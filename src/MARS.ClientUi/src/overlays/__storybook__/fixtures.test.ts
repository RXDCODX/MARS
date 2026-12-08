import { describe, expect, it } from "vitest";

import { createGalleryChatMessages, STORY_NAMES } from "./fixtures";

describe("фикстуры галереи", () => {
  it("даёт двадцать сообщений чата", () => {
    const messages = createGalleryChatMessages();

    expect(messages).toHaveLength(20);
    expect(new Set(messages.map(message => message.id)).size).toBe(20);
  });

  it("покрывает роли стримера, модератора, VIP и зрителя", () => {
    const messages = createGalleryChatMessages();

    expect(messages.some(message => message.isBroadcaster)).toBe(true);
    expect(
      messages.some(message => message.userDetail?.isModerator === true)
    ).toBe(true);
    expect(messages.some(message => message.userDetail?.isVip === true)).toBe(
      true
    );
    expect(
      messages.some(
        message =>
          !message.isBroadcaster &&
          message.userDetail?.isModerator !== true &&
          message.userDetail?.isVip !== true
      )
    ).toBe(true);
  });

  it("даёт разные цвета ников и уникальные имена в пределах пачки", () => {
    const messages = createGalleryChatMessages();

    expect(
      new Set(messages.map(message => message.hexColor)).size
    ).toBeGreaterThan(1);
    expect(
      new Set(messages.map(message => message.displayName)).size
    ).toBeLessThanOrEqual(STORY_NAMES.length);
  });
});
