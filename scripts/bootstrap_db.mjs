/**
 * Идемпотентная инициализация базы данных PostgreSQL при запуске сервера (Docker или VPS):
 *   1. Ждёт готовности PostgreSQL (до 30 секунд).
 *   2. Если таблица `users` ещё не создана — применяет `schema.sql`.
 *   3. Добавляет все базовые ключи доступа музея (включая EDIT_ROOM_HALL) и очищает устаревшие CREATE_ROOMS / DELETE_ROOMS.
 *   4. Если в базе нет ни одного администратора — создаёт стартового администратора
 *      из переменных окружения ADMIN_EMAIL / ADMIN_PASSWORD (по умолчанию admin@museum.local / 123456).
 */
import 'dotenv/config';
import fs from 'node:fs';
import crypto from 'node:crypto';
import bcrypt from 'bcrypt';
import { Client } from 'pg';

const CONN_STR = process.env.DATABASE_URL;
if (!CONN_STR) {
    console.error('[bootstrap-db] DATABASE_URL is not set!');
    process.exit(1);
}

const ALL_KEYS = [
    'EDIT_ROOM_HALL',
    'EDIT_ROOM_IVITSH',
    'EDIT_ROOM_IFMEN',
    'EDIT_ROOM_UIN',
    'EDIT_ROOM_IUEF',
    'EDIT_ROOM_IGNIST',
    'EDIT_ROOM_IKI',
    'EDIT_ROOM_IPTD',
    'EDIT_ROOM_IPP',
];

const DEPRECATED_KEYS = ['CREATE_ROOMS', 'DELETE_ROOMS'];

async function connectWithRetry(retries = 20, delayMs = 1500) {
    for (let i = 1; i <= retries; i++) {
        const client = new Client({ connectionString: CONN_STR });
        try {
            await client.connect();
            return client;
        } catch (err) {
            if (i === retries) throw err;
            console.log(`[bootstrap-db] Waiting for PostgreSQL (${i}/${retries})...`);
            await new Promise((r) => setTimeout(r, delayMs));
        }
    }
    throw new Error('Could not connect to PostgreSQL');
}

async function run() {
    const client = await connectWithRetry();
    try {
        const tbl = await client.query(`SELECT to_regclass('public.users') AS t`);
        if (!tbl.rows[0].t) {
            console.log('[bootstrap-db] Fresh database detected — applying schema.sql...');
            await client.query(fs.readFileSync('schema.sql', 'utf8'));
        }

        for (const dep of DEPRECATED_KEYS) {
            await client.query('DELETE FROM keys WHERE key = $1', [dep]);
            await client.query(
                'UPDATE moderators SET permissions = array_remove(permissions, $1) WHERE $1 = ANY(permissions)',
                [dep]
            );
        }

        for (const k of ALL_KEYS) {
            await client.query('INSERT INTO keys (key) VALUES ($1) ON CONFLICT (key) DO NOTHING', [k]);
        }

        const adminCheck = await client.query(`SELECT id, email FROM users WHERE status = 'admin' LIMIT 1`);
        if (adminCheck.rows.length === 0) {
            const adminEmail = (process.env.ADMIN_EMAIL || 'admin@museum.local').trim().toLowerCase();
            const adminPass = process.env.ADMIN_PASSWORD || '123456';
            const adminName = process.env.ADMIN_NAME || 'Администратор';
            const hash = await bcrypt.hash(adminPass, 10);
            const token = crypto.randomBytes(24).toString('hex');

            await client.query(
                `INSERT INTO users (token, name, email, password, status, confirmation, is_blocked)
                 VALUES ($1, $2, $3, $4, 'admin', 'confirmed', false)
                 ON CONFLICT (email) DO NOTHING`,
                [token, adminName, adminEmail, hash]
            );
            console.log(`[bootstrap-db] Seeded initial administrator: ${adminEmail} (change default password in production!)`);
        }

        console.log('[bootstrap-db] Database schema and keys are ready.');
    } finally {
        await client.end();
    }
}

run().catch((err) => {
    console.error('[bootstrap-db] Fatal error:', err);
    process.exit(1);
});
