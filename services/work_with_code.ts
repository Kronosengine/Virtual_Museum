import { selectCode, updateTokenCode, deleteFromWaitingToToken } from "../db/first_step_asks.queries.ts";
import {fastify} from "../index.ts";
import { write_pass } from "../returns/return_types.ts";
import { Hashes } from "./hashes.ts";
import { SendCode } from "./send_code.ts";
type CodeType = {
    code: string,
    isOld: boolean
};
const STATUS_LABELS: Record<"moderator" | "admin", string> = {
    moderator: "модератор",
    admin: "админ",
};
type GetCodeReturn = {ok: false, res: string} | {ok: true, res: CodeType};
export class WorkWithCode {
    public static async GetCode(token: string) : Promise<GetCodeReturn> {
        try {
            const result = await selectCode.run({token: token}, fastify.pg.pool);
            if (result.length === 0) {
                return {ok: false, res: write_pass.codeErr};
            }
            return {ok: true, res: {code: result[0].code, isOld: result[0].is_old}}
        }
        catch (err) {
            console.error(`[selectCode error]: `, err);
            return {ok: false, res: write_pass.dbErr};
        }
    }
    public static CreateMessage = (status: "moderator" | "admin"): string =>
        `Запрос на предоставление статуса: ${STATUS_LABELS[status]}`;
    private static async UpdateTokenCode(token: string, code: string) {
        try {
            const result = await updateTokenCode.run({token: token, code: code}, fastify.pg.pool);
            if (result.length === 0) {
                return {ok: false, res: write_pass.codeErr};
            }
            return {ok: true, res: result[0].email};
        }
        catch (err) {
            console.error(`[updateTokenCode error]: `, err);
            return {ok: false, res: write_pass.dbErr};
        }
    }
    public static async UpdateCode(token: string) {
        const code = Hashes.CodeGeneration();
        const code_hash = await Hashes.CreateHash(code);
        if (!code_hash.success) {
            return {ok: false, res: write_pass.bcryptErr};
        }
        const result = await WorkWithCode.UpdateTokenCode(token, code_hash.result);
        if (!result.ok) {return result}
        const sendData = {email: result.res, 
            message: SendCode.CreateMessage(code),
            html: SendCode.CreateHTML(code)
        };
        const sendResult = await SendCode.SendEmail(sendData);
        if (!sendResult.success) {
            return {ok: false, res: write_pass.sendError}
        }
        return {ok: true, res: write_pass.newCode}
    }
    public static async DeleteFromWaitingUsers(token: string) {
        try {
            await deleteFromWaitingToToken.run({token: token}, fastify.pg.pool);
        }
        catch (err) {
            console.error(`[deleteFromWaitingToToken error]: `, err);
        }
    }
}