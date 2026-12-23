import { mkdirSync, readFileSync, writeFileSync } from "node:fs";
import { generateQueries } from "./queries.ts";
import { generateSchemas, type Document } from "./schemas.ts";

const root = new URL("../", import.meta.url);
const output = new URL("src/generated/", root);
const document = JSON.parse(readFileSync(new URL("openapi.json", root), "utf8")) as Document;

mkdirSync(output, { recursive: true });
writeFileSync(new URL("schemas.ts", output), generateSchemas(document));
writeFileSync(new URL("queries.ts", output), generateQueries(document));
