import { fireEvent, render, screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { MemoryRouter, Route, Routes } from "react-router-dom";
import { beforeEach, describe, expect, it, vi } from "vitest";

import { Providers } from "@/tests/renderWithProviders";

const api = vi.hoisted(() => ({
  typesList: vi.fn(),
  ordersList: vi.fn(),
  typesCreate: vi.fn(),
  typesUpdate: vi.fn(),
  typesDelete: vi.fn(),
  ordersCreate: vi.fn(),
  ordersUpdate: vi.fn(),
  ordersDelete: vi.fn(),
}));

vi.mock("@/shared/api", async importOriginal => {
  const actual = await importOriginal<typeof import("@/shared/api")>();

  return {
    ...actual,
    RandomMeme: class {
      randomMemeTypesList = api.typesList;
      randomMemeOrdersList = api.ordersList;
      randomMemeTypesCreate = api.typesCreate;
      randomMemeTypesUpdate = api.typesUpdate;
      randomMemeTypesDelete = api.typesDelete;
      randomMemeOrdersCreate = api.ordersCreate;
      randomMemeOrdersUpdate = api.ordersUpdate;
      randomMemeOrdersDelete = api.ordersDelete;
    },
  };
});

import RandomMemePage from "./RandomMemePage";

const memeTypes = [
  { id: 1, name: "Коты", folderPath: "/memes/cats" },
  { id: 2, name: "Собаки", folderPath: "/memes/dogs" },
];

const memeOrders = [
  {
    id: "o1",
    order: 1,
    filePath: "/memes/cats/first.png",
    memeTypeId: 1,
    type: memeTypes[0],
  },
  {
    id: "o2",
    order: 2,
    filePath: "/memes/dogs/second.png",
    memeTypeId: 2,
    type: memeTypes[1],
  },
];

const renderPage = () =>
  render(
    <Providers>
      <MemoryRouter initialEntries={["/random-meme"]}>
        <RandomMemePage />
      </MemoryRouter>
    </Providers>
  );

const okList = (items: unknown[]) => ({ data: { data: items } });
const okResult = { data: { success: true, message: "OK", data: null } };

describe("RandomMemePage", () => {
  beforeEach(() => {
    vi.clearAllMocks();
    api.typesList.mockResolvedValue(okList(memeTypes));
    api.ordersList.mockResolvedValue(okList(memeOrders));
    api.typesCreate.mockResolvedValue(okResult);
    api.typesUpdate.mockResolvedValue(okResult);
    api.typesDelete.mockResolvedValue(okResult);
    api.ordersCreate.mockResolvedValue(okResult);
    api.ordersUpdate.mockResolvedValue(okResult);
    api.ordersDelete.mockResolvedValue(okResult);
    vi.spyOn(console, "error").mockImplementation(() => {});
  });

  it("загружает типы и заказы и показывает вкладку заказов со счётчиками", async () => {
    renderPage();

    expect(await screen.findByText("first.png")).toBeTruthy();
    expect(screen.getByText("second.png")).toBeTruthy();
    expect(
      screen.getByRole("tab", { name: /Заказы мемов \(2\)/ })
    ).toBeTruthy();
    expect(screen.getByRole("tab", { name: /Типы мемов \(2\)/ })).toBeTruthy();
    expect(api.typesList).toHaveBeenCalled();
    expect(api.ordersList).toHaveBeenCalled();
  });

  it("переключает вкладку на типы мемов", async () => {
    const user = userEvent.setup();
    renderPage();
    await screen.findByText("first.png");

    await user.click(screen.getByRole("tab", { name: /Типы мемов \(2\)/ }));

    expect(await screen.findByText("Коты")).toBeTruthy();
    expect(screen.getByText("Собаки")).toBeTruthy();
    expect(screen.getByRole("button", { name: "Добавить тип" })).toBeTruthy();
  });

  it("создаёт заказ через форму и возвращается к списку", async () => {
    const user = userEvent.setup();
    renderPage();
    await screen.findByText("first.png");

    await user.click(screen.getByRole("button", { name: "Добавить заказ" }));

    expect(
      await screen.findByRole("heading", { name: /Создание заказа мема/ })
    ).toBeTruthy();

    await user.type(
      screen.getByPlaceholderText("Введите путь к файлу мема"),
      "/memes/cats/new.png"
    );
    fireEvent.mouseDown(screen.getByRole("combobox"));
    await user.click(await screen.findByText("Коты (ID: 1)"));

    await user.click(screen.getByRole("button", { name: "Создать" }));

    await waitFor(() => {
      expect(api.ordersCreate).toHaveBeenCalledWith({
        filePath: "/memes/cats/new.png",
        memeTypeId: 1,
        order: 1,
      });
    });
    expect(await screen.findByText("first.png")).toBeTruthy();
  });

  it("отмена в форме заказа возвращает к списку без вызова API", async () => {
    const user = userEvent.setup();
    renderPage();
    await screen.findByText("first.png");

    await user.click(screen.getByRole("button", { name: "Добавить заказ" }));
    await screen.findByRole("heading", { name: /Создание заказа мема/ });

    await user.click(screen.getAllByRole("button", { name: "Отмена" })[1]);

    expect(await screen.findByText("first.png")).toBeTruthy();
    expect(api.ordersCreate).not.toHaveBeenCalled();
  });

  it("удаляет заказ через модалку подтверждения", async () => {
    const user = userEvent.setup();
    renderPage();
    await screen.findByText("first.png");

    await user.click(screen.getAllByRole("button", { name: "Удалить" })[0]);

    expect(await screen.findByText("Подтверждение удаления")).toBeTruthy();
    expect(screen.getByText(/Заказ #1/)).toBeTruthy();

    await user.click(
      screen.getByRole("button", { name: "Удалить заказ мема" })
    );

    await waitFor(() => {
      expect(api.ordersDelete).toHaveBeenCalledWith("o1");
    });
    // Список перезагружается после удаления.
    await waitFor(() => {
      expect(api.ordersList.mock.calls.length).toBeGreaterThan(1);
    });
  });

  it("показывает ошибку, если загрузка списков падает", async () => {
    api.typesList.mockRejectedValue(new Error("сервис типов недоступен"));
    api.ordersList.mockRejectedValue(new Error("сервис заказов недоступен"));

    renderPage();

    expect(await screen.findByText("Ошибка загрузки")).toBeTruthy();
    expect(
      screen.getAllByText(/сервис (типов|заказов) недоступен/).length
    ).toBeGreaterThan(0);
  });

  it("создаёт тип мема через вкладку типов", async () => {
    const user = userEvent.setup();
    renderPage();
    await screen.findByText("first.png");

    await user.click(screen.getByRole("tab", { name: /Типы мемов \(2\)/ }));
    await user.click(
      await screen.findByRole("button", { name: "Добавить тип" })
    );

    expect(
      await screen.findByRole("heading", { name: /Создание заказа мема/ })
    ).toBeTruthy();

    // Страница создания типа рендерит заказную форму (memeType не передан),
    // поэтому заполняем именно её поля; сохранение же уходит в typesCreate.
    await user.type(
      screen.getByPlaceholderText("Введите путь к файлу мема"),
      "/memes/new.png"
    );
    fireEvent.mouseDown(screen.getByRole("combobox"));
    await user.click(await screen.findByText("Собаки (ID: 2)"));
    await user.click(screen.getByRole("button", { name: "Создать" }));

    await waitFor(() => {
      expect(api.typesCreate).toHaveBeenCalledWith({
        filePath: "/memes/new.png",
        memeTypeId: 2,
        order: 1,
      });
    });
  });
});

describe("RandomMemePage (потоки типов, навигация заказов, отказы)", () => {
  beforeEach(() => {
    vi.clearAllMocks();
    api.typesList.mockResolvedValue(okList(memeTypes));
    api.ordersList.mockResolvedValue(okList(memeOrders));
    api.typesCreate.mockResolvedValue(okResult);
    api.typesUpdate.mockResolvedValue(okResult);
    api.typesDelete.mockResolvedValue(okResult);
    api.ordersCreate.mockResolvedValue(okResult);
    api.ordersUpdate.mockResolvedValue(okResult);
    api.ordersDelete.mockResolvedValue(okResult);
    vi.spyOn(console, "error").mockImplementation(() => {});
  });

  const renderRoutedPage = () =>
    render(
      <Providers>
        <MemoryRouter initialEntries={["/random-meme"]}>
          <Routes>
            <Route path="/random-meme" element={<RandomMemePage />} />
            <Route
              path="/random-meme/edit/:id"
              element={<div>Правка заказа</div>}
            />
            <Route path="/random-meme/:id" element={<div>Детали заказа</div>} />
          </Routes>
        </MemoryRouter>
      </Providers>
    );

  const openTypesTab = async (user: ReturnType<typeof userEvent.setup>) => {
    await user.click(screen.getByRole("tab", { name: /Типы мемов \(2\)/ }));
    expect(await screen.findByText("Коты")).toBeTruthy();
  };

  it("открывает детали типа по «Просмотр», уходит назад и открывает удаление из деталей", async () => {
    const user = userEvent.setup();
    renderPage();
    await screen.findByText("first.png");
    await openTypesTab(user);

    await user.click(screen.getAllByRole("button", { name: "Просмотр" })[0]);

    expect(screen.getByRole("heading", { name: "Тип мема" })).toBeTruthy();
    expect(screen.getByText("/memes/cats")).toBeTruthy();

    await user.click(screen.getByRole("button", { name: "Удалить" }));
    expect(await screen.findByText("Подтверждение удаления")).toBeTruthy();
    expect(screen.getByText(/Вместе с типом/)).toBeTruthy();

    await user.click(screen.getByRole("button", { name: "Отмена" }));
    expect(api.typesDelete).not.toHaveBeenCalled();

    await user.click(screen.getByRole("button", { name: "Назад к списку" }));
    expect(await screen.findByText("Коты")).toBeTruthy();
  });

  it("редактирует тип из деталей через typesUpdate", async () => {
    const user = userEvent.setup();
    renderPage();
    await screen.findByText("first.png");
    await openTypesTab(user);

    await user.click(screen.getAllByRole("button", { name: "Просмотр" })[0]);
    await user.click(screen.getByRole("button", { name: "Изменить" }));

    expect(
      await screen.findByRole("heading", { name: /Редактирование типа мема/ })
    ).toBeTruthy();

    const nameInput = screen.getByPlaceholderText("Введите название типа мема");
    await user.clear(nameInput);
    await user.type(nameInput, "Кошки");

    await user.click(
      screen.getByRole("button", { name: "Сохранить изменения" })
    );

    await waitFor(() => {
      expect(api.typesUpdate).toHaveBeenCalledWith(1, {
        name: "Кошки",
        folderPath: "/memes/cats",
      });
    });
    expect(await screen.findByText("Коты")).toBeTruthy();
  });

  it("открывает редактирование типа кнопкой списка и отменяет форму", async () => {
    const user = userEvent.setup();
    renderPage();
    await screen.findByText("first.png");
    await openTypesTab(user);

    await user.click(
      screen.getAllByRole("button", { name: "Редактировать" })[0]
    );

    expect(
      await screen.findByRole("heading", { name: /Редактирование типа мема/ })
    ).toBeTruthy();

    await user.click(screen.getAllByRole("button", { name: "Отмена" })[1]);

    expect(await screen.findByText("Коты")).toBeTruthy();
    expect(api.typesUpdate).not.toHaveBeenCalled();
  });

  it("удаляет тип через модалку подтверждения", async () => {
    const user = userEvent.setup();
    renderPage();
    await screen.findByText("first.png");
    await openTypesTab(user);

    await user.click(screen.getAllByRole("button", { name: "Удалить" })[0]);
    expect(await screen.findByText("Подтверждение удаления")).toBeTruthy();
    expect(screen.getByText(/«Коты»/)).toBeTruthy();

    await user.click(screen.getByRole("button", { name: "Удалить тип мема" }));

    await waitFor(() => {
      expect(api.typesDelete).toHaveBeenCalledWith(1);
    });
    await waitFor(() => {
      expect(api.typesList.mock.calls.length).toBeGreaterThan(1);
    });
  });

  it("отказ удаления типа показывает тост с причиной", async () => {
    const user = userEvent.setup();
    api.typesDelete.mockRejectedValueOnce(new Error("тип занят"));
    renderPage();
    await screen.findByText("first.png");
    await openTypesTab(user);

    await user.click(screen.getAllByRole("button", { name: "Удалить" })[0]);
    await user.click(
      await screen.findByRole("button", { name: "Удалить тип мема" })
    );

    await waitFor(() => {
      expect(api.typesDelete).toHaveBeenCalledWith(1);
    });
    expect((await screen.findAllByText("тип занят")).length).toBeGreaterThan(0);
  });

  it("отказ удаления заказа показывает тост с причиной", async () => {
    const user = userEvent.setup();
    api.ordersDelete.mockRejectedValueOnce(new Error("заказ занят"));
    renderPage();
    await screen.findByText("first.png");

    await user.click(screen.getAllByRole("button", { name: "Удалить" })[0]);
    await user.click(
      await screen.findByRole("button", { name: "Удалить заказ мема" })
    );

    await waitFor(() => {
      expect(api.ordersDelete).toHaveBeenCalledWith("o1");
    });
    expect((await screen.findAllByText("заказ занят")).length).toBeGreaterThan(
      0
    );
  });

  it("отказ создания заказа показывает тост с причиной", async () => {
    const user = userEvent.setup();
    api.ordersCreate.mockRejectedValueOnce(new Error("плохие данные"));
    renderPage();
    await screen.findByText("first.png");

    await user.click(screen.getByRole("button", { name: "Добавить заказ" }));
    await screen.findByRole("heading", { name: /Создание заказа мема/ });
    await user.type(
      screen.getByPlaceholderText("Введите путь к файлу мема"),
      "/memes/cats/new.png"
    );
    fireEvent.mouseDown(screen.getByRole("combobox"));
    await user.click(await screen.findByText("Коты (ID: 1)"));
    await user.click(screen.getByRole("button", { name: "Создать" }));

    await waitFor(() => {
      expect(api.ordersCreate).toHaveBeenCalled();
    });
    expect(
      (await screen.findAllByText("плохие данные")).length
    ).toBeGreaterThan(0);
  });

  it("«Просмотр» заказа уводит на маршрут деталей", async () => {
    const user = userEvent.setup();
    renderRoutedPage();
    await screen.findByText("first.png");

    await user.click(screen.getAllByRole("button", { name: "Просмотр" })[0]);

    expect(await screen.findByText("Детали заказа")).toBeTruthy();
  });

  it("«Редактировать» заказа уводит на маршрут правки", async () => {
    const user = userEvent.setup();
    renderRoutedPage();
    await screen.findByText("first.png");

    await user.click(
      screen.getAllByRole("button", { name: "Редактировать" })[0]
    );

    expect(await screen.findByText("Правка заказа")).toBeTruthy();
  });
});
