/* eslint-disable unicorn/filename-case, unicorn/no-null -- имя файла повторяет компонент; payload без тела передаётся как null */
import { fireEvent, render, screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { beforeEach, describe, expect, it, vi } from "vitest";

import { Providers } from "@/tests/renderWithProviders";

/**
 * `OverlayTest` — сгенерированный клиент. Страница отправляет события через
 * Gateway, поэтому в тесте мокается только сетевой вызов, а шаблоны остаются
 * настоящими: их состав — часть проверяемого поведения.
 */
const send = vi.hoisted(() => vi.fn());

vi.mock("@/shared/api/http-clients/OverlayTest", () => ({
  OverlayTest: class {
    overlayTestEventCreate = send;
  },
}));

import OverlayTestPanel from "./OverlayTestPanel";

const renderPage = () =>
  render(
    <Providers>
      <OverlayTestPanel />
    </Providers>
  );

describe("OverlayTestPanel", () => {
  beforeEach(() => {
    send.mockReset();
    send.mockResolvedValue({ data: { success: true } });
  });

  it("рендерит заголовок, предупреждение и карточки шаблонов", () => {
    renderPage();

    expect(
      screen.getByRole("heading", {
        name: "Пульт тестирования оверлеев",
        level: 1,
      })
    ).toBeTruthy();
    expect(
      screen.getByText(/Требуется OverlayDevTools:Enabled=true/)
    ).toBeTruthy();
    expect(screen.getByText("Титры (пустое событие).")).toBeTruthy();
    expect(
      screen.getByText("Michael Jackson алерт (пустое событие).")
    ).toBeTruthy();
    expect(screen.getByText(/Покрытие оверлеев/)).toBeTruthy();
  });

  it("отправляет событие без payload, не показывая редактор JSON", async () => {
    const user = userEvent.setup();
    renderPage();

    expect(
      screen.queryByLabelText("JSON payload события MichaelJackson")
    ).toBeNull();

    await user.click(
      screen.getByRole("button", {
        name: "Отправить событие MichaelJackson",
      })
    );

    await waitFor(() => {
      expect(send).toHaveBeenCalledWith({
        eventName: "MichaelJackson",
        payloadJson: null,
      });
    });
    expect(await screen.findByText("Отправлено")).toBeTruthy();
  });

  it("отправляет отредактированный JSON payload", async () => {
    const user = userEvent.setup();
    renderPage();

    const editor = screen.getAllByLabelText(/JSON payload события /)[0]!;
    const event = editor
      .getAttribute("aria-label")!
      .replace("JSON payload события ", "");

    await user.clear(editor);
    fireEvent.change(editor, {
      target: { value: '{"guid":"1","text":"привет"}' },
    });

    await user.click(
      screen.getByRole("button", { name: `Отправить событие ${event}` })
    );

    await waitFor(() => {
      expect(send).toHaveBeenCalledWith({
        eventName: event,
        payloadJson: '{"guid":"1","text":"привет"}',
      });
    });
  });

  it("не отправляет событие с невалидным JSON и показывает ошибку", async () => {
    const user = userEvent.setup();
    renderPage();

    const editor = screen.getAllByLabelText(/JSON payload события /)[0]!;
    const event = editor
      .getAttribute("aria-label")!
      .replace("JSON payload события ", "");

    await user.clear(editor);
    fireEvent.change(editor, { target: { value: "{не json" } });

    await user.click(
      screen.getByRole("button", { name: `Отправить событие ${event}` })
    );

    expect(send).not.toHaveBeenCalled();
    // Ошибка разбора остаётся на карточке: до вызова Gateway дело не дошло,
    // поэтому общего Alert страницы нет.
    expect(
      await screen.findAllByText(
        /Expected property name|Unexpected token|is not valid JSON/
      )
    ).toHaveLength(1);
  });

  it("показывает ошибку Gateway на карточке и вверху страницы", async () => {
    send.mockRejectedValue(new Error("OverlayDevTools выключен"));
    const user = userEvent.setup();
    renderPage();

    await user.click(
      screen.getByRole("button", {
        name: "Отправить событие MichaelJackson",
      })
    );

    // Текст ошибки есть и в карточке шаблона, и в общем Alert: карточка
    // сообщает о своём событии, общий — о последнем отказе.
    expect(await screen.findAllByText("OverlayDevTools выключен")).toHaveLength(
      2
    );
  });
});
