import { describe, expect, it } from "vitest";

import { parseTinyAsrEvents } from "./tiny-asr-events";

describe("parseTinyAsrEvents", () => {
  it("parses commit, replace and partial events", () => {
    const json = JSON.stringify([
      {
        type: "commit",
        words: [
          { text: "Привет,", start: 0.1, end: 0.4 },
          { text: "мир", start: 0.5, end: 0.8, join: true },
        ],
      },
      { type: "replace", words: [{ text: "Готово", start: 1, end: 2 }] },
      {
        type: "partial",
        open: [{ text: "как", start: 0.9, end: 1.1 }],
        tail: [{ text: "дела", start: 1.2, end: 1.5 }],
      },
    ]);

    expect(parseTinyAsrEvents(json)).toEqual([
      {
        type: "commit",
        words: [
          { text: "Привет,", start: 0.1, end: 0.4 },
          { text: "мир", start: 0.5, end: 0.8, join: true },
        ],
      },
      {
        type: "replace",
        words: [{ text: "Готово", start: 1, end: 2 }],
      },
      {
        type: "partial",
        open: [{ text: "как", start: 0.9, end: 1.1 }],
        tail: [{ text: "дела", start: 1.2, end: 1.5 }],
      },
    ]);
  });

  it("drops eou and unknown events", () => {
    const json = JSON.stringify([
      { type: "eou", at: 3.1, p: 0.93 },
      { type: "unknown", words: [] },
      { type: "commit", words: [{ text: "да", start: 0, end: 0.2 }] },
    ]);

    expect(parseTinyAsrEvents(json)).toEqual([
      { type: "commit", words: [{ text: "да", start: 0, end: 0.2 }] },
    ]);
  });

  it("ignores malformed event entries and non-array word lists", () => {
    expect(
      parseTinyAsrEvents(
        JSON.stringify([
          undefined,
          1,
          "x",
          { type: "commit", words: "bad" },
          { type: "partial", open: {}, tail: undefined },
        ])
      )
    ).toEqual([
      { type: "commit", words: [] },
      { type: "partial", open: [], tail: [] },
    ]);
  });

  it("replaces non-finite timings with zero", () => {
    expect(
      parseTinyAsrEvents(
        JSON.stringify([
          {
            type: "commit",
            words: [{ text: "a", start: NaN, end: Infinity }],
          },
        ])
      )
    ).toEqual([{ type: "commit", words: [{ text: "a", start: 0, end: 0 }] }]);
  });

  it("handles empty input and malformed words safely", () => {
    expect(parseTinyAsrEvents("")).toEqual([]);
    expect(parseTinyAsrEvents("[]")).toEqual([]);
    expect(parseTinyAsrEvents("{}")).toEqual([]);
    expect(
      parseTinyAsrEvents(
        JSON.stringify([
          {
            type: "commit",
            words: [
              0,
              { text: 123 },
              { text: "ок", start: "bad", end: "bad", join: "yes" },
            ],
          },
        ])
      )
    ).toEqual([{ type: "commit", words: [{ text: "ок", start: 0, end: 0 }] }]);
  });
});
