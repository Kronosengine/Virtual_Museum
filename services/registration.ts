import { addInWaitingAndSendCode, checkUser, deleteWaiting } from "../db/first_step_asks.queries.ts";
import { Hashes } from "./hashes.ts";
import {fastify} from "../index.ts";
import { registration_returns } from "../returns/return_types.ts";
import { SendCode } from "./send_code.ts";
type CreateAccountTypes = {
    name: string,
    email: string,
    password: string,
    status: 'moderator' | 'admin',
}
type AddType = {
    name: string,
    email: string,
    status: 'moderator' | 'admin',
    regData: RegData
}
type AddUserReturn = {ok: boolean, res: string};
type RegData = {token: string, password: string, code: string, baseCode: string};
type AnswerData = {ok: true, res: RegData} | {ok: false, res: string};
type CheckResult = {ok: false, res: string} | {ok: true};

export class Registration {
    public static async RegistrationMain({name, email, password, status} 
        : CreateAccountTypes)
        : Promise<AddUserReturn> 
    {
        const check = await Registration.CheckUser(email);
        if (!check.ok) {return check;}
        const data = await Registration.CreateRegData(password);
        if (!data.ok) {return data;}
        const registration = await Registration.AddInWaiting({name, email, status, regData: data.res});
        if (!registration.ok) {return registration; }
        const sendData = {email, 
            message: SendCode.CreateMessage(data.res.baseCode),
            html: SendCode.CreateHTML(data.res.baseCode)
        };
        const sendResult = await SendCode.SendEmail(sendData);
        if (!sendResult.success) {
            await Registration.DeleteWaiting(email);
            return {ok: false, res: registration_returns.serverErr}
        }
        return {ok: true, res: data.res.token}
    }
    private static async AddInWaiting ({name, email, status, regData} : AddType) : Promise<AddUserReturn> {
        try {
            const result = await addInWaitingAndSendCode.run({
                token: regData.token,
                name: name,
                email: email,
                password: regData.password,
                status: status,
                code: regData.code
            }, fastify.pg.pool);
            if (result.length === 0) {
                return {ok: false, res: registration_returns.regErr}
            }
            return {ok: true, res: result[0].token}
        }
        catch (err) {
            console.error(`[addInWaitingAndSendCode error]: `, err);
            return {ok: false, res: registration_returns.dbErr};
        }
    }
    private static async CheckUser(email: string) : Promise<CheckResult> {
        try {
            const result = await checkUser.run({email: email}, fastify.pg.pool);
            if (result[0]?.exists) {
                return {ok: false, res: registration_returns.userExisis};
            }
            return {ok: true}
        }
        catch (err) {
            console.error(`[checkUser error]: `, err);
            return {ok: false, res: registration_returns.dbErr};
        }
    }
    private static async CreateRegData(pass: string) : Promise<AnswerData> {
        const token = Hashes.TokenGeneration();
        const code = Hashes.CodeGeneration();
        const code_hash = await Hashes.CreateHash(code);
        const password_hash = await Hashes.CreateHash(pass);
        if (!password_hash.success || !code_hash.success) {
            return {ok: false, res: registration_returns.bcryptErr};
        }
        return {ok: true, res: {token: token, password: password_hash.result, code: code_hash.result, baseCode: code}};
    }
    private static async DeleteWaiting(email: string) : Promise<boolean> {
        try {
            const result = await deleteWaiting.run({email: email}, fastify.pg.pool);
            if (result.length === 0) {
                return false;
            }
            return true;
        }
        catch (err) {
            console.error(`[deleteWaiting error]: `, err);
            return false;
        }
    }
} 