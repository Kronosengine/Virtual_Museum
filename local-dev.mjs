/**
 * Local all-in-one development launcher (Windows / Linux / Mac — no Docker required):
 *   1. Starts portable embedded PostgreSQL 16 on 127.0.0.1:5432 (.local-pgdata)
 *   2. Creates database `mydatabase` & applies schema.sql if first run
 *   3. Seeds all 9 museum room keys (including EDIT_ROOM_HALL) and local test accounts:
 *        admin@museum.local  / 123456  (Администратор — полный доступ, ключи, создание и удаление комнат)
 *        moder1@museum.local / 123456  (Модератор — ИВИТШ, ИФМЕН)
 *        moder2@museum.local / 123456  (Модератор — ИГНИСТ, Главный холл)
 *   4. Starts Fastify server on http://127.0.0.1:3000
 */

import EmbeddedPostgres from 'embedded-postgres';
import { Client } from 'pg';
import bcrypt from 'bcrypt';
import fs from 'node:fs';
import path from 'node:path';
import { spawn } from 'node:child_process';

const PG_DIR = path.resolve('.local-pgdata');
const PG_USER = 'user';
const PG_PASS = 'password';
const PG_DB = 'mydatabase';
const PG_PORT = 5432;
const CONN_STR = `postgresql://${PG_USER}:${PG_PASS}@127.0.0.1:${PG_PORT}/${PG_DB}`;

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

async function initDbAndSeed() {
    const client = new Client({ connectionString: CONN_STR });
    await client.connect();

    // Check if users table exists
    const tbl = await client.query(`SELECT to_regclass('public.users') AS t`);
    if (!tbl.rows[0].t) {
        console.log('[local-dev] Applying schema.sql...');
        await client.query(fs.readFileSync('schema.sql', 'utf8'));
    }

    // Clean deprecated keys (room creation/deletion is admin-only)
    for (const dep of DEPRECATED_KEYS) {
        await client.query('DELETE FROM keys WHERE key = $1', [dep]);
        await client.query(
            'UPDATE moderators SET permissions = array_remove(permissions, $1) WHERE $1 = ANY(permissions)',
            [dep]
        );
    }

    // Seed all keys idempotently
    for (const k of ALL_KEYS) {
        await client.query('INSERT INTO keys (key) VALUES ($1) ON CONFLICT (key) DO NOTHING', [k]);
    }

    // Seed test accounts idempotently (password = 123456)
    const passHash = await bcrypt.hash('123456', 10);
    const seedUsers = [
        { token: 'local-admin-token-001', name: 'Администратор', email: 'admin@museum.local', status: 'admin', perms: null },
        { token: 'local-moder1-token-002', name: 'Модератор 1', email: 'moder1@museum.local', status: 'moderator', perms: ['EDIT_ROOM_IVITSH', 'EDIT_ROOM_IFMEN'] },
        { token: 'local-moder2-token-003', name: 'Модератор 2', email: 'moder2@museum.local', status: 'moderator', perms: ['EDIT_ROOM_HALL', 'EDIT_ROOM_IGNIST'] },
    ];

    for (const u of seedUsers) {
        const res = await client.query(
            `INSERT INTO users (token, name, email, password, status, confirmation, is_blocked)
             VALUES ($1, $2, $3, $4, $5, 'confirmed', false)
             ON CONFLICT (email) DO UPDATE SET email = EXCLUDED.email
             RETURNING id`,
            [u.token, u.name, u.email, passHash, u.status]
        );
        if (u.status === 'moderator' && u.perms) {
            await client.query(
                `INSERT INTO moderators (user_id, permissions)
                 VALUES ($1, $2)
                 ON CONFLICT (user_id) DO NOTHING`,
                [res.rows[0].id, u.perms]
            );
        }
    }

    await client.end();
    console.log('[local-dev] PostgreSQL ready & seeded! Test accounts (password: 123456):');
    console.log('   admin@museum.local  (admin)');
    console.log('   moder1@museum.local (moderator)');
    console.log('   moder2@museum.local (moderator)');
}

async function main() {
    const pg = new EmbeddedPostgres({
        databaseDir: PG_DIR,
        user: PG_USER,
        password: PG_PASS,
        port: PG_PORT,
        persistent: true,
    });

    const isFresh = !fs.existsSync(path.join(PG_DIR, 'PG_VERSION'));
    if (isFresh) {
        console.log('[local-dev] Initializing fresh portable PostgreSQL 16...');
        await pg.initialise();
    }

    console.log('[local-dev] Starting portable PostgreSQL 16 on 127.0.0.1:5432...');
    await pg.start();

    try {
        await pg.createDatabase(PG_DB);
        console.log(`[local-dev] Created database '${PG_DB}'.`);
    } catch (err) {
        // Already exists on subsequent runs
    }

    await initDbAndSeed();

    const env = {
        ...process.env,
        DATABASE_URL: CONN_STR,
        JWT_SECRET: process.env.JWT_SECRET || 'virtual-museum-local-secret',
        BLENDER_BIN: process.env.BLENDER_BIN || 'D:\\AntigravityData\\scratch\\tools\\blender-4.3.2-windows-x64\\blender.exe',
        PORT: process.env.PORT || '3000',
    };

    const tsxBin = path.resolve('node_modules', '.bin', process.platform === 'win32' ? 'tsx.cmd' : 'tsx');
    console.log('[local-dev] Launching Fastify API on http://127.0.0.1:3000 ...');
    const api = spawn(tsxBin, ['index.ts'], { stdio: 'inherit', env, shell: process.platform === 'win32' });

    const shutdown = async () => {
        api.kill();
        await pg.stop().catch(() => {});
        process.exit(0);
    };
    process.on('SIGINT', shutdown);
    process.on('SIGTERM', shutdown);
    api.on('exit', async (code) => {
        await pg.stop().catch(() => {});
        process.exit(code ?? 0);
    });
}

main().catch((err) => {
    console.error('[local-dev] Fatal:', err);
    process.exit(1);
});
