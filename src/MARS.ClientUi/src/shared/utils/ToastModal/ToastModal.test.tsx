import {
  act,
  cleanup,
  fireEvent,
  render,
  screen,
} from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";

import {
  createErrorResult,
  createSuccessResult,
} from "@/shared/types/OperationResult";

import ToastModal, { ToastModalProvider } from "./ToastModal";
import { useToastModal } from "./ToastModal.hooks";
import { ToastModalData } from "./ToastModal.types";

// Кнопки дёргают showToast из контекста: конверты, пустые сообщения
// (фолбэк-тексты) и устаревшая форма (строка, вид). Тексты с префиксом
// теста: react-hot-toast держит глобальный стор, и тосты прошлых тестов
// переигрываются в новом Toaster.
function Harness({ tag }: { tag: string }) {
  const { showToast } = useToastModal();
  return (
    <div>
      <button
        type="button"
        onClick={() =>
          showToast(createSuccessResult(`${tag} успешно`, { id: 7 }))
        }
      >
        success
      </button>
      <button
        type="button"
        onClick={() =>
          showToast(createErrorResult(`${tag} провал`, { code: 42 }))
        }
      >
        error
      </button>
      <button
        type="button"
        onClick={() => showToast(createSuccessResult(null))}
      >
        success-empty
      </button>
      <button type="button" onClick={() => showToast(createErrorResult(null))}>
        error-empty
      </button>
      <button
        type="button"
        onClick={() => showToast(`${tag} легаси ок`, "success")}
      >
        legacy-ok
      </button>
      <button
        type="button"
        onClick={() => showToast(`${tag} легаси провал`, "error")}
      >
        legacy-err
      </button>
      <button type="button" onClick={() => showToast(`${tag} легаси без вида`)}>
        legacy-default
      </button>
    </div>
  );
}

const renderHarness = (tag: string) =>
  render(
    <ToastModalProvider>
      <Harness tag={tag} />
    </ToastModalProvider>
  );

afterEach(() => {
  cleanup();
  vi.useRealTimers();
});

describe("ToastModal (прямой рендер)", () => {
  it("показывает сообщение, данные и метаданные успеха; футер закрывает", () => {
    const onClose = vi.fn();
    const result = createSuccessResult("Готово", { a: 1 });
    const data: ToastModalData = {
      type: "success",
      message: "Готово",
      data: { a: 1 },
      timestamp: new Date("2026-01-02T03:04:05"),
      operationResult: result,
    };
    render(<ToastModal data={data} show onClose={onClose} />);
    expect(screen.getByText("Успех")).toBeTruthy();
    expect(screen.getByText("Готово")).toBeTruthy();
    expect(screen.getByText("Данные:")).toBeTruthy();
    expect(screen.getByText(/"a": 1/)).toBeTruthy();
    expect(screen.getByText("Статус:")).toBeTruthy();
    expect(screen.getByText("Успешно")).toBeTruthy();
    expect(screen.getByText("Время:")).toBeTruthy();

    fireEvent.click(screen.getByRole("button", { name: "Закрыть" }));
    expect(onClose).toHaveBeenCalledTimes(1);
  });

  it("ошибка без данных: заголовок «Ошибка», секция данных не рендерится", () => {
    const onClose = vi.fn();
    const data: ToastModalData = {
      type: "error",
      message: "Всё сломалось",
      data: undefined,
      timestamp: new Date(),
      operationResult: createErrorResult("Всё сломалось"),
    };
    render(<ToastModal data={data} show onClose={onClose} />);
    expect(screen.getAllByText("Ошибка").length).toBeGreaterThanOrEqual(1);
    expect(screen.getByText("Всё сломалось")).toBeTruthy();
    expect(screen.queryByText("Данные:")).toBeNull();

    // Крестик модалки (onCancel) тоже ведёт в handleClose.
    fireEvent.click(document.querySelector(".ant-modal-close") as HTMLElement);
    expect(onClose).toHaveBeenCalledTimes(1);
  });

  it("без onClose кнопка «Закрыть» не падает", () => {
    const data: ToastModalData = {
      type: "success",
      message: "Без обработчика",
      data: null,
      timestamp: new Date(),
      operationResult: createSuccessResult("Без обработчика"),
    };
    render(<ToastModal data={data} show />);
    fireEvent.click(screen.getByRole("button", { name: "Закрыть" }));
    expect(screen.getByText("Без обработчика")).toBeTruthy();
  });
});

describe("ToastModalProvider.showToast", () => {
  it("конверты success/error показывают тосты и открывают модалку по клику", () => {
    renderHarness("T1");

    fireEvent.click(screen.getByText("success"));
    expect(screen.getByText("T1 успешно")).toBeTruthy();

    fireEvent.click(screen.getByText("error"));
    expect(screen.getByText("T1 провал")).toBeTruthy();

    // Клик по тосту: модалка с деталями.
    fireEvent.click(screen.getByText("T1 успешно"));
    expect(screen.getByText("Успех")).toBeTruthy();
    expect(screen.getByText(/"id": 7/)).toBeTruthy();

    fireEvent.click(screen.getByRole("button", { name: "Закрыть" }));
    expect(screen.queryByText("Успех")).toBeNull();
  });

  it("несколько тостов стекаются вместе", () => {
    renderHarness("T2");
    fireEvent.click(screen.getByText("success"));
    fireEvent.click(screen.getByText("error"));
    fireEvent.click(screen.getByText("legacy-ok"));
    expect(screen.getByText("T2 успешно")).toBeTruthy();
    expect(screen.getByText("T2 провал")).toBeTruthy();
    expect(screen.getByText("T2 легаси ок")).toBeTruthy();
  });

  it("пустые сообщения получают фолбэк-тексты по типу результата", () => {
    renderHarness("T3");
    fireEvent.click(screen.getByText("success-empty"));
    expect(screen.getByText("Операция выполнена успешно")).toBeTruthy();
    fireEvent.click(screen.getByText("error-empty"));
    expect(screen.getByText("Произошла ошибка")).toBeTruthy();
  });

  it("устаревшая строковая форма: error, success и без вида", () => {
    renderHarness("T4");
    fireEvent.click(screen.getByText("legacy-err"));
    expect(screen.getByText("T4 легаси провал")).toBeTruthy();
    fireEvent.click(screen.getByText("legacy-default"));
    expect(screen.getByText("T4 легаси без вида")).toBeTruthy();

    // Клик по легаси-error открывает ошибку-модалку.
    fireEvent.click(screen.getByText("T4 легаси провал"));
    expect(screen.getAllByText("Ошибка").length).toBeGreaterThanOrEqual(1);
  });

  it("тост сам исчезает по duration=5000 (fake timers)", async () => {
    vi.useFakeTimers();
    renderHarness("T5");
    fireEvent.click(screen.getByText("success"));
    expect(screen.getByText("T5 успешно")).toBeTruthy();
    await act(async () => {
      await vi.advanceTimersByTimeAsync(7000);
    });
    await act(async () => {
      vi.advanceTimersByTime(2000);
    });
    expect(screen.queryByText("T5 успешно")).toBeNull();
  });
});
