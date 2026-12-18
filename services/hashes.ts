import bcrypt from 'bcrypt';
import { return_types } from '../returns/return_types.ts';
import { randomBytes } from 'node:crypto';
import { randomInt } from 'node:crypto';
type AnswerCreateReturn = {success: boolean, result: string}
type AnswerCompareReturn = {success: true, result: boolean} | {success: false, result: string}
export class Hashes {
    static readonly _saltRound = 10
    static CreateHash = async (needString: string) : Promise<AnswerCreateReturn> => {
        try {
            const hash = await bcrypt.hash(needString, this._saltRound);
            return { success: true, result: hash };
        } 
        catch
        {
            return {success: false, result: return_types.librError}
        }
    }
    static CompareHashes = async (needString: string, oldHash: string) : Promise<AnswerCompareReturn> => {
        try {
            const result = await bcrypt.compare(needString, oldHash);
            return { success: true, result: result };
        } 
        catch
        {
            return { success: false, result: return_types.librError };
        }
    }
    static TokenGeneration = (lenght = 32) => 
        randomBytes(lenght).toString('base64url');
    static CodeGeneration = (length = 6) =>
        randomInt(0, 10 ** length).toString().padStart(length, '0');
}