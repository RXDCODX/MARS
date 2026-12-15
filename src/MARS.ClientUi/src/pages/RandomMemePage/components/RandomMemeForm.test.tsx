import { fireEvent, render, screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { beforeEach, describe, expect, it, vi } from "vitest";

import { Providers } from "@/tests/renderWithProviders";

import RandomMemeForm from "./RandomMemeForm";

// Компонент выбирает форму типа по наличию memeType, поэтому для создания
// передаём пустой объект, а не null.
const emptyType = { id: 0, name: "", folderPath: "" } as never;

const types = [
  { id: 1, name: "Коты", folderPath: "/memes/cats" },
  { id: 2, name: "Собаки", folderPath: "/memes/dogs" },
];

describe("RandomMemeForm (тип мема)", () => {
  const onSubmit = vi.fn(async () => {});
  const onCancel = vi.fn();

  beforeEach(() => {
    vi.clearAllMocks();
    onSubmit.mockResolvedValue(undefined);
  });

  it("создаёт тип: заполняет поля и вызывает onSubmit с данными", async () => {
    const user = userEvent.setup();
    render(
      <Providers>
        <RandomMemeForm
          isSubmitting={false}
          mode="create"
          memeType={emptyType}
          memeTypes={types}
          onSubmit={onSubmit}
          onCancel={onCancel}
        />
      </Providers>
    );

    expect(
      screen.getByRole("heading", { name: /Создание типа мема/ })
    ).toBeTruthy();

    await user.type(
      screen.getByPlaceholderText("Введите название типа мема"),
      "Мемы"
    );
    await user.type(
      screen.getByPlaceholderText("Введите путь к папке с мемами"),
      "/memes/new"
    );
    await user.click(screen.getByRole("button", { name: "Создать" }));

    await waitFor(() => {
      expect(onSubmit).toHaveBeenCalledWith({
        name: "Мемы",
        folderPath: "/memes/new",
      });
    });
  });

  it("показывает ошибки валидации пустой формы и не вызывает onSubmit", async () => {
    const user = userEvent.setup();
    render(
      <Providers>
        <RandomMemeForm
          isSubmitting={false}
          mode="create"
          memeType={emptyType}
          memeTypes={types}
          onSubmit={onSubmit}
          onCancel={onCancel}
        />
      </Providers>
    );

    await user.click(screen.getByRole("button", { name: "Создать" }));

    expect(await screen.findByText("Название типа обязательно")).toBeTruthy();
    expect(screen.getByText("Путь к папке обязателен")).toBeTruthy();
    expect(onSubmit).not.toHaveBeenCalled();
  });

  it("в режиме редактирования показывает текущие значения и заголовок", async () => {
    const user = userEvent.setup();
    render(
      <Providers>
        <RandomMemeForm
          isSubmitting={false}
          mode="edit"
          memeType={types[0]}
          memeTypes={types}
          onSubmit={onSubmit}
          onCancel={onCancel}
        />
      </Providers>
    );

    expect(
      screen.getByRole("heading", { name: /Редактирование типа мема/ })
    ).toBeTruthy();
    expect(
      screen.getByPlaceholderText("Введите название типа мема")
    ).toHaveValue("Коты");
    expect(
      screen.getByPlaceholderText("Введите путь к папке с мемами")
    ).toHaveValue("/memes/cats");

    await user.click(
      screen.getByRole("button", { name: "Сохранить изменения" })
    );
    await waitFor(() => {
      expect(onSubmit).toHaveBeenCalledWith({
        name: "Коты",
        folderPath: "/memes/cats",
      });
    });
  });

  it("показывает ошибку сохранения, если onSubmit бросает", async () => {
    const user = userEvent.setup();
    onSubmit.mockRejectedValueOnce(new Error("сервис недоступен"));
    render(
      <Providers>
        <RandomMemeForm
          isSubmitting={false}
          mode="create"
          memeType={emptyType}
          memeTypes={types}
          onSubmit={onSubmit}
          onCancel={onCancel}
        />
      </Providers>
    );

    await user.type(
      screen.getByPlaceholderText("Введите название типа мема"),
      "Мемы"
    );
    await user.type(
      screen.getByPlaceholderText("Введите путь к папке с мемами"),
      "/memes/new"
    );
    await user.click(screen.getByRole("button", { name: "Создать" }));

    expect(await screen.findByText("сервис недоступен")).toBeTruthy();
    expect(screen.getByText("Ошибка сохранения")).toBeTruthy();
  });

  it("кнопка Отмена вызывает onCancel, при isSubmitting блокирует отправку", async () => {
    const user = userEvent.setup();
    const { rerender } = render(
      <Providers>
        <RandomMemeForm
          isSubmitting={false}
          mode="create"
          memeType={emptyType}
          memeTypes={types}
          onSubmit={onSubmit}
          onCancel={onCancel}
        />
      </Providers>
    );

    await user.click(screen.getAllByRole("button", { name: "Отмена" })[1]);
    expect(onCancel).toHaveBeenCalledTimes(1);

    rerender(
      <Providers>
        <RandomMemeForm
          isSubmitting
          mode="create"
          memeType={emptyType}
          memeTypes={types}
          onSubmit={onSubmit}
          onCancel={onCancel}
        />
      </Providers>
    );

    expect(screen.getByText("Сохранение...")).toBeTruthy();
    expect(screen.getByRole("button", { name: /Сохранение/ })).toBeDisabled();
  });
});

describe("RandomMemeForm (заказ мема)", () => {
  const onSubmit = vi.fn(async () => {});
  const onCancel = vi.fn();

  beforeEach(() => {
    vi.clearAllMocks();
    onSubmit.mockResolvedValue(undefined);
  });

  it("показывает ошибки валидации пустого заказа", async () => {
    const user = userEvent.setup();
    render(
      <Providers>
        <RandomMemeForm
          isSubmitting={false}
          mode="create"
          memeTypes={types}
          onSubmit={onSubmit}
          onCancel={onCancel}
        />
      </Providers>
    );

    expect(
      screen.getByRole("heading", { name: /Создание заказа мема/ })
    ).toBeTruthy();

    await user.click(screen.getByRole("button", { name: "Создать" }));

    expect(await screen.findByText("Путь к файлу обязателен")).toBeTruthy();
    expect(screen.getByText("Необходимо выбрать тип мема")).toBeTruthy();
    expect(onSubmit).not.toHaveBeenCalled();
  });

  it("создаёт заказ при заполненном пути и выбранном типе", async () => {
    const user = userEvent.setup();
    render(
      <Providers>
        <RandomMemeForm
          isSubmitting={false}
          mode="create"
          memeTypes={types}
          onSubmit={onSubmit}
          onCancel={onCancel}
        />
      </Providers>
    );

    await user.type(
      screen.getByPlaceholderText("Введите путь к файлу мема"),
      "/memes/cats/a.png"
    );

    // antd Select: открыть дропдаун и выбрать опцию.
    fireEvent.mouseDown(screen.getByRole("combobox"));
    const option = await screen.findByText("Коты (ID: 1)");
    await user.click(option);

    await user.click(screen.getByRole("button", { name: "Создать" }));

    await waitFor(() => {
      expect(onSubmit).toHaveBeenCalledWith({
        filePath: "/memes/cats/a.png",
        memeTypeId: 1,
        order: 1,
      });
    });
  });
});
