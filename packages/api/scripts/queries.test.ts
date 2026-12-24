import { test } from "node:test";
import assert from "node:assert/strict";
import { generateQueries } from "./queries.ts";
import type { Document, Operation } from "./schemas.ts";

const ref = (name: string) => ({ $ref: `#/components/schemas/${name}` });
const json = (name: string) => ({ content: { "application/json": { schema: ref(name) } } });

const generateFor = (path: string, method: string, operation: Operation) =>
  generateQueries({ paths: { [path]: { [method]: operation } } } as Document);

test("GET endpoints become query options keyed under their resource", () => {
  const output = generateFor("/tags/{id}", "get", {
    operationId: "GetTag",
    tags: ["Tags"],
    parameters: [
      { name: "id", in: "path", required: true, schema: { type: "string", format: "uuid" } },
      { name: "deleted", in: "query", schema: { type: "boolean" } },
    ],
    responses: { "200": json("GetTagResponse"), "404": {} },
  });

  assert.match(output, /import \{ queryOptions \} from "@tanstack\/react-query";/);
  assert.match(output, /import \{ GetTagResponseSchema \} from "\.\/schemas\.ts";/);
  assert.match(output, /export type GetTagVariables = \{ id: string; deleted\?: boolean \};/);
  assert.match(
    output,
    /getTag: \(variables: GetTagVariables\) => \[\.\.\.tagsKeys\.all, "getTag", variables\] as const,/,
  );
  assert.match(output, /queryKey: tagsKeys\.getTag\(variables\),/);
  assert.match(
    output,
    /request\(\{ method: "GET", path: `\/tags\/\$\{encodeURIComponent\(variables\.id\)\}`, query: \{ deleted: variables\.deleted \}, signal, response: GetTagResponseSchema \}\)/,
  );
});

test("other methods become mutation options that invalidate their resource", () => {
  const output = generateFor("/tags/{id}", "put", {
    operationId: "EditTag",
    tags: ["Tags"],
    parameters: [{ name: "id", in: "path", required: true, schema: { type: "string" } }],
    requestBody: json("EditTagRequest"),
    responses: { "204": {} },
  });

  assert.match(output, /import \{ type EditTagRequest \} from "\.\/schemas\.ts";/);
  assert.match(output, /export type EditTagVariables = \{ id: string; body: EditTagRequest \};/);
  assert.match(output, /mutationKey: \[\.\.\.tagsKeys\.all, "editTag"\],/);
  assert.match(output, /path: `\/tags\/\$\{encodeURIComponent\(variables\.id\)\}`, body: variables\.body \}\)/);
  assert.match(output, /meta: \{ invalidates: \[tagsKeys\.all\] \},/);
});

test("endpoints without variables take no arguments", () => {
  const output = generateFor("/tags", "get", {
    operationId: "ListTags",
    tags: ["Tags"],
    responses: { "200": json("ListTagsResponse") },
  });

  assert.match(output, /listTags: \(\) => \[\.\.\.tagsKeys\.all, "listTags"\] as const,/);
  assert.match(output, /export const listTagsQuery = \(\) =>/);
  assert.doesNotMatch(output, /ListTagsVariables/);
});

test("array responses are parsed as arrays of their items", () => {
  const output = generateFor("/tags", "get", {
    operationId: "ListTags",
    tags: ["Tags"],
    responses: {
      "200": { content: { "application/json": { schema: { type: "array", items: ref("ListTagsItem") } } } },
    },
  });

  assert.match(output, /import \{ z \} from "zod";/);
  assert.match(output, /import \{ ListTagsItemSchema \} from "\.\/schemas\.ts";/);
  assert.match(output, /response: z\.array\(ListTagsItemSchema\) \}\)/);
});

test("ref responses do not import zod", () => {
  const output = generateFor("/tags", "get", {
    operationId: "ListTags",
    tags: ["Tags"],
    responses: { "200": json("ListTagsResponse") },
  });

  assert.doesNotMatch(output, /from "zod"/);
});

test("unsupported operations throw", () => {
  const base = { operationId: "GetTag", tags: ["Tags"], responses: { "200": json("Tag") } };

  assert.throws(() => generateFor("/tags", "get", { ...base, operationId: undefined }), /operationId/);
  assert.throws(() => generateFor("/tags", "get", { ...base, tags: [] }), /exactly one tag/);
  assert.throws(
    () => generateFor("/tags", "get", { ...base, parameters: [{ name: "x", in: "header" }] }),
    /Unsupported 'header' parameter/,
  );
  assert.throws(
    () => generateFor("/tags", "get", { ...base, responses: { "200": { content: { "application/json": { schema: { type: "object" } } } } } }),
    /Only JSON '\$ref' schemas/,
  );
  assert.throws(
    () => generateFor("/tags", "get", { ...base, responses: { "200": { content: { "application/json": { schema: { type: "array", items: { type: "string" } } } } } } }),
    /Only JSON '\$ref' schemas are supported at 'GET \/tags 200 response items'/,
  );
  assert.throws(() => generateFor("/tags/{id}", "get", base), /Undeclared path parameter 'id'/);
});
