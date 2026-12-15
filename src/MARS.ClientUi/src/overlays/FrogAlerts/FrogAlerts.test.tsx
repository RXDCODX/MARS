/* eslint-disable unicorn/no-null, unicorn/prefer-scoped-selector -- поля каталога типизированы null; у плашки нет доступного узла для миниатюры */
import { act, fireEvent, render, screen } from "@testing-library/react";
import type { ReactNode } from "react";
import { beforeEach, describe, expect, it, vi } from "vitest";

import useFrogPrizesStore from "@/shared/stores/frogPrizesStore";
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
    <div data-testid="frog-roulette">
      <button type="button" onClick={callback}>
        complete roulette
      </button>
    </div>
  ),
}));

import FrogAlerts from "./FrogAlerts";

const twitchUser = {
  twitchId: "2001",
  userLogin: "frogfan",
  displayName: "FrogFan",
  profileImageUrl: "https://example.test/frog.png",
  chatColor: "#2ed573",
  isModerator: false,
  isVip: false,
  isBroadcaster: false,
  lastUpdated: "2026-01-01T00:00:00.000Z",
  createdAt: "2026-01-01T00:00:00.000Z",
  isInBlockList: false,
  isSimpleUser: true,
};

const message = {
  frog: {
    pid: 7,
    commonName: "Tree Frog",
    russianName: "Квакша",
    scientificName: "Hyla",
    thumbnailUrl: "https://example.test/frog.jpg",
    lastOrder: "2026-01-01T00:00:00.000Z",
    orderCount: 1,
    whenAdded: "2026-01-01T00:00:00.000Z",
  },
  twitchUser,
};

describe("FrogAlerts", () => {
  const sendMessage = vi.fn();
  const shuffle = vi.fn();

  beforeEach(() => {
    vi.clearAllMocks();
    useOverlayHubStore.setState({
      currentFrogMessage: undefined,
      isFrogShowing: false,
      frogMessages: [],
    });
    useFrogPrizesStore.setState({
      prizes: [
        { id: "7", image: "https://example.test/frog.jpg", text: "Квакша" },
      ],
      status: "ready",
      error: null,
      loadPrizes: vi.fn(async () => {}),
      shuffle,
    } as never);
    useTwitchStore.setState({ sendMsgToPyrokxnezxz: sendMessage } as never);
  });

  it("renders nothing without a current frog", () => {
    render(<FrogAlerts />);
    expect(screen.queryByTestId("frog-roulette")).not.toBeInTheDocument();
    expect(screen.queryByTestId("frog-alert-user-row")).not.toBeInTheDocument();
  });

  it("shows roulette for a current frog with a matching prize", () => {
    useOverlayHubStore.setState({ currentFrogMessage: message as never });
    render(<FrogAlerts />);
    expect(screen.getByTestId("frog-roulette")).toBeTruthy();
  });

  it("shows result after roulette completes", async () => {
    useOverlayHubStore.setState({ currentFrogMessage: message as never });
    render(<FrogAlerts />);
    await act(async () => {
      screen.getByRole("button", { name: "complete roulette" }).click();
    });
    expect(screen.queryByTestId("frog-roulette")).not.toBeInTheDocument();
    expect(screen.getByTestId("frog-alert-user-row")).toBeTruthy();
    expect(screen.getByText("FROGFAN")).toBeTruthy();
    expect(screen.getByTestId("frog-alert-avatar")).toHaveAttribute(
      "src",
      "https://example.test/frog.png"
    );
  });

  it("shows catalog error text when prizes failed to load", () => {
    useFrogPrizesStore.setState({
      prizes: [],
      status: "error",
      error: "network",
    } as never);
    useOverlayHubStore.setState({ currentFrogMessage: message as never });
    render(<FrogAlerts />);
    expect(screen.getByText("Ошибка загрузки рулетки Frog...")).toBeTruthy();
  });

  it("dequeues current frog on thumbnail error", async () => {
    useOverlayHubStore.setState({ currentFrogMessage: message as never });
    const { container } = render(<FrogAlerts />);
    await act(async () => {
      screen.getByRole("button", { name: "complete roulette" }).click();
    });
    const thumbnail = container.querySelector(
      '[id="7"] img'
    ) as HTMLImageElement;
    expect(thumbnail).toBeInTheDocument();
    await act(async () => {
      fireEvent.error(thumbnail);
    });
    expect(useOverlayHubStore.getState().currentFrogMessage).toBeUndefined();
  });

  it("announce callback hides the announce", async () => {
    render(<FrogAlerts />);
    await act(async () => {
      screen.getByTestId("announce-done").click();
    });
    expect(screen.queryByTestId("announce-done")).not.toBeInTheDocument();
  });

  it("thumbnail load: sends message, then dequeues and shuffles after exit animation", async () => {
    vi.useFakeTimers();
    try {
      const localShuffle = vi.fn();
      useFrogPrizesStore.setState({ shuffle: localShuffle } as never);
      useOverlayHubStore.setState({ currentFrogMessage: message as never });
      const { container } = render(<FrogAlerts />);
      await act(async () => {
        screen.getByRole("button", { name: "complete roulette" }).click();
      });
      const thumbnail = container.querySelector(
        '[id="7"] img'
      ) as HTMLImageElement;
      await act(async () => {
        fireEvent.load(thumbnail);
      });
      expect(sendMessage).toHaveBeenCalledWith(
        expect.stringContaining("@FrogFan")
      );
      await act(async () => {
        vi.advanceTimersByTime(7000);
      });
      const root = container.querySelector('[id="7"]')!;
      await act(async () => {
        fireEvent.animationEnd(root);
      });
      expect(useOverlayHubStore.getState().currentFrogMessage).toBeUndefined();
      expect(localShuffle).toHaveBeenCalledTimes(1);
    } finally {
      vi.useRealTimers();
    }
  });

  it("dequeues after the 10s image-load timeout when thumbnail never loads", async () => {
    vi.useFakeTimers();
    try {
      useOverlayHubStore.setState({ currentFrogMessage: message as never });
      render(<FrogAlerts />);
      await act(async () => {
        screen.getByRole("button", { name: "complete roulette" }).click();
      });
      expect(screen.getByTestId("frog-alert-user-row")).toBeTruthy();
      await act(async () => {
        vi.advanceTimersByTime(10_000);
      });
      expect(useOverlayHubStore.getState().currentFrogMessage).toBeUndefined();
    } finally {
      vi.useRealTimers();
    }
  });

  it("skips roulette after 5s when no prize matches the frog", async () => {
    vi.useFakeTimers();
    try {
      useFrogPrizesStore.setState({
        prizes: [{ id: "999", image: "x.jpg", text: "Other" }],
        status: "ready",
      } as never);
      useOverlayHubStore.setState({ currentFrogMessage: message as never });
      render(<FrogAlerts />);
      expect(screen.queryByTestId("frog-roulette")).not.toBeInTheDocument();
      await act(async () => {
        vi.advanceTimersByTime(5000);
      });
      expect(screen.getByTestId("frog-alert-user-row")).toBeTruthy();
    } finally {
      vi.useRealTimers();
    }
  });

  it("skips roulette after 5s when the catalog failed to load", async () => {
    vi.useFakeTimers();
    try {
      useFrogPrizesStore.setState({
        prizes: [],
        status: "error",
        error: "network",
      } as never);
      useOverlayHubStore.setState({ currentFrogMessage: message as never });
      render(<FrogAlerts />);
      expect(screen.getByText("Ошибка загрузки рулетки Frog...")).toBeTruthy();
      await act(async () => {
        vi.advanceTimersByTime(5000);
      });
      expect(screen.getByTestId("frog-alert-user-row")).toBeTruthy();
    } finally {
      vi.useRealTimers();
    }
  });

  it("plays queued frogs sequentially on thumbnail errors", async () => {
    const second = {
      ...message,
      frog: { ...message.frog, pid: 8 },
    };
    useFrogPrizesStore.setState({
      prizes: [
        { id: "7", image: "https://example.test/frog.jpg", text: "Квакша" },
        { id: "8", image: "https://example.test/frog2.jpg", text: "Лягушка" },
      ],
    } as never);
    useOverlayHubStore.setState({
      currentFrogMessage: message as never,
      frogMessages: [second as never],
      isFrogShowing: true,
    });
    const { container } = render(<FrogAlerts />);

    await act(async () => {
      screen.getByRole("button", { name: "complete roulette" }).click();
    });
    await act(async () => {
      fireEvent.error(container.querySelector('[id="7"] img') as HTMLElement);
    });
    expect(useOverlayHubStore.getState().currentFrogMessage?.frog.pid).toBe(8);
    expect(screen.getByTestId("frog-roulette")).toBeTruthy();

    await act(async () => {
      screen.getByRole("button", { name: "complete roulette" }).click();
    });
    await act(async () => {
      fireEvent.error(container.querySelector('[id="8"] img') as HTMLElement);
    });
    expect(useOverlayHubStore.getState().currentFrogMessage).toBeUndefined();
    expect(useOverlayHubStore.getState().frogMessages).toHaveLength(0);
  });

  it("waits for the catalog while status is loading instead of skipping roulette", async () => {
    vi.useFakeTimers();
    try {
      useFrogPrizesStore.setState({
        prizes: [],
        status: "loading",
        error: null,
      } as never);
      useOverlayHubStore.setState({ currentFrogMessage: message as never });
      render(<FrogAlerts />);
      expect(screen.getByText("Загрузка рулетки Frog...")).toBeTruthy();
      await act(async () => {
        vi.advanceTimersByTime(5000);
      });
      expect(
        screen.queryByTestId("frog-alert-user-row")
      ).not.toBeInTheDocument();
      expect(screen.getByText("Загрузка рулетки Frog...")).toBeTruthy();
    } finally {
      vi.useRealTimers();
    }
  });
});
