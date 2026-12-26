import type {MultipartFile} from '@fastify/multipart';
import { createWriteStream } from 'node:fs';
import fs from 'node:fs/promises';
import path from 'node:path';
import crypto from 'node:crypto';
import { pipeline } from 'node:stream/promises';
import { model_returns } from '../../returns/return_types.ts';
import nodePath from 'node:path';
type DataType = {
    key: string,
    title: string,
    path: string
}
type FileType = '.json' | '.glb';
type LoadModelData = {data: MultipartFile, fileType: FileType, folder?: string}
type LoadModelResponse = {ok: false, res: string} | {ok: true, path?: string, modelPath?: string}
type ReturnType = Array<DataType>
type CheckPathReturn = string | null;
export type JsonInfo = {
    path: string, 
    hash: string, 
    mtime: number
}
const MODELS_ROOT = nodePath.resolve('models');
const LOAD_MODEL_PATH = nodePath.resolve('models', 'load_models');
const ALLOWED_MODEL_FOLDERS = new Set(['Rooms', 'Furniture', 'Awards', 'load_models']);
const LOAD_JSON_PATH = nodePath.resolve('files');
const HISTORY_PATH = nodePath.join(LOAD_JSON_PATH, '_history');
const JSON_NAME_RE = /^[A-Za-z0-9_-]{1,64}\.json$/;
const SYSTEM_JSON_NAMES = new Set(['lighting_presets.json', 'museum_config.json']);
const MAX_JSON_SIZE = 5 * 1024 * 1024;
export class Models {
    public static async GetManifest(rootDir: string): Promise<DataType[]> {
        const files = await this.GetFilePath(rootDir);

        return files.map((item) => {
            return {
                key: item.key,
                title: item.title,
                path: `/models/${item.path}`,
            };
        });
    }
    public static CheckPath(path: string) : CheckPathReturn {
        const pathArr = path.split('/');
        const fileName = pathArr[pathArr.length - 1];
        const fileNameArr = fileName.split('.');
        if ((fileNameArr[fileNameArr.length - 1] || '').toLowerCase() !== "glb") {
            return model_returns.errorDataFormat;
        }
        return null;
    }
    public static JsonNameFromPath(p: string): string | null {
        const clean = p.replace(/\\/g, '/').replace(/^\/?files\//, '').replace(/^\//, '');
        return JSON_NAME_RE.test(clean) ? clean : null;
    }
    public static HashBuffer(buf: Buffer): string {
        return crypto.createHash('sha1').update(buf).digest('hex');
    }
    private static async GetFilePath(rootDir: string): Promise<ReturnType>{
        const data: DataType[] = [];
        const entries = await fs.readdir(rootDir, {
            recursive: true,
            withFileTypes: true,
        });
        entries.forEach((element) => {
            if (element.isFile() && element.name.toLowerCase().endsWith('.glb')) {
                const parentDir = element.parentPath;
                const fullPath = path.join(parentDir, element.name);
                const relPath = path.relative(rootDir, fullPath).split(path.sep);
                data.push({
                    key: relPath[relPath.length - 2] + "/" + relPath[relPath.length - 1],
                    title: relPath[relPath.length - 1].split('.')[0],
                    path: relPath.join('/')
                })
            }
        })
        return data;
    }

    // ---------- JSON комнат ----------

    public static async ListJsons(): Promise<JsonInfo[]> {
        let entries;
        try {
            entries = await fs.readdir(LOAD_JSON_PATH, { withFileTypes: true });
        } catch (err: any) {
            if (err?.code === 'ENOENT') return [];
            throw err;
        }
        const result: JsonInfo[] = [];
        for (const entry of entries) {
            if (!entry.isFile() || !JSON_NAME_RE.test(entry.name) || SYSTEM_JSON_NAMES.has(entry.name)) continue;
            const full = path.join(LOAD_JSON_PATH, entry.name);
            const [buf, st] = await Promise.all([fs.readFile(full), fs.stat(full)]);
            result.push({
                path: `files/${entry.name}`,
                hash: this.HashBuffer(buf),
                mtime: Math.floor(st.mtimeMs),
            });
        }
        return result;
    }

    public static async ReadJson(name: string): Promise<Buffer | null> {
        try {
            return await fs.readFile(path.join(LOAD_JSON_PATH, name));
        } catch (err: any) {
            if (err?.code === 'ENOENT') return null;
            throw err;
        }
    }

    // Старая версия не пропадает, а уходит в files/_history
    private static async Archive(name: string, tag: string): Promise<void> {
        await fs.mkdir(HISTORY_PATH, { recursive: true });
        const stamp = new Date().toISOString().replace(/[:.]/g, '-');
        const base = name.replace(/\.json$/, '');
        await fs.copyFile(
            path.join(LOAD_JSON_PATH, name),
            path.join(HISTORY_PATH, `${base}.${stamp}${tag}.json`)
        );
    }

    public static async SaveJson(name: string, buf: Buffer): Promise<void> {
        await fs.mkdir(LOAD_JSON_PATH, { recursive: true });
        const full = path.join(LOAD_JSON_PATH, name);

        const old = await this.ReadJson(name);
        if (old !== null) {
            if (this.HashBuffer(old) === this.HashBuffer(buf)) return;   // ничего не изменилось
            await this.Archive(name, '');
        }

        // Пишем во временный файл и переименовываем, чтобы читающий никогда не увидел наполовину записанный JSON
        const tmp = `${full}.${process.pid}.tmp`;
        await fs.writeFile(tmp, buf);
        await fs.rename(tmp, full);
    }

    public static async DeleteJson(name: string): Promise<boolean> {
        if (SYSTEM_JSON_NAMES.has(name.toLowerCase())) return false;
        const full = path.join(LOAD_JSON_PATH, name);
        try {
            await fs.access(full);
        } catch {
            return false;
        }
        await this.Archive(name, '.deleted');
        await fs.unlink(full);
        return true;
    }

    public static async LoadModelFile({data, fileType, folder} 
        : LoadModelData) 
        : Promise<LoadModelResponse> {
        const filename = path.basename(data.filename || '');

        if (fileType === '.json') {
            if (!JSON_NAME_RE.test(filename)) {
                data.file.resume();
                return {ok: false, res: model_returns.errorFileFormat};
            }
            let buf: Buffer;
            try {
                buf = await data.toBuffer();
            } catch {
                return {ok: false, res: model_returns.sizeError};
            }
            if (buf.length > MAX_JSON_SIZE) {
                return {ok: false, res: model_returns.sizeError};
            }
            try {
                JSON.parse(buf.toString('utf8').replace(/^\uFEFF/, ''));
            } catch {
                return {ok: false, res: model_returns.errorDataFormat};
            }
            await this.SaveJson(filename, buf);
            return { ok: true };
        }

        if (path.extname(filename).toLowerCase() !== fileType) {
            data.file.resume(); 
            return {ok: false, res: model_returns.errorFileFormat};
        }

        const targetFolder = folder && ALLOWED_MODEL_FOLDERS.has(folder) ? folder : 'load_models';
        const targetDir = path.join(MODELS_ROOT, targetFolder);
        await fs.mkdir(targetDir, { recursive: true });
        const safeFile = filename.replace(/[<>:"/\\|?*\x00-\x1F]/g, '_');
        const filepath = path.join(targetDir, safeFile);
        await pipeline(data.file, createWriteStream(filepath));

        if (data.file.truncated) {
            await fs.unlink(filepath);
            return {
                ok: false,
                res: model_returns.sizeError
            }
        }
        return {
            ok: true,
            path: `/models/${targetFolder}/${safeFile}`,
            modelPath: `Models/${targetFolder}/${safeFile}`,
        };
    }
}
