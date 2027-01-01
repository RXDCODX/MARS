import "@testing-library/jest-dom/vitest";

import { act, screen } from "@testing-library/react";
import { describe, expect, it } from "vitest";

import type { BrowserTrackInfo } from "@/shared/api";
import { renderWithProviders } from "@/tests/renderWithProviders";

import { SoundRequestPlayerClassic } from "./Classic/SoundRequestPlayerClassic";
import { SoundRequestPlayerMobile } from "./Mobile/SoundRequestPlayerMobile";
import { usePlayerStore } from "./stores/usePlayerStore";
import {
  emptyPlayerStateFixture,
  queueFixture,
  seedPlayerStore,
} from "./Variants/__fixtures__";
import { SoundRequestPlayerBento } from "./Variants/Bento/SoundRequestPlayerBento";
import { SoundRequestPlayerDeck } from "./Variants/Deck/SoundRequestPlayerDeck";
import { SoundRequestPlayerFanzine } from "./Variants/Fanzine/SoundRequestPlayerFanzine";
import { SoundRequestPlayerHud } from "./Variants/Hud/SoundRequestPlayerHud";
import { SoundRequestPlayerRail } from "./Variants/Rail/SoundRequestPlayerRail";
import { SoundRequestPlayerTabbed } from "./Variants/Tabbed/SoundRequestPlayerTabbed";

const browserTrack = (
  overrides: Partial<BrowserTrackInfo> = {}
): BrowserTrackInfo => ({
  source: "yandex-music",
  title: "Browser Song",
  artist: "Browser Artist",
  album: "Browser Album",
  artworkUrl: "https://example.test/browser-art.jpg",
  url: "https://music.yandex.ru/album/1/track/2",
  durationSeconds: 200,
  positionSeconds: 30,
  reportedAtUtc: new Date(Date.now() - 5000).toISOString(),
  ...overrides,
});

const seedBrowserTrack = (track: BrowserTrackInfo = browserTrack()) => {
  seedPlayerStore({
    playerState: {
      ...emptyPlayerStateFixture,
      browserTrack: track,
    },
  });
};

const clearBrowserTrack = () => {
  act(() => {
    usePlayerStore.setState({ playerState: emptyPlayerStateFixture });
  });
};

const expectTrackControlsDisabled = () => {
  const buttons = screen
    .queryAllByRole("button")
    .filter(button =>
      /^(Пауза|Воспроизвести|Остановить|Предыдущий трек|Следующий трек|Skip)$/.test(
        button.getAttribute("aria-label") ?? button.textContent?.trim() ?? ""
      )
    );

  expect(buttons.length).toBeGreaterThan(0);
  for (const button of buttons) {
    expect(button).toBeDisabled();
  }
};

const expectVolumeStillUsable = () => {
  const sliders = [
    ...document.querySelectorAll<HTMLInputElement>('input[type="range"]'),
  ];
  expect(sliders.length).toBeGreaterThan(0);
  expect(sliders.some(slider => !slider.disabled)).toBe(true);
};

const PLAYER_VARIANTS = [
  {
    name: "Bento",
    Component: SoundRequestPlayerBento,
    emptyText: "Очередь пуста",
  },
  {
    name: "Deck",
    Component: SoundRequestPlayerDeck,
    emptyText: "Нет трека",
  },
  {
    name: "Fanzine",
    Component: SoundRequestPlayerFanzine,
    emptyText: "Очередь пуста",
  },
  {
    name: "Hud",
    Component: SoundRequestPlayerHud,
    emptyText: "НЕТ СИГНАЛА",
  },
  {
    name: "Rail",
    Component: SoundRequestPlayerRail,
    emptyText: "Очередь пуста",
  },
  {
    name: "Tabbed",
    Component: SoundRequestPlayerTabbed,
    emptyText: "Очередь пуста",
  },
] as const;

describe.each(PLAYER_VARIANTS)(
  "Раскладка $name и трек браузера",
  ({ Component, emptyText }) => {
    it("показывает трек браузера с бейджем, скрывает управление треком и возвращается в пустое состояние", () => {
      seedBrowserTrack();
      renderWithProviders(<Component />);

      expect(
        screen.getByRole("heading", { level: 1, name: "Browser Song" })
      ).toBeInTheDocument();
      const badges = screen.getAllByTestId("browser-track-badge");
      expect(badges.length).toBeGreaterThan(0);
      expect(badges[0]).toHaveTextContent("Браузер");
      expect(badges[0]).toHaveTextContent("Яндекс.Музыка");
      expect(screen.getAllByText(/Browser Artist/).length).toBeGreaterThan(0);
      expect(
        screen.getByRole("progressbar", { name: "Прогресс трека" })
      ).toHaveAttribute("aria-valuetext", expect.stringContaining("из 3:20"));

      expectTrackControlsDisabled();
      expectVolumeStillUsable();
      expect(
        screen.queryByText(/^(нет заказа|REQ —|no-requester)$/)
      ).not.toBeInTheDocument();

      clearBrowserTrack();

      expect(
        screen.queryByTestId("browser-track-badge")
      ).not.toBeInTheDocument();
      expect(
        screen.queryByRole("heading", { level: 1, name: "Browser Song" })
      ).not.toBeInTheDocument();
      expect(
        screen.getByRole("heading", { level: 1, name: emptyText })
      ).toBeInTheDocument();
    });
  }
);

describe("Classic и Mobile: трек браузера", () => {
  it("Classic показывает трек браузера, блокирует транспорт и сохраняет очередь", () => {
    seedBrowserTrack();
    renderWithProviders(<SoundRequestPlayerClassic />);

    expect(screen.getByText("Browser Song")).toBeInTheDocument();
    expect(screen.getByTestId("browser-track-badge")).toHaveTextContent(
      "Браузер"
    );
    expect(screen.getByText(/Browser Artist/)).toBeInTheDocument();
    expect(
      screen.getByText(queueFixture[0]!.track!.trackName)
    ).toBeInTheDocument();

    for (const testId of [
      "button-previous",
      "button-play-pause",
      "button-stop",
      "button-skip",
      "button-video-state",
    ]) {
      expect(screen.getByTestId(testId)).toBeDisabled();
    }
    expect(screen.getByTestId("button-mute")).toBeEnabled();
    expect(screen.getByTestId("player-progress")).toHaveAttribute(
      "aria-disabled",
      "true"
    );

    clearBrowserTrack();

    expect(screen.queryByText("Browser Song")).not.toBeInTheDocument();
    expect(screen.queryByTestId("browser-track-badge")).not.toBeInTheDocument();
    expect(
      screen.getByText(queueFixture[0]!.track!.trackName)
    ).toBeInTheDocument();
  });

  it("Classic возвращается к пустой оболочке при пустой очереди", () => {
    seedPlayerStore({
      playerState: {
        ...emptyPlayerStateFixture,
        browserTrack: browserTrack(),
      },
      queue: [],
      history: [],
    });
    renderWithProviders(<SoundRequestPlayerClassic />);

    expect(screen.getByText("Browser Song")).toBeInTheDocument();

    clearBrowserTrack();

    expect(screen.queryByTestId("browser-track-badge")).not.toBeInTheDocument();
    expect(screen.queryByText("Browser Song")).not.toBeInTheDocument();
    expect(screen.getByTestId("obs-sr-player-desktop")).toBeInTheDocument();
  });

  it("Mobile показывает карточку трека браузера, блокирует транспорт, громкость остаётся доступной", () => {
    seedBrowserTrack();
    renderWithProviders(<SoundRequestPlayerMobile />);

    expect(screen.getByText("Browser Song")).toBeInTheDocument();
    expect(screen.getByTestId("browser-track-badge")).toHaveTextContent(
      "Браузер"
    );
    expect(
      screen.getByText("Browser Artist · Browser Album")
    ).toBeInTheDocument();
    expect(screen.getByRole("img", { name: "Browser Song" })).toHaveAttribute(
      "src",
      "https://example.test/browser-art.jpg"
    );

    const transportButtons = screen
      .getAllByRole("button")
      .filter(button =>
        ["Пауза", "Стоп", "Пропустить трек"].includes(
          button.getAttribute("title") ?? ""
        )
      );
    expect(transportButtons.length).toBeGreaterThanOrEqual(3);
    for (const button of transportButtons) {
      expect(button).toBeDisabled();
    }

    expect(
      screen.getByRole("button", { name: /Звук вкл\.|Звук выкл\./ })
    ).toBeEnabled();
    expect(screen.getByRole("slider", { name: "Громкость" })).toBeEnabled();

    clearBrowserTrack();

    expect(screen.getByText("Нет активного трека")).toBeInTheDocument();
    expect(screen.queryByTestId("browser-track-badge")).not.toBeInTheDocument();
  });
});
