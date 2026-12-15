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
  default: () => null,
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
});
