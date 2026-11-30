import "@testing-library/jest-dom/vitest";

import { act, fireEvent, render, screen } from "@testing-library/react";
import { createElement } from "react";
import type { ReactNode } from "react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import useOverlayHubStore from "@/shared/stores/overlayHubStore";
import useTwitchStore from "@/shared/stores/twitchStore";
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
  default: () => {
    /* noop */
  },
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
});
