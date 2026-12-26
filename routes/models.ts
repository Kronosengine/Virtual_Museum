import { Models } from "../services/work_with_models/models.ts";
import { normalizeGlbForUnity } from "../services/work_with_models/glb_normalizer.ts";
import { ensureRoomKeyInDb, removeRoomKeyFromDb } from "../services/personal_account/room_keys.ts";
import type { FastifyInstance } from 'fastify';
import { model_returns } from "../returns/return_types.ts";
import fs from 'node:fs';
import nodePath from 'node:path';

const modelsRoot = nodePath.resolve('models');

interface GetModel {
    path?: string;
}

export async function ModelsRoutes(fastify: FastifyInstance) {
    fastify.get('/getManifest', async (request, reply) => {
        const result = await Models.GetManifest('models');
        return reply.code(200).send(result);
    });

    fastify.post<{ Body: GetModel }>('/getModel', async (request, reply) => {
        const { path } = request.body ?? {};

        if (typeof path !== 'string' || !path) {
            return reply.code(200).send({
                ok: false,
                err: model_returns.errorDataFormat,
                res: null,
            });
        }

        if (Models.CheckPath(path) !== null) {
            return reply.code(200).send({
                ok: false,
                err: model_returns.errorDataFormat,
                res: null,
            });
        }

        const cleanRel = path.replace(/^\/?models\//, '');
        const fullPath = nodePath.resolve(modelsRoot, cleanRel);

        if (!fullPath.startsWith(modelsRoot + nodePath.sep) && fullPath !== modelsRoot) {
            return reply.code(200).send({
                ok: false,
                err: model_returns.errorDataFormat,
                res: null,
            });
        }
        console.log('[getModel]', { path, cleanRel, fullPath, exists: fs.existsSync(fullPath) });
        if (!fs.existsSync(fullPath)) {
            return reply.code(200).send({
                ok: false,
                err: model_returns.errorDataFormat,
                res: null,
            });
        }

        return reply
            .code(200)
            .type('model/gltf-binary')
            .send(fs.createReadStream(fullPath));
    });

    fastify.get('/getJSONs', async (request, reply) => {
        try {
            const items = await Models.ListJsons();
            return reply.code(200).send({ ok: true, files: items.map((i) => i.path), items });
        } catch (err: any) {
            fastify.log.error({ err }, '[getJSONs error]');
            return reply.code(500).send({ ok: false, err: model_returns.errorDataFormat });
        }
    });

    fastify.post<{ Body: GetModel & { hash?: string } }>('/getJSON', async (request, reply) => {
        const { path, hash } = request.body ?? {};

        const name = typeof path === 'string' ? Models.JsonNameFromPath(path) : null;
        if (name === null) {
            return reply.code(400).send({ ok: false, err: model_returns.errorDataFormat });
        }

        try {
            const buf = await Models.ReadJson(name);
            if (buf === null) {
                return reply.code(404).send({ ok: false, err: model_returns.errorDataFormat });
            }

            const current = Models.HashBuffer(buf);
            reply.header('ETag', current);
            if (typeof hash === 'string' && hash === current) {
                return reply.code(304).send();
            }
            return reply.code(200).type('application/json').send(buf);
        } catch (err: any) {
            fastify.log.error({ err }, '[getJSON error]');
            return reply.code(500).send({ ok: false, err: model_returns.errorDataFormat });
        }
    });

    fastify.post<{ Body: GetModel }>('/deleteJSON', async (request, reply) => {
        const { path } = request.body ?? {};

        const name = typeof path === 'string' ? Models.JsonNameFromPath(path) : null;
        if (name === null) {
            return reply.code(400).send({ ok: false, err: model_returns.errorDataFormat });
        }

        try {
            const deleted = await Models.DeleteJson(name);
            if (!deleted) {
                return reply.code(404).send({ ok: false, err: model_returns.errorDataFormat });
            }
            await removeRoomKeyFromDb(name);
            return reply.code(200).send({ ok: true });
        } catch (err: any) {
            fastify.log.error({ err }, '[deleteJSON error]');
            return reply.code(500).send({ ok: false, err: model_returns.errorDataFormat });
        }
    });

    fastify.post<{ Querystring: { folder?: string } }>('/uploadModel', async (request, reply) => {
        const folder = typeof request.query?.folder === 'string' ? request.query.folder : undefined;
        let count = 0;
        let uploadedPath: string | undefined;
        let uploadedModelPath: string | undefined;
        for await (const file of request.files()) {
            count++;
            if (count >= 2) {
                file.file.resume();
                for await (const rest of request.files()) {
                    rest.file.resume();
                }
                return reply.code(400).send({
                    ok: false,
                    res: model_returns.countError,
                });
            }
            const result = await Models.LoadModelFile({ data: file, fileType: '.glb', folder });
            if (!result.ok) {
                for await (const rest of request.files()) {
                    rest.file.resume();
                }
                return reply.code(400).send({
                    ok: false,
                    res: result.res,
                });
            }
            uploadedPath = result.path;
            uploadedModelPath = result.modelPath;

            // Автоматически распаковываем Meshopt/Draco/Quantization и нормализуем миниатюрные AI-комнаты (Tripo3D и т.д.)
            if (uploadedPath) {
                const cleanRel = uploadedPath.replace(/^\/?models\//i, '');
                const diskPath = nodePath.resolve(modelsRoot, cleanRel);
                const isRoom = (folder || '').toLowerCase() === 'rooms';
                try {
                    const norm = await normalizeGlbForUnity(diskPath, isRoom);
                    if (norm.normalized) {
                        fastify.log.info({ uploadedPath, norm }, '[uploadModel] Auto-normalized GLB for Unity glTFast');
                    }
                } catch (normErr: any) {
                    fastify.log.warn({ uploadedPath, err: normErr?.message }, '[uploadModel] GLB normalize skipped');
                }
            }
        }

        if (count === 0) {
            return reply.code(400).send({
                ok: false,
                res: model_returns.errorDataFormat,
            });
        }

        return reply.code(200).send({ ok: true, path: uploadedPath, modelPath: uploadedModelPath });
    });

    fastify.post('/uploadJSONs', async (request, reply) => {
        let count = 0;
        for await (const file of request.files()) {
            count++;
            const origName = file.filename;
            const result = await Models.LoadModelFile({ data: file, fileType: '.json' });
            if (!result.ok) {
                for await (const rest of request.files()) {
                    rest.file.resume();
                }
                return reply.code(400).send({
                    ok: false,
                    res: result.res,
                });
            }
            // Сразу регистрируем ключ доступа EDIT_ROOM_<ID> в БД, чтобы админ мог выдавать его модераторам
            await ensureRoomKeyInDb(origName);
        }

        if (count === 0) {
            return reply.code(400).send({
                ok: false,
                res: model_returns.errorDataFormat,
            });
        }

        return reply.code(200).send({ ok: true });
    });
}