import 'dotenv/config';
import Fastify from 'fastify';
import cors from '@fastify/cors';
import postgres from '@fastify/postgres';
import fastifyJwt from '@fastify/jwt';
import nodemailer from 'nodemailer';
import { updateTokenOld } from './db/first_step_asks.queries.ts';
import multipart from '@fastify/multipart';

export const fastify = Fastify({ logger: true });
export const transporter = nodemailer.createTransport({
    service: 'gmail',
    auth: {
        user: process.env.MAIL_NAME,
        pass: process.env.MAIL_PASSWORD,
    },
});
const start = async () => {
  try {
    await fastify.register(cors, { origin: true });

    await fastify.register(postgres, {
      connectionString: process.env.DATABASE_URL,
    });

    await fastify.register(fastifyJwt, {
      secret: process.env.JWT_SECRET || 'super-secret-key-123',
    });
    fastify.register(multipart, { limits: { fileSize: 100 * 1024 * 1024 } });
    const { authRoutes } = await import('./routes/reg.ts');
    const {PersonalRoutes} = await import('./routes/personal_accounts.ts');
    const {ModelsRoutes} = await import('./routes/models.ts');
    await fastify.register(authRoutes);
    await fastify.register(PersonalRoutes);
    await fastify.register(ModelsRoutes);
    const cleanupIntervalCodes = setInterval(async () => {
      try {
        await updateTokenOld.run(undefined, fastify.pg.pool);
      } catch (err) {
        fastify.log.error({ err }, '[updateTokenOld error]');
    }}, 90 * 1000);
    cleanupIntervalCodes.unref();
    await fastify.listen({ port: 3000, host: '0.0.0.0' });
  } catch (err) {
    fastify.log.error(err);
    process.exit(1);
  }
};

start();