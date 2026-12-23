import type { z } from "zod";
import { HttpValidationProblemDetailsSchema, type ErrorCode } from "./generated/schemas.ts";

export type ApiConfig = {
  baseUrl: string;
  headers?: () => HeadersInit | Promise<HeadersInit>;
  credentials?: RequestCredentials;
  onUnauthorized?: () => void;
  fetch?: typeof fetch;
};

export type RequestOptions<T> = {
  method: string;
  path: string;
  query?: Record<string, string | number | boolean | undefined>;
  body?: unknown;
  signal?: AbortSignal;
  response?: z.ZodType<T>;
};

export class ApiError extends Error {
  override readonly name = "ApiError";
  readonly status: number;
  readonly code?: string;
  readonly codes: Partial<Record<string, ErrorCode[]>>;

  constructor(
    status: number,
    message: string,
    code?: string,
    codes: Partial<Record<string, ErrorCode[]>> = {},
  ) {
    super(message);
    this.status = status;
    this.code = code;
    this.codes = codes;
  }
}

let config: ApiConfig = { baseUrl: "" };

export function configureApi(next: ApiConfig): void {
  config = next;
}

export async function request<T = void>(options: RequestOptions<T>): Promise<T> {
  const headers = new Headers(await config.headers?.());
  headers.set("Accept", "application/json");
  if (options.body !== undefined) {
    headers.set("Content-Type", "application/json");
  }

  const fetchFn = config.fetch ?? fetch;
  const response = await fetchFn(urlOf(options), {
    method: options.method,
    headers,
    body: options.body === undefined ? undefined : JSON.stringify(options.body),
    signal: options.signal,
    credentials: config.credentials,
  });

  if (!response.ok) {
    if (response.status === 401) {
      config.onUnauthorized?.();
    }
    throw await toApiError(response);
  }

  if (!options.response) {
    return undefined as T;
  }
  return options.response.parse(await response.json());
}

function urlOf({ path, query = {} }: RequestOptions<unknown>): string {
  const search = new URLSearchParams();
  for (const [key, value] of Object.entries(query)) {
    if (value !== undefined) {
      search.set(key, String(value));
    }
  }
  return `${config.baseUrl}${path}${search.size > 0 ? `?${search}` : ""}`;
}

async function toApiError(response: Response): Promise<ApiError> {
  const body: unknown = await response.json().catch(() => undefined);
  const problem = HttpValidationProblemDetailsSchema.safeParse(body).data;
  const code =
    typeof body === "object" && body !== null && "code" in body && typeof body.code === "string"
      ? body.code
      : undefined;

  return new ApiError(
    response.status,
    problem?.title ?? `Request failed with status ${response.status}.`,
    code,
    (problem?.codes ?? {}) as Partial<Record<string, ErrorCode[]>>,
  );
}
