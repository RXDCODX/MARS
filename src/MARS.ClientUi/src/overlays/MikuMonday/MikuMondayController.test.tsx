import { fireEvent, render, screen, waitFor } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";

const fake = vi.hoisted(() => ({
  status: "idle",
  error: null as string | null,
  currentAlert: undefined as unknown,
  isAlertShowing: false,
  start: vi.fn(),
  stop: vi.fn(),
}));

const audioMocks = vi.hoisted(() => ({
  requestUnmuteOtherAudio: vi.fn(),
}));

vi.mock("./store/mikuMondayStore", () => ({
  default: (selector: (state: typeof fake) => unknown) => selector(fake),
}));

vi.mock("./mikuMondayAudio", () => ({
  requestUnmuteOtherAudio: audioMocks.requestUnmuteOtherAudio,
}));

const toastMock = vi.hoisted(() => ({ showToast: vi.fn() }));

vi.mock("@/shared/utils/ToastModal", () => ({
  useToastModal: () => ({ showToast: toastMock.showToast }),
}));

vi.mock("@/shared/utils/Announce/Announce", () => ({
  default: ({ callback }: { callback: () => void }) => (
    <button type="button" onClick={callback}>
      announce-done
    </button>
  ),
}));

vi.mock("./MikuMonday", () => ({
  default: () => <div data-testid="miku-monday" />,
}));

import MikuMondayController from "./MikuMondayController";

describe("MikuMondayController", () => {
  beforeEach(() => {
    vi.clearAllMocks();
    fake.status = "idle";
    fake.error = null;
    fake.currentAlert = undefined;
    fake.isAlertShowing = false;
    fake.start.mockResolvedValue(undefined);
    fake.stop.mockResolvedValue(undefined);
    audioMocks.requestUnmuteOtherAudio.mockResolvedValue(undefined);
    vi.spyOn(console, "log").mockImplementation(() => {});
    vi.spyOn(console, "error").mockImplementation(() => {});
  });

  it("стартует хаб при монтировании, останавливает при размонтировании, анмьют без алерта", async () => {
    const { unmount } = render(<MikuMondayController />);
    expect(screen.getByTestId("obs-miku-monday")).toBeTruthy();
    await waitFor(() => expect(fake.start).toHaveBeenCalled());
    await waitFor(() =>
      expect(audioMocks.requestUnmuteOtherAudio).toHaveBeenCalled()
    );

    unmount();
    expect(fake.stop).toHaveBeenCalled();
  });

  it("Announce скрывается по клику", () => {
    render(<MikuMondayController />);
    fireEvent.click(screen.getByText("announce-done"));
    expect(screen.queryByText("announce-done")).toBeNull();
  });

  it("отказ start показывает тост, отказ stop проглатывается", async () => {
    fake.start.mockRejectedValue(new Error("hub down"));
    fake.stop.mockRejectedValue(new Error("stop down"));
    const { unmount } = render(<MikuMondayController />);
    await waitFor(() => expect(fake.start).toHaveBeenCalled());
    unmount();
    expect(fake.stop).toHaveBeenCalled();
  });

  it("отказ start показывает error-тост с сообщением", async () => {
    fake.start.mockRejectedValue(new Error("hub down"));
    render(<MikuMondayController />);
    await waitFor(() =>
      expect(toastMock.showToast).toHaveBeenCalledWith(
        expect.objectContaining({ success: false, message: "hub down" })
      )
    );
  });

  it("статус error показывает тост с ошибкой стора", async () => {
    const { rerender } = render(<MikuMondayController />);
    fake.status = "error";
    fake.error = "соединение потеряно";
    rerender(<MikuMondayController />);
    expect(screen.getByTestId("obs-miku-monday")).toBeTruthy();
    expect(toastMock.showToast).toHaveBeenCalledWith(
      expect.objectContaining({
        success: false,
        message: "соединение потеряно",
      })
    );
  });
});
