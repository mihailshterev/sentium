import { describe, it, expect, vi, beforeEach } from "vitest";
import * as skillsService from "./skills.service";
import { client } from "@/shared/api/client";

vi.mock("@/shared/api/client", async (importOriginal) => {
  const actual = await importOriginal<typeof import("@/shared/api/client")>();
  return {
    ...actual,
    client: { get: vi.fn(), post: vi.fn(), put: vi.fn(), delete: vi.fn(), postForm: vi.fn() },
  };
});

beforeEach(() => {
  vi.clearAllMocks();
});

describe("skills.service", () => {
  it("skill CRUD hits the right endpoints", async () => {
    vi.mocked(client.get).mockResolvedValue([] as never);
    vi.mocked(client.post).mockResolvedValue({} as never);
    vi.mocked(client.put).mockResolvedValue(undefined as never);
    vi.mocked(client.delete).mockResolvedValue(undefined as never);
    await skillsService.fetchBuiltInSkills();
    await skillsService.fetchSkillsPaged();
    await skillsService.createSkill({ name: "s" } as never);
    await skillsService.updateSkill("s1", { name: "s" } as never);
    await skillsService.deleteSkill("s1");
    expect(client.get).toHaveBeenCalledWith("/praxis/skills/built-in");
    expect(client.put).toHaveBeenCalledWith("/praxis/skills/s1", { name: "s" });
    expect(client.delete).toHaveBeenCalledWith("/praxis/skills/s1");
  });

  it("uploadSkillFile posts the file as a form", async () => {
    vi.mocked(client.postForm).mockResolvedValueOnce({ id: "s1" } as never);
    const file = new File(["x"], "s.md");
    expect(await skillsService.uploadSkillFile(file)).toEqual({ id: "s1" });
    const [endpoint, form] = vi.mocked(client.postForm).mock.calls[0];
    expect(endpoint).toBe("/praxis/skills/upload");
    expect((form as FormData).get("file")).toBe(file);
  });
});
