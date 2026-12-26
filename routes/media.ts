import type { FastifyInstance } from 'fastify';
import { createWriteStream } from 'node:fs';
import fs from 'node:fs/promises';
import nodePath from 'node:path';
import { pipeline } from 'node:stream/promises';
import { spawn } from 'node:child_process';

const MEDIA_ROOT = nodePath.resolve('media');
const IMAGES_DIR = nodePath.join(MEDIA_ROOT, 'images');
const VIDEOS_DIR = nodePath.join(MEDIA_ROOT, 'videos');
const MODELS_ROOT = nodePath.resolve('models');
const ROOMS_DIR = nodePath.resolve('models', 'Rooms');
const FILES_DIR = nodePath.resolve('files');
const TMP_DIR = nodePath.resolve('tmp_uploads');
const BLENDER_SCRIPT = nodePath.resolve('scripts', 'convert_blend_room.py');

const IMAGE_EXTS = new Set(['.jpg', '.jpeg', '.png', '.webp']);
const VIDEO_EXTS = new Set(['.mp4', '.webm']);

export interface MediaItem {
    path: string;
    type: 'image' | 'video';
    name: string;
    size: number;
    mtime: number;
}

function sanitizeFileName(raw: string): string {
    const base = nodePath.basename(raw || '').trim();
    return base.replace(/[<>:"/\\|?*\x00-\x1F]/g, '_');
}

function sanitizeRoomKey(rawBase: string): string {
    const cleaned = rawBase
        .trim()
        .replace(/[^A-Za-z0-9_-]+/g, '_')
        .replace(/^_+|_+$/g, '')
        .slice(0, 48);
    return cleaned || `room_${Date.now()}`;
}

async function listDirMedia(dir: string, urlPrefix: string, type: 'image' | 'video', exts: Set<string>): Promise<MediaItem[]> {
    let entries;
    try {
        entries = await fs.readdir(dir, { withFileTypes: true });
    } catch (err: any) {
        if (err?.code === 'ENOENT') return [];
        throw err;
    }

    const items: MediaItem[] = [];
    for (const e of entries) {
        if (!e.isFile()) continue;
        const ext = nodePath.extname(e.name).toLowerCase();
        if (!exts.has(ext)) continue;
        const st = await fs.stat(nodePath.join(dir, e.name));
        items.push({
            path: `${urlPrefix}/${e.name}`,
            type,
            name: e.name,
            size: st.size,
            mtime: Math.floor(st.mtimeMs),
        });
    }
    return items;
}

function runBlenderConvert(blendPath: string, outGlbPath: string, presetsJsonPath: string, key: string): Promise<any> {
    return new Promise((resolve, reject) => {
        const blenderBin = process.env.BLENDER_BIN || 'blender';
        const args = [
            '-b',
            blendPath,
            '--python',
            BLENDER_SCRIPT,
            '--',
            '--out-glb',
            outGlbPath,
            '--presets-json',
            presetsJsonPath,
            '--key',
            key,
        ];

        const proc = spawn(blenderBin, args, { stdio: ['ignore', 'pipe', 'pipe'] });
        let stdout = '';
        let stderr = '';

        const timer = setTimeout(() => {
            proc.kill('SIGKILL');
            reject(new Error('Blender conversion timeout (180s)'));
        }, 180_000);

        proc.stdout.on('data', (d) => { stdout += d.toString(); });
        proc.stderr.on('data', (d) => { stderr += d.toString(); });

        proc.on('error', (err) => {
            clearTimeout(timer);
            reject(new Error(`Не удалось запустить Blender (${blenderBin}): ${err.message}`));
        });

        proc.on('close', (code) => {
            clearTimeout(timer);
            const marker = 'CONVERT_RESULT_JSON:';
            const idx = stdout.lastIndexOf(marker);
            if (code === 0 && idx >= 0) {
                const line = stdout.slice(idx + marker.length).split(/\r?\n/)[0].trim();
                try {
                    return resolve(JSON.parse(line));
                } catch {
                    // fall through to ok fallback
                }
                return resolve({ ok: true, key });
            }
            const tail = (stderr || stdout).slice(-600);
            reject(new Error(`Blender exit code ${code}: ${tail}`));
        });
    });
}

export async function MediaRoutes(fastify: FastifyInstance) {
    await fs.mkdir(IMAGES_DIR, { recursive: true });
    await fs.mkdir(VIDEOS_DIR, { recursive: true });
    await fs.mkdir(ROOMS_DIR, { recursive: true });
    await fs.mkdir(TMP_DIR, { recursive: true });

    fastify.get('/health', async (_request, reply) => {
        return reply.code(200).send({
            ok: true,
            blenderBin: process.env.BLENDER_BIN || 'blender',
        });
    });

    // Серверные пресеты освещения всех залов (вместо зашитого в .exe Resources/RoomLightingPresets.json)
    fastify.get('/getLightingPresets', async (_request, reply) => {
        const presetsPath = nodePath.join(FILES_DIR, 'lighting_presets.json');
        try {
            const raw = (await fs.readFile(presetsPath, 'utf8')).replace(/^\uFEFF/, '');
            return reply.code(200).type('application/json').send(raw);
        } catch (err: any) {
            if (err?.code === 'ENOENT') return reply.code(200).send({});
            return reply.code(500).send({ ok: false, res: 'Ошибка чтения lighting_presets.json' });
        }
    });

    // Глобальная конфигурация музея (в т.ч. какая комната назначена стартовой / Главным холлом)
    fastify.get('/getMuseumConfig', async (_request, reply) => {
        const cfgPath = nodePath.join(FILES_DIR, 'museum_config.json');
        try {
            const raw = (await fs.readFile(cfgPath, 'utf8')).replace(/^\uFEFF/, '');
            return reply.code(200).type('application/json').send(raw);
        } catch (err: any) {
            if (err?.code === 'ENOENT') return reply.code(200).send({ startRoomId: 'hall' });
            return reply.code(500).send({ ok: false, res: 'Ошибка чтения museum_config.json' });
        }
    });

    fastify.post<{ Body: { startRoomId?: string } }>('/setMuseumConfig', async (request, reply) => {
        const startRoomId = typeof request.body?.startRoomId === 'string' ? request.body.startRoomId.trim() : '';
        if (!startRoomId || !/^[A-Za-z0-9_-]{1,64}$/.test(startRoomId)) {
            return reply.code(400).send({ ok: false, res: 'Некорректный ID стартовой комнаты' });
        }
        const cfgPath = nodePath.join(FILES_DIR, 'museum_config.json');
        await fs.mkdir(FILES_DIR, { recursive: true });
        const payload = JSON.stringify({ startRoomId }, null, 2);
        const tmp = `${cfgPath}.${process.pid}.tmp`;
        await fs.writeFile(tmp, payload, 'utf8');
        await fs.rename(tmp, cfgPath);
        return reply.code(200).send({ ok: true, startRoomId });
    });

    fastify.get('/getMediaList', async (_request, reply) => {
        try {
            const [images, videos] = await Promise.all([
                listDirMedia(IMAGES_DIR, '/media/images', 'image', IMAGE_EXTS),
                listDirMedia(VIDEOS_DIR, '/media/videos', 'video', VIDEO_EXTS),
            ]);
            const items = [...images, ...videos].sort((a, b) => a.name.localeCompare(b.name, 'ru'));
            return reply.code(200).send({ ok: true, items });
        } catch (err: any) {
            fastify.log.error({ err }, '[getMediaList error]');
            return reply.code(500).send({ ok: false, res: 'Ошибка чтения медиатеки' });
        }
    });

    fastify.post('/uploadMedia', async (request, reply) => {
        let uploaded: MediaItem | null = null;
        for await (const file of request.files()) {
            if (uploaded) {
                file.file.resume();
                continue;
            }
            const safeName = sanitizeFileName(file.filename || '');
            const ext = nodePath.extname(safeName).toLowerCase();
            let type: 'image' | 'video' | null = null;
            let targetDir = '';
            let urlPrefix = '';

            if (IMAGE_EXTS.has(ext)) {
                type = 'image';
                targetDir = IMAGES_DIR;
                urlPrefix = '/media/images';
            } else if (VIDEO_EXTS.has(ext)) {
                type = 'video';
                targetDir = VIDEOS_DIR;
                urlPrefix = '/media/videos';
            } else {
                file.file.resume();
                return reply.code(400).send({
                    ok: false,
                    res: 'Неподдерживаемый формат. Разрешены: .jpg, .png, .webp, .mp4, .webm',
                });
            }

            await fs.mkdir(targetDir, { recursive: true });
            const destPath = nodePath.join(targetDir, safeName);
            await pipeline(file.file, createWriteStream(destPath));

            if (file.file.truncated) {
                await fs.unlink(destPath).catch(() => {});
                return reply.code(400).send({ ok: false, res: 'Файл превышает максимальный размер' });
            }

            const st = await fs.stat(destPath);
            uploaded = {
                path: `${urlPrefix}/${safeName}`,
                type,
                name: safeName,
                size: st.size,
                mtime: Math.floor(st.mtimeMs),
            };
        }

        if (!uploaded) {
            return reply.code(400).send({ ok: false, res: 'Файл не передан' });
        }

        return reply.code(200).send({ ok: true, ...uploaded });
    });

    fastify.post<{ Body: { path?: string } }>('/deleteMedia', async (request, reply) => {
        const rel = request.body?.path;
        if (typeof rel !== 'string' || !rel) {
            return reply.code(400).send({ ok: false, res: 'Не указан путь' });
        }
        const clean = rel.replace(/\\/g, '/').replace(/^\/?media\//, '');
        const full = nodePath.resolve(MEDIA_ROOT, clean);
        if (!full.startsWith(MEDIA_ROOT + nodePath.sep)) {
            return reply.code(400).send({ ok: false, res: 'Некорректный путь' });
        }
        try {
            await fs.unlink(full);
            return reply.code(200).send({ ok: true });
        } catch (err: any) {
            if (err?.code === 'ENOENT') return reply.code(404).send({ ok: false, res: 'Файл не найден' });
            return reply.code(500).send({ ok: false, res: 'Ошибка удаления файла' });
        }
    });

    // Удаление 3D-модели (.glb) на сервере (предмет или модель комнаты)
    fastify.post<{ Body: { path?: string } }>('/deleteModel', async (request, reply) => {
        const rel = request.body?.path;
        if (typeof rel !== 'string' || !rel) {
            return reply.code(400).send({ ok: false, res: 'Не указан путь к модели' });
        }
        const clean = rel.replace(/\\/g, '/').replace(/^\/?models\//i, '');
        if (!clean.toLowerCase().endsWith('.glb')) {
            return reply.code(400).send({ ok: false, res: 'Можно удалять только .glb файлы' });
        }
        const lowerClean = clean.toLowerCase();
        const baseFile = nodePath.basename(lowerClean);
        if (lowerClean === 'rooms/hall.glb'
            || baseFile === 'framed_painting.glb'
            || baseFile === 'lectern_book.glb'
            || baseFile === 'museum_door.glb') {
            return reply.code(400).send({ ok: false, res: 'Системную базовую модель удалять нельзя' });
        }
        const full = nodePath.resolve(MODELS_ROOT, clean);
        if (!full.startsWith(MODELS_ROOT + nodePath.sep)) {
            return reply.code(400).send({ ok: false, res: 'Некорректный путь модели' });
        }
        try {
            await fs.unlink(full);
            return reply.code(200).send({ ok: true });
        } catch (err: any) {
            if (err?.code === 'ENOENT') return reply.code(404).send({ ok: false, res: 'Модель не найдена' });
            return reply.code(500).send({ ok: false, res: 'Ошибка удаления модели' });
        }
    });

    // Загрузка .blend комнаты -> headless Blender конвертирует в .glb + извлекает свет в files/lighting_presets.json
    fastify.post('/uploadBlendRoom', async (request, reply) => {
        let tmpBlendPath: string | null = null;
        let origName = '';

        try {
            for await (const file of request.files()) {
                if (tmpBlendPath) {
                    file.file.resume();
                    continue;
                }
                origName = sanitizeFileName(file.filename || '');
                if (nodePath.extname(origName).toLowerCase() !== '.blend') {
                    file.file.resume();
                    return reply.code(400).send({ ok: false, res: 'Ожидается файл .blend' });
                }
                await fs.mkdir(TMP_DIR, { recursive: true });
                tmpBlendPath = nodePath.join(TMP_DIR, `${Date.now()}_${origName}`);
                await pipeline(file.file, createWriteStream(tmpBlendPath));
                if (file.file.truncated) {
                    await fs.unlink(tmpBlendPath).catch(() => {});
                    return reply.code(400).send({ ok: false, res: 'Файл .blend превышает 300 МБ' });
                }
            }

            if (!tmpBlendPath) {
                return reply.code(400).send({ ok: false, res: 'Файл .blend не передан' });
            }

            const rawBase = nodePath.basename(origName, nodePath.extname(origName));
            const safeKey = sanitizeRoomKey(rawBase);
            const outGlbName = `${safeKey}.glb`;
            const outGlbPath = nodePath.join(ROOMS_DIR, outGlbName);
            const presetsPath = nodePath.join(FILES_DIR, 'lighting_presets.json');

            fastify.log.info({ origName, safeKey, outGlbPath }, '[uploadBlendRoom] Starting Blender conversion');
            const summary = await runBlenderConvert(tmpBlendPath, outGlbPath, presetsPath, safeKey);

            return reply.code(200).send({
                ok: true,
                path: `/models/Rooms/${outGlbName}`,
                modelPath: `Models/Rooms/${outGlbName}`,
                presetKey: safeKey,
                lightsCount: summary.lightsCount ?? 0,
                emissivesCount: summary.emissivesCount ?? 0,
                hasSun: Boolean(summary.hasSun),
                sizeBytes: summary.sizeBytes ?? 0,
            });
        } catch (err: any) {
            fastify.log.error({ err }, '[uploadBlendRoom error]');
            return reply.code(500).send({ ok: false, res: err?.message || 'Ошибка конвертации .blend' });
        } finally {
            if (tmpBlendPath) {
                await fs.unlink(tmpBlendPath).catch(() => {});
            }
        }
    });
}
