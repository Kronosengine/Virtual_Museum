import {fastify} from "../index.ts";
import { Hashes } from "./hashes.ts";
import { confirmAndRegisterUserWithApplication} from "../db/first_step_asks.queries.ts";
import { write_pass } from "../returns/return_types.ts";
import { WorkWithCode } from "./work_with_code.ts";
type RegType = {ok: boolean, res: string}
type MainReturn = {ok: boolean, res: string};
type MainData = {
    token: string,
    code: string,
    status: 'moderator' | 'admin'
}
export class WritePassword {
    public static async WritePasswordMain({token, code, status}
        : MainData) 
        : Promise<MainReturn>
    {
        const result = await WorkWithCode.GetCode(token);
        if (!result.ok) {return result;}
        if (result.res.isOld) {return {ok: false, res: write_pass.codeOld};}
        const checkCode = await Hashes.CompareHashes(code, result.res.code);
        if (!checkCode.success) {return {ok: false, res: write_pass.bcryptErr};}
        if (!checkCode.result) {return {ok: false, res: write_pass.codeErr}}
        const regResult = await WritePassword.RegisterUser(token, WorkWithCode.CreateMessage(status));
        if (!regResult.ok) {return regResult}
        return {ok: true, res: write_pass.successReg}

    }
    private static async RegisterUser(token: string, message: string)
        : Promise<RegType>
    {
        try {
            const result = await confirmAndRegisterUserWithApplication.run({
                token: token,
                message: message
            }, fastify.pg.pool);
            if (result.length === 0) {
                return {ok: false, res: write_pass.regErr}
            }
            return {ok: true, res: result[0].status}
        }
        catch (err) {
            console.error('[registerUserWithApplication error]: ', err);
            return {ok: false, res: write_pass.dbErr}
        }
    }
    
}