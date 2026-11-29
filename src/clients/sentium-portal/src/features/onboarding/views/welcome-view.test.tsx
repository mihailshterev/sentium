import { afterEach, describe, expect, it, vi } from "vitest";
import { render, screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { MemoryRouter, Route, Routes } from "react-router";
import { WelcomeView } from "./welcome-view";
import { passwordStrength } from "../schemas/claim";

const json = (body: unknown, status = 200) =>
  Promise.resolve(
    new Response(JSON.stringify(body), { status, headers: { "Content-Type": "application/json" } }),
  );

function renderWelcome(bootstrap: boolean, register = () => json({ id: "u1", userName: "ada" })) {
  const fetchMock = vi.fn((url: string) =>
    url.endsWith("/identity/account/registration") ? json({ open: true, bootstrap }) : register(),
  );
  vi.stubGlobal("fetch", fetchMock);

  render(
    <QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}>
      <MemoryRouter initialEntries={["/welcome"]}>
        <Routes>
          <Route path="/welcome" element={<WelcomeView />} />
          <Route path="/login" element={<p>login page</p>} />
        </Routes>
      </MemoryRouter>
    </QueryClientProvider>,
  );

  return fetchMock;
}

afterEach(() => vi.unstubAllGlobals());

describe("WelcomeView", () => {
  it("is only for a fresh installation", async () => {
    renderWelcome(false);

    expect(await screen.findByText("login page")).toBeInTheDocument();
  });

  it("asks for matching passwords before claiming", async () => {
    const fetchMock = renderWelcome(true);

    await userEvent.type(await screen.findByLabelText("First name"), "Ada");
    await userEvent.type(screen.getByLabelText("Username"), "ada");
    await userEvent.type(screen.getByLabelText("Password"), "correct-horse-1");
    await userEvent.type(screen.getByLabelText("Repeat password"), "correct-horse-2");
    await userEvent.click(screen.getByRole("button", { name: "Create the Sovereign account" }));

    expect(await screen.findByText("The passwords do not match")).toBeInTheDocument();
    expect(fetchMock).toHaveBeenCalledTimes(1);
  });

  it("explains when someone else claimed the installation first", async () => {
    renderWelcome(true, () => json({ detail: "closed" }, 403));

    await userEvent.type(await screen.findByLabelText("First name"), "Ada");
    await userEvent.type(screen.getByLabelText("Username"), "ada");
    await userEvent.type(screen.getByLabelText("Password"), "correct-horse-1");
    await userEvent.type(screen.getByLabelText("Repeat password"), "correct-horse-1");
    await userEvent.click(screen.getByRole("button", { name: "Create the Sovereign account" }));

    await waitFor(() => expect(screen.getByText(/claimed this installation a moment ago/)).toBeInTheDocument());
  });
});

describe("passwordStrength", () => {
  it("grades by length and character variety", () => {
    expect(passwordStrength("abc12345")).toBe("weak");
    expect(passwordStrength("abcdef12345")).toBe("fair");
    expect(passwordStrength("Correct-horse-42")).toBe("strong");
  });
});
