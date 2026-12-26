import { getAllKeys, selectPermissions } from "../../db/personal_account.queries.ts";
import { multi_window } from "../../returns/return_types.ts";
import { fastify } from "../../index.ts";
import { syncAllRoomKeysFromDisk, isDeprecatedRoomAdminKey } from "./room_keys.ts";
type GetPermissionsType = {ok: false, res: string}
                        | {ok: true, res: Array<string>}
type GetPermissionData = {token: string}
type GetKeysType = {ok: false, res: string}
                        | {ok: true, res: Array<string>}
type VerifySessionType = {ok: false, res: string}
                        | {ok: true, res: { token: string, name: string, email: string, status: string }}
export class MultiAccScreen {
    public static async GetAllKeys(): Promise<GetKeysType> {
        try {
            // Автоматически синхронизируем ключи всех существующих комнат из files/*.json
            await syncAllRoomKeysFromDisk();
            const keys = Array<string>();
            const result = await getAllKeys.run(undefined, fastify.pg.pool);
            result.forEach((value) => {
                keys.push(value.key);
            })
            return {ok: true, res: keys}
        }
        catch (err) {
            console.error(`[getAllKeys]: `, err);
            return {ok: false, res: multi_window.serverErr}
        }
    }
    public static async GetPermissions({token} 
        : GetPermissionData) 
        : Promise<GetPermissionsType> 
    {
        try {
            const result = await selectPermissions.run({token: token}, fastify.pg.pool);
            if (result.length === 0 ) {
                return {ok: false, res: multi_window.userErr};
            }
            const cleaned = (result[0].permissions || []).filter((k: string) => !isDeprecatedRoomAdminKey(k));
            return {ok: true, res: cleaned};
        }
        catch (err) {
            console.error(`[selectPermissions error]: `, err);
            return {ok: false, res: multi_window.serverErr};
        }
    }
    public static async VerifySession({token}: GetPermissionData): Promise<VerifySessionType> {
        try {
            const q = await fastify.pg.pool.query(
                'SELECT token, name, email, status, confirmation, is_blocked FROM users WHERE token = $1 LIMIT 1',
                [token]
            );
            if (q.rows.length === 0) {
                return { ok: false, res: 'Сессия не найдена на этом сервере. Войдите по почте и паролю.' };
            }
            const row = q.rows[0];
            if (row.is_blocked) {
                return { ok: false, res: 'Аккаунт заблокирован администратором.' };
            }
            if (row.confirmation !== 'confirmed') {
                return { ok: false, res: 'Аккаунт ожидает подтверждения администратором.' };
            }
            return {
                ok: true,
                res: {
                    token: row.token,
                    name: row.name,
                    email: row.email,
                    status: row.status,
                }
            };
        } catch (err) {
            console.error(`[verifySession error]: `, err);
            return { ok: false, res: multi_window.serverErr };
        }
    }
}