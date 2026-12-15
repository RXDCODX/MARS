/* eslint-disable unicorn/no-null -- null в моках хаба повторяет реальные типы */
import "@testing-library/jest-dom/vitest";

import { act, fireEvent, screen, waitFor } from "@testing-library/react";
import type { ReactElement } from "react";
import { beforeEach, describe, expect, it, vi } from "vitest";

import { PlayerStateStateEnum, PlayerStateVideoStateEnum } from "@/shared/api";
import { renderWithProviders } from "@/tests/renderWithProviders";

import { useAddTrackModalStore } from "../Classic/PlayerToolbar/stores/useAddTrackModalStore";
import { SoundRequestPlayerInitializer } from "../SoundRequestPlayerInitializer";
import { usePlayerStore } from "../stores/usePlayerStore";
import { SoundRequestPlayerBento } from "./Bento/SoundRequestPlayerBento";
import { SoundRequestPlayerDeck } from "./Deck/SoundRequestPlayerDeck";
import { SoundRequestPlayerFanzine } from "./Fanzine/SoundRequestPlayerFanzine";
import { SoundRequestPlayerHud } from "./Hud/SoundRequestPlayerHud";
import { SoundRequestPlayerRail } from "./Rail/SoundRequestPlayerRail";
import { SoundRequestPlayerTabbed } from "./Tabbed/SoundRequestPlayerTabbed";

const mocks = vi.hoisted(() => ({
  showToast: vi.fn(),
  send: vi.fn(),
  release: vi.fn(),
  acquire: vi.fn(),
  start: vi.fn(),
  handlers: {
    current: null as Record<string, (payload: never) => void> | null,
  },
  stateList: vi.fn(),
  queueList: vi.fn(),
  historyList: vi.fn(),
  queueDelete: vi.fn(),
  playNowCreate: vi.fn(),
  queueReorderCreate: vi.fn(),
  searchList: vi.fn(),
  addTrackCreate: vi.fn(),
  spotifyStatus: vi.fn(),
  rootStateDetail: vi.fn(),
  rootStateCreate: vi.fn(),
}));

vi.mock("@/shared/api/realtime/hubConnections", () => ({
  soundRequestConnection: {
    acquire: mocks.acquire,
    start: mocks.start,
  },
  scoreboardConnection: {
    acquire: mocks.acquire,
    start: mocks.start,
  },
  steamConnection: {
    acquire: mocks.acquire,
    start: mocks.start,
  },
}));

vi.mock("@/shared/utils/ToastModal", async importOriginal => {
  const actual =
    await importOriginal<typeof import("@/shared/utils/ToastModal")>();
  return {
    ...actual,
    useToastModal: () => ({ showToast: mocks.showToast }),
  };
});

vi.mock("@/shared/api", async importOriginal => {
  const actual = await importOriginal<typeof import("@/shared/api")>();
  class SoundRequestStub {
    soundRequestStateList = mocks.stateList;
    soundRequestQueueList = mocks.queueList;
    soundRequestHistoryQueueItemsList = mocks.historyList;
    soundRequestQueueDelete = mocks.queueDelete;
    soundRequestPlayNowCreate = mocks.playNowCreate;
    soundRequestQueueReorderCreate = mocks.queueReorderCreate;
    soundRequestSearchList = mocks.searchList;
    soundRequestAddTrackCreate = mocks.addTrackCreate;
  }
  class SpotifyAuthStub {
    spotifyAuthStatusList = mocks.spotifyStatus;
  }
  return {
    ...actual,
    SoundRequest: SoundRequestStub,
    SpotifyAuth: SpotifyAuthStub,
  };
});

vi.mock("@/shared/api/http-clients/RootState", () => ({
  RootState: class RootStateStub {
    rootStateDetail = mocks.rootStateDetail;
    rootStateCreate = mocks.rootStateCreate;
  },
}));

const makeTrack = (id: string, trackName: string) => ({
  id,
  trackName,
  authors: ["Author"],
  duration: "PT3M00S",
  url: `https://example.test/${id}`,
  artworkUrl: `https://example.test/${id}.png`,
  videoId: `video-${id}`,
  lastTimePlays: "2026-01-01T00:00:00.000Z",
  isDeleted: false,
  createdAt: "2026-01-01T00:00:00.000Z",
  updatedAt: "2026-01-01T00:00:00.000Z",
  title: trackName,
});

const makeItem = (
  id: string,
  trackId: string,
  trackName: string,
  overrides: Record<string, unknown> = {}
) => ({
  id,
  trackId,
  track: makeTrack(trackId, trackName),
  queueOrder: 1,
  requestedByTwitchId: `user-${trackId}`,
  requestedAt: "2026-01-01T10:30:00.000Z",
  ...overrides,
});

const currentItem = makeItem("qi-current", "track-current", "Current Song");
const queueItems = [
  makeItem("qi-2", "track-2", "Second Song"),
  makeItem("qi-3", "track-3", "Third Song"),
];
const historyItems = [
  makeItem("qi-h1", "track-h1", "History One"),
  makeItem("qi-h2", "track-h2", "History Two"),
];

const makePlayerState = (overrides: Record<string, unknown> = {}) => ({
  id: "state-1",
  stateVersion: "v1",
  state: PlayerStateStateEnum.Playing,
  videoState: PlayerStateVideoStateEnum.Video,
  isMuted: false,
  pausedByMute: false,
  volume: 68,
  currentQueueItemId: "qi-current",
  currentTrackProgress: "PT1M42S",
  currentQueueItem: currentItem,
  ...overrides,
});

const ok = (data: unknown) => ({ data: { success: true, message: "", data } });

function seedEmptyMocks() {
  mocks.stateList.mockResolvedValue(
    ok(
      makePlayerState({
        state: PlayerStateStateEnum.Stopped,
        currentQueueItem: undefined,
        currentQueueItemId: undefined,
        currentTrackProgress: undefined,
      })
    )
  );
  mocks.queueList.mockResolvedValue(ok([]));
  mocks.historyList.mockResolvedValue(ok([]));
}

async function flush() {
  await act(async () => {
    await Promise.resolve();
    await Promise.resolve();
    await Promise.resolve();
  });
}

async function renderWithPlayer(ui: ReactElement) {
  const utilities = renderWithProviders(
    <SoundRequestPlayerInitializer>{ui}</SoundRequestPlayerInitializer>
  );
  await waitFor(() => expect(usePlayerStore.getState().actions).toBeTruthy());
  await waitFor(() =>
    expect(usePlayerStore.getState().playerState).toBeTruthy()
  );
  await flush();
  return utilities;
}

async function click(element: Element) {
  fireEvent.click(element);
  await flush();
}

function frontStateCall(state: unknown) {
  expect(mocks.send).toHaveBeenCalledWith(
    "FrontStateChange",
    expect.objectContaining(state as Record<string, unknown>)
  );
}

async function exerciseTransport() {
  mocks.send.mockClear();
  await click(screen.getAllByRole("button", { name: "Пауза" })[0]!);
  frontStateCall({ state: PlayerStateStateEnum.Paused });

  mocks.send.mockClear();
  await click(screen.getAllByRole("button", { name: "Остановить" })[0]!);
  frontStateCall({ state: PlayerStateStateEnum.Stopped });

  mocks.send.mockClear();
  mocks.queueList.mockClear();
  mocks.historyList.mockClear();
  await click(screen.getAllByRole("button", { name: "Предыдущий трек" })[0]!);
  expect(mocks.send).toHaveBeenCalledWith("PlayPrevious");
  await waitFor(() => expect(mocks.queueList).toHaveBeenCalled());

  mocks.send.mockClear();
  await click(screen.getAllByRole("button", { name: "Следующий трек" })[0]!);
  expect(mocks.send).toHaveBeenCalledWith("SkipTrack");
  await waitFor(() =>
    expect(mocks.historyList).toHaveBeenCalledWith({ count: 5 })
  );
}

async function exerciseVolumeAndMute(container: HTMLElement) {
  mocks.send.mockClear();
  await click(screen.getAllByRole("button", { name: "Выключить звук" })[0]!);
  frontStateCall({ isMuted: true });

  mocks.send.mockClear();
  const slider = container.querySelector<HTMLInputElement>(
    'input[type="range"]'
  );
  expect(slider).toBeTruthy();
  fireEvent.change(slider!, { target: { value: "80" } });
  await flush();
  expect(usePlayerStore.getState().volume).toBe(80);
  frontStateCall({ volume: 80 });
}

async function exerciseQueueButtons() {
  // Подъём второй позиции: qi-3 с индекса 1 на 0.
  await click(
    screen.getByRole("button", { name: /Поднять «Third Song» в очереди/ })
  );
  await waitFor(() =>
    expect(mocks.queueReorderCreate).toHaveBeenCalledWith({
      queueItemId: "qi-3",
      newPosition: 0,
    })
  );
  expect(usePlayerStore.getState().queue.map(q => q.id)).toEqual([
    "qi-3",
    "qi-2",
  ]);

  // Опускание обратно: qi-3 с индекса 0 на 1.
  mocks.queueReorderCreate.mockClear();
  await click(
    screen.getByRole("button", { name: /Опустить «Third Song» в очереди/ })
  );
  await waitFor(() =>
    expect(mocks.queueReorderCreate).toHaveBeenCalledWith({
      queueItemId: "qi-3",
      newPosition: 1,
    })
  );
  expect(usePlayerStore.getState().queue.map(q => q.id)).toEqual([
    "qi-2",
    "qi-3",
  ]);

  await click(
    screen.getByRole("button", { name: /Запустить «Second Song» сейчас/ })
  );
  await waitFor(() => expect(mocks.playNowCreate).toHaveBeenCalledWith("qi-2"));
  expect(mocks.showToast).toHaveBeenCalledWith(
    expect.objectContaining({ success: true, message: "Трек запущен" })
  );

  await click(
    screen.getByRole("button", { name: /Убрать «Second Song» из очереди/ })
  );
  await waitFor(() => expect(mocks.queueDelete).toHaveBeenCalledWith("qi-2"));
  expect(usePlayerStore.getState().queue.map(q => q.id)).toEqual(["qi-3"]);
}

async function exerciseHistoryPlayNow() {
  await click(
    screen.getByRole("button", { name: /Запустить «History One» сейчас/ })
  );
  await waitFor(() =>
    expect(mocks.playNowCreate).toHaveBeenCalledWith("qi-h1")
  );
}

async function exerciseProviderToggleByTitle() {
  const button = screen.getByTitle(/Провайдер: YouTube\. Переключить/);
  await waitFor(() => expect(button).not.toBeDisabled());
  await click(button);
  await waitFor(() =>
    expect(mocks.rootStateCreate).toHaveBeenCalledWith(
      expect.objectContaining({ value: "Spotify" })
    )
  );
  expect(mocks.spotifyStatus).toHaveBeenCalled();
}

async function expectAddTrackModalOpens(element: Element) {
  await click(element);
  expect(useAddTrackModalStore.getState().isOpen).toBe(true);
  act(() => {
    useAddTrackModalStore.getState().close();
  });
  await flush();
}

beforeEach(() => {
  vi.clearAllMocks();
  vi.spyOn(console, "log").mockImplementation(() => {});
  vi.spyOn(console, "warn").mockImplementation(() => {});
  vi.spyOn(console, "error").mockImplementation(() => {});

  mocks.handlers.current = null;
  mocks.send.mockResolvedValue(undefined);
  mocks.acquire.mockImplementation(
    (handlers: Record<string, (payload: never) => void>) => {
      mocks.handlers.current = handlers;
      return mocks.release;
    }
  );
  mocks.start.mockResolvedValue({ send: mocks.send });
  mocks.stateList.mockResolvedValue(ok(makePlayerState()));
  mocks.queueList.mockResolvedValue(ok(queueItems));
  mocks.historyList.mockResolvedValue(ok(historyItems));
  mocks.queueDelete.mockResolvedValue(ok(null));
  mocks.playNowCreate.mockResolvedValue(ok(null));
  mocks.queueReorderCreate.mockResolvedValue(ok(null));
  mocks.searchList.mockResolvedValue(ok([]));
  mocks.addTrackCreate.mockResolvedValue(ok(null));
  mocks.spotifyStatus.mockResolvedValue({
    data: { success: true, data: { isLinked: true } },
  });
  mocks.rootStateDetail.mockResolvedValue({
    data: { success: true, message: "", data: { value: "YouTube" } },
  });
  mocks.rootStateCreate.mockResolvedValue({
    data: { success: true, message: "ok", data: { value: "Spotify" } },
  });

  usePlayerStore.setState({
    playerState: null,
    queue: [],
    history: [],
    volume: 0,
    loading: false,
    actions: null,
  });
  useAddTrackModalStore.setState({ isOpen: false });
});

describe("Tabbed: взаимодействие", () => {
  it("транспорт, громкость и mute на вкладке «Сейчас» и в доке", async () => {
    const { container } = await renderWithPlayer(<SoundRequestPlayerTabbed />);
    expect(screen.getByTestId("sr-layout-tabbed")).toBeInTheDocument();
    expect(screen.getAllByText("Current Song").length).toBeGreaterThan(0);

    await exerciseTransport();
    await exerciseVolumeAndMute(container);
  });

  it("очередь: подъём, опускание, playNow и удаление строк", async () => {
    await renderWithPlayer(<SoundRequestPlayerTabbed initialTab="queue" />);
    // Док виден на вкладке очереди: пауза оттуда тоже уходит в хаб.
    mocks.send.mockClear();
    await click(screen.getAllByRole("button", { name: "Пауза" })[0]!);
    frontStateCall({ state: PlayerStateStateEnum.Paused });

    await exerciseQueueButtons();
  });

  it("невалидное requestedAt в очереди показывает прочерк", async () => {
    mocks.queueList.mockResolvedValue(
      ok([makeItem("qi-2", "track-2", "Second Song", { requestedAt: "bad" })])
    );
    await renderWithPlayer(<SoundRequestPlayerTabbed initialTab="queue" />);
    const row = screen.getByTestId("tabbed-row-qi-2");
    expect(row.textContent).toContain("—");
  });

  it("история: playNow из карточки истории", async () => {
    await renderWithPlayer(<SoundRequestPlayerTabbed initialTab="history" />);
    expect(screen.getAllByTestId(/^tabbed-history-/)).toHaveLength(2);
    await exerciseHistoryPlayNow();
  });

  it("настройки: сегменты режима показа и провайдер", async () => {
    const { container } = await renderWithPlayer(
      <SoundRequestPlayerTabbed initialTab="settings" />
    );
    mocks.send.mockClear();
    await click(screen.getByRole("button", { name: "Только аудио" }));
    frontStateCall({ videoState: PlayerStateVideoStateEnum.AudioOnly });

    mocks.send.mockClear();
    await click(screen.getByRole("button", { name: "Без видео" }));
    frontStateCall({ videoState: PlayerStateVideoStateEnum.NoVideo });

    // Слайдер настроек — первый range в DOM на этой вкладке.
    await exerciseVolumeAndMute(container);

    mocks.rootStateCreate.mockClear();
    await click(screen.getByRole("button", { name: "Spotify" }));
    await waitFor(() =>
      expect(mocks.rootStateCreate).toHaveBeenCalledWith(
        expect.objectContaining({ value: "Spotify" })
      )
    );
  });

  it("быстрые действия: переход в настройки, провайдер в шапке, добавление трека", async () => {
    await renderWithPlayer(<SoundRequestPlayerTabbed />);

    await click(screen.getByRole("button", { name: /Настройки пульта/ }));
    expect(
      screen.getByRole("heading", { level: 2, name: "Настройки пульта" })
    ).toBeInTheDocument();

    await click(screen.getByRole("tab", { name: /Сейчас/ }));
    await exerciseProviderToggleByTitle();

    await expectAddTrackModalOpens(
      screen.getAllByRole("button", { name: /Добавить трек/ })[0]!
    );
  });

  it("пауза в начальном состоянии: кнопка «Воспроизвести» шлёт Playing", async () => {
    mocks.stateList.mockResolvedValue(
      ok(makePlayerState({ state: PlayerStateStateEnum.Paused }))
    );
    await renderWithPlayer(<SoundRequestPlayerTabbed />);
    mocks.send.mockClear();
    await click(screen.getAllByRole("button", { name: "Воспроизвести" })[0]!);
    frontStateCall({ state: PlayerStateStateEnum.Playing });
  });

  it("пустой пульт: пустые очередь и история по вкладкам", async () => {
    seedEmptyMocks();
    await renderWithPlayer(<SoundRequestPlayerTabbed />);
    expect(
      screen.getByRole("heading", { level: 1, name: "Очередь пуста" })
    ).toBeInTheDocument();

    await click(screen.getByRole("tab", { name: /Очередь/ }));
    expect(
      screen.getByText(/Очередь пуста — заказы зрителей появятся здесь\./)
    ).toBeInTheDocument();

    await click(screen.getByRole("tab", { name: /История/ }));
    expect(screen.getByText(/История пуста/)).toBeInTheDocument();
  });
});

describe("Fanzine: взаимодействие", () => {
  it("транспорт, громкость, mute, режим показа и провайдер", async () => {
    const { container } = await renderWithPlayer(<SoundRequestPlayerFanzine />);
    expect(screen.getByTestId("sr-layout-fanzine")).toBeInTheDocument();

    await exerciseTransport();
    await exerciseVolumeAndMute(container);

    mocks.send.mockClear();
    await click(screen.getByTitle("Переключить режим показа"));
    frontStateCall({ videoState: PlayerStateVideoStateEnum.NoVideo });

    await exerciseProviderToggleByTitle();
    await expectAddTrackModalOpens(
      screen.getByRole("button", { name: /Добавить трек/ })
    );
  });

  it("очередь и история: все построчные действия", async () => {
    await renderWithPlayer(<SoundRequestPlayerFanzine />);
    await exerciseQueueButtons();
    await exerciseHistoryPlayNow();
  });

  it("пустой пульт показывает пустые очередь и историю", async () => {
    seedEmptyMocks();
    const { container } = await renderWithPlayer(<SoundRequestPlayerFanzine />);
    expect(container.textContent).toContain("Пока ничего не играло.");
    await exerciseVolumeAndMute(container);
  });
});

describe("Rail: взаимодействие", () => {
  it("транспорт, громкость, mute, режим показа, следующий и провайдер", async () => {
    const { container } = await renderWithPlayer(<SoundRequestPlayerRail />);
    expect(screen.getByTestId("sr-layout-rail")).toBeInTheDocument();

    await exerciseTransport();
    await exerciseVolumeAndMute(container);

    mocks.send.mockClear();
    await click(screen.getByRole("button", { name: /Режим показа: Видео/ }));
    frontStateCall({ videoState: PlayerStateVideoStateEnum.NoVideo });

    mocks.send.mockClear();
    await click(screen.getByRole("button", { name: "Следующий" }));
    expect(mocks.send).toHaveBeenCalledWith("SkipTrack");

    await exerciseProviderToggleByTitle();
    await expectAddTrackModalOpens(
      screen.getByTitle("Добавить трек в очередь")
    );
  });

  it("очередь, история (только playNow) и зрители по разделам рейла", async () => {
    await renderWithPlayer(<SoundRequestPlayerRail />);
    await exerciseQueueButtons();

    await click(screen.getByRole("button", { name: /История/ }));
    const historyRow = screen.getByTestId("rail-row-qi-h1");
    expect(historyRow.textContent).toContain("History One");
    await exerciseHistoryPlayNow();

    await click(screen.getByRole("button", { name: /Зрители/ }));
    expect(screen.getByText(/Кто заказывает/)).toBeInTheDocument();
    expect(screen.getByText("user-track-3")).toBeInTheDocument();

    await click(screen.getByRole("button", { name: /К очереди/ }));
    expect(
      screen.getByRole("heading", { level: 2, name: "Очередь запросов" })
    ).toBeInTheDocument();
  });

  it("пустой пульт: пустые очередь, история, зрители и кнопка добавления", async () => {
    seedEmptyMocks();
    await renderWithPlayer(<SoundRequestPlayerRail />);

    expect(
      screen.getByRole("heading", { level: 1, name: "Очередь пуста" })
    ).toBeInTheDocument();
    await expectAddTrackModalOpens(
      screen.getAllByRole("button", { name: /Добавить трек/ })[0]!
    );

    await click(screen.getByRole("button", { name: /История/ }));
    expect(screen.getByText(/История пуста/)).toBeInTheDocument();

    await click(screen.getByRole("button", { name: /Зрители/ }));
    expect(screen.getByText(/Пока никто не заказывал/)).toBeInTheDocument();
  });
});

describe("Bento: взаимодействие", () => {
  it("транспорт, громкость, mute, сегменты режима и провайдер", async () => {
    const { container } = await renderWithPlayer(<SoundRequestPlayerBento />);
    expect(screen.getByTestId("sr-layout-bento")).toBeInTheDocument();

    await exerciseTransport();
    await exerciseVolumeAndMute(container);

    mocks.send.mockClear();
    await click(screen.getByRole("button", { name: "Без видео" }));
    frontStateCall({ videoState: PlayerStateVideoStateEnum.NoVideo });

    mocks.send.mockClear();
    await click(screen.getByRole("button", { name: "Аудио" }));
    frontStateCall({ videoState: PlayerStateVideoStateEnum.AudioOnly });

    await exerciseProviderToggleByTitle();
    await expectAddTrackModalOpens(
      screen.getByRole("button", { name: "Добавить" })
    );
  });

  it("очередь и история: все построчные действия", async () => {
    await renderWithPlayer(<SoundRequestPlayerBento />);
    await exerciseQueueButtons();
    await exerciseHistoryPlayNow();
  });

  it("пустой пульт: плитки пусты, mute всё равно уходит в хаб", async () => {
    seedEmptyMocks();
    await renderWithPlayer(<SoundRequestPlayerBento />);
    expect(screen.getByText("Очередь пуста.")).toBeInTheDocument();
    await exerciseVolumeAndMute(document.body);
  });
});

describe("Deck: взаимодействие", () => {
  it("транспорт, фейдер, mute, режим показа, провайдер и ADD", async () => {
    const { container } = await renderWithPlayer(<SoundRequestPlayerDeck />);
    expect(screen.getByTestId("sr-layout-deck")).toBeInTheDocument();
    expect(
      screen.getByRole("heading", { level: 2, name: "Second Song" })
    ).toBeInTheDocument();

    await exerciseTransport();
    await exerciseVolumeAndMute(container);

    mocks.send.mockClear();
    await click(
      screen.getByRole("button", { name: /Режим показа: VIDEO\. Переключить/ })
    );
    frontStateCall({ videoState: PlayerStateVideoStateEnum.NoVideo });

    await exerciseProviderToggleByTitle();
    await expectAddTrackModalOpens(screen.getByRole("button", { name: "ADD" }));
  });

  it("дек B: «Играть сейчас» и Skip следующего трека", async () => {
    await renderWithPlayer(<SoundRequestPlayerDeck />);

    await click(screen.getByRole("button", { name: "Играть сейчас" }));
    await waitFor(() =>
      expect(mocks.playNowCreate).toHaveBeenCalledWith("qi-2")
    );

    mocks.send.mockClear();
    await click(screen.getByRole("button", { name: "Skip" }));
    expect(mocks.send).toHaveBeenCalledWith("SkipTrack");
  });

  it("cue list: все построчные действия", async () => {
    await renderWithPlayer(<SoundRequestPlayerDeck />);
    await exerciseQueueButtons();
  });

  it("пауза на старте и пустой дек B", async () => {
    mocks.stateList.mockResolvedValue(
      ok(makePlayerState({ state: PlayerStateStateEnum.Paused }))
    );
    await renderWithPlayer(<SoundRequestPlayerDeck />);
    expect(screen.getByText("PAUSE")).toBeInTheDocument();
    mocks.send.mockClear();
    await click(screen.getByRole("button", { name: "Воспроизвести" }));
    frontStateCall({ state: PlayerStateStateEnum.Playing });
  });

  it("пустой пульт: дек B и cue list пусты, cue-кнопки отключены", async () => {
    seedEmptyMocks();
    await renderWithPlayer(<SoundRequestPlayerDeck />);
    expect(
      screen.getByRole("heading", { level: 2, name: "Очередь пуста" })
    ).toBeInTheDocument();
    expect(
      screen.getByRole("button", { name: "Играть сейчас" })
    ).toBeDisabled();
    expect(screen.getByRole("button", { name: "Skip" })).toBeDisabled();
  });
});

describe("Hud: взаимодействие", () => {
  it("транспорт, громкость, mute, режим показа, провайдер и INJECT", async () => {
    const { container } = await renderWithPlayer(<SoundRequestPlayerHud />);
    expect(screen.getByTestId("sr-layout-hud")).toBeInTheDocument();
    expect(screen.getAllByText(/Second Song/).length).toBeGreaterThan(0);

    await exerciseTransport();
    await exerciseVolumeAndMute(container);

    mocks.send.mockClear();
    await click(
      screen.getByRole("button", { name: /Режим показа: VIDEO\. Переключить/ })
    );
    frontStateCall({ videoState: PlayerStateVideoStateEnum.NoVideo });

    const providerButton = screen.getByRole("button", { name: "YOUTUBE" });
    await waitFor(() => expect(providerButton).not.toBeDisabled());
    await click(providerButton);
    await waitFor(() =>
      expect(mocks.rootStateCreate).toHaveBeenCalledWith(
        expect.objectContaining({ value: "Spotify" })
      )
    );

    await expectAddTrackModalOpens(
      screen.getByRole("button", { name: /INJECT TRACK/ })
    );
  });

  it("поток очереди: все построчные действия", async () => {
    await renderWithPlayer(<SoundRequestPlayerHud />);
    await exerciseQueueButtons();
  });

  it("пауза на старте показывает HOLD и шлёт Playing", async () => {
    mocks.stateList.mockResolvedValue(
      ok(makePlayerState({ state: PlayerStateStateEnum.Paused }))
    );
    await renderWithPlayer(<SoundRequestPlayerHud />);
    expect(screen.getByText("HOLD")).toBeInTheDocument();
    mocks.send.mockClear();
    await click(screen.getByRole("button", { name: "Воспроизвести" }));
    frontStateCall({ state: PlayerStateStateEnum.Playing });
  });

  it("пустой пульт: поток пуст, mute всё равно уходит в хаб", async () => {
    seedEmptyMocks();
    await renderWithPlayer(<SoundRequestPlayerHud />);
    expect(screen.getByText(/ПОТОК ПУСТ/)).toBeInTheDocument();
    await exerciseVolumeAndMute(document.body);
  });
});
