import { 
    getMail, 
    getModerators, 
    updatePermissions, 
    confirmStatus, 
    addPermissions, 
    notConfirmPermissions ,
    deleteMail,
    updateStatusToAdmin,
    userBan,
    addToModerators
} from "../../db/personal_account.queries.ts";
import {fastify} from "../../index.ts";
import { admin_window } from "../../returns/return_types.ts";
import { Email } from "../send_email.ts";
import { isDeprecatedRoomAdminKey } from "./room_keys.ts";
type GetMailData = {ok: false, res: string} | {ok: true, res: object};
type StatusType = 'not_confirmed' | 'confirmed';
type UpdateStatusType = {
    id: number,
    confirmation: StatusType
};
type AddPermissions = {
    id: number,
    permissions: Array<string>
};
type UpdatePermissions = {
    email: string,
    permissions: Array<string>
}
type Status = 'админ' | 'модератор';
type ColorConfirm = 'red' | 'green'
type ResultData = {ok: false, res: string} | {ok: true};
type OkConfirm = {status: Status, color: ColorConfirm};
type OkConfirmText = { status: Status };
type OkPermissions = {permissions: Array<string>};
type NotConfirm = {
    id: number
};
type SendEmail = {
    type: 'confirmStatus', 
    status: Status,
    color: ColorConfirm,
    email: string
} | 
{
    type: 'addPermissions',
    permissions: Array<string>,
    email: string
} |
{
    type: 'nothing',
    email: string
}
type UserBan = {
    email: string,
    isBan: boolean
}
export class AdminRoom {
    public static async UserInBan({email, isBan}
        : UserBan)
        : Promise<ResultData>
    {
        try {
            const result = await userBan.run({email: email, is_blocked: isBan}, fastify.pg.pool);
            if (result.length === 0) {
                return {ok: false, res: admin_window.rewriteErr}
            }
            return {ok: true}
        }
        catch (err) {
            console.error(`[userBan error]: `, err);
            return {ok: false, res: admin_window.serverErr}
        }
    }
    public static async GetMessages() : Promise<GetMailData> {
        try {
            const result = await getMail.run(undefined, fastify.pg.pool)
            return {ok: true, res: result}
        }
        catch (err) {
            console.error(`[getMail error]: `, err);
            return {ok: false, res: admin_window.serverErr}
        }
    }
    public static async GetModers() : Promise<GetMailData> {
        try {
            const result = await getModerators.run(undefined, fastify.pg.pool);
            const cleaned = result.map((m: any) => ({
                ...m,
                permissions: Array.isArray(m.permissions)
                    ? m.permissions.filter((k: string) => !isDeprecatedRoomAdminKey(k))
                    : m.permissions
            }));
            return {ok: true, res: cleaned};
        }
        catch (err) {
            console.error(`[getModerators error]: `, err);
            return {ok: false, res: admin_window.serverErr}
        }
    }
    public static async UpdateStatus({id, confirmation} 
        : UpdateStatusType) 
        : Promise<ResultData>

    {
        try {
            console.log(`hello ${id}`);
            const result = await confirmStatus.run({id: id, confirmation: confirmation}, fastify.pg.pool);
            if (result.length === 0) {
                return {ok: false, res: admin_window.answerErr}
            }
            if (confirmation === 'confirmed' && result[0].status === 'moderator') {
                await addToModerators.run({user_id: result[0].id}, fastify.pg.pool);
            }
            if (confirmation === 'confirmed') {
                const isAdmin = result[0].status === 'admin';
                await AdminRoom.SendEmail({
                    type: 'confirmStatus',
                    email: result[0].email,
                    status: isAdmin ? 'админ' : 'модератор',
                    color: isAdmin
                        ? 'red'
                        : 'green'
                });
            }
            else {
                await AdminRoom.SendEmail({
                    type: 'nothing',
                    email: result[0].email
                });
            }
            return {ok: true}
        }
        catch (err) {
            console.error(`[confirmStatus error]: `, err);
            return {ok: false, res: admin_window.serverErr}
        }
    }
    public static async UpdateStatusToAdmin({id} 
        : NotConfirm)
        : Promise<ResultData> 
    {
        try {
            const result = await updateStatusToAdmin.run({id: id}, fastify.pg.pool);
            console.log(result)
            if (result.length === 0) {
                return {ok: false, res: admin_window.answerErr}
            }
            await AdminRoom.SendEmail({
                type: 'confirmStatus',
                email: result[0].email,
                status: 'админ',
                color: 'red'
            });
            return {ok: true}
        }
        catch (err) {
            console.error(`[updateStatusToAdmin error]: `, err);
            return {ok: false, res: admin_window.serverErr}
        }
    }
    public static async AddPermissions({id, permissions} 
        : AddPermissions)
        : Promise<ResultData> 
    {
        try {
            const safePerms = (permissions || []).filter((k) => !isDeprecatedRoomAdminKey(k));
            const result = await addPermissions.run({id: id, permissions: safePerms}, fastify.pg.pool);
            console.log(result)
            if (result.length === 0) {
                return {ok: false, res: admin_window.answerErr}
            }
            await AdminRoom.SendEmail({
                type: 'addPermissions',
                permissions: result[0].permissions,
                email: result[0].email
            });
            return {ok: true}
        }
        catch (err) {
            console.error(`[addPermissions error]: `, err);
            return {ok: false, res: admin_window.serverErr}
        }
    }
    public static async UpdatePermissions({email, permissions} 
        : UpdatePermissions) 
        : Promise<ResultData>
    {
        try {
            const safePerms = (permissions || []).filter((k) => !isDeprecatedRoomAdminKey(k));
            const result = await updatePermissions.run({email: email, permissions: safePerms}, fastify.pg.pool);
            console.log(result)
            if (result.length === 0) {
                return {ok: false, res: admin_window.answerErr}
            }
            await AdminRoom.SendEmail({
                type: 'addPermissions',
                permissions: result[0].permissions,
                email: result[0].email
            });
            return {ok: true}
        }
        catch (err) {
            console.error(`[updatePermissions error]: `, err);
            return {ok: false, res: admin_window.serverErr}
        }
    }
    public static async NotConfirm({id}
        : NotConfirm) 
        : Promise<ResultData>
    {
        try {
            console.log(`hello ${id}`);
            const result = await notConfirmPermissions.run({id: id}, fastify.pg.pool);
            console.log(result)
            if (result.length === 0) {
                return {ok: false, res: admin_window.answerErr}
            }
            await AdminRoom.SendEmail({
                type: 'nothing',
                email: result[0].email
            });
            return {ok: true}
        }
        catch (err) {
            console.error(`[notConfirmPermissions error]: `, err);
            return {ok: false, res: admin_window.serverErr}
        }
    }
    public static async DeleteMail({id}
        : NotConfirm)
        : Promise<ResultData> 
    {
        try {
            const result = await deleteMail.run({id: id}, fastify.pg.pool);
            console.log(result)
            if (result.length === 0) {
                return {ok: false, res: admin_window.answerErr}
            }
            await AdminRoom.SendEmail({
                type: 'nothing',
                email: result[0].email
            });
            return {ok: true}
        }
        catch (err) {
            console.error(`[deleteMail error]: `, err);
            return {ok: false, res: admin_window.serverErr}
        }
    }
    private static async SendEmail(data: SendEmail) {
        try {
            switch (data.type) {
                case('confirmStatus'):
                    await Email.SendCode({
                        email: data.email,
                        message: AdminRoom.CreateConfirmOkMessage({status: data.status}),
                        html: AdminRoom.CreateConfirmOkHtml({status: data.status, color: data.color})
                    });
                break;
                case('addPermissions'): 
                    await Email.SendCode({
                        email: data.email,
                        message: AdminRoom.CreateOkPermissionsMessage({permissions: data.permissions}),
                        html: AdminRoom.CreateOkPermissions({permissions: data.permissions})
                    });
                    break;
                case('nothing'):
                    await Email.SendCode({
                        email: data.email,
                        message: AdminRoom.CreateNotMessage(),
                        html: AdminRoom.CreateNotHtml()
                    });
                    break;
            }
        }
        catch (err) {
            console.error(`[SendEmail error]: `, err);
        }
            
    }
    
    private static CreateConfirmOkHtml = ({ status, color }: OkConfirm) => `
        <!DOCTYPE html>
        <html lang="ru">
        <head>
            <meta charset="UTF-8">
            <meta name="viewport" content="width=device-width, initial-scale=1.0">
        </head>
        <body style="margin: 0; padding: 0; background: #ffffff;">
            <div style="max-width: 600px; margin: 0 auto; padding: 24px; text-align: center; font-family: Arial, sans-serif;">
                <p style="margin: 0 0 16px 0; font-size: 24px;">Заявка одобрена!!!</p>
                <p style="margin: 0 0 8px 0; font-size: 16px;">Вам присвоен статус:</p>
                <p style="margin: 0; color: ${color}; font-weight: bold; font-size: 18px;">${status}</p>
            </div>
        </body>
        </html>`;

    private static CreateNotHtml = () => `
        <!DOCTYPE html>
        <html lang="ru">
        <head>
            <meta charset="UTF-8">
            <meta name="viewport" content="width=device-width, initial-scale=1.0">
        </head>
        <body style="margin: 0; padding: 0; background: #ffffff;">
            <div style="max-width: 600px; margin: 0 auto; padding: 24px; text-align: center; font-family: Arial, sans-serif;">
                <p style="margin: 0; font-size: 24px;">Заявка отклонена.</p>
            </div>
        </body>
        </html>`;

    private static CreateOkPermissions = ({ permissions }: OkPermissions) => `
        <!DOCTYPE html>
        <html lang="ru">
        <head>
            <meta charset="UTF-8">
            <meta name="viewport" content="width=device-width, initial-scale=1.0">
        </head>
        <body style="margin: 0; padding: 0; background: #ffffff;">
            <div style="max-width: 600px; margin: 0 auto; padding: 24px; text-align: center; font-family: Arial, sans-serif;">
                <p style="margin: 0 0 16px 0; font-size: 24px;">Вам выданы разрешения:</p>
                <p style="margin: 0; font-weight: bold; font-size: 18px;">${permissions.join(', ')}</p>
            </div>
        </body>
        </html>`;

    private static CreateConfirmOkMessage = ({ status }: OkConfirmText) =>
        `Заявка одобрена!!!\n\nВам присвоен статус:\n${status}`;

    private static CreateNotMessage = () =>
        `Заявка отклонена.`;

    private static CreateOkPermissionsMessage = ({ permissions }: OkPermissions) =>
        `Вам выданы разрешения:\n${permissions.join(', ')}`;
}