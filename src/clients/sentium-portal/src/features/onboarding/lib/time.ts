export const TIME_ZONES = [...new Set(["UTC", ...Intl.supportedValuesOf("timeZone")])];

/** The browser's IANA zone, or UTC when it cannot tell. */
export function browserTimeZone(): string {
  try {
    return Intl.DateTimeFormat().resolvedOptions().timeZone || "UTC";
  } catch {
    return "UTC";
  }
}

/** `HH:mm:ss` from the server to the `HH:mm` of a time input. */
export const toTimeInput = (value: string | null | undefined) => (value ? value.slice(0, 5) : "");

/** The `HH:mm` of a time input to the server's `HH:mm:ss`; empty means "not set". */
export const fromTimeInput = (value: string) => (value ? `${value}:00` : null);
