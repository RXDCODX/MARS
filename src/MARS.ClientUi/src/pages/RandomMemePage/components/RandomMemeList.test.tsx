import { fireEvent, render, screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { MemoryRouter } from "react-router-dom";
import { beforeEach, describe, expect, it, vi } from "vitest";

import { Providers } from "@/tests/renderWithProviders";

import RandomMemeList from "./RandomMemeList";

const memeTypes = [
  { id: 1, name: "Коты", folderPath: "/memes/cats" },
  { id: 2, name: "Собаки", folderPath: "/memes/dogs" },
];

const memeOrders = [
  {
    id: "o3",
    order: 3,
    filePath: "/memes/cats/third.png",
    memeTypeId: 1,
    type: memeTypes[0],
  },
  {
    id: "o1",
    order: 1,
    filePath: "C:\\memes\\dogs\\first.png",
    memeTypeId: 2,
    type: memeTypes[1],
  },
  {
    id: "o2",
    order: 2,
    filePath: "/memes/orphan.png",
    memeTypeId: 0,
    type: null,
  },
] as never[];

function setup(
  entry = "/",
  overrides: Partial<React.ComponentProps<typeof RandomMemeList>> = {}
) {
  const props = {
    memeOrders,
    memeTypes: memeTypes as never,
    isLoading: false,
    error: "",
    onRefresh: vi.fn(),
    onViewDetails: vi.fn(),
    onEdit: vi.fn(),
    onDelete: vi.fn(),
    onCreate: vi.fn(),
    showToast: vi.fn(),
    ...overrides,
  };
  render(
    <Providers>
      <MemoryRouter initialEntries={[entry]}>
        <RandomMemeList {...props} />
      </MemoryRouter>
    </Providers>
  );
  return props;
}

describe("RandomMemeList", () => {
  beforeEach(() => {
    vi.clearAllMocks();
  });

  it("показывает загрузку при пустом списке", () => {
    setup("/", { memeOrders: [] as never, isLoading: true });

    expect(screen.getByText("Загрузка очереди...")).toBeTruthy();
  });

  it("рендерит заказы, отсортированные по order, с именем файла и типом", () => {
    setup();

    expect(
      screen.getByRole("heading", { name: /Очередь заказов/ })
    ).toBeTruthy();
    const titles = screen
      .getAllByText(/· #\d/)
      .map(element => element.textContent);
    expect(titles).toEqual(["Собаки · #1", "Без типа · #2", "Коты · #3"]);
    expect(screen.getByText("first.png")).toBeTruthy();
    expect(screen.getByText("orphan.png")).toBeTruthy();
  });

  it("клик по карточке открывает детали, кнопки действий не всплывают", async () => {
    const user = userEvent.setup();
    const props = setup();

    await user.click(screen.getByText("first.png"));
    expect(props.onViewDetails).toHaveBeenCalledTimes(1);
    expect(props.onViewDetails).toHaveBeenCalledWith(
      expect.objectContaining({ id: "o1" })
    );

    vi.clearAllMocks();
    await user.click(
      screen.getAllByRole("button", { name: "Редактировать" })[0]
    );
    expect(props.onEdit).toHaveBeenCalledWith(
      expect.objectContaining({ id: "o1" })
    );
    expect(props.onViewDetails).not.toHaveBeenCalled();

    await user.click(screen.getAllByRole("button", { name: "Удалить" })[1]);
    expect(props.onDelete).toHaveBeenCalledWith(
      expect.objectContaining({ id: "o2" })
    );
    expect(props.onViewDetails).not.toHaveBeenCalled();
  });

  it("кнопки Обновить и Добавить заказ вызывают колбэки", async () => {
    const user = userEvent.setup();
    const props = setup();

    await user.click(screen.getByRole("button", { name: "Обновить" }));
    await user.click(screen.getByRole("button", { name: "Добавить заказ" }));

    expect(props.onRefresh).toHaveBeenCalledTimes(1);
    expect(props.onCreate).toHaveBeenCalledTimes(1);
  });

  it("показывает пустую очередь и ошибку загрузки", () => {
    setup("/", {
      memeOrders: [] as never,
      error: "сеть недоступна",
    });

    expect(screen.getByText("Очередь пуста")).toBeTruthy();
    expect(screen.getByText("Нет элементов в очереди")).toBeTruthy();
    expect(screen.getByText("Ошибка загрузки")).toBeTruthy();
    expect(screen.getByText("сеть недоступна")).toBeTruthy();
  });

  it("фильтрует по типу из URL (?type=no-type) и помечает активные фильтры", () => {
    setup("/?type=no-type");

    expect(screen.getByText("orphan.png")).toBeTruthy();
    expect(screen.queryByText("first.png")).toBeNull();
    expect(screen.getByText(/Фильтры активны/)).toBeTruthy();
    expect(screen.getAllByText(/Без типа/).length).toBeGreaterThan(0);
  });

  it("фильтрует по поисковому запросу из URL", () => {
    setup("/?search=dogs");

    expect(screen.getByText("first.png")).toBeTruthy();
    expect(screen.queryByText("third.png")).toBeNull();
  });

  it("поиск по вводу фильтрует после дебаунса", async () => {
    setup();
    const input = screen.getByLabelText("Поиск по заказам");

    fireEvent.change(input, { target: { value: "third" } });

    await waitFor(
      () => {
        expect(screen.queryByText("first.png")).toBeNull();
      },
      { timeout: 2000 }
    );
    expect(screen.getByText("third.png")).toBeTruthy();
  });

  it("сбрасывает фильтры и показывает «Ничего не найдено» при пустом результате", async () => {
    const user = userEvent.setup();
    setup("/?type=999");

    expect(screen.getByText("Ничего не найдено")).toBeTruthy();

    await user.click(screen.getByRole("button", { name: "Сбросить фильтры" }));

    await waitFor(() => {
      expect(screen.getByText("first.png")).toBeTruthy();
    });
  });

  it("копирует ссылку с фильтрами в буфер обмена", async () => {
    // jsdom даёт собственный clipboard с разрешающимся writeText, а установка
    // своей заглушки на navigator в этой среде игнорируется, поэтому проверяем
    // успешную ветку по тосту.
    const user = userEvent.setup();
    const props = setup("/?type=no-type");

    await user.click(
      screen.getByRole("button", { name: "Копировать ссылку с фильтрами" })
    );

    await waitFor(() => {
      expect(props.showToast).toHaveBeenCalledWith({
        success: true,
        message: "Ссылка с примененными фильтрами скопирована в буфер обмена",
      });
    });
  });
});
