import 'dotenv/config';
import Fastify from 'fastify';
import cors from '@fastify/cors';
import postgres from '@fastify/postgres';
import fastifyJwt from '@fastify/jwt';
import fastifyStatic from '@fastify/static';
import nodemailer from 'nodemailer';
import nodePath from 'node:path';
import fs from 'node:fs';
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

    await fastify.register(multipart, { limits: { fileSize: 300 * 1024 * 1024 } });

    const mediaRoot = nodePath.resolve('media');
    fs.mkdirSync(nodePath.join(mediaRoot, 'images'), { recursive: true });
    fs.mkdirSync(nodePath.join(mediaRoot, 'videos'), { recursive: true });

    await fastify.register(fastifyStatic, {
      root: mediaRoot,
      prefix: '/media/',
      acceptRanges: true,
      decorateReply: false,
    });

    const { authRoutes } = await import('./routes/reg.ts');
    const { PersonalRoutes } = await import('./routes/personal_accounts.ts');
    const { ModelsRoutes } = await import('./routes/models.ts');
    const { MediaRoutes } = await import('./routes/media.ts');
    await fastify.register(authRoutes);
    await fastify.register(PersonalRoutes);
    await fastify.register(ModelsRoutes);
    await fastify.register(MediaRoutes);

    const cleanupIntervalCodes = setInterval(async () => {
      try {
        await updateTokenOld.run(undefined, fastify.pg.pool);
      } catch (err) {
        fastify.log.error({ err }, '[updateTokenOld error]');
      }
    }, 90 * 1000);
    cleanupIntervalCodes.unref();

    const port = Number(process.env.PORT || 3000);
    await fastify.listen({ port, host: '0.0.0.0' });
  } catch (err) {
    fastify.log.error(err);
    process.exit(1);
  }
};

start();
