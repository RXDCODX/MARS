import "@testing-library/jest-dom/vitest";

import { act, fireEvent, render, screen } from "@testing-library/react";
import { createElement } from "react";
import type { ReactNode } from "react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import useOverlayHubStore from "@/shared/stores/overlayHubStore";
import useTwitchStore from "@/shared/stores/twitchStore";
import { ROULETTE_PLACEHOLDER_IMAGE } from "@/shared/utils/waifuRouletteImageCache";
import useWaifuPrizesStore from "@/shared/stores/waifuPrizesStore";

import WaifuAlerts from "./WaifuAlerts";

vi.mock("react-textfit", () => ({
  Textfit: ({ children }: { children?: unknown }) =>
    createElement("div", {}, children as ReactNode),
}));

vi.mock("./WaifuAlerts.module.scss", () => ({ default: {} }));
vi.mock("../OBSCommon.module.scss", () => ({ default: {} }));
vi.mock("./WaifuRoulette", () => ({
  default: ({ callback }: { callback: () => void }) =>
    createElement(
      "div",
      { "data-testid": "waifu-roulette" },
      createElement(
        "button",
        {
          type: "button",
          "data-testid": "mock-roulette-complete",
          onClick: callback,
        },
        "complete roulette"
      )
    ),
}));
vi.mock("@/shared/utils/Announce/Announce", () => ({
  default: ({ callback }: { callback: () => void }) =>
    createElement(
      "button",
      {
        type: "button",
        "data-testid": "announce-done",
        onClick: callback,
      },
      "announce done"
    ),
}));

vi.mock("react-canvas-confetti/dist/presets/pride", () => ({
  default: () => createElement("canvas", { "data-testid": "pride-confetti" }),
}));

const CACHED_IMAGE = "data:image/png;base64,AAAA";
const RAW_IMAGE = "/images/winner.png";

function createMessage() {
  return {
    waifu: {
      shikiId: "shiki-1",
      name: "Аяка",
      imageUrl: RAW_IMAGE,
      anime: "Аяка",
      manga: "",
      isAdded: false,
      isMerged: false,
    },
    displayName: "Viewer",
    color: "white",
    waifuHusband: undefined,
    isReminder: false,
  } as never;
}

async function flushMicrotasks() {
  for (let index = 0; index < 10; index += 1) {
    await act(async () => {
      await Promise.resolve();
    });
  }
}

describe("WaifuAlerts result screen", () => {
  const shuffleMock = vi.fn();
  const sendMock = vi.fn();

  beforeEach(() => {
    vi.useRealTimers();
    shuffleMock.mockClear();
    sendMock.mockClear();

    useOverlayHubStore.setState({
      messages: [],
      currentMessage: undefined,
      isWaifuShowing: false,
    });
    useWaifuPrizesStore.setState({
      prizes: [{ id: "shiki-1", image: CACHED_IMAGE, text: "Аяка" }],
      status: "ready",
      error: undefined,
      loadPrizes: vi.fn(async () => {}),
      shuffle: shuffleMock,
    } as never);
    useTwitchStore.setState({
      sendMsgToPyrokxnezxz: sendMock,
    } as never);
  });

  afterEach(() => {
    vi.useRealTimers();
  });

  it("shows the cached roulette image and source text after roulette completes", async () => {
    useOverlayHubStore.setState({ currentMessage: createMessage() });

    render(createElement(WaifuAlerts));

    expect(screen.getByTestId("waifu-roulette")).toBeInTheDocument();

    await act(async () => {
      screen.getByTestId("mock-roulette-complete").click();
    });
    await flushMicrotasks();

    expect(screen.queryByTestId("waifu-roulette")).not.toBeInTheDocument();
    const imageBox = screen.getByTestId("waifu-alert-box");
    expect(imageBox.querySelector("img")?.getAttribute("src")).toBe(
      CACHED_IMAGE
    );

    const text = screen.getByTestId("waifu-alert-text");
    expect(text).toHaveTextContent("Аяка");
    expect(text).toHaveTextContent("из аниме Аяка");
    expect(useOverlayHubStore.getState().currentMessage).toBeTruthy();
  });

  it("keeps the result text and auto-closes after 7 seconds when the image fails", async () => {
    vi.useFakeTimers();
    useOverlayHubStore.setState({ currentMessage: createMessage() });

    render(createElement(WaifuAlerts));

    await act(async () => {
      screen.getByTestId("mock-roulette-complete").click();
    });
    await flushMicrotasks();

    const image = document.querySelector<HTMLImageElement>(`#shiki-1 img`);
    expect(image).toBeTruthy();
    await act(async () => {
      fireEvent.error(image!);
    });
    await flushMicrotasks();

    expect(screen.getByText("Изображение недоступно")).toBeInTheDocument();
    const text = screen.getByTestId("waifu-alert-text");
    expect(text).toHaveTextContent("Аяка");
    expect(text).toHaveTextContent("из аниме Аяка");
    expect(sendMock).toHaveBeenCalledTimes(1);
    expect(useOverlayHubStore.getState().currentMessage).toBeTruthy();

    const root = document.querySelector("#shiki-1")!;
    await act(async () => {
      vi.advanceTimersByTime(7000);
    });
    await act(async () => {
      fireEvent.animationEnd(root, { target: root, currentTarget: root });
    });
    await flushMicrotasks();

    expect(useOverlayHubStore.getState().currentMessage).toBeUndefined();
    expect(shuffleMock).toHaveBeenCalledTimes(1);
  });

  it("cancels the result timer when the alert unmounts early", async () => {
    vi.useFakeTimers();
    useOverlayHubStore.setState({ currentMessage: createMessage() });

    const { unmount } = render(createElement(WaifuAlerts));

    await act(async () => {
      screen.getByTestId("mock-roulette-complete").click();
    });
    await flushMicrotasks();

    unmount();
    await act(async () => {
      vi.advanceTimersByTime(7000);
    });
    await flushMicrotasks();

    expect(useOverlayHubStore.getState().currentMessage).toBeTruthy();
    expect(shuffleMock).not.toHaveBeenCalled();
  });

  it("announce callback hides the announce", async () => {
    render(createElement(WaifuAlerts));
    await act(async () => {
      screen.getByTestId("announce-done").click();
    });
    expect(screen.queryByTestId("announce-done")).not.toBeInTheDocument();
  });

  it("shows the result after 5s when no prize matches the waifu", async () => {
    vi.useFakeTimers();
    try {
      useWaifuPrizesStore.setState({
        prizes: [{ id: "other", image: CACHED_IMAGE, text: "Другая" }],
        status: "ready",
      } as never);
      useOverlayHubStore.setState({ currentMessage: createMessage() });
      render(createElement(WaifuAlerts));
      expect(screen.queryByTestId("waifu-roulette")).not.toBeInTheDocument();
      await act(async () => {
        vi.advanceTimersByTime(5000);
      });
      expect(screen.getByTestId("waifu-alert-box")).toBeTruthy();
    } finally {
      vi.useRealTimers();
    }
  });

  it("shows the result with the raw image after 5s when the winner image is the placeholder", async () => {
    vi.useFakeTimers();
    try {
      useWaifuPrizesStore.setState({
        prizes: [
          { id: "shiki-1", image: ROULETTE_PLACEHOLDER_IMAGE, text: "Аяка" },
        ],
        status: "ready",
      } as never);
      useOverlayHubStore.setState({ currentMessage: createMessage() });
      render(createElement(WaifuAlerts));
      expect(screen.getByTestId("status-error-roulette")).toBeTruthy();
      await act(async () => {
        vi.advanceTimersByTime(5000);
      });
      expect(screen.getByTestId("waifu-alert-box")).toBeTruthy();
      expect(
        document.querySelector<HTMLImageElement>("#shiki-1 img")?.src
      ).toContain(RAW_IMAGE);
    } finally {
      vi.useRealTimers();
    }
  });

  it("waits while prizes load, then shows the result after 5s once the catalog errors", async () => {
    vi.useFakeTimers();
    try {
      useWaifuPrizesStore.setState({
        prizes: [],
        status: "loading",
        error: undefined,
      } as never);
      useOverlayHubStore.setState({ currentMessage: createMessage() });
      render(createElement(WaifuAlerts));
      expect(screen.getByTestId("status-loading-roulette")).toBeTruthy();
      await act(async () => {
        vi.advanceTimersByTime(5000);
      });
      expect(screen.queryByTestId("waifu-alert-box")).toBeNull();

      await act(async () => {
        useWaifuPrizesStore.setState({
          status: "error",
          error: "down",
        } as never);
      });
      expect(screen.getByTestId("status-loading-roulette")).toHaveTextContent(
        "Ошибка загрузки рулетки..."
      );
      await act(async () => {
        vi.advanceTimersByTime(5000);
      });
      expect(screen.getByTestId("waifu-alert-box")).toBeTruthy();
    } finally {
      vi.useRealTimers();
    }
  });

  it("renders viewer avatar, name and mention from roll message with husband.twitchUser", async () => {
    const base = createMessage() as unknown as Record<string, unknown>;
    const message = {
      ...base,
      waifuHusband: {
        twitchUser: {
          displayName: "Viewer",
          profileImageUrl: "https://cdn.example/avatar.png",
          chatColor: "#ff8800",
        },
      },
    } as never;
    useOverlayHubStore.setState({ currentMessage: message });

    render(createElement(WaifuAlerts));

    await act(async () => {
      screen.getByTestId("mock-roulette-complete").click();
    });
    await flushMicrotasks();

    const avatar = screen.getByTestId("waifu-alert-avatar");
    expect(avatar).toHaveAttribute("src", "https://cdn.example/avatar.png");
    expect(screen.getByTestId("waifu-alert-text")).toHaveTextContent("VIEWER");
    expect(sendMock).toHaveBeenCalledTimes(1);
    expect(sendMock.mock.calls[0]?.[0]).toMatch(/^@Viewer,/);
  });

  it("mutes on canPlayThrough and unmutes+dequeues on ended for a merged waifu", async () => {
    const invokeMock = vi.fn(() => Promise.reject(new Error("no hub method")));
    useOverlayHubStore.setState({ invoke: invokeMock } as never);
    const base = createMessage() as unknown as {
      waifu: Record<string, unknown>;
      waifuHusband: unknown;
    };
    const message = {
      ...base,
      waifu: { ...base.waifu, isMerged: true },
      waifuHusband: {
        twitchUser: {
          displayName: "Жених",
          chatColor: "#ff0000",
          profileImageUrl: "https://example.test/husband.png",
        },
      },
    } as never;
    useOverlayHubStore.setState({ currentMessage: message });
    render(createElement(WaifuAlerts));
    await flushMicrotasks();

    expect(screen.getByTestId("waifu-wedding-container")).toBeTruthy();
    const audio = document.querySelector("audio")!;
    fireEvent.canPlayThrough(audio);
    expect(invokeMock).toHaveBeenCalledWith("MuteAll");

    fireEvent.ended(audio);
    expect(invokeMock).toHaveBeenCalledWith("UnmuteSessions");
    expect(useOverlayHubStore.getState().currentMessage).toBeUndefined();
  });
});
