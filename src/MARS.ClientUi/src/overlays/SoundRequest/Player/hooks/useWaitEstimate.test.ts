import { describe, expect, it } from "vitest";

import type { QueueItem } from "@/shared/api";

import {
  estimateWaitSeconds,
  formatCompactWait,
  getQueueWaitLabel,
} from "./useWaitEstimate";

const item = (id: string, queueOrder: number, duration: string): QueueItem =>
  ({
    id,
    trackId: `track-${id}`,
    queueOrder,
    requestedByTwitchId: "viewer",
    requestedAt: "2026-12-19T00:00:00Z",
    track: {
      id: `track-${id}`,
      trackName: id,
      authors: [],
      duration,
      url: "https://example.test",
      lastTimePlays: "2026-12-19T00:00:00Z",
      isDeleted: false,
      createdAt: "2026-12-19T00:00:00Z",
      updatedAt: "2026-12-19T00:00:00Z",
      title: id,
    },
  }) as unknown as QueueItem;

describe("wait time estimate", () => {
  const current = item("current", 0, "00:04:00");
  const first = item("first", 1, "00:03:00");
  const second = item("second", 2, "00:02:00");
  const history = item("history", -1, "00:05:00");
  const queue = [current, first, second, history];

  it("counts the remaining current track and tracks ahead", () => {
    expect(estimateWaitSeconds(queue, current.id, 240, 60, second)).toBe(
      180 + 180
    );
    expect(getQueueWaitLabel(queue, current, 60, first)).toBe("~3 мин");
  });

  it("returns 'сейчас' for the current item and null for history", () => {
    expect(getQueueWaitLabel(queue, current, 60, current)).toBe("сейчас");
    expect(getQueueWaitLabel(queue, current, 60, history)).toBeNull();
  });

  it("formats compact durations", () => {
    expect(formatCompactWait(40)).toBe("~40 сек");
    expect(formatCompactWait(120)).toBe("~2 мин");
    expect(formatCompactWait(3900)).toBe("~1 ч 05 мин");
  });
});
