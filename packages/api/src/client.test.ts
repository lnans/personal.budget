import { test } from "node:test";
import assert from "node:assert/strict";
import { ApiError, configureApi, request } from "./client.ts";
import { CreateTagResponseSchema } from "./generated/schemas.ts";

const tag = {
  id: "0195f3c4-6a7b-7c8d-9e0f-1a2b3c4d5e6f",
  name: "Food",
  color: "#FF5733",
  createdAt: "2026-12-23T10:00:00Z",
  updatedAt: "2026-12-23T10:00:00Z",
};

function fakeFetch(status: number, body?: unknown) {
  const calls: { url: string; init: RequestInit }[] = [];
  const fetch = async (url: string | URL | Request, init: RequestInit = {}) => {
    calls.push({ url: String(url), init });
    return new Response(body === undefined ? null : JSON.stringify(body), { status });
  };
  return { calls, fetch: fetch as typeof globalThis.fetch };
}

test("sends the configured headers, the JSON body and the query string", async () => {
  const { calls, fetch } = fakeFetch(201, tag);
  configureApi({ baseUrl: "/api", headers: async () => ({ Authorization: "Bearer t" }), fetch });

  const result = await request({
    method: "POST",
    path: "/tags",
    query: { deleted: false, page: undefined },
    body: { name: "Food" },
    response: CreateTagResponseSchema,
  });

  assert.deepEqual(result, tag);
  assert.equal(calls[0].url, "/api/tags?deleted=false");
  const headers = new Headers(calls[0].init.headers);
  assert.equal(headers.get("Authorization"), "Bearer t");
  assert.equal(headers.get("Content-Type"), "application/json");
  assert.equal(calls[0].init.body, '{"name":"Food"}');
});

test("rejects responses that do not match the contract", async () => {
  configureApi({ baseUrl: "", fetch: fakeFetch(200, { ...tag, id: "nope" }).fetch });
  await assert.rejects(request({ method: "GET", path: "/tags", response: CreateTagResponseSchema }));
});

test("throws an ApiError carrying the validation codes", async () => {
  const problem = { title: "One or more validation errors occurred.", status: 400, codes: { name: ["tag.name.too_long"] } };
  configureApi({ baseUrl: "", fetch: fakeFetch(400, problem).fetch });

  const error = await request({ method: "POST", path: "/tags" }).catch((e: unknown) => e);
  assert.ok(error instanceof ApiError);
  assert.equal(error.status, 400);
  assert.deepEqual(error.codes, { name: ["tag.name.too_long"] });
});

test("throws an ApiError carrying the problem code", async () => {
  configureApi({ baseUrl: "", fetch: fakeFetch(404, { title: "tag.not_found", status: 404, code: "tag.not_found" }).fetch });

  const error = await request({ method: "GET", path: "/tags/1" }).catch((e: unknown) => e);
  assert.ok(error instanceof ApiError);
  assert.equal(error.code, "tag.not_found");
});

test("calls onUnauthorized on 401", async () => {
  let called = false;
  configureApi({ baseUrl: "", onUnauthorized: () => (called = true), fetch: fakeFetch(401).fetch });

  await assert.rejects(request({ method: "GET", path: "/tags" }), ApiError);
  assert.ok(called);
});
