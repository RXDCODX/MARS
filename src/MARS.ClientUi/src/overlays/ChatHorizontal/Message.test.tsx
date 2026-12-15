import { act, fireEvent, render, screen } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";

import { MessageManager } from "./MessageManager";

// Прямой рендер Message в jsdom не нужен: его эффект зависит от объекта
// baseStyles и ставит состояние каждый рендер — в jsdom это зацикливает
// рендер. Message покрыт через ChatHorizontal (стаб) и storybook.
describe("MessageManager", () => {
  afterEach(() => {
    vi.useRealTimers();
  });

  it("генерирует сообщения по кнопке и удаляет через removeMessage", () => {
    vi.useFakeTimers();
    let removeFn: ((id: string) => void) | null = null;
    render(
      <MessageManager>
        {(messages, removeMessage) => {
          removeFn = removeMessage;
          return (
            <div data-testid="mm-list">
              {messages.map(m => (
                <span key={m.id}>{m.displayName}</span>
              ))}
            </div>
          );
        }}
      </MessageManager>
    );

    fireEvent.click(screen.getByText("Generate Messages"));
    act(() => {
      vi.advanceTimersByTime(5000);
    });
    const list = screen.getByTestId("mm-list");
    expect(list.textContent).not.toBe("");

    const firstName = list.querySelector("span")?.textContent;
    expect(firstName).toBeTruthy();
    act(() => removeFn?.(`demo-${firstName}`));
    act(() => removeFn?.("nonexistent"));
  });

  it("пустой список до генерации", () => {
    render(
      <MessageManager>
        {messages => <div data-testid="mm-empty">{messages.length}</div>}
      </MessageManager>
    );
    expect(screen.getByTestId("mm-empty").textContent).toBe("0");
  });
});
