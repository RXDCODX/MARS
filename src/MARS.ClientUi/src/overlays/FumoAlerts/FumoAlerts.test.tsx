/* eslint-disable unicorn/filename-case, unicorn/no-null, unicorn/prefer-scoped-selector -- имя файла повторяет компонент; поля каталога и состояния типизированы null; у плашки нет доступного узла для миниатюры */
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
  default: () => {},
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
});
