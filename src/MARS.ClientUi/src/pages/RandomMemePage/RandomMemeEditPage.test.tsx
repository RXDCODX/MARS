import { render, screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { MemoryRouter, Route, Routes } from "react-router-dom";
import { beforeEach, describe, expect, it, vi } from "vitest";

import { Providers } from "@/tests/renderWithProviders";

const api = vi.hoisted(() => ({
  detail: vi.fn(),
  typesList: vi.fn(),
  update: vi.fn(),
}));

const toast = vi.hoisted(() => ({
  showToast: vi.fn(),
}));

vi.mock("@/shared/api", async importOriginal => {
  const actual = await importOriginal<typeof import("@/shared/api")>();

  return {
    ...actual,
    RandomMeme: class {
      randomMemeOrdersDetail = api.detail;
      randomMemeTypesList = api.typesList;
      randomMemeOrdersUpdate = api.update;
    },
  };
});

vi.mock("@/shared/utils/ToastModal", () => ({
  useToastModal: () => ({ showToast: toast.showToast }),
}));

vi.mock("./components", () => ({
  RandomMemeForm: (properties: {
    memeOrder: { id: string; filePath: string };
    memeTypes: unknown[];
    isSubmitting: boolean;
    mode: string;
    onSubmit: (data: Record<string, unknown>) => Promise<void>;
    onCancel: () => void;
  }) => (
    <div data-testid="mock-form">
      <span>{`${properties.mode}:${properties.memeOrder.id}:${properties.memeTypes.length}:${String(properties.isSubmitting)}`}</span>
      <button
        type="button"
        onClick={() =>
          void properties.onSubmit({
            filePath: "/random_meme/cats/edited.png",
            memeTypeId: 3,
            order: 9,
          })
        }
      >
        Сохранить
      </button>
      <button type="button" onClick={properties.onCancel}>
        Отмена формы
      </button>
    </div>
  ),
}));

import RandomMemeEditPage from "./RandomMemeEditPage";

const order = {
  id: "order-1",
  order: 5,
  filePath: "/random_meme/cats/cat.png",
  memeTypeId: 3,
  type: { id: 3, name: "Коты", folderPath: "/random_meme/cats" },
};

const memeTypes = [
  { id: 3, name: "Коты", folderPath: "/random_meme/cats" },
  { id: 4, name: "Собаки", folderPath: "/random_meme/dogs" },
];

function renderPage(path = "/random-meme/order-1/edit") {
  return render(
    <Providers>
      <MemoryRouter initialEntries={[path]}>
        <Routes>
          <Route
            path="/random-meme/:id/edit"
            element={<RandomMemeEditPage />}
          />
          <Route path="/random-meme/edit" element={<RandomMemeEditPage />} />
          <Route path="/random-meme/:id" element={<div>Страница заказа</div>} />
          <Route path="/random-meme" element={<div>Список мемов</div>} />
        </Routes>
      </MemoryRouter>
    </Providers>
  );
}

beforeEach(() => {
  api.detail.mockReset();
  api.typesList.mockReset();
  api.update.mockReset();
  toast.showToast.mockReset();
  api.detail.mockResolvedValue({ data: { data: order } });
  api.typesList.mockResolvedValue({ data: { data: memeTypes } });
  api.update.mockResolvedValue({
    data: { success: true, message: "Сохранено", data: null },
  });
  vi.spyOn(console, "error").mockImplementation(() => {});
});

describe("RandomMemeEditPage", () => {
  it("shows the loading block while the order is being fetched", async () => {
    let resolveDetail!: (value: unknown) => void;
    api.detail.mockReturnValue(
      new Promise(resolve => {
        resolveDetail = resolve;
      })
    );

    renderPage();

    expect(
      await screen.findByText("Загрузка данных для редактирования...")
    ).toBeTruthy();

    resolveDetail({ data: { data: order } });
    expect(await screen.findByTestId("mock-form")).toBeTruthy();
  });

  it("loads the order and types and renders the edit form", async () => {
    renderPage();

    const form = await screen.findByTestId("mock-form");
    expect(form.textContent).toContain("edit:order-1:2:false");
    expect(api.detail).toHaveBeenCalledWith("order-1");
    expect(api.typesList).toHaveBeenCalled();
  });

  it("saves through the API, toasts the result and navigates to the order", async () => {
    const user = userEvent.setup();
    renderPage();
    await screen.findByTestId("mock-form");

    await user.click(screen.getByRole("button", { name: "Сохранить" }));

    await waitFor(() => {
      expect(api.update).toHaveBeenCalledWith("order-1", {
        filePath: "/random_meme/cats/edited.png",
        memeTypeId: 3,
        order: 9,
      });
    });
    expect(toast.showToast).toHaveBeenCalledWith({
      success: true,
      message: "Сохранено",
      data: null,
    });
    expect(await screen.findByText("Страница заказа")).toBeTruthy();
  });

  it("toasts an error and stays on the page when saving fails", async () => {
    const user = userEvent.setup();
    api.update.mockRejectedValue(new Error("server down"));

    renderPage();
    await screen.findByTestId("mock-form");

    await user.click(screen.getByRole("button", { name: "Сохранить" }));

    await waitFor(() => {
      expect(toast.showToast).toHaveBeenCalledWith({
        success: false,
        message: "Ошибка сохранения данных",
      });
    });
    expect(screen.getByTestId("mock-form")).toBeTruthy();
  });

  it("cancel from the form navigates back to the order page", async () => {
    const user = userEvent.setup();
    renderPage();
    await screen.findByTestId("mock-form");

    await user.click(screen.getByRole("button", { name: "Отмена формы" }));

    expect(await screen.findByText("Страница заказа")).toBeTruthy();
    expect(api.update).not.toHaveBeenCalled();
  });

  it("shows the load error with back-to-list and retry actions", async () => {
    const user = userEvent.setup();
    api.detail.mockResolvedValueOnce({ data: { data: null } });

    renderPage();

    expect(await screen.findByText("Ошибка загрузки")).toBeTruthy();
    expect(
      screen.getAllByText("Мем с указанным ID не найден").length
    ).toBeGreaterThan(0);
    expect(toast.showToast).toHaveBeenCalledWith({
      success: false,
      message: "Мем с указанным ID не найден",
    });

    // Retry now succeeds (default mock) and the form appears.
    await user.click(screen.getByRole("button", { name: /Попробовать снова/ }));
    expect(await screen.findByTestId("mock-form")).toBeTruthy();
    expect(api.detail.mock.calls.length).toBeGreaterThan(1);
  });

  it("back from the error screen goes to the list when no order was loaded", async () => {
    const user = userEvent.setup();
    api.detail.mockResolvedValue({ data: { data: null } });

    renderPage();
    await screen.findByText("Ошибка загрузки");

    await user.click(screen.getByRole("button", { name: /Вернуться/ }));

    expect(await screen.findByText("Список мемов")).toBeTruthy();
  });

  it("errors when no id is present in the route", async () => {
    renderPage("/random-meme/edit");

    expect(await screen.findByText("Ошибка загрузки")).toBeTruthy();
    expect(screen.getAllByText("ID мема не указан").length).toBeGreaterThan(0);
    expect(api.detail).not.toHaveBeenCalled();
  });
});
