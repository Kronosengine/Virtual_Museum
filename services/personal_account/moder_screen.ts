import { sendMessageFromUser, sendToUpdateStatus } from "../../db/personal_account.queries.ts";
import { moder_window } from "../../returns/return_types.ts";
import {fastify} from "../../index.ts";
import { isDeprecatedRoomAdminKey } from "./room_keys.ts";
type SendPermissionData = {
    token: string,
    permissions: Array<string>
}
type CreateMessageData = {
    permissions: Array<string>
}
type SendUpdateStatus = {
    token: string
}
type SendPermissionsType = {ok: false, res: string} | {ok: true}
export class ModerScreen {
    
    public static async SendPermissions({permissions, token}
        : SendPermissionData) 
        : Promise<SendPermissionsType>
    {
        try {
            const safePerms = (permissions || []).filter((k) => !isDeprecatedRoomAdminKey(k));
            const result = await sendMessageFromUser.run({
                token: token,
                message: ModerScreen.CreateMessage({permissions: safePerms}),
                permissions: safePerms
            }, fastify.pg.pool);
            if (result.length === 0) {
                return {ok: false, res: moder_window.sendError};
            }
            else {
                return {ok: true};
            }
        }
        catch (err) {
            console.error(`[sendMessageFromUser error]: `, err);
            return {ok: false, res: moder_window.serverErr};
        }
    }
    public static async SendUpdateStatus({token}
        : SendUpdateStatus) 
        : Promise<SendPermissionsType>
    {
        try {
            const result = await sendToUpdateStatus.run({
                token: token,
                message: ModerScreen.CreateMessageUpdate(),
            }, fastify.pg.pool);
            if (result.length === 0) {
                return {ok: false, res: moder_window.sendError};
            }
            else {
                return {ok: true};
            }
        }
        catch (err) {
            console.error(`[sendToUpdateStatus error]: `, err);
            return {ok: false, res: moder_window.serverErr};
        }
    }
    private static CreateMessage = ({permissions}: CreateMessageData) =>
        `Пользователь запрашивает разрешения:\n${permissions.join(', ')}`;

    private static CreateMessageUpdate = () =>
        'Пользователь запрашивает повышение статуса до: админ';
}