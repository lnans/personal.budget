import { test } from "node:test";
import assert from "node:assert/strict";
import { generateSchemas, type Document } from "./schemas.ts";
import { CreateTagRequestSchema, CreateTagResponseSchema } from "../src/generated/schemas.ts";

const generateSchema = (schema: object) =>
  generateSchemas({ components: { schemas: { Sample: schema } } } as Document);

test("request schemas enforce the backend rules", () => {
  assert.ok(CreateTagRequestSchema.safeParse({ name: "Food", color: "#FF5733" }).success);
  assert.ok(!CreateTagRequestSchema.safeParse({ name: "", color: "#FF5733" }).success);
  assert.ok(!CreateTagRequestSchema.safeParse({ name: "a".repeat(16), color: "#FF5733" }).success);
  assert.ok(!CreateTagRequestSchema.safeParse({ name: "Food", color: "red" }).success);
});

test("response schemas accept .NET dates with offsets and 7 fractional digits", () => {
  const response = {
    id: "0195f3c4-6a7b-7c8d-9e0f-1a2b3c4d5e6f",
    name: "Food",
    color: "#FF5733",
    createdAt: "2026-12-23T10:00:00.1234567+00:00",
    updatedAt: "2026-12-23T10:00:00Z",
  };
  assert.ok(CreateTagResponseSchema.safeParse(response).success);
});

test("client-side issues carry the backend error codes", () => {
  const messages = (input: unknown) =>
    CreateTagRequestSchema.safeParse(input).error?.issues.map((issue) => issue.message);

  assert.deepEqual(messages({ name: "", color: "#FF5733" }), ["tag.name.required"]);
  assert.deepEqual(messages({ name: "a".repeat(16), color: "red" }), [
    "tag.name.too_long",
    "tag.color.invalid",
  ]);
});

test("ErrorCode lists every code, custom ones included, once", () => {
  const output = generateSchema({
    type: "object",
    properties: {
      a: { type: "string", minLength: 1, "x-error-codes": { minLength: "x.a.required" } },
      b: { type: "string", "x-error-codes": { custom: ["x.b.taken", "x.a.required"] } },
    },
  });
  assert.match(output, /export type ErrorCode = "x\.a\.required" \| "x\.b\.taken";/);
});

test("optional, nullable, enum and record properties", () => {
  const output = generateSchema({
    type: "object",
    required: ["kind"],
    properties: {
      kind: { enum: ["income", "expense"] },
      note: { type: ["null", "string"] },
      amounts: { type: "object", additionalProperties: { type: "number" } },
    },
  });
  assert.match(output, /kind: z\.enum\(\["income", "expense"\]\),/);
  assert.match(output, /note: z\.string\(\)\.nullable\(\)\.optional\(\),/);
  assert.match(output, /amounts: z\.record\(z\.string\(\), z\.number\(\)\)\.optional\(\),/);
});

test("referenced schemas are declared before their users", () => {
  const output = generateSchemas({
    components: {
      schemas: {
        A: { type: "object", properties: { b: { $ref: "#/components/schemas/B" } } },
        B: { type: "string" },
      },
    },
  });
  assert.match(output, /b: BSchema\.optional\(\)/);
  assert.ok(output.indexOf("export const BSchema") < output.indexOf("export const ASchema"));
});

test("unsupported shapes fail instead of being silently dropped", () => {
  assert.throws(() => generateSchema({ allOf: [] }), /Unsupported keywords at 'Sample': allOf/);
  assert.throws(
    () => generateSchema({ type: "object", properties: { self: { $ref: "#/components/schemas/Sample" } } }),
    /Recursive schemas are not supported/,
  );
});
