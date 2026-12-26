import fs from 'node:fs/promises';
import { NodeIO, getBounds } from '@gltf-transform/core';
import { ALL_EXTENSIONS } from '@gltf-transform/extensions';
import { dequantize, center } from '@gltf-transform/functions';
import { MeshoptDecoder } from 'meshoptimizer';
// @ts-ignore draco3dgltf ships untyped CommonJS/ESM glue
import draco3d from 'draco3dgltf';

const UNSUPPORTED_IN_UNITY = new Set([
    'EXT_meshopt_compression',
    'KHR_draco_mesh_compression',
    'KHR_mesh_quantization',
]);

let cachedIO: NodeIO | null = null;

async function getIO(): Promise<NodeIO> {
    if (cachedIO) return cachedIO;
    await MeshoptDecoder.ready;
    const dracoDecoder = await draco3d.createDecoderModule();
    cachedIO = new NodeIO()
        .registerExtensions(ALL_EXTENSIONS)
        .registerDependencies({
            'meshopt.decoder': MeshoptDecoder,
            'draco3d.decoder': dracoDecoder,
        });
    return cachedIO;
}

function readGlbJsonHeader(buf: Buffer): any | null {
    if (buf.length < 20) return null;
    if (buf.readUInt32LE(0) !== 0x46546c67) return null; // "glTF"
    const jsonLen = buf.readUInt32LE(12);
    if (20 + jsonLen > buf.length) return null;
    try {
        return JSON.parse(buf.subarray(20, 20 + jsonLen).toString('utf8'));
    } catch {
        return null;
    }
}

export interface GlbNormalizeResult {
    normalized: boolean;
    removedExtensions: string[];
    scaleApplied: number;
    dimensionsAfter?: [number, number, number];
}

/**
 * Автоматически распаковывает .glb с расширениями EXT_meshopt_compression / KHR_draco_mesh_compression /
 * KHR_mesh_quantization (например модели из Tripo3D, Meshy, Sketchfab) в чистый стандартный GLB,
 * который 100% поддерживается Unity glTFast без дополнительных нативных плагинов.
 * Для комнат (isRoom = true) также вычисляет реальные габариты сцены после деквантизации и
 * нормализует миниатюрные AI-модели (высотой < 2.2 м) до натурального масштаба зала/замка, ставя пол на Y=0.
 */
export async function normalizeGlbForUnity(fullPath: string, isRoom: boolean): Promise<GlbNormalizeResult> {
    const raw = await fs.readFile(fullPath);
    const hdr = readGlbJsonHeader(raw);
    if (!hdr) return { normalized: false, removedExtensions: [], scaleApplied: 1 };

    const used: string[] = Array.from(new Set([
        ...(Array.isArray(hdr.extensionsUsed) ? hdr.extensionsUsed : []),
        ...(Array.isArray(hdr.extensionsRequired) ? hdr.extensionsRequired : []),
    ]));
    const badExts = used.filter((e) => UNSUPPORTED_IN_UNITY.has(e));

    // Быстрый выход для обычных экспонатов без неподдерживаемых расширений
    if (badExts.length === 0 && !isRoom) {
        return { normalized: false, removedExtensions: [], scaleApplied: 1 };
    }

    const io = await getIO();
    const doc = await io.read(fullPath);

    // 1. Декодируем квантизацию и удаляем расширения сжатия (Meshopt / Draco / Quantization)
    if (badExts.length > 0) {
        await doc.transform(dequantize());
        for (const ext of doc.getRoot().listExtensionsUsed()) {
            if (UNSUPPORTED_IN_UNITY.has(ext.extensionName)) {
                ext.dispose();
            }
        }
    }

    // 2. Вычисляем точные габариты сцены в метрах (после деквантизации и с учётом иерархии узлов)
    const scene = doc.getRoot().getDefaultScene() || doc.getRoot().listScenes()[0];
    let scaleApplied = 1;
    let needsRoomRescale = false;
    let dimsAfter: [number, number, number] | undefined;

    if (isRoom && scene) {
        const b = getBounds(scene);
        const w = b.max[0] - b.min[0];
        const h = b.max[1] - b.min[1];
        const d = b.max[2] - b.min[2];
        const horiz = Math.max(w, d);

        if (h > 0.01 && h < 2.2) {
            needsRoomRescale = true;
            // Широкие залы (соотношение ширина/высота > 1.5) приводим к ~7м высоты (12-16м ширина),
            // высокие здания/замки — к ~14м высоты. Модератор сможет подкорректировать масштаб в Free-Fly (+/-).
            const targetHeight = horiz / h > 1.5 ? 7.0 : 14.0;
            scaleApplied = Math.round((targetHeight / h) * 100) / 100;

            for (const sc of doc.getRoot().listScenes()) {
                for (const node of sc.listChildren()) {
                    const s = node.getScale();
                    node.setScale([s[0] * scaleApplied, s[1] * scaleApplied, s[2] * scaleApplied]);
                }
            }
            // Центрируем ПОСЛЕ масштабирования, чтобы нижняя точка модели встала ровно на Y = 0
            await doc.transform(center({ pivot: 'below' }));

            // Для одиночных AI-мешей (Tripo3D / Meshy) включаем doubleSided, чтобы стены были видны и изнутри, и снаружи
            if (doc.getRoot().listMeshes().length <= 2) {
                for (const mat of doc.getRoot().listMaterials()) {
                    mat.setDoubleSided(true);
                }
            }

            const b2 = getBounds(scene);
            dimsAfter = [
                Math.round((b2.max[0] - b2.min[0]) * 100) / 100,
                Math.round((b2.max[1] - b2.min[1]) * 100) / 100,
                Math.round((b2.max[2] - b2.min[2]) * 100) / 100,
            ];
        }
    }

    if (badExts.length === 0 && !needsRoomRescale) {
        return { normalized: false, removedExtensions: [], scaleApplied: 1 };
    }

    const tmpPath = `${fullPath}.${process.pid}.norm.glb`;
    await io.write(tmpPath, doc);
    await fs.rename(tmpPath, fullPath);

    return { normalized: true, removedExtensions: badExts, scaleApplied, dimensionsAfter: dimsAfter };
}
