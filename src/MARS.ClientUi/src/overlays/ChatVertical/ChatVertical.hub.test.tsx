import {
  act,
  fireEvent,
  render,
  screen,
  waitFor,
} from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";

import {
  buildOverlayBusHandlers,
  resetOverlayEventBus,
} from "@/shared/api/realtime/overlayEventBus";
import { SCROLL_TIMEOUT } from "./animationTimings";

vi.mock("@/shared/utils/Announce/Announce", () => ({
  default: () => null,
}));

vi.mock("./Message", () => ({
  Message: ({
    message,
    onRemove,
  }: {
    message: { id?: string; displayName: string; message: string };
    onRemove?: () => void;
  }) => (
    <div data-testid={`chat-message-${message.id}`} onClick={onRemove}>
      {message.displayName}: {message.message}
    </div>
  ),
}));

import ChatVertical from "./ChatVertical";

function handlers() {
  return buildOverlayBusHandlers() as unknown as Record<
    string,
    (payload: unknown) => void
  >;
}

const hubMessage = (id: string, text: string, user = "HubUser") => ({
  id,
  message: {
    message: text,
    userName: user,
    chatColor: "#00ff00",
    userId: "u1",
    timestamp: "2026-01-01T00:00:00.000Z",
  },
});

beforeEach(() => {
  resetOverlayEventBus();
  Element.prototype.scrollIntoView = vi.fn();
  vi.spyOn(console, "log").mockImplementation(() => {});
  vi.spyOn(console, "warn").mockImplementation(() => {});
});

describe("ChatVertical hub events", () => {
  it("adds a NewMessage from the hub and deduplicates the same id", async () => {
    render(<ChatVertical />);
    const bus = handlers();

    bus.NewMessage!(hubMessage("hub-1", "Привет из хаба"));
    await waitFor(() => {
      expect(screen.getByTestId("chat-message-hub-1")).toBeTruthy();
    });
    expect(screen.getByText(/HubUser: Привет из хаба/)).toBeTruthy();

    bus.NewMessage!(hubMessage("hub-1", "Дубль"));
    expect(screen.getAllByTestId("chat-message-hub-1")).toHaveLength(1);
    expect(screen.queryByText(/Дубль/)).toBeNull();
  });

  it("removes a message on DeleteMessage and ignores malformed deletes", async () => {
    render(<ChatVertical />);
    const bus = handlers();

    bus.NewMessage!(hubMessage("hub-2", "Удаляемое"));
    await waitFor(() => {
      expect(screen.getByTestId("chat-message-hub-2")).toBeTruthy();
    });

    bus.DeleteMessage!({});
    bus.DeleteMessage!({ id: "missing" });
    expect(screen.getByTestId("chat-message-hub-2")).toBeTruthy();

    bus.DeleteMessage!({ id: "hub-2" });
    await waitFor(
      () => {
        expect(screen.queryByTestId("chat-message-hub-2")).toBeNull();
      },
      { timeout: 4000 }
    );
  });

  it("ignores malformed NewMessage payloads", async () => {
    render(<ChatVertical />);
    const bus = handlers();

    bus.NewMessage!({ nope: true });
    bus.NewMessage!({ id: "x" });
    bus.NewMessage!({ id: "x", message: { nope: 1 } });
    bus.NewMessage!(null);

    expect(screen.queryByTestId(/chat-message-/)).toBeNull();
  });

  it("keeps at most 15 hub messages, dropping the oldest tail", async () => {
    render(<ChatVertical />);
    const bus = handlers();

    for (let index = 0; index < 17; index += 1) {
      bus.NewMessage!(hubMessage(`cap-${index}`, `Msg ${index}`));
    }

    await waitFor(() => {
      expect(screen.getByTestId("chat-message-cap-16")).toBeTruthy();
    });
    expect(
      document.querySelectorAll("[data-testid^='chat-message-']")
    ).toHaveLength(15);
    expect(screen.queryByTestId("chat-message-cap-0")).toBeNull();
    expect(screen.queryByTestId("chat-message-cap-1")).toBeNull();
  });

  it("removes an internal message through the Message onRemove callback", async () => {
    render(<ChatVertical />);
    const bus = handlers();

    bus.NewMessage!(hubMessage("hub-3", "Клик для удаления"));
    const element = await waitFor(() =>
      screen.getByTestId("chat-message-hub-3")
    );
    fireEvent.click(element);

    await waitFor(
      () => {
        expect(screen.queryByTestId("chat-message-hub-3")).toBeNull();
      },
      { timeout: 4000 }
    );
  });

  it("forwards removal to onRemoveMessage for external messages", async () => {
    const onRemoveMessage = vi.fn();
    render(
      <ChatVertical
        messages={[
          {
            id: "ext-1",
            message: "Внешнее",
            displayName: "ExtUser",
          } as never,
        ]}
        onRemoveMessage={onRemoveMessage}
      />
    );

    fireEvent.click(await screen.findByTestId("chat-message-ext-1"));
    expect(onRemoveMessage).toHaveBeenCalledWith("ext-1");
  });

  it("ignores hub NewMessage when external messages are passed", async () => {
    render(
      <ChatVertical
        messages={[
          { id: "ext-2", message: "Внешнее", displayName: "Ext" } as never,
        ]}
      />
    );
    handlers().NewMessage!(hubMessage("hub-9", "Не должно появиться"));

    expect(await screen.findByTestId("chat-message-ext-2")).toBeTruthy();
    expect(screen.queryByTestId("chat-message-hub-9")).toBeNull();
  });

  it("scrolls to bottom after the scroll timeout when messages change", async () => {
    vi.useFakeTimers();
    render(<ChatVertical />);
    act(() => handlers().NewMessage!(hubMessage("hub-4", "Скролл")));

    expect(screen.getByTestId("chat-message-hub-4")).toBeTruthy();
    vi.advanceTimersByTime(SCROLL_TIMEOUT);
    expect(Element.prototype.scrollIntoView).toHaveBeenCalled();
    vi.useRealTimers();
  });
});
