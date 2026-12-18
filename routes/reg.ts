import type { FastifyInstance } from 'fastify';
import { SignIn } from '../services/sign_in.ts';
import { rewrite_pass, signIn_returns, write_pass } from '../returns/return_types.ts';
import { registration_returns } from '../returns/return_types.ts';
import { Registration } from '../services/registration.ts';
import { WritePassword } from '../services/write_password.ts';
import { WorkWithCode } from '../services/work_with_code.ts';
import { LoginCheckCode } from '../services/login_check_code.ts';
import { RewritePassword } from '../services/rewrite_password.ts';
interface AuthBody {
  email?: string;
  password?: string;
}
interface RegBody {
  name?: string;
  email?: string;
  password?: string;
  status?: "moderator" | "admin";
}
interface CheckCodeBody {
  token?: string,
  code?: string,
  status?: 'moderator' | 'admin'
}
interface UpdateCodeBody {
  token?: string
}
interface DeleteWaitingBody {
  token?: string
}
interface UpdatePasswordBody {
  token?: string,
  code?: string,
}
interface UpdatePassword {
  email?: string,
  password? :string
}
const EMAIL_RE = /^[a-zA-Z0-9.!#$%&'*+/=?^_`{|}~-]+@[a-zA-Z0-9](?:[a-zA-Z0-9-]{0,61}[a-zA-Z0-9])?(?:\.[a-zA-Z0-9](?:[a-zA-Z0-9-]{0,61}[a-zA-Z0-9])?)+$/;
export async function authRoutes(fastify: FastifyInstance) {
  fastify.post<{ Body: AuthBody }>('/login', async (request, reply) => {
    const { email, password } = request.body ?? {};

    if (!email || !password) {
      return reply.status(400).send({
        ok: false,
        err: signIn_returns.emptyData,
        res: null
      });
    }
    if (typeof(email) !== 'string' || !EMAIL_RE.test(email)) {
      return reply.status(400).send({
        ok: false,
        err: signIn_returns.uncorrectEmail,
        res: null
      })
    }
    if (typeof(password) !== 'string') {
      return reply.status(400).send({
        ok: false,
        err: signIn_returns.uncorrectPass,
        res: null
      })
    }
    try {
      const result = await SignIn.CheckUser(email, password);
      if (result.res === signIn_returns.bcryptErr || result.res === signIn_returns.dbErr) {
        return reply.status(500).send({ok: false, err: signIn_returns.serverErr, res: null});
      }
      if (!result.ok) {
        return reply.status(200).send({
          ok: false,
          err: result.res,
          res: null
        });
      }
      return reply.status(200).send({
        ok: true,
        err: null,
        res: result.res
      });
    }
    catch (err) {
      console.error(`[signIn error]: `, err);
      return reply.status(500).send({ok: false, res: signIn_returns.serverErr})
    }
  });
  fastify.post<{Body: RegBody}>('/registration', async (request, reply) => {
    const {name, email, password, status} = request.body ?? {};
    if (!name || !email || !password || !status) {
      return reply.status(400).send({
        ok: false,
        res: registration_returns.emptyData,
      });
    }
    if (typeof(name) !== 'string' 
        || typeof(email) !== 'string' 
        || typeof(password) !== 'string'
        || (status !== 'moderator'
        && status !== 'admin') )
    {
      return reply.status(400).send({
        ok: false,
        res: registration_returns.uncorrectedFormat
      })
    }
    if (!EMAIL_RE.test(email)) {
      return reply.status(400).send({
        ok: false,
        res: registration_returns.uncorrectEmail
      })
    }
    try {
      const result = await Registration.RegistrationMain({name, email, password, status});
      if (result.res === registration_returns.bcryptErr || result.res === registration_returns.dbErr) {
        return reply.status(500).send({ok: false, res: registration_returns.serverErr});
      }
      return reply.status(200).send(result);
    }
    catch (err) {
      console.error(`[Registration error]: `, err);
      return reply.status(500).send({ok: false, res: registration_returns.serverErr});
    }
  });
  fastify.post<{Body: CheckCodeBody}>('/registration/checkCode', async (request, reply) => {
    const {token, code, status} = request.body ?? {};
    if (!token || typeof(code) !== 'string' || typeof(token) !== 'string' || (status !== 'moderator'
        && status !== 'admin')) {
      return reply.status(400).send({
        ok: false,
        res: write_pass.errorDataFormat
      })
    }
    if (!code) {
      return reply.status(400).send({
        ok: false,
        res: write_pass.emptyCode
      })
    }
    if (!/^\d{6}$/.test(code)) {
      return reply.status(400).send({
        ok: false,
        res: write_pass.errorCodeFormat
      });
    }
    try {
      const result = await WritePassword.WritePasswordMain({token: token, code: code, status: status});
      if (result.res === write_pass.bcryptErr || result.res === write_pass.dbErr) {
        return reply.status(500).send({ok: false, res: write_pass.serverErr});
      }
      return reply.status(200).send(result);
    }
    catch (err) {
      console.error(`[CheckCode error]: `, err);
      return reply.status(500).send({ok: false, res: write_pass.serverErr});
    }
  })
  fastify.post<{Body: UpdateCodeBody}>('/updateCode', async (request, reply) => {
    const {token} = request.body ?? {};
    if (typeof(token) !== 'string' || !token) {
      return reply.status(400).send({
        ok: false,
        res: write_pass.errorDataFormat
      });
    }
    try {
      const result = await WorkWithCode.UpdateCode(token);
      if (result.res === write_pass.bcryptErr || result.res === write_pass.dbErr) {
        return reply.status(500).send({ok: false, res: write_pass.serverErr});
      }
      return reply.status(200).send(result);
    }
    catch (err) {
      console.error(`[CheckCode error]: `, err);
      return reply.status(500).send({ok: false, res: write_pass.serverErr});
    }
  })
  fastify.post<{Body: DeleteWaitingBody}>('/deleteWaiting', async (request, reply) => {
    const { token } = request.body ?? {};
    if (typeof token !== 'string' || !token) {
      return reply.status(200).send({ ok: true });
    }
    try {
      await WorkWithCode.DeleteFromWaitingUsers(token);
    } catch (err) {
      console.error(`[deleteWaiting error]: `, err);
    }
    return reply.status(200).send({ ok: true });
  });
  fastify.post<{Body: UpdatePasswordBody}>('/registration/updatePassword', async (request, reply) => {
    const {token, code} = request.body ?? {};
    if (!token || typeof(code) !== 'string' || typeof(token) !== 'string') {
      return reply.status(400).send({
        ok: false,
        res: write_pass.errorDataFormat
      })
    }
    if (!code) {
      return reply.status(400).send({
        ok: false,
        res: write_pass.emptyCode
      })
    }
    if (!/^\d{6}$/.test(code)) {
      return reply.status(400).send({
        ok: false,
        res: write_pass.errorCodeFormat
      });
    }
    try {
      const result = await LoginCheckCode.WritePasswordMain({token: token, code: code});
      if (result.res === write_pass.bcryptErr || result.res === write_pass.dbErr) {
        return reply.status(500).send({ok: false, res: write_pass.serverErr});
      }
      return reply.status(200).send(result);
    }
    catch (err) {
      console.error(`[UpdateCode error]: `, err);
      return reply.status(500).send({ok: false, res: write_pass.serverErr});
    }
  })
  fastify.post<{ Body: AuthBody }>('/updatePassword', async (request, reply) => {
    const { email, password } = request.body ?? {};

    if (!email || !password) {
      return reply.status(400).send({
        ok: false,
        res: rewrite_pass.emptyData,
      });
    }
    if (typeof(email) !== 'string' || !EMAIL_RE.test(email)) {
      return reply.status(400).send({
        ok: false,
        res: rewrite_pass.uncorrectEmail
      })
    }
    if (typeof(password) !== 'string') {
      return reply.status(400).send({
        ok: false,
        res: rewrite_pass.uncorrectPass
      })
    }
    try {
      const result = await RewritePassword.RegistrationMain({email, password});
      if (result.res === rewrite_pass.bcryptErr || result.res === rewrite_pass.dbErr) {
        return reply.status(500).send({ok: false, res: rewrite_pass.serverErr});
      }
      return reply.status(200).send(result);
    }
    catch (err) {
      console.error(`[signIn error]: `, err);
      return reply.status(500).send({ok: false, res: rewrite_pass.serverErr})
    }
  });
}