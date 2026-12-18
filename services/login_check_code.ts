import {fastify} from "../index.ts";
import { Hashes } from "./hashes.ts";
import { updatePasswordAndDeleteWaiting} from "../db/first_step_asks.queries.ts";
import { write_pass } from "../returns/return_types.ts";
import { WorkWithCode } from "./work_with_code.ts";
type RegType = {ok: boolean, res: string}
type MainReturn = {ok: boolean, res: string};
type MainData = {
    token: string,
    code: string,
}
export class LoginCheckCode {
    public static async WritePasswordMain({token, code}
        : MainData) 
        : Promise<MainReturn>
    {
        const result = await WorkWithCode.GetCode(token);
        if (!result.ok) {return result;}
        if (result.res.isOld) {return {ok: false, res: write_pass.codeOld};}
        const checkCode = await Hashes.CompareHashes(code, result.res.code);
        if (!checkCode.success) {return {ok: false, res: write_pass.bcryptErr};}
        if (!checkCode.result) {return {ok: false, res: write_pass.codeErr}}
        const regResult = await LoginCheckCode.UpdatePass(token);
        if (!regResult.ok) {return regResult}
        return {ok: true, res: write_pass.successReg}

    }
    private static async UpdatePass(token: string)
        : Promise<RegType>
    {
        try {
            const result = await updatePasswordAndDeleteWaiting.run({
                token: token,
            }, fastify.pg.pool);
            if (result.length === 0) {
                return {ok: false, res: write_pass.regErr}
            }
            return {ok: true, res: write_pass.successCode}
        }
        catch (err) {
            console.error('[updatePasswordAndDeleteWaiting error]: ', err);
            return {ok: false, res: write_pass.dbErr}
        }
    }
}