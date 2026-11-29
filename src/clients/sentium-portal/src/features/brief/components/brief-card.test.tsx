import { describe, it, expect, vi } from "vitest";
import { fireEvent, render, screen } from "@testing-library/react";
import { MemoryRouter } from "react-router";
import { BriefCard } from "./brief-card";
import type { DailyBrief } from "@/features/brief/types/brief";

const brief = (overrides: Partial<DailyBrief> = {}): DailyBrief => ({
  date: "2026-11-29",
  state: "Ready",
  narrative: "Your backup failed overnight.\n\nThe dentist is at 09:30.",
  sections: [
    {
      key: "timeline",
      title: "Today",
      items: [{ text: "Dentist", tone: "Neutral", detail: "09:30", link: "/timeline" }],
    },
    {
      key: "inbox",
      title: "Inbox",
      items: [
        { text: "Backup failed", tone: "Critical", detail: null, link: "https://evil.example" },
      ],
    },
  ],
  generatedAt: "2026-11-29T07:31:00Z",
  scheduledFor: "2026-11-29T07:30:00Z",
  isScheduled: true,
  ...overrides,
});

const renderCard = (value: DailyBrief | undefined, onRegenerate = vi.fn(), loading = false) =>
  render(
    <MemoryRouter>
      <BriefCard brief={value} loading={loading} requesting={false} onRegenerate={onRegenerate} />
    </MemoryRouter>,
  );

describe("BriefCard", () => {
  it("shows the summary paragraphs and the sections", () => {
    renderCard(brief());

    expect(screen.getByText("Your backup failed overnight.")).toBeInTheDocument();
    expect(screen.getByText("The dentist is at 09:30.")).toBeInTheDocument();
    expect(screen.getByRole("region", { name: "Today" })).toBeInTheDocument();
    expect(screen.getByRole("link", { name: /dentist/i })).toHaveAttribute("href", "/timeline");
    expect(screen.getByRole("button", { name: /regenerate/i })).toBeEnabled();
  });

  it("never links outside the portal", () => {
    renderCard(brief());

    expect(screen.getByText("Backup failed").closest("a")).toBeNull();
  });

  it("falls back to the sections when the summary is unavailable", () => {
    renderCard(brief({ narrative: null }));

    expect(screen.getByText(/summary unavailable/i)).toBeInTheDocument();
    expect(screen.getByText("Dentist")).toBeInTheDocument();
  });

  it("offers to generate the brief before it is due", () => {
    const onRegenerate = vi.fn();
    renderCard(brief({ state: "Pending", narrative: null, sections: [], generatedAt: null }), onRegenerate);

    expect(screen.getByText(/your brief arrives at/i)).toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: /generate now/i }));
    expect(onRegenerate).toHaveBeenCalledOnce();
  });

  it("says when the scheduled brief is turned off", () => {
    renderCard(brief({ state: "Pending", narrative: null, sections: [], generatedAt: null, isScheduled: false }));

    expect(screen.getByText("Your daily brief is turned off")).toBeInTheDocument();
  });

  it("shows progress while the first brief is being written", () => {
    renderCard(brief({ state: "Generating", narrative: null, sections: [], generatedAt: null }));

    expect(screen.getByText("Writing your brief…")).toHaveAttribute("aria-live", "polite");
    expect(screen.getByRole("button", { name: /regenerate/i })).toBeDisabled();
  });

  it("keeps the earlier brief visible while it is rewritten", () => {
    renderCard(brief({ state: "Generating" }));

    expect(screen.getByText("Updating your brief…")).toHaveAttribute("aria-live", "polite");
    expect(screen.getByText("Dentist")).toBeInTheDocument();
  });
});
