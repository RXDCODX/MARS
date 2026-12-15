/* eslint-disable unicorn/no-null, unicorn/prefer-scoped-selector -- поля каталога типизированы null; у плашки нет доступного узла для миниатюры */
import { act, fireEvent, render, screen } from "@testing-library/react";
import type { ReactNode } from "react";
import { beforeEach, describe, expect, it, vi } from "vitest";

import useMikuPrizesStore from "@/shared/stores/mikuPrizesStore";
import useOverlayHubStore from "@/shared/stores/overlayHubStore";
import useTwitchStore from "@/shared/stores/twitchStore";

vi.mock("react-textfit", () => ({
  Textfit: ({ children }: { children?: ReactNode }) => <div>{children}</div>,
}));

vi.mock("@/shared/utils/Announce/Announce", () => ({
  default: ({ callback }: { callback: () => void }) => (
    <button type="button" data-testid="announce-done" onClick={callback}>
      announce done
    </button>
  ),
}));

vi.mock("../WaifuAlerts/WaifuRoulette", () => ({
  default: ({ callback }: { callback: () => void }) => (
    <div data-testid="miku-roulette">
      <button type="button" onClick={callback}>
        complete roulette
      </button>
    </div>
  ),
}));

import MikuAlerts from "./MikuAlerts";

const twitchUser = {
  twitchId: "3001",
  userLogin: "mikufan",
  displayName: "MikuFan",
  profileImageUrl: "https://example.test/miku.png",
  chatColor: "#00d2ff",
  isModerator: false,
  isVip: false,
  isBroadcaster: false,
  lastUpdated: "2026-01-01T00:00:00.000Z",
  createdAt: "2026-01-01T00:00:00.000Z",
  isInBlockList: false,
  isSimpleUser: true,
};

const message = {
  mikuModule: {
    pageId: 9,
    title: "Racing Miku",
    japaneseName: "レーシングミク",
    thumbnailUrl: "https://example.test/miku.jpg",
    lastOrder: "2026-01-01T00:00:00.000Z",
    whenAdded: "2026-01-01T00:00:00.000Z",
  },
  twitchUser,
  collectedCount: 2,
  totalCount: 5,
};

describe("MikuAlerts", () => {
  const sendMessage = vi.fn();
  const shuffle = vi.fn();

  beforeEach(() => {
    vi.clearAllMocks();
    useOverlayHubStore.setState({
      currentMikuMessage: undefined,
      isMikuShowing: false,
      mikuMessages: [],
    });
    useMikuPrizesStore.setState({
      prizes: [
        { id: "9", image: "https://example.test/miku.jpg", text: "Racing" },
      ],
      status: "ready",
      error: null,
      loadPrizes: vi.fn(async () => {}),
      shuffle,
    } as never);
    useTwitchStore.setState({ sendMsgToPyrokxnezxz: sendMessage } as never);
  });

  it("renders nothing without a current miku", () => {
    render(<MikuAlerts />);
    expect(screen.queryByTestId("miku-roulette")).not.toBeInTheDocument();
    expect(screen.queryByTestId("miku-alert-user-row")).not.toBeInTheDocument();
  });

  it("shows roulette for a current miku with a matching prize", () => {
    useOverlayHubStore.setState({ currentMikuMessage: message as never });
    render(<MikuAlerts />);
    expect(screen.getByTestId("miku-roulette")).toBeTruthy();
  });

  it("shows result with collection after roulette completes", async () => {
    useOverlayHubStore.setState({ currentMikuMessage: message as never });
    render(<MikuAlerts />);
    await act(async () => {
      screen.getByRole("button", { name: "complete roulette" }).click();
    });
    expect(screen.queryByTestId("miku-roulette")).not.toBeInTheDocument();
    expect(screen.getByTestId("miku-alert-user-row")).toBeTruthy();
    expect(screen.getByText("MIKUFAN")).toBeTruthy();
    expect(screen.getByText("Коллекция: 2/5")).toBeTruthy();
    expect(screen.getByTestId("miku-alert-avatar")).toHaveAttribute(
      "src",
      "https://example.test/miku.png"
    );
  });

  it("shows catalog error text when prizes failed to load", () => {
    useMikuPrizesStore.setState({
      prizes: [],
      status: "error",
      error: "network",
    } as never);
    useOverlayHubStore.setState({ currentMikuMessage: message as never });
    render(<MikuAlerts />);
    expect(screen.getByText("Ошибка загрузки рулетки Miku...")).toBeTruthy();
  });

  it("dequeues current miku on thumbnail error", async () => {
    useOverlayHubStore.setState({ currentMikuMessage: message as never });
    const { container } = render(<MikuAlerts />);
    await act(async () => {
      screen.getByRole("button", { name: "complete roulette" }).click();
    });
    const thumbnail = container.querySelector(
      '[id="9"] img'
    ) as HTMLImageElement;
    expect(thumbnail).toBeInTheDocument();
    await act(async () => {
      fireEvent.error(thumbnail);
    });
    expect(useOverlayHubStore.getState().currentMikuMessage).toBeUndefined();
  });

  it("announce callback hides the announce", async () => {
    render(<MikuAlerts />);
    await act(async () => {
      screen.getByTestId("announce-done").click();
    });
    expect(screen.queryByTestId("announce-done")).not.toBeInTheDocument();
  });

  it("thumbnail load: sends message, then dequeues and shuffles after exit animation", async () => {
    vi.useFakeTimers();
    try {
      const localShuffle = vi.fn();
      useMikuPrizesStore.setState({ shuffle: localShuffle } as never);
      useOverlayHubStore.setState({ currentMikuMessage: message as never });
      const { container } = render(<MikuAlerts />);
      await act(async () => {
        screen.getByRole("button", { name: "complete roulette" }).click();
      });
      const thumbnail = container.querySelector(
        '[id="9"] img'
      ) as HTMLImageElement;
      await act(async () => {
        fireEvent.load(thumbnail);
      });
      expect(sendMessage).toHaveBeenCalledWith(
        expect.stringContaining("@MikuFan")
      );
      await act(async () => {
        vi.advanceTimersByTime(7000);
      });
      const root = container.querySelector('[id="9"]')!;
      await act(async () => {
        fireEvent.animationEnd(root);
      });
      expect(useOverlayHubStore.getState().currentMikuMessage).toBeUndefined();
      expect(localShuffle).toHaveBeenCalledTimes(1);
    } finally {
      vi.useRealTimers();
    }
  });

  it("dequeues after the 10s image-load timeout when thumbnail never loads", async () => {
    vi.useFakeTimers();
    try {
      useOverlayHubStore.setState({ currentMikuMessage: message as never });
      render(<MikuAlerts />);
      await act(async () => {
        screen.getByRole("button", { name: "complete roulette" }).click();
      });
      expect(screen.getByTestId("miku-alert-user-row")).toBeTruthy();
      await act(async () => {
        vi.advanceTimersByTime(10_000);
      });
      expect(useOverlayHubStore.getState().currentMikuMessage).toBeUndefined();
    } finally {
      vi.useRealTimers();
    }
  });

  it("skips roulette after 5s when no prize matches the module", async () => {
    vi.useFakeTimers();
    try {
      useMikuPrizesStore.setState({
        prizes: [{ id: "999", image: "x.jpg", text: "Other" }],
        status: "ready",
      } as never);
      useOverlayHubStore.setState({ currentMikuMessage: message as never });
      render(<MikuAlerts />);
      expect(screen.queryByTestId("miku-roulette")).not.toBeInTheDocument();
      await act(async () => {
        vi.advanceTimersByTime(5000);
      });
      expect(screen.getByTestId("miku-alert-user-row")).toBeTruthy();
    } finally {
      vi.useRealTimers();
    }
  });

  it("skips roulette after 5s when the catalog failed to load", async () => {
    vi.useFakeTimers();
    try {
      useMikuPrizesStore.setState({
        prizes: [],
        status: "error",
        error: "network",
      } as never);
      useOverlayHubStore.setState({ currentMikuMessage: message as never });
      render(<MikuAlerts />);
      expect(screen.getByText("Ошибка загрузки рулетки Miku...")).toBeTruthy();
      await act(async () => {
        vi.advanceTimersByTime(5000);
      });
      expect(screen.getByTestId("miku-alert-user-row")).toBeTruthy();
    } finally {
      vi.useRealTimers();
    }
  });

  it("plays queued modules sequentially on thumbnail errors", async () => {
    const second = {
      ...message,
      mikuModule: { ...message.mikuModule, pageId: 10 },
    };
    useMikuPrizesStore.setState({
      prizes: [
        { id: "9", image: "https://example.test/miku.jpg", text: "Racing" },
        { id: "10", image: "https://example.test/miku2.jpg", text: "Snow" },
      ],
    } as never);
    useOverlayHubStore.setState({
      currentMikuMessage: message as never,
      mikuMessages: [second as never],
      isMikuShowing: true,
    });
    const { container } = render(<MikuAlerts />);

    await act(async () => {
      screen.getByRole("button", { name: "complete roulette" }).click();
    });
    await act(async () => {
      fireEvent.error(container.querySelector('[id="9"] img') as HTMLElement);
    });
    expect(
      useOverlayHubStore.getState().currentMikuMessage?.mikuModule.pageId
    ).toBe(10);
    expect(screen.getByTestId("miku-roulette")).toBeTruthy();

    await act(async () => {
      screen.getByRole("button", { name: "complete roulette" }).click();
    });
    await act(async () => {
      fireEvent.error(container.querySelector('[id="10"] img') as HTMLElement);
    });
    expect(useOverlayHubStore.getState().currentMikuMessage).toBeUndefined();
    expect(useOverlayHubStore.getState().mikuMessages).toHaveLength(0);
  });

  it("waits for the catalog while status is loading instead of skipping roulette", async () => {
    vi.useFakeTimers();
    try {
      useMikuPrizesStore.setState({
        prizes: [],
        status: "loading",
        error: null,
      } as never);
      useOverlayHubStore.setState({ currentMikuMessage: message as never });
      render(<MikuAlerts />);
      expect(screen.getByText("Загрузка рулетки Miku...")).toBeTruthy();
      await act(async () => {
        vi.advanceTimersByTime(5000);
      });
      expect(
        screen.queryByTestId("miku-alert-user-row")
      ).not.toBeInTheDocument();
      expect(screen.getByText("Загрузка рулетки Miku...")).toBeTruthy();
    } finally {
      vi.useRealTimers();
    }
  });
});
