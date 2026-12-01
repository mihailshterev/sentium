import { describe, expect, it } from "vitest";
import { articleContentUrl, articleFromContentPath, readerPath } from "./orbis.service";

describe("orbis reader URLs", () => {
  it("escapes each path segment but keeps the slashes", () => {
    expect(readerPath("devdocs_en_python", "library/os.path (x)")).toBe("/orbis/read/devdocs_en_python/library/os.path%20(x)");
    expect(articleContentUrl("wikipedia_en_all_maxi", "Café")).toBe("/api/orbis/kiwix/content/wikipedia_en_all_maxi/Caf%C3%A9");
    expect(readerPath("w", "Sofia", "History")).toBe("/orbis/read/w/Sofia#History");
  });

  it("reads book and article back from a proxied content path", () => {
    expect(articleFromContentPath("/api/orbis/kiwix/content/wikipedia_en_all_maxi/Caf%C3%A9")).toEqual({
      book: "wikipedia_en_all_maxi",
      path: "Café",
    });
    expect(articleFromContentPath("/api/orbis/kiwix/content/devdocs/library/os.path")).toEqual({ book: "devdocs", path: "library/os.path" });
    expect(articleFromContentPath("/api/orbis/kiwix/catch/external")).toBeNull();
    expect(articleFromContentPath("/orbis")).toBeNull();
  });
});
