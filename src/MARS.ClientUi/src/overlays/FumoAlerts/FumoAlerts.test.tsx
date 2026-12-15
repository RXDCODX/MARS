/* eslint-disable unicorn/no-null, unicorn/prefer-scoped-selector -- поля каталога и состояния типизированы null; у плашки нет доступного узла для миниатюры */
import { act, fireEvent, render, screen } from "@testing-library/react";
import type { ReactNode } from "react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import useFumoPrizesStore from "@/shared/stores/fumoPrizesStore";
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
    <div data-testid="fumo-roulette">
      <button type="button" onClick={callback}>
        complete roulette
      </button>
    </div>
  ),
}));

import FumoAlerts from "./FumoAlerts";

const twitchUser = {
  twitchId: "1001",
  userLogin: "fumofan",
  displayName: "FumoFan",
  profileImageUrl: "https://example.test/fumo.png",
  chatColor: "#00b894",
};

const message = {
  fumo: {
    mfcId: 1,
    name: "Fumo Cirno",
    thumbnailUrl: "https://example.test/cirno.jpg",
    character: "Cirno",
    characterTranslit: "Cirno",
    lastOrder: "2026-01-01T00:00:00.000Z",
    orderCount: 1,
    rating: 4.8,
    ratingCount: 10,
    whenAdded: "2026-01-01T00:00:00.000Z",
  },
  twitchUser,
  collectedCount: 3,
  totalCount: 10,
};

describe("FumoAlerts", () => {
  const sendMessage = vi.fn();

  beforeEach(() => {
    sendMessage.mockClear();
    useOverlayHubStore.setState({
      currentFumoMessage: undefined,
      isFumoShowing: false,
      fumoMessages: [],
    });
    useFumoPrizesStore.setState({
      prizes: [
        { id: "1", image: "https://example.test/cirno.jpg", text: "Cirno" },
      ],
      status: "ready",
      error: null,
      loadPrizes: vi.fn(async () => {}),
      shuffle: vi.fn(),
    } as never);
    useTwitchStore.setState({ sendMsgToPyrokxnezxz: sendMessage } as never);
  });

  afterEach(() => {
    useOverlayHubStore.setState({
      currentFumoMessage: undefined,
      isFumoShowing: false,
      fumoMessages: [],
    });
  });

  it("не показывает рулетку без текущего фумо", () => {
    render(<FumoAlerts />);

    expect(screen.queryByTestId("fumo-roulette")).not.toBeInTheDocument();
    expect(screen.queryByTestId("fumo-alert-user-row")).not.toBeInTheDocument();
  });

  it("показывает рулетку для полученного фумо", () => {
    useOverlayHubStore.setState({ currentFumoMessage: message as never });

    render(<FumoAlerts />);

    expect(screen.getByTestId("fumo-roulette")).toBeTruthy();
  });

  it("показывает результат после рулетки", async () => {
    useOverlayHubStore.setState({ currentFumoMessage: message as never });

    render(<FumoAlerts />);

    await act(async () => {
      screen.getByRole("button", { name: "complete roulette" }).click();
    });

    expect(screen.queryByTestId("fumo-roulette")).not.toBeInTheDocument();
    expect(screen.getByTestId("fumo-alert-user-row")).toBeTruthy();
    expect(screen.getByText("FUMOFAN")).toBeTruthy();
    expect(screen.getAllByText(/Cirno/).length).toBeGreaterThan(0);
    expect(screen.getByText("Коллекция: 3/10")).toBeTruthy();
    expect(screen.getByTestId("fumo-alert-avatar")).toHaveAttribute(
      "src",
      "https://example.test/fumo.png"
    );
  });

  it("сообщает об ошибке загрузки каталога призов", () => {
    useFumoPrizesStore.setState({
      prizes: [],
      status: "error",
      error: "network",
    } as never);
    useOverlayHubStore.setState({ currentFumoMessage: message as never });

    render(<FumoAlerts />);

    expect(screen.getByText("Ошибка загрузки рулетки Fumo...")).toBeTruthy();
  });

  it("убирает текущий фумо при ошибке миниатюры", async () => {
    useOverlayHubStore.setState({ currentFumoMessage: message as never });

    const { container } = render(<FumoAlerts />);

    await act(async () => {
      screen.getByRole("button", { name: "complete roulette" }).click();
    });

    // Миниатюра фумо — картинка внутри плашки; доступного имени у неё нет.
    const thumbnail = container.querySelector(
      '[id="1"] img'
    ) as HTMLImageElement;
    expect(thumbnail).toBeInTheDocument();

    await act(async () => {
      fireEvent.error(thumbnail);
    });

    expect(useOverlayHubStore.getState().currentFumoMessage).toBeUndefined();
  });

  it("announce callback скрывает Announce", async () => {
    render(<FumoAlerts />);
    await act(async () => {
      screen.getByTestId("announce-done").click();
    });
    expect(screen.queryByTestId("announce-done")).not.toBeInTheDocument();
  });

  it("миниатюра загрузилась: сообщение уходит, после анимации фумо убирается и шафлится", async () => {
    vi.useFakeTimers();
    try {
      const localShuffle = vi.fn();
      useFumoPrizesStore.setState({ shuffle: localShuffle } as never);
      useOverlayHubStore.setState({ currentFumoMessage: message as never });
      const { container } = render(<FumoAlerts />);
      await act(async () => {
        screen.getByRole("button", { name: "complete roulette" }).click();
      });
      const thumbnail = container.querySelector(
        '[id="1"] img'
      ) as HTMLImageElement;
      await act(async () => {
        fireEvent.load(thumbnail);
      });
      expect(sendMessage).toHaveBeenCalledWith(
        expect.stringContaining("@FumoFan")
      );
      await act(async () => {
        vi.advanceTimersByTime(7000);
      });
      const root = container.querySelector('[id="1"]')!;
      await act(async () => {
        fireEvent.animationEnd(root);
      });
      expect(useOverlayHubStore.getState().currentFumoMessage).toBeUndefined();
      expect(localShuffle).toHaveBeenCalledTimes(1);
    } finally {
      vi.useRealTimers();
    }
  });

  it("убирает фумо по таймауту 10с, если миниатюра не загрузилась", async () => {
    vi.useFakeTimers();
    try {
      useOverlayHubStore.setState({ currentFumoMessage: message as never });
      render(<FumoAlerts />);
      await act(async () => {
        screen.getByRole("button", { name: "complete roulette" }).click();
      });
      expect(screen.getByTestId("fumo-alert-user-row")).toBeTruthy();
      await act(async () => {
        vi.advanceTimersByTime(10_000);
      });
      expect(useOverlayHubStore.getState().currentFumoMessage).toBeUndefined();
    } finally {
      vi.useRealTimers();
    }
  });

  it("пропускает рулетку через 5с, если приза нет в каталоге", async () => {
    vi.useFakeTimers();
    try {
      useFumoPrizesStore.setState({
        prizes: [{ id: "999", image: "x.jpg", text: "Other" }],
        status: "ready",
      } as never);
      useOverlayHubStore.setState({ currentFumoMessage: message as never });
      render(<FumoAlerts />);
      expect(screen.queryByTestId("fumo-roulette")).not.toBeInTheDocument();
      await act(async () => {
        vi.advanceTimersByTime(5000);
      });
      expect(screen.getByTestId("fumo-alert-user-row")).toBeTruthy();
    } finally {
      vi.useRealTimers();
    }
  });

  it("пропускает рулетку через 5с при ошибке каталога", async () => {
    vi.useFakeTimers();
    try {
      useFumoPrizesStore.setState({
        prizes: [],
        status: "error",
        error: "network",
      } as never);
      useOverlayHubStore.setState({ currentFumoMessage: message as never });
      render(<FumoAlerts />);
      expect(screen.getByText("Ошибка загрузки рулетки Fumo...")).toBeTruthy();
      await act(async () => {
        vi.advanceTimersByTime(5000);
      });
      expect(screen.getByTestId("fumo-alert-user-row")).toBeTruthy();
    } finally {
      vi.useRealTimers();
    }
  });

  it("показывает фумо из очереди последовательно при ошибках миниатюр", async () => {
    const second = {
      ...message,
      fumo: { ...message.fumo, mfcId: 2, name: "Fumo Marisa" },
    };
    useFumoPrizesStore.setState({
      prizes: [
        { id: "1", image: "https://example.test/cirno.jpg", text: "Cirno" },
        { id: "2", image: "https://example.test/marisa.jpg", text: "Marisa" },
      ],
    } as never);
    useOverlayHubStore.setState({
      currentFumoMessage: message as never,
      fumoMessages: [second as never],
      isFumoShowing: true,
    });
    const { container } = render(<FumoAlerts />);

    await act(async () => {
      screen.getByRole("button", { name: "complete roulette" }).click();
    });
    await act(async () => {
      fireEvent.error(container.querySelector('[id="1"] img') as HTMLElement);
    });
    expect(useOverlayHubStore.getState().currentFumoMessage?.fumo.mfcId).toBe(
      2
    );
    expect(screen.getByTestId("fumo-roulette")).toBeTruthy();

    await act(async () => {
      screen.getByRole("button", { name: "complete roulette" }).click();
    });
    await act(async () => {
      fireEvent.error(container.querySelector('[id="2"] img') as HTMLElement);
    });
    expect(useOverlayHubStore.getState().currentFumoMessage).toBeUndefined();
    expect(useOverlayHubStore.getState().fumoMessages).toHaveLength(0);
  });

  it("ждёт каталог при статусе loading и не пропускает рулетку по таймауту", async () => {
    vi.useFakeTimers();
    try {
      useFumoPrizesStore.setState({
        prizes: [],
        status: "loading",
        error: null,
      } as never);
      useOverlayHubStore.setState({ currentFumoMessage: message as never });
      render(<FumoAlerts />);
      expect(screen.getByText("Загрузка рулетки Fumo...")).toBeTruthy();
      await act(async () => {
        vi.advanceTimersByTime(5000);
      });
      expect(
        screen.queryByTestId("fumo-alert-user-row")
      ).not.toBeInTheDocument();
      expect(screen.getByText("Загрузка рулетки Fumo...")).toBeTruthy();
    } finally {
      vi.useRealTimers();
    }
  });
});
