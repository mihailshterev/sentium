/** Served by Caddy in the Compose deployment (see infra/caddy/Caddyfile); absent under Aspire. */
export const ROOT_CA_PATH = "/sentium-root-ca.crt";

const PEM_HEADER = "-----BEGIN CERTIFICATE-----";
const PEM_FOOTER = "-----END CERTIFICATE-----";

export function pemToDer(pem: string): Uint8Array<ArrayBuffer> | null {
  const start = pem.indexOf(PEM_HEADER);
  const end = pem.indexOf(PEM_FOOTER);
  if (start < 0 || end < start) {
    return null;
  }

  try {
    const base64 = pem.slice(start + PEM_HEADER.length, end).replace(/\s+/g, "");
    return Uint8Array.from(atob(base64), (c) => c.charCodeAt(0));
  } catch {
    return null;
  }
}

/** `AB:CD:...`, the form certificate dialogs on every OS show, so the user can compare it at a glance. */
export function formatFingerprint(digest: ArrayBuffer): string {
  return [...new Uint8Array(digest)].map((b) => b.toString(16).padStart(2, "0").toUpperCase()).join(":");
}

/**
 * The SHA-256 fingerprint of this installation's root certificate, or `null` when the installation has none (a
 * development setup answers the path with the portal itself).
 */
export async function fetchRootCaFingerprint(signal?: AbortSignal): Promise<string | null> {
  const response = await fetch(ROOT_CA_PATH, { credentials: "omit", signal });
  if (!response.ok) {
    return null;
  }

  const der = pemToDer(await response.text());
  if (!der || !crypto.subtle) {
    return null;
  }

  return formatFingerprint(await crypto.subtle.digest("SHA-256", der));
}
