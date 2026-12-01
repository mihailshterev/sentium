import { describe, expect, it } from "vitest";
import { NAV_GROUPS, visibleLinks } from "./nav-config";

describe("visibleLinks", () => {
  const knowledge = NAV_GROUPS.find((g) => g.id === "knowledge")!.links;

  it("leaves out the links of a hidden feature", () => {
    const shown = visibleLinks(knowledge, true, new Set(["library"])).map((l) => l.to);

    expect(shown).not.toContain("/orbis");
    expect(shown).not.toContain("/map");
    expect(shown).toContain("/vault");
  });

  it("shows every link when no feature is hidden", () => {
    const shown = visibleLinks(knowledge, true).map((l) => l.to);

    expect(shown).toEqual(expect.arrayContaining(["/orbis", "/map", "/vault"]));
  });
});
