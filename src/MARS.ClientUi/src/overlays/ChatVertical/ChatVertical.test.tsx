/* eslint-disable unicorn/filename-case -- имя файла повторяет PascalCase-компонент */
import { render, screen } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";

import { createTestMessage } from "@/shared/utils/testMessageUtils";

vi.mock("@/shared/utils/Announce/Announce", () => ({
  default: () => {},
}));

import ChatVertical from "./ChatVertical";

/**
 * Вертикальный чат принимает сообщения пропсом — это режим предпросмотра.
 * Ник и текст сообщения — доступный текст, по ним и проверяем рендер.
 */
const makeMessages = () => [
  createTestMessage("m1", "Первое сообщение", "ViewerOne", "#ff0000"),
  createTestMessage("m2", "Второе сообщение", "ViewerTwo", "#00ff00", true),
];

describe("ChatVertical", () => {
  beforeEach(() => {
    Element.prototype.scrollIntoView = vi.fn();
  });

  it("рендерит переданные сообщения", () => {
    render(<ChatVertical messages={makeMessages()} />);

    expect(screen.getByTestId("obs-chat-vertical")).toBeTruthy();
    expect(screen.getByText("ViewerOne")).toBeTruthy();
    expect(screen.getByText("ViewerTwo")).toBeTruthy();
    expect(screen.getByText("Первое сообщение")).toBeTruthy();
    expect(screen.getByText("Второе сообщение")).toBeTruthy();
  });

  it("убирает сообщение по таймеру жизни", () => {
    vi.useFakeTimers();
    const onRemoveMessage = vi.fn();

    render(
      <ChatVertical
        messages={makeMessages()}
        onRemoveMessage={onRemoveMessage}
      />
    );

    // В DEV сообщения живут заметно дольше, чем в проде; время берётся из
    // animationTimings, поэтому вместо магической константы прокручиваем
    // час — этого достаточно для любого из значений.
    vi.advanceTimersByTime(60 * 60 * 1000);

    expect(onRemoveMessage).toHaveBeenCalledWith("m1");
    expect(onRemoveMessage).toHaveBeenCalledWith("m2");

    vi.useRealTimers();
  });

  it("не рендерит ничего без сообщений", () => {
    render(<ChatVertical messages={[]} />);

    expect(screen.getByTestId("obs-chat-vertical")).toBeTruthy();
    expect(screen.queryByText("ViewerOne")).not.toBeInTheDocument();
  });
});
