/* eslint-disable unicorn/filename-case -- имя файла повторяет PascalCase-компонент */
import { render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it } from "vitest";

import { Providers } from "@/tests/renderWithProviders";

import AutoMessageBillboardPage from "./AutoMessageBillboardPage";

/**
 * Страница — витрина билборда автосообщений. Демо-сообщения идут не по сети,
 * а через очередь оверлея, поэтому мокать нечего: проверяется, что страница
 * показывает описание, принимает сообщение и передаёт его билборду.
 */
const renderPage = () =>
  render(
    <Providers>
      <AutoMessageBillboardPage />
    </Providers>
  );

describe("AutoMessageBillboardPage", () => {
  it("рендерит заголовок, описание работы и контролы", () => {
    renderPage();

    expect(
      screen.getByRole("heading", {
        name: "AutoMessageBillboard",
        level: 1,
      })
    ).toBeTruthy();
    expect(
      screen.getByText("Демонстрация билборда автоматических сообщений.")
    ).toBeTruthy();
    expect(
      screen.getByRole("heading", { name: "Как это работает", level: 2 })
    ).toBeTruthy();
    expect(
      screen.getByText(
        'Компонент подписывается на SignalR событие "AutoMessage"'
      )
    ).toBeTruthy();
    expect(
      screen.getByRole("button", { name: "Отправить серию сообщений" })
    ).toBeTruthy();
    expect(
      screen.getByRole("button", { name: "Отправить сообщения с эмодзи" })
    ).toBeTruthy();
  });

  it("показывает билборд с первым сообщением демо-очереди", async () => {
    renderPage();

    // Список в тестовом блоке нумерует сообщения, поэтому точный текст без
    // номера принадлежит именно плашке билборда.
    expect(await screen.findByText("Привет всем! Как дела?")).toBeTruthy();
    expect(screen.getByTestId("obs-auto-message")).toBeTruthy();
  });

  it("требует непустое тестовое сообщение", async () => {
    const user = userEvent.setup();
    renderPage();

    await user.click(screen.getByRole("button", { name: "Отправить" }));

    expect(
      await screen.findByText(
        "Введите тестовое сообщение, прежде чем отправлять"
      )
    ).toBeTruthy();
  });

  it("отправляет тестовое сообщение и очищает поле", async () => {
    const user = userEvent.setup();
    renderPage();

    const input = screen.getByLabelText("Тестовое сообщение");
    await user.type(input, "Привет из теста");
    await user.click(screen.getByRole("button", { name: "Отправить" }));

    expect(
      await screen.findByText("Сообщение отправлено на билборд")
    ).toBeTruthy();
    expect(input).toHaveValue("");
  });

  it("сообщает о запуске серии сообщений", async () => {
    const user = userEvent.setup();
    renderPage();

    await user.click(
      screen.getByRole("button", { name: "Отправить серию сообщений" })
    );

    expect(
      await screen.findByText("Запущена серия из 8 сообщений")
    ).toBeTruthy();
  });
});
