import type { MutationCacheConfig, QueryKey } from "@tanstack/react-query";

export * from "./generated/queries.ts";

declare module "@tanstack/react-query" {
  interface Register {
    mutationMeta: { invalidates?: readonly QueryKey[] };
  }
}

export const invalidateFromMeta: NonNullable<MutationCacheConfig["onSuccess"]> = (
  _data,
  _variables,
  _onMutateResult,
  mutation,
  { client },
) =>
  Promise.all(
    (mutation.meta?.invalidates ?? []).map((queryKey) => client.invalidateQueries({ queryKey })),
  );
