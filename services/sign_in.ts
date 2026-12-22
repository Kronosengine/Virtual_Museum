import { selectUserToEmail, type ISelectUserToEmailResult } from "../db/first_step_asks.queries.ts";
import {fastify} from "../index.ts";
import { Hashes } from "./hashes.ts";
import { signIn_returns } from "../returns/return_types.ts";
type GetUserResult =
    | { ok: true; user: ISelectUserToEmailResult }
    | { ok: false; res: string };
type CheckFunctions = {ok: false, res: string}
                        | {ok: true}
type MainReturn = {ok: false, res: string}
                | {ok: true, res: {
                    token: string,
                    status: string,
                    email: string,
                    name: string
                }}
export class SignIn {
    public static async CheckUser(email: string, password: string) : Promise<MainReturn> {
        const result = await this.GetUser(email);
        if (!result.ok) {
            return result;
        }
        console.log(result.user.is_blocked);
        if (result.user.is_blocked) {
            return {
                ok: false,
                res: signIn_returns.isBan
            }
        }
        const passCheck = await this.CheckPassword(result.user.password, password);
        if (!passCheck.ok) {
            return passCheck;
        }
        const checkResult = this.CheckConfirmation(result.user.confirmation!);
        if (!checkResult.ok) {return checkResult}
        return {ok: true, res: 
            {token: result.user.token,
            status: result.user.status,
            email: result.user.email,
            name: result.user.name
         }
        }
    }
    private static async GetUser(email: string) : Promise<GetUserResult> {
        try {
            const result = await selectUserToEmail.run({email: email}, fastify.pg.pool);
            if (result.length === 0) {
                return {ok: false, res: signIn_returns.userErr}
            }
            return {ok: true, user: result[0]}
        }
        catch (err) {
            console.error(err);
            return {ok: false, res: signIn_returns.dbErr}
        }
    }
    private static CheckConfirmation(status: string) : CheckFunctions {
        switch(status) {
            case("not_confirmed"):
                return {ok: false, res: signIn_returns.notConfirmed};
            case("under_consideration"):
                return {ok: false, res: signIn_returns.underConsideration};
            default:
                return {ok: true};
        }
    }
    private static async CheckPassword(databasePass: string, userPass: string) : Promise<CheckFunctions> {
        const checkPass = await Hashes.CompareHashes(userPass, databasePass);
        if (!checkPass.success) {
            return {ok: false, res: signIn_returns.bcryptErr}
        }
        if (!checkPass.result) {
            return {ok: false, res: signIn_returns.uncorrectPassword};
        }
        return {ok: true}
    }
}