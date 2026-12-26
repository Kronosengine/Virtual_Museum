import type { FastifyInstance } from 'fastify';
import { multi_window, moder_window, admin_window } from '../returns/return_types.ts';
import { MultiAccScreen } from '../services/personal_account/multiacc_screen.ts';
import { ModerScreen } from '../services/personal_account/moder_screen.ts';
import { AdminRoom } from '../services/personal_account/admin_room.ts';
interface GetPermissionsBody {
    token?: string
}
interface SendPermissions {
    permissions?: Array<string>,
    token?: string
}
interface UpdatePermissions {
    permissions?: Array<string>,
    email?: string
}
interface IdBody {
    id?: number,
    messType?: MessageType
}
interface ConfirmBody {
    id?: number,
    messType?: MessageType,
    permissions?: Array<string> | null
}
interface UserBan {
    email?: string,
    isBan?: boolean
}
type MessageType = 'permission'| 'status'| 'other'| 'update_status';
const EMAIL_RE = /^[a-zA-Z0-9.!#$%&'*+/=?^_`{|}~-]+@[a-zA-Z0-9](?:[a-zA-Z0-9-]{0,61}[a-zA-Z0-9])?(?:\.[a-zA-Z0-9](?:[a-zA-Z0-9-]{0,61}[a-zA-Z0-9])?)+$/;
export async function PersonalRoutes(fastify: FastifyInstance) {
    fastify.post<{Body: GetPermissionsBody}>('/verifySession', async (request, reply) => {
        const { token } = request.body ?? {};
        if (!token || typeof token !== 'string') {
            return reply.code(400).send({
                ok: false,
                res: multi_window.errorDataFormat,
            });
        }
        const result = await MultiAccScreen.VerifySession({ token });
        if (!result.ok) {
            return reply.code(200).send({
                ok: false,
                res: result.res,
            });
        }
        return reply.code(200).send({
            ok: true,
            res: result.res,
        });
    })
    fastify.post<{Body: GetPermissionsBody}>('/getPermissions', async (request, reply) => {
        const { token } = request.body ?? {};
        if (!token) {
            return reply.code(400).send({
                ok: false,
                res: multi_window.errorDataFormat,
                permission: null
            })
        }
        const result = await MultiAccScreen.GetPermissions({token});
        if (result.res === multi_window.serverErr) {
            return reply.code(400).send({
                ok: false,
                res: multi_window.serverErr,
                permission: null
            })
        }
        if (typeof result.res === 'string') {
            return reply.code(200).send({
                ok: result.ok,
                res: result.res,
                permission: null
            })
        }
        return reply.code(200).send({
            ok: result.ok,
            res: null,
            permission: result.res
        })
    })
    fastify.get('/getAllKeys', async (request, reply) => {
        const result = await MultiAccScreen.GetAllKeys();
        if (result.res === multi_window.serverErr) {
            return reply.code(400).send({
                ok: false,
                res: multi_window.serverErr,
                permission: null
            })
        }
        if (typeof result.res === 'string') {
            return reply.code(200).send({
                ok: result.ok,
                res: result.res,
                permission: null
            })
        }
        return reply.code(200).send({
            ok: true,
            res: null,
            permission: result.res
        })
    })
    fastify.post<{Body: SendPermissions}>('/sendPermissions', async (request, reply) => {
        const {permissions, token} = request.body ?? {};
        if (!permissions || !token) {
            return reply.code(400).send({
                ok: false,
                res: moder_window.errorDataFormat,
            })
        }
        const result = await ModerScreen.SendPermissions({permissions, token});
        if (!result.ok && result.res === moder_window.serverErr) {
            return reply.code(400).send({
                ok: false,
                res: moder_window.serverErr,
            })
        }
        return reply.code(200).send(result);
    })
    fastify.post<{Body: GetPermissionsBody}>('/requestUpdateStatus', async (request, reply) => {
        const { token } = request.body ?? {};
        if (!token) {
            return reply.code(400).send({
                ok: false,
                res: moder_window.errorDataFormat,
            })
        }
        const result = await ModerScreen.SendUpdateStatus({token});
        if (!result.ok && result.res === moder_window.serverErr) {
            return reply.code(400).send({
                ok: false,
                res: moder_window.serverErr,
            })
        }
        return reply.code(200).send(result);
    })
    fastify.get('/getModers', async (request, reply) => {
        const result = await AdminRoom.GetModers();
        if (!result.ok) {
            return reply.code(400).send({
                ok: false,
                err: result.res,
                res: null
            })
        }
        return reply.code(200).send({
            ok: true,
            err: null,
            res: result.res
        })
    })
    fastify.post<{Body: UpdatePermissions}>('/updatePermissions', async (request, reply) => {
        const {email, permissions} = request.body ?? {}
        if (typeof(email) !== 'string' || !EMAIL_RE.test(email) || !permissions) {
            return reply.status(400).send({
                ok: false,
                res: admin_window.errorDataFormat,
            })
        }
        const result = await AdminRoom.UpdatePermissions({email, permissions});
        if (!result.ok && result.res === admin_window.serverErr) {
            return reply.status(400).send({
                ok: false,
                res: admin_window.serverErr,
            })
        }
        if (!result.ok) {
            return reply.status(200).send({
                ok: false,
                res: result.res,
            })
        }
        return reply.status(200).send({
            ok: true,
            res: null,
        })
    })
    fastify.get('/getAllMail', async (request, reply) => {
        const result = await AdminRoom.GetMessages();
        if (!result.ok) {
            return reply.code(400).send({
                ok: false,
                err: admin_window.serverErr,
                res: null
            })
        }
        return reply.code(200).send({
            ok: true,
            err: null,
            res: result.res
        })
    })
    fastify.post<{Body: IdBody}>('/notConfirm', async (request, reply) => {
        const {id, messType} = request.body ?? {};
        console.log(id);
        console.log(messType);
        if (id === null || typeof id !== "number" || !messType) {
            return reply.status(400).send({
                ok: false,
                res: admin_window.errorDataFormat,
            })
        }
        let result;
        if (messType === 'status') {
            result = await AdminRoom.UpdateStatus({id: id, confirmation: 'not_confirmed'});
        }
        else {
            result = await AdminRoom.DeleteMail({id: id});
        }
        if (!result.ok) {
            return reply.code(400).send({
                ok: false,
                res: admin_window.serverErr
            })
        }
        return reply.code(200).send({
            ok: true,
            res: null
        })
    })
    fastify.post<{Body: ConfirmBody}>("/confirm", async (request, reply) => {
        const {id, messType, permissions} = request.body ?? {};
        if (id === null || typeof id !== "number" || !messType) {
            return reply.status(400).send({
                ok: false,
                res: admin_window.errorDataFormat,
            })
        }
        let result;
        switch(messType) {
            case('status'):
                result = await AdminRoom.UpdateStatus({id: id, confirmation: 'confirmed'});
                break;
            case('update_status'):
                result = await AdminRoom.UpdateStatusToAdmin({id: id});
                break;
            case('permission'):
                if (!permissions) 
                {return reply.status(400).send({
                    ok: false,
                    res: admin_window.errorDataFormat,
                })}
                result = await AdminRoom.AddPermissions({id: id, permissions: permissions});
                break;
            default:
                return reply.status(400).send({
                    ok: false,
                    res: admin_window.errorDataFormat,
                })
        }
        if (!result.ok) {
            return reply.code(400).send({
                ok: false,
                res: admin_window.serverErr
            })
        }
        return reply.code(200).send({
            ok: true,
            res: null
        })

    })
    fastify.post<{Body: UserBan}>("/ban", async (request, reply) => {
        const {email, isBan} = request.body ?? {};
        console.log(isBan);
        if (typeof(email) !== 'string' || !EMAIL_RE.test(email) || typeof isBan !== 'boolean') {
            return reply.status(400).send({
                ok: false,
                res: admin_window.errorDataFormat,
            })
        }
        const result = await AdminRoom.UserInBan({email: email, isBan: isBan!});
        if (!result.ok) {
            return reply.code(400).send({
                ok: false,
                res: admin_window.rewriteErr
            })
        }
        return reply.code(200).send({
            ok: true,
            res: null
        })
    })
}