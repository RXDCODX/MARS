import { fireEvent, screen } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";

import { PlayerStateStateEnum } from "@/shared/api";
import { renderWithProviders } from "@/tests/renderWithProviders";

import { usePlayerStore } from "../stores/usePlayerStore";
import { SoundRequestPlayerClassic } from "./SoundRequestPlayerClassic";

const makeItem = (id: string, trackId: string, trackName: string) =>
  ({
    id,
    trackId,
    track: {
      id: trackId,
      trackName,
      authors: ["Author"],
      duration: "00:03:00",
      url: `https://example.test/${trackId}`,
      lastTimePlays: "2026-01-01T00:00:00.000Z",
      isDeleted: false,
      createdAt: "2026-01-01T00:00:00.000Z",
      updatedAt: "2026-01-01T00:00:00.000Z",
      title: trackName,
    },
    queueOrder: 1,
    requestedByTwitchId: `user-${trackId}`,
    requestedAt: "2026-01-01T00:00:00.000Z",
  }) as never;

describe("SoundRequestPlayerClassic scroll sync", () => {
  beforeEach(() => {
    vi.spyOn(console, "error").mockImplementation(() => {});
    vi.spyOn(console, "warn").mockImplementation(() => {});
    usePlayerStore.setState({
      playerState: {
        id: "s1",
        state: PlayerStateStateEnum.Playing,
        videoState: "Video",
        isMuted: false,
        pausedByMute: false,
        volume: 50,
        currentQueueItem: makeItem("qi-1", "t1", "Current"),
      } as never,
      queue: [makeItem("qi-2", "t2", "Second")],
      history: [],
      viewMode: "default",
      actions: null,
      loading: false,
    } as never);
  });

  const scrollLists = (container: HTMLElement) =>
    [...container.querySelectorAll("div")].filter(el =>
      (el.className || "").toString().includes("scrollList")
    ) as HTMLDivElement[];

  it("скролл треков синхронизирует колонку пользователей и наоборот", () => {
    const { container } = renderWithProviders(<SoundRequestPlayerClassic />);
    expect(screen.getByTestId("obs-sr-player-desktop")).toBeTruthy();

    const [trackList, userList] = scrollLists(container);
    expect(trackList).toBeTruthy();
    expect(userList).toBeTruthy();

    trackList.scrollTop = 42;
    fireEvent.scroll(trackList);
    expect(userList.scrollTop).toBe(42);

    // программная синхронизация помечает источник: первый обратный скролл
    // только сбрасывает флаг, не синхронизируя
    userList.scrollTop = 7;
    fireEvent.scroll(userList);
    expect(trackList.scrollTop).toBe(42);

    // следующий скролл пользователей синхронизирует обратно
    userList.scrollTop = 99;
    fireEvent.scroll(userList);
    expect(trackList.scrollTop).toBe(99);

    // равное значение — ветка без синхронизации
    trackList.scrollTop = 99;
    fireEvent.scroll(trackList);
    expect(userList.scrollTop).toBe(99);
  });
});
