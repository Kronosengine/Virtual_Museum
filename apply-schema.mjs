import fs from "node:fs";
import { Client } from "pg";

const connectionString = "postgresql://postgres:postgres@127.0.0.1:5432/uniti_db";

const client = new Client({ connectionString });
await client.connect();
await client.query(fs.readFileSync("schema.sql", "utf8"));
await client.end();

console.log("schema applied");