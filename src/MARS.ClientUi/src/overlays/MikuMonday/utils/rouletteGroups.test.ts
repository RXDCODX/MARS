import { describe, expect, it } from "vitest";

import type { MikuTrackDto } from "@/shared/api";

import { divideTracksIntoGroups } from "./rouletteGroups";

const track = (overrides: Partial<MikuTrackDto> = {}): MikuTrackDto => ({
  artist: "Artist",
  id: "id",
  number: 1,
  title: "Title",
  url: "url",
  ...overrides,
});

describe("rouletteGroups", () => {
  it("создаёт одну группу для малого набора", () => {
    const tracks = [
      track({ id: "1", number: 1 }),
      track({ id: "2", number: 2 }),
    ];
    const groups = divideTracksIntoGroups(tracks, tracks[0]);
    expect(groups.length).toBe(1);
    expect(groups[0].hasWinner).toBe(true);
  });

  it("создаёт несколько групп для большого набора", () => {
    const tracks = Array.from({ length: 6 }, (_, i) =>
      track({ id: String(i + 1), number: i + 1 })
    );
    const groups = divideTracksIntoGroups(tracks, tracks[0]);
    expect(groups.length).toBe(3);
  });
});
