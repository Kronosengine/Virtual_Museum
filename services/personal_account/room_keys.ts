import { fastify } from '../../index.ts';
import { Models } from '../work_with_models/models.ts';

// Базовое соответствие исторических ID комнат КГУ их каноническим ключам,
// чтобы не плодить дубликаты (например room_8 -> EDIT_ROOM_IVITSH, а не EDIT_ROOM_ROOM_8).
const CANONICAL_ROOM_KEYS: Record<string, string> = {
    hall: 'EDIT_ROOM_HALL',
    room_3: 'EDIT_ROOM_IFMEN',
    ifmen: 'EDIT_ROOM_IFMEN',
    room_7: 'EDIT_ROOM_IPTD',
    iptd: 'EDIT_ROOM_IPTD',
    room_8: 'EDIT_ROOM_IVITSH',
    ivitsh: 'EDIT_ROOM_IVITSH',
    ignist: 'EDIT_ROOM_IGNIST',
    iki: 'EDIT_ROOM_IKI',
    ipp: 'EDIT_ROOM_IPP',
    iuef: 'EDIT_ROOM_IUEF',
    uin: 'EDIT_ROOM_UIN',
    yin: 'EDIT_ROOM_UIN',
};

const SYSTEM_JSONS = new Set(['lighting_presets', 'museum_config']);

// Устаревшие ключи CREATE_ROOMS / DELETE_ROOMS — создание и удаление комнат доступно только администратору.
const DEPRECATED_KEYS = ['CREATE_ROOMS', 'DELETE_ROOMS'];

export function isDeprecatedRoomAdminKey(key: string): boolean {
    const u = (key || '').trim().toUpperCase();
    return u === 'CREATE_ROOMS' || u === 'DELETE_ROOMS';
}

export function roomKeyForJsonName(fileOrId: string): string | null {
    const clean = (fileOrId || '')
        .replace(/\\/g, '/')
        .replace(/^\/?files\//i, '')
        .replace(/\.json$/i, '')
        .trim()
        .toLowerCase();
    if (!clean || SYSTEM_JSONS.has(clean)) return null;
    if (CANONICAL_ROOM_KEYS[clean]) return CANONICAL_ROOM_KEYS[clean];
    const safe = clean.replace(/[^a-z0-9_]/g, '_').replace(/_+/g, '_').replace(/^_|_$/g, '').toUpperCase();
    return safe ? `EDIT_ROOM_${safe}` : null;
}

export async function ensureRoomKeyInDb(fileOrId: string): Promise<string | null> {
    const key = roomKeyForJsonName(fileOrId);
    if (!key) return null;
    try {
        await fastify.pg.pool.query(
            'INSERT INTO keys (key) VALUES ($1) ON CONFLICT (key) DO NOTHING',
            [key]
        );
    } catch (err) {
        fastify.log.warn({ key, err }, '[room_keys] Failed to register room key');
    }
    return key;
}

export async function removeRoomKeyFromDb(fileOrId: string): Promise<void> {
    const clean = (fileOrId || '').replace(/\.json$/i, '').trim().toLowerCase();
    // Базовый ключ Главного холла никогда не удаляем
    if (!clean || clean === 'hall') return;
    const key = roomKeyForJsonName(clean);
    if (!key) return;
    try {
        await fastify.pg.pool.query('DELETE FROM keys WHERE key = $1', [key]);
        await fastify.pg.pool.query(
            'UPDATE moderators SET permissions = array_remove(permissions, $1) WHERE $1 = ANY(permissions)',
            [key]
        );
    } catch (err) {
        fastify.log.warn({ key, err }, '[room_keys] Failed to remove deleted room key');
    }
}

export async function syncAllRoomKeysFromDisk(): Promise<void> {
    try {
        // Убираем устаревшие ключи CREATE_ROOMS / DELETE_ROOMS из БД и прав модераторов
        for (const dep of DEPRECATED_KEYS) {
            await fastify.pg.pool.query('DELETE FROM keys WHERE key = $1', [dep]);
            await fastify.pg.pool.query(
                'UPDATE moderators SET permissions = array_remove(permissions, $1) WHERE $1 = ANY(permissions)',
                [dep]
            );
        }

        const items = await Models.ListJsons();
        await fastify.pg.pool.query(
            'INSERT INTO keys (key) VALUES ($1) ON CONFLICT (key) DO NOTHING',
            ['EDIT_ROOM_HALL']
        );
        for (const it of items) {
            const key = roomKeyForJsonName(it.path);
            if (key) {
                await fastify.pg.pool.query(
                    'INSERT INTO keys (key) VALUES ($1) ON CONFLICT (key) DO NOTHING',
                    [key]
                );
            }
        }
    } catch (err) {
        fastify.log.warn({ err }, '[room_keys] Failed to sync keys from files/');
    }
}
