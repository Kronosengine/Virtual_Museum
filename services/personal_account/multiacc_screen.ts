import { getAllKeys, selectPermissions } from "../../db/personal_account.queries.ts";
import { multi_window } from "../../returns/return_types.ts";
import { fastify } from "../../index.ts";
import { syncAllRoomKeysFromDisk } from "./room_keys.ts";
type GetPermissionsType = {ok: false, res: string}
                        | {ok: true, res: Array<string>}
type GetPermissionData = {token: string}
type GetKeysType = {ok: false, res: string}
                        | {ok: true, res: Array<string>}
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
            return {ok: true, res: result[0].permissions};
        }
        catch (err) {
            console.error(`[selectPermissions error]: `, err);
            return {ok: false, res: multi_window.serverErr};
        }
    }
}