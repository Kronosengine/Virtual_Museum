FROM node:22-bookworm-slim

# Install headless Blender (for automatic .blend -> .glb + lighting extraction on upload)
RUN apt-get update && apt-get install -y --no-install-recommends \
    blender \
    libgl1 \
    libxi6 \
    libxkbcommon0 \
    libsm6 \
    libxrender1 \
    && rm -rf /var/lib/apt/lists/*

WORKDIR /app

COPY package.json package-lock.json* ./
RUN npm install --legacy-peer-deps --no-audit --no-fund

COPY . .

RUN mkdir -p models/Rooms models/Furniture models/Awards models/load_models \
    files files/_history media/images media/videos tmp_uploads

ENV PORT=3000
ENV BLENDER_BIN=blender

EXPOSE 3000

CMD ["sh", "-c", "node scripts/bootstrap_db.mjs && npx tsx index.ts"]
