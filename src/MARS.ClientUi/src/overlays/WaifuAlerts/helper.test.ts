import { describe, expect, it } from "vitest";

import {
  getHusbandText,
  getMarriageDisplayText,
  getMergeCongratulationText,
  getMergeMarriageText,
  getText,
  getTitle,
  shuffleArray,
  type WaifuAlertProps,
} from "./helper";

const props = (overrides: Partial<WaifuAlertProps> = {}): WaifuAlertProps =>
  ({
    displayName: "Viewer",
    waifu: {
      name: "Rem",
      anime: "Re:Zero",
      manga: "",
      isAdded: false,
      isMerged: false,
      isPrivated: true,
      shikiId: 42,
    },
    ...overrides,
  }) as WaifuAlertProps;

describe("WaifuAlerts helper", () => {
  it("shuffleArray сохраняет все элементы", () => {
    const input = [1, 2, 3, 4, 5];
    const result = shuffleArray(input);
    expect([...result].sort((a, b) => a - b)).toEqual(input);
    expect(shuffleArray([])).toEqual([]);
  });

  it("getText по флагам вайфу", () => {
    expect(getText(props())).toContain("тебе выпал(-а) Rem");
    expect(
      getText(
        props({
          waifu: { name: "Rem", isAdded: true } as never,
        })
      )
    ).toContain("ты добавил Rem");
    expect(
      getText(
        props({
          waifu: { name: "Rem", isMerged: true } as never,
        })
      )
    ).toContain("поженился с Rem");
  });

  it("getTitle предпочитает аниме, затем мангу", () => {
    expect(getTitle(props())).toBe("из аниме Re:Zero");
    expect(
      getTitle(
        props({
          waifu: { name: "Rem", anime: " ", manga: "Manga X" } as never,
        })
      )
    ).toBe("из манги Manga X");
    expect(getTitle(props({ waifu: { name: "Rem" } as never }))).toBe(
      "произведение неизвестно"
    );
  });

  it("тексты свадьбы", () => {
    expect(getMergeCongratulationText(props())).toContain("поженился с Rem");
    expect(getMarriageDisplayText(props())).toContain("уже в браке с Rem");
  });

  it("getMergeMarriageText без даты пуст, с датой содержит длительность", () => {
    expect(getMergeMarriageText(props())).toBe("");
    const longAgo = new Date(Date.now() - 400 * 24 * 3600 * 1000).toISOString();
    const text = getMergeMarriageText(
      props({
        waifuHusband: { whenPrivated: longAgo } as never,
      })
    );
    expect(text).toMatch(/^уже /);
    expect(text).toContain("год");
  });

  it("getHusbandText при несоответствиях пуст, при браке содержит текст", () => {
    expect(getHusbandText(props())).toBe("");
    const twoDaysAgo = new Date(
      Date.now() - 2 * 24 * 3600 * 1000
    ).toISOString();
    const text = getHusbandText(
      props({
        waifuHusband: {
          whenPrivated: twoDaysAgo,
          waifuBrideId: 42,
        } as never,
      })
    );
    expect(text).toContain("ты в браке с Rem");
  });
});
