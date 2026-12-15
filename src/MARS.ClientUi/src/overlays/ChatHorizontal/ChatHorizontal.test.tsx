import { fireEvent, render, screen, waitFor } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";

import { buildOverlayBusHandlers } from "@/shared/api/realtime/overlayEventBus";
import { resetOverlayEventBus } from "@/shared/api/realtime/overlayEventBus";
import { createTestMessage } from "@/shared/utils/testMessageUtils";

vi.mock("@/shared/utils/Announce/Announce", () => ({
  default: () => {},
}));

vi.mock("./Message", () => ({
  Message: ({
    message,
    callback,
  }: {
    message: { id?: string; displayName: string; message: string };
    callback?: () => void;
  }) => (
    <div data-testid={`chat-message-${message.id}`} onClick={callback}>
      {message.displayName}: {message.message}
    </div>
  ),
}));

import ChatHorizontal from "./ChatHorizontal";

beforeEach(() => {
  resetOverlayEventBus();
  vi.spyOn(console, "log").mockImplementation(() => {});
  vi.spyOn(console, "warn").mockImplementation(() => {});
});

describe("ChatHorizontal", () => {
  it("renders external messages through slots", async () => {
    render(
      <ChatHorizontal
        messages={[
          createTestMessage("m1", "Hello external", "ViewerOne", "#ff0000"),
        ]}
      />
    );
    await waitFor(() => {
      expect(screen.getByTestId("chat-message-m1")).toBeTruthy();
    });
    expect(screen.getByText(/ViewerOne: Hello external/)).toBeTruthy();
  });

  it("renders nothing without messages", () => {
    const { container } = render(<ChatHorizontal messages={[]} />);
    expect(screen.queryByTestId(/chat-message-/)).toBeNull();
    expect(container).toBeTruthy();
  });

  it("calls onRemoveMessage when a slotted message finishes", async () => {
    const onRemoveMessage = vi.fn();
    render(
      <ChatHorizontal
        messages={[createTestMessage("m1", "Bye soon", "ViewerOne", "#ff0000")]}
        onRemoveMessage={onRemoveMessage}
      />
    );
    const element = await waitFor(() => screen.getByTestId("chat-message-m1"));
    fireEvent.click(element);
    expect(onRemoveMessage).toHaveBeenCalledWith("m1");
  });

  it("accepts hub NewMessage/DeleteMessage events without external messages", async () => {
    render(<ChatHorizontal />);
    const handlers = buildOverlayBusHandlers() as unknown as Record<
      string,
      (payload: unknown) => void
    >;

    handlers.NewMessage!({
      id: "hub-1",
      message: {
        message: "Hello from hub",
        userName: "HubUser",
        chatColor: "#00ff00",
        userId: "u1",
        timestamp: "2026-01-01T00:00:00.000Z",
      },
    });

    await waitFor(() => {
      expect(screen.getByTestId("chat-message-hub-1")).toBeTruthy();
    });
    expect(screen.getByText(/HubUser: Hello from hub/)).toBeTruthy();

    handlers.DeleteMessage!({ id: "hub-1" });
    await waitFor(() => {
      expect(screen.queryByTestId("chat-message-hub-1")).toBeNull();
    });
  });

  it("ignores malformed hub payloads", async () => {
    render(<ChatHorizontal />);
    const handlers = buildOverlayBusHandlers() as unknown as Record<
      string,
      (payload: unknown) => void
    >;
    handlers.NewMessage!({ nope: true });
    handlers.NewMessage!({ id: "x", message: { nope: 1 } });
    handlers.DeleteMessage!({});
    // Nothing rendered, no crash.
    expect(screen.queryByTestId(/chat-message-/)).toBeNull();
  });

  it("удаляет внутреннее сообщение по callback плашки (fallback handleRemove)", async () => {
    render(<ChatHorizontal />);
    const handlers = buildOverlayBusHandlers() as unknown as Record<
      string,
      (payload: unknown) => void
    >;
    handlers.NewMessage!({
      id: "hub-9",
      message: {
        message: "Удаляемое",
        userName: "HubUser",
        chatColor: "#00ff00",
        userId: "u9",
        timestamp: "2026-01-01T00:00:00.000Z",
      },
    });
    const element = await waitFor(() =>
      screen.getByTestId("chat-message-hub-9")
    );
    fireEvent.click(element);
    await waitFor(() => {
      expect(screen.queryByTestId("chat-message-hub-9")).toBeNull();
    });
  });

  it("дедуплицирует повторную доставку того же id", async () => {
    render(<ChatHorizontal />);
    const handlers = buildOverlayBusHandlers() as unknown as Record<
      string,
      (payload: unknown) => void
    >;
    const payload = {
      id: "hub-dup",
      message: {
        message: "Один раз",
        userName: "HubUser",
        chatColor: "#00ff00",
        userId: "u1",
        timestamp: "2026-01-01T00:00:00.000Z",
      },
    };
    handlers.NewMessage!(payload);
    handlers.NewMessage!(payload);
    await waitFor(() => {
      expect(screen.getAllByTestId("chat-message-hub-dup")).toHaveLength(1);
    });
  });
});
