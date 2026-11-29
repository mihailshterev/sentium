import { useQuery } from "@tanstack/react-query";
import { identityQueries } from "../api/identity.queries";
import type { RegistrationStatus } from "../api/identity.service";

/** Registration is offered only while the server accepts it; while loading or on any failure it reads as closed. */
export function useRegistrationStatus(): RegistrationStatus & { isLoading: boolean } {
  const { data, isLoading } = useQuery(identityQueries.registration());

  return {
    open: data?.open === true,
    bootstrap: data?.bootstrap === true,
    isLoading,
  };
}
