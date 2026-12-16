import { describe, expect, it } from "vitest";
import { applyFilterParams, parseFilterParams } from "./useAssetFilterParams";

describe("asset filter URL params", () => {
  it("round-trips every filter through the page URL", () => {
    const filters = {
      q: "drill",
      locationId: "garage",
      includeSubLocations: false,
      category: "Tools",
      tags: ["power", "diy"],
      agentAccessible: false,
      sort: "Updated" as const,
    };

    const params = applyFilterParams(new URLSearchParams(), filters);

    expect(params.toString()).toBe("q=drill&location=garage&nested=false&category=Tools&shared=false&sort=Updated&tag=power&tag=diy");
    expect(parseFilterParams(params)).toEqual(filters);
  });

  it("drops defaults and keeps unrelated params", () => {
    const params = applyFilterParams(new URLSearchParams("private=true&q=old"), {
      q: "  ",
      includeSubLocations: true,
      agentAccessible: null,
      sort: "Name",
      tags: [],
    });

    expect(params.toString()).toBe("private=true");
  });
});
