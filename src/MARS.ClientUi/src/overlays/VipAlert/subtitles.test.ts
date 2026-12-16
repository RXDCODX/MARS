import { describe, expect, it } from "vitest";

import {
  findCueAtTime,
  formatCueLines,
  parseSrt,
  replaceDisplayName,
  VIP_SUBTITLES,
} from "./subtitles";

describe("VipAlert subtitles", () => {
  it("разбирает SRT ролика и сохраняет тайминги и переносы строк", () => {
    expect(VIP_SUBTITLES).toHaveLength(22);
    expect(VIP_SUBTITLES[0]).toEqual({
      startMs: 2419,
      endMs: 3837,
      lines: ["Вы все!"],
    });
    expect(VIP_SUBTITLES[12].lines).toEqual([
      "--СТАРШИЙ ЕБЛАН ТВИЧА-- {DisplayName}",
      "НАГРАДА ЗА ПОИМКУ:",
      "3 миски риса",
    ]);
  });

  it("находит реплику по времени и не показывает её вне интервала", () => {
    expect(findCueAtTime(VIP_SUBTITLES, 2418)).toBeUndefined();
    expect(findCueAtTime(VIP_SUBTITLES, 2419)?.lines).toEqual(["Вы все!"]);
    expect(findCueAtTime(VIP_SUBTITLES, 3837)).toBeUndefined();
    expect(findCueAtTime(VIP_SUBTITLES, 44_377)?.lines).toEqual([
      "«Главный еблан твича» {DisplayName}!",
    ]);
  });

  it("подставляет ник во все вхождения и сохраняет регистр", () => {
    const cue = VIP_SUBTITLES.find(subtitle => subtitle.startMs === 44_377);

    expect(cue).toBeDefined();
    expect(formatCueLines(cue!, "PyroKxnezxz")).toEqual([
      "«Главный еблан твича» PyroKxnezxz!",
    ]);
    expect(
      formatCueLines(
        { startMs: 0, endMs: 1, lines: ["{DisplayName} — {DisplayName}"] },
        "Ivan_25"
      )
    ).toEqual(["Ivan_25 — Ivan_25"]);
  });

  it("оставляет десятую реплику двумя строками", () => {
    const cue = VIP_SUBTITLES.find(subtitle => subtitle.startMs === 47_630);

    expect(formatCueLines(cue!, "PyroKxnezxz")).toEqual([
      "СТАРШИЙ ЕБЛАН",
      "PyroKxnezxz",
    ]);
  });

  it("подставляет ник буквально, не трактуя $ как замену regex", () => {
    expect(replaceDisplayName("{DisplayName}!", "$&")).toBe("$&!");
  });

  it("терпит BOM, CRLF и пропускает битые блоки", () => {
    const cues = parseSrt(
      "\u{FEFF}1\r\n00:00:01,000 --> 00:00:02,500\r\nПервая\r\n\r\n" +
        "мусор\r\n\r\n" +
        "2\r\n00:00:03,000 --> 00:00:04,000\r\n\r\n" +
        "3\r\n00:00:05,000 --> 00:00:06,000\r\nВторая\r\nТретья строка\r\n"
    );

    expect(cues).toEqual([
      { startMs: 1000, endMs: 2500, lines: ["Первая"] },
      {
        startMs: 5000,
        endMs: 6000,
        lines: ["Вторая", "Третья строка"],
      },
    ]);
  });
});
