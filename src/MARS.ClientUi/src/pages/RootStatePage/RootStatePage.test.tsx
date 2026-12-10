import { fireEvent, render, screen } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";

import { Providers } from "@/tests/renderWithProviders";

const rootStateData = vi.hoisted(() => ({
  items: [] as Array<Record<string, unknown>>,
}));

vi.mock("@/shared/api/http-clients/RootState", () => ({
  RootState: class {
    rootStateList = async () => ({
      data: { success: true, data: rootStateData.items },
    });
    rootStateCreate = vi.fn();
    rootStateValuePartialUpdate = vi.fn();
    rootStateDelete = vi.fn();
  },
}));

import RootStatePage from "./RootStatePage";

const renderPage = () =>
  render(
    <Providers>
      <RootStatePage />
    </Providers>
  );

describe("RootStatePage", () => {
  beforeEach(() => {
    rootStateData.items = [];
  });

  it("renders the page heading", async () => {
    renderPage();

    expect(
      await screen.findByRole("heading", {
        name: "Управление RootState",
        level: 1,
      })
    ).toBeTruthy();
    expect(
      screen.getByRole("heading", { name: "Создание", level: 5 })
    ).toBeTruthy();
    expect(
      screen.getByRole("heading", { name: "Список RootState", level: 5 })
    ).toBeTruthy();
  });

  it("renders loaded RootState entries", async () => {
    rootStateData.items = [
      {
        name: "feature-toggle",
        value: "true",
        description: "Флаг функции",
        typeDescription: "bool",
      },
    ];

    renderPage();

    expect(await screen.findByText("feature-toggle")).toBeTruthy();
    expect(screen.getByText("Флаг функции")).toBeTruthy();
    expect(
      screen.getByRole("button", { name: "Изменить feature-toggle" })
    ).toBeTruthy();
  });

  it("shows the row count and filters entries by query", async () => {
    rootStateData.items = [
      {
        name: "feature-toggle",
        value: "true",
        description: "Флаг функции",
        typeDescription: "bool",
      },
      {
        name: "media-path",
        value: "/var/lib/mars",
        description: "Каталог медиа",
        typeDescription: "string",
      },
    ];

    renderPage();

    expect(await screen.findByText("Всего 2")).toBeTruthy();

    fireEvent.change(screen.getByLabelText("Поиск по RootState"), {
      target: { value: "медиа" },
    });

    expect(screen.getByText("Найдено 1 из 2")).toBeTruthy();
    expect(screen.queryByText("feature-toggle")).toBeNull();
    expect(screen.getByText("media-path")).toBeTruthy();
  });

  it("explains when the search finds nothing", async () => {
    rootStateData.items = [
      {
        name: "feature-toggle",
        value: "true",
        description: "Флаг функции",
        typeDescription: "bool",
      },
    ];

    renderPage();

    await screen.findByText("feature-toggle");

    fireEvent.change(screen.getByLabelText("Поиск по RootState"), {
      target: { value: "zzz" },
    });

    expect(
      screen.getByText("Ничего не найдено — измените поисковый запрос")
    ).toBeTruthy();
  });
});
