import "@testing-library/jest-dom/vitest";

import { fireEvent, screen, within } from "@testing-library/react";
import { beforeEach, describe, expect, it } from "vitest";

import { renderWithProviders } from "@/tests/renderWithProviders";

import { SoundRequestPlayerClassic } from "./Classic/SoundRequestPlayerClassic";
import { SoundRequestPlayerMobile } from "./Mobile/SoundRequestPlayerMobile";
import {
  StreamerConsoleViewMode,
  usePlayerStore,
} from "./stores/usePlayerStore";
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

const platformOf = (element: Element) =>
  within(element as HTMLElement).getByTestId("track-platform").dataset.platform;

const firstPlatformOf = (element: Element) =>
  within(element as HTMLElement).getAllByTestId("track-platform")[0]!.dataset
    .platform;

const renderedPlatforms = () =>
  new Set(
    screen.getAllByTestId("track-platform").map(badge => badge.dataset.platform)
  );

const renderedPlatformsOf = (element: Element) =>
  new Set(
    within(element as HTMLElement)
      .getAllByTestId("track-platform")
      .map(badge => badge.dataset.platform)
  );

beforeEach(() => {
  seedPlayerStore();
  usePlayerStore.setState({ viewMode: StreamerConsoleViewMode.Default });
});

describe("Метка платформы трека на всех раскладках", () => {
  it("classic: текущий трек, очередь и история", () => {
    usePlayerStore.setState({ viewMode: StreamerConsoleViewMode.WithHistory });
    renderWithProviders(<SoundRequestPlayerClassic />);

    expect(platformOf(screen.getByTestId("track-item-track-1"))).toBe(
      "youtube"
    );
    expect(platformOf(screen.getByTestId("track-item-track-3"))).toBe(
      "soundcloud"
    );
    expect(platformOf(screen.getByTestId("track-item-track-4"))).toBe(
      "yandexmusic"
    );
    expect(platformOf(screen.getByTestId("track-item-track-10"))).toBe(
      "soundcloud"
    );
    expect(renderedPlatforms()).toEqual(
      new Set(["youtube", "soundcloud", "yandexmusic"])
    );
  });

  it("rail: текущий трек, очередь, история и «Далее»", () => {
    renderWithProviders(<SoundRequestPlayerRail />);

    const hero = screen.getByRole("heading", {
      level: 1,
      name: "Nightcall",
    }).parentElement!;
    expect(platformOf(hero)).toBe("youtube");
    expect(platformOf(screen.getByTestId("rail-row-queue-3"))).toBe(
      "soundcloud"
    );
    expect(platformOf(screen.getByTestId("rail-row-queue-4"))).toBe(
      "yandexmusic"
    );

    const next = screen.getByRole("complementary", {
      name: "Что играет дальше",
    });
    expect(renderedPlatformsOf(next)).toEqual(
      new Set(["youtube", "soundcloud", "yandexmusic"])
    );

    fireEvent.click(screen.getByRole("button", { name: /История/ }));
    expect(platformOf(screen.getByTestId("rail-row-queue-10"))).toBe(
      "soundcloud"
    );
  });

  it("tabbed: текущий, recent, next, очередь, история и док", () => {
    renderWithProviders(<SoundRequestPlayerTabbed />);

    const stageInfo = screen.getByRole("heading", {
      level: 1,
      name: "Nightcall",
    }).parentElement!;
    expect(firstPlatformOf(stageInfo)).toBe("youtube");
    expect(renderedPlatforms()).toEqual(
      new Set(["youtube", "soundcloud", "yandexmusic"])
    );

    const recent = screen.getByRole("heading", {
      name: "Недавно играли",
    }).parentElement!;
    expect(renderedPlatformsOf(recent)).toEqual(
      new Set(["youtube", "soundcloud", "yandexmusic"])
    );

    const dock = screen.getByLabelText("Мини-плеер");
    expect(platformOf(dock)).toBe("youtube");

    fireEvent.click(screen.getByRole("tab", { name: /Очередь/ }));
    expect(platformOf(screen.getByTestId("tabbed-row-queue-3"))).toBe(
      "soundcloud"
    );
    expect(platformOf(screen.getByTestId("tabbed-row-queue-4"))).toBe(
      "yandexmusic"
    );

    fireEvent.click(screen.getByRole("tab", { name: /История/ }));
    expect(platformOf(screen.getByTestId("tabbed-history-queue-10"))).toBe(
      "soundcloud"
    );
  });

  it("deck: текущий дек, очередь-карточка и cue list", () => {
    renderWithProviders(<SoundRequestPlayerDeck />);

    const deckMeta = screen.getByRole("heading", {
      level: 1,
      name: "Nightcall",
    }).parentElement!;
    expect(platformOf(deckMeta)).toBe("youtube");
    expect(
      screen.getByRole("heading", { level: 2, name: "Плачу на техно" })
    ).toBeInTheDocument();
    expect(renderedPlatforms()).toEqual(
      new Set(["youtube", "soundcloud", "yandexmusic"])
    );
    expect(platformOf(screen.getByTestId("deck-row-queue-3"))).toBe(
      "soundcloud"
    );
    expect(platformOf(screen.getByTestId("deck-row-queue-4"))).toBe(
      "yandexmusic"
    );
  });

  it("bento: текущий, очередь, история и «Далее»", () => {
    renderWithProviders(<SoundRequestPlayerBento />);

    const nowTile = screen.getByRole("heading", {
      level: 1,
      name: "Nightcall",
    }).parentElement!;
    expect(firstPlatformOf(nowTile)).toBe("youtube");
    expect(platformOf(screen.getByTestId("bento-row-queue-3"))).toBe(
      "soundcloud"
    );
    expect(platformOf(screen.getByTestId("bento-row-queue-4"))).toBe(
      "yandexmusic"
    );
    const history = screen.getByLabelText("История");
    expect(platformOf(screen.getByText("Sonne").closest("li")!)).toBe(
      "soundcloud"
    );
    expect(renderedPlatformsOf(history)).toEqual(
      new Set(["youtube", "soundcloud", "yandexmusic"])
    );
    const next = screen.getByLabelText("Далее");
    expect(renderedPlatformsOf(next)).toEqual(
      new Set(["youtube", "soundcloud", "yandexmusic"])
    );
  });

  it("fanzine: lead, очередь и история", () => {
    seedPlayerStore({
      queue: [queueFixture[1]!, ...queueFixture.slice(2)],
    });
    renderWithProviders(<SoundRequestPlayerFanzine />);

    const lead = screen.getByRole("heading", {
      level: 1,
      name: "Nightcall",
    }).parentElement!;
    expect(firstPlatformOf(lead)).toBe("youtube");
    expect(platformOf(screen.getByTestId("fanzine-row-queue-3"))).toBe(
      "soundcloud"
    );
    expect(platformOf(screen.getByTestId("fanzine-row-queue-4"))).toBe(
      "yandexmusic"
    );
    expect(platformOf(screen.getByText("Sonne").closest("li")!)).toBe(
      "soundcloud"
    );
    const pullQuote = screen.getByText(/^Далее:/).closest("blockquote")!;
    expect(platformOf(pullQuote)).toBe("soundcloud");
  });

  it("fanzine: без следующего трека в pullQuote метки нет", () => {
    seedPlayerStore({
      playerState: emptyPlayerStateFixture,
      queue: [],
      history: [],
    });
    renderWithProviders(<SoundRequestPlayerFanzine />);

    const pullQuote = screen
      .getByText(/Самое время позвать/)
      .closest("blockquote")!;
    expect(
      within(pullQuote).queryByTestId("track-platform")
    ).not.toBeInTheDocument();
  });

  it("hud: текущий, next readout и поток очереди", () => {
    renderWithProviders(<SoundRequestPlayerHud />);

    const targetPanel = screen.getByRole("heading", {
      level: 1,
      name: "Nightcall",
    }).parentElement!;
    expect(platformOf(targetPanel)).toBe("youtube");
    expect(platformOf(screen.getByTestId("hud-row-queue-3"))).toBe(
      "soundcloud"
    );
    expect(platformOf(screen.getByTestId("hud-row-queue-4"))).toBe(
      "yandexmusic"
    );
    expect(renderedPlatforms()).toEqual(
      new Set(["youtube", "soundcloud", "yandexmusic"])
    );
  });

  it("mobile: текущий трек и очередь", () => {
    renderWithProviders(<SoundRequestPlayerMobile />);

    const root = screen.getByTestId("obs-sr-player-mobile");
    expect(renderedPlatformsOf(root)).toEqual(
      new Set(["youtube", "soundcloud", "yandexmusic"])
    );
    const currentTrack = screen.getByText("Nightcall").closest("div")!;
    expect(platformOf(currentTrack)).toBe("youtube");
  });
});
