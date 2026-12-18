import { addInWaitingAndSendCode, selectUserToEmail, deleteWaiting } from "../db/first_step_asks.queries.ts";
import { Hashes } from "./hashes.ts";
import {fastify} from "../index.ts";
import { registration_returns, rewrite_pass } from "../returns/return_types.ts";
import { SendCode } from "./send_code.ts";

type CreateAccountTypes = {
    email: string,
    password: string,
}

type AddUserReturn = {ok: boolean, res: string};
type SelectUser = {ok: false, res: string} | {ok: true, res: UserData}
type UserData = {
    token: string, 
    name: string,
    status: 'moderator' | 'admin'
}
type AddData = {
    email: string
    password: string,
    code: string,
    userData: UserData
}
type AnswerData = {ok: true, res: RegData} | {ok: false, res: string};
type RegData = {password: string, code: string, baseCode: string};
export class RewritePassword {
    public static async RegistrationMain({email, password} 
        : CreateAccountTypes)
        : Promise<AddUserReturn> 
    {
        const user = await RewritePassword.SelectUser(email);
        if (!user.ok) {return user;}
        const data = await RewritePassword.CreateRegData(password);
        if (!data.ok) {return data;}
        const registration = await RewritePassword.AddInWaiting({
            email: email,
            password: data.res.password,
            code: data.res.code,
            userData: user.res
        });
        if (!registration.ok) {return registration; }
        const sendData = {email, 
            message: SendCode.CreateMessage(data.res.baseCode),
            html: SendCode.CreateHTML(data.res.baseCode)
        };
        const sendResult = await SendCode.SendEmail(sendData);
        if (!sendResult.success) {
            await RewritePassword.DeleteWaiting(email);
            return {ok: false, res: rewrite_pass.serverErr}
        }
        return {ok: true, res: user.res.token}
    }
    private static async AddInWaiting ({email, password, code, userData} : AddData) : Promise<AddUserReturn> {
        try {
            const result = await addInWaitingAndSendCode.run({
                token: userData.token,
                name: userData.name,
                email: email,
                password: password,
                status: userData.status,
                code: code
            }, fastify.pg.pool);
            if (result.length === 0) {
                return {ok: false, res: rewrite_pass.passErr}
            }
            return {ok: true, res: result[0].token}
        }
        catch (err) {
            console.error(`[addInWaitingAndSendCode error]: `, err);
            return {ok: false, res: rewrite_pass.dbErr};
        }
    }
    private static async SelectUser(email: string) : Promise<SelectUser> {
        try {
            const result = await selectUserToEmail.run({email: email}, fastify.pg.pool);
            if (result.length === 0) {
                return {ok: false, res: rewrite_pass.userNotExists};
            }
            return {ok: true, res: 
                {token: result[0].token,
                name: result[0].name,
                status: result[0].status as "moderator" | "admin"
                }}
        }
        catch (err) {
            console.error(`[checkUser error]: `, err);
            return {ok: false, res: rewrite_pass.dbErr};
        }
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
    private static async CreateRegData(pass: string) : Promise<AnswerData> {
        const code = Hashes.CodeGeneration();
        const code_hash = await Hashes.CreateHash(code);
        const password_hash = await Hashes.CreateHash(pass);
        if (!password_hash.success || !code_hash.success) {
            return {ok: false, res: registration_returns.bcryptErr};
        }
        return {ok: true, res: {password: password_hash.result, code: code_hash.result, baseCode: code}};
    }
}