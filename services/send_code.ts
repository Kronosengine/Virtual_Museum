import { Email } from "./send_email.ts";
type SendType = {
    email: string,
    message: string,
    html: string
}
export class SendCode{
    public static SendEmail = async ({email, message, html} : SendType ) => 
            await Email.SendCode({email, message, html});

    public static CreateMessage = (code: string) =>
        `Ваш код подтверждения\n${code}`;

    public static CreateHTML = (code: string) =>
    `
        <div style="text-align: center; font-family: Arial, sans-serif;">
            <p style="margin: 0 0 12px 0;">
                Ваш код подтверждения:
            </p>
            <div style="margin-top: 12px; font-size: 28px; font-weight: bold; letter-spacing: 4px;">
                ${code}
            </div>
        </div>
    `;
}