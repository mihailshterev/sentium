import { afterEach, describe, expect, it, vi } from "vitest";
import * as assistantService from "@/features/assistant/api/assistant.service";
import type { ConversationDetail } from "@/features/assistant/types/assistant";
import { createConversationStore, useConversationStore } from "./assistant-conversation-store";

const detail = (id: string): ConversationDetail =>
  ({ id, model: "m", messages: [{ id: `${id}-m1`, role: "user", content: id, timestamp: "2025-01-01T00:00:00Z" }] }) as never;

afterEach(() => {
  vi.restoreAllMocks();
});

describe("createConversationStore", () => {
  it("creates stores that never share conversations", () => {
    const drawer = createConversationStore();

    drawer
      .getState()
      .setActiveConversation("drawer-conv", [{ id: "m1", role: "user", content: "hi", timestamp: new Date() }], "m");

    expect(drawer.getState().activeConversationId).toBe("drawer-conv");
    expect(useConversationStore.getState().activeConversationId).not.toBe("drawer-conv");
    expect(useConversationStore.getState().messages).not.toEqual(drawer.getState().messages);
  });
});

describe("openConversation()", () => {
  it("shows the loaded conversation", async () => {
    vi.spyOn(assistantService, "fetchConversation").mockResolvedValue(detail("c1"));
    const store = createConversationStore();

    const loaded = await store.getState().openConversation("c1");

    expect(loaded?.id).toBe("c1");
    expect(store.getState().activeConversationId).toBe("c1");
    expect(store.getState().messages.map((m) => m.content)).toEqual(["c1"]);
  });

  it("never lets a slow load replace a conversation opened after it", async () => {
    let finishFirst: (value: ConversationDetail) => void = () => {};
    vi.spyOn(assistantService, "fetchConversation")
      .mockImplementationOnce(() => new Promise((resolve) => (finishFirst = resolve)))
      .mockResolvedValueOnce(detail("c2"));
    const store = createConversationStore();

    const first = store.getState().openConversation("c1");
    await store.getState().openConversation("c2");
    finishFirst(detail("c1"));

    expect(await first).toBeNull();
    expect(store.getState().activeConversationId).toBe("c2");
  });

  it("drops the failure of a load that was superseded", async () => {
    let failFirst: (reason: unknown) => void = () => {};
    vi.spyOn(assistantService, "fetchConversation").mockImplementationOnce(
      () => new Promise((_, reject) => (failFirst = reject)),
    );
    const store = createConversationStore();

    const first = store.getState().openConversation("c1");
    store.getState().setActiveConversation(null, [], "m");
    failFirst(new Error("gone"));

    await expect(first).resolves.toBeNull();
  });

  it("rejects when the conversation still wanted cannot be loaded", async () => {
    vi.spyOn(assistantService, "fetchConversation").mockRejectedValue(new Error("gone"));
    const store = createConversationStore();

    await expect(store.getState().openConversation("c1")).rejects.toThrow("gone");
  });
});
