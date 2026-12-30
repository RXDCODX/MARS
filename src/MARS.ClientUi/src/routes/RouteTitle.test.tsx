import { render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { Link, MemoryRouter } from "react-router-dom";
import { afterEach, describe, expect, it } from "vitest";

import RouteTitle from "./route-title";

const originalTitle = document.title;

afterEach(() => {
  document.title = originalTitle;
});

const renderAt = (path: string) =>
  render(
    <MemoryRouter initialEntries={[path]}>
      <RouteTitle />
    </MemoryRouter>
  );

describe("RouteTitle", () => {
  it("ставит название статического маршрута", () => {
    renderAt("/discord");

    expect(document.title).toBe("Discord");
  });

  it("обновляет заголовок при переходе между маршрутами", async () => {
    render(
      <MemoryRouter initialEntries={["/discord"]}>
        <RouteTitle />
        <Link to="/commands">go</Link>
      </MemoryRouter>
    );

    expect(document.title).toBe("Discord");

    await userEvent.click(screen.getByRole("link", { name: "go" }));

    expect(document.title).toBe("Команды");
  });

  it("добавляет id динамического маршрута перед названием", () => {
    renderAt("/random-meme/42");

    expect(document.title).toBe("42 — Random Meme Details");
  });

  it("оставляет wildcard-маршрут без splat-части", () => {
    renderAt("/sr/foo/bar");

    expect(document.title).toBe("SR: SoundRequest");
  });

  it("ставит fallback для неизвестного пути", () => {
    renderAt("/definitely-not-a-route");

    expect(document.title).toBe("MARS");
  });
});
