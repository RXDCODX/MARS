/* eslint-disable unicorn/no-null -- отсутствующий мем приходит как null */
import { fireEvent, render, screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { MemoryRouter, Route, Routes } from "react-router-dom";
import { beforeEach, describe, expect, it, vi } from "vitest";

import { Providers } from "@/tests/renderWithProviders";

/**
 * `RandomMeme` — сгенерированный клиент из `@/shared/api`; страница создаёт его
 * сама, поэтому мокается класс, а не экземпляр.
 */
const api = vi.hoisted(() => ({
  detail: vi.fn(),
  remove: vi.fn(),
  file: vi.fn(),
}));

vi.mock("@/shared/api", async importOriginal => {
  const actual = await importOriginal<typeof import("@/shared/api")>();

  return {
    ...actual,
    RandomMeme: class {
      randomMemeOrdersDetail = api.detail;
      randomMemeOrdersDelete = api.remove;
      randomMemeFileDetail = api.file;
    },
  };
});

import RandomMemeDetailsPage from "./RandomMemeDetailsPage";

const order = {
  id: "12345678-90ab-cdef-1234-567890abcdef",
  order: 5,
  filePath: "/random_meme/cats/cat.png",
  memeTypeId: 1,
  type: {
    id: 1,
    name: "Коты",
    folderPath: "/random_meme/cats",
    description: "Котики",
  },
};

const renderPage = (
  path = "/random-meme/12345678-90ab-cdef-1234-567890abcdef"
) =>
  render(
    <Providers>
      <MemoryRouter initialEntries={[path]}>
        <Routes>
          <Route path="/random-meme/:id" element={<RandomMemeDetailsPage />} />
          <Route path="/random-meme" element={<RandomMemeDetailsPage />} />
        </Routes>
      </MemoryRouter>
    </Providers>
  );

describe("RandomMemeDetailsPage", () => {
  beforeEach(() => {
    api.detail.mockReset();
    api.detail.mockResolvedValue({ data: { data: order } });
    api.remove.mockReset();
    api.remove.mockResolvedValue({
      data: { success: true, message: "Удалено" },
    });
    api.file.mockReset();
  });

  it("показывает загрузку и затем заказ мема", async () => {
    renderPage();

    expect(screen.getByText("Загрузка деталей мема...")).toBeTruthy();

    expect(
      await screen.findByRole("heading", { name: "Заказ мема", level: 1 })
    ).toBeTruthy();
    expect(screen.getAllByText("#5")).toHaveLength(2);
    expect(screen.getByText("/random_meme/cats/cat.png")).toBeTruthy();
    expect(screen.getByText("PNG")).toBeTruthy();
    expect(screen.getByText("Коты · #1")).toBeTruthy();
    expect(screen.getByText("/random_meme/cats")).toBeTruthy();
    expect(api.detail).toHaveBeenCalledWith(order.id);
  });

  it("показывает изображение и скрывает его по кнопке", async () => {
    const user = userEvent.setup();
    renderPage();

    const image = await screen.findByAltText("Мем #5");
    expect(image).toHaveAttribute("src", `/api/RandomMeme/file/${order.id}`);
    expect(api.file).not.toHaveBeenCalled();

    await user.click(screen.getByRole("button", { name: "Скрыть" }));

    expect(screen.queryByAltText("Мем #5")).toBeNull();
    expect(screen.getByText("Медиа файл скрыт")).toBeTruthy();

    await user.click(
      screen.getByRole("button", { name: "Показать медиа файл" })
    );
    expect(await screen.findByAltText("Мем #5")).toBeTruthy();
  });

  it("показывает ошибку, если медиа не загрузилось", async () => {
    renderPage();

    const image = await screen.findByAltText("Мем #5");
    fireEvent.error(image);

    expect(await screen.findByText("Ошибка загрузки медиа файла")).toBeTruthy();
    expect(screen.getByText("Не удалось загрузить изображение")).toBeTruthy();
  });

  it("удаляет заказ и возвращается к списку", async () => {
    const user = userEvent.setup();
    renderPage();
    await screen.findByRole("heading", { name: "Заказ мема", level: 1 });

    await user.click(screen.getByRole("button", { name: "Удалить" }));

    await waitFor(() => {
      expect(api.remove).toHaveBeenCalledWith(order.id);
    });
  });

  it("показывает ошибку, если мем не найден", async () => {
    api.detail.mockResolvedValue({ data: { data: null } });

    renderPage();

    expect(await screen.findByText("Ошибка загрузки")).toBeTruthy();
    expect(
      screen.getAllByText("Мем с указанным ID не найден").length
    ).toBeGreaterThan(0);
    expect(
      screen.getByRole("button", { name: /Вернуться к списку/ })
    ).toBeTruthy();
  });

  it("показывает ошибку, если id не передан", async () => {
    renderPage("/random-meme");

    expect(await screen.findByText("Ошибка загрузки")).toBeTruthy();
    expect(screen.getAllByText("ID мема не указан").length).toBeGreaterThan(0);
  });
});
