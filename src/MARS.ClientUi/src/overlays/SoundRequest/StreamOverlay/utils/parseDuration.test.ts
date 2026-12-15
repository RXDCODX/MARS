import { describe, expect, it } from "vitest";

import { parseDurationToSeconds } from "./parseDuration";

describe("parseDurationToSeconds", () => {
  it("парсит mm:ss и hh:mm:ss", () => {
    expect(parseDurationToSeconds("3:30")).toBe(210);
    expect(parseDurationToSeconds("1:02:03")).toBe(3723);
    expect(parseDurationToSeconds("0:00")).toBe(0);
  });

  it("парсит ISO8601 PT", () => {
    expect(parseDurationToSeconds("PT1H2M3S")).toBe(3723);
    expect(parseDurationToSeconds("PT45S")).toBe(45);
    expect(parseDurationToSeconds("PT2M")).toBe(120);
  });

  it("возвращает 0 для пустых и невалидных значений", () => {
    expect(parseDurationToSeconds()).toBe(0);
    expect(parseDurationToSeconds("")).toBe(0);
    expect(parseDurationToSeconds("abc")).toBe(0);
    expect(parseDurationToSeconds("PT")).toBe(0);
  });
});
