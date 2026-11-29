import { describe, expect, it } from "vitest";
import { formatFingerprint, pemToDer } from "./certificate";

describe("certificate helpers", () => {
  it("decodes the body of a PEM block", () => {
    const pem = "-----BEGIN CERTIFICATE-----\nAQID\nBA==\n-----END CERTIFICATE-----\n";
    expect(Array.from(pemToDer(pem) ?? [])).toEqual([1, 2, 3, 4]);
  });

  it("rejects anything that is not a PEM certificate, such as the portal's HTML", () => {
    expect(pemToDer("<!doctype html><html></html>")).toBeNull();
  });

  it("formats a digest as colon-separated upper-case hex", () => {
    expect(formatFingerprint(new Uint8Array([0, 171, 15]).buffer)).toBe("00:AB:0F");
  });
});
