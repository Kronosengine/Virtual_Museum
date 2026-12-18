import { transporter } from '../index.ts';
import { sendMessage } from '../returns/return_types.ts';

type EmailReturn = { success: boolean; error: string | null };
type GetTypes = {
    email: string,
    message: string,
    html: string
}
export class Email {
    static SendCode = async ({email, message, html} : GetTypes): Promise<EmailReturn> => {
        try {
            await transporter.sendMail({
                from: process.env.MAIL_NAME,
                to: email,
                subject: 'museum',
                text: message,
                html: html
            });
            return { success: true, error: null };
        } catch (err) {
            console.error(`[transporter error: ]`, err);
            return { success: false, error: sendMessage.apiErr };
        }
    };
}