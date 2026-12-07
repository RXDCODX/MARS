import { describe, expect, it } from "vitest";

import { readHighlitePayload } from "./highlitePayload";

describe("readHighlitePayload", () => {
  it("разбирает объектную ветку с ником и цветом", () => {
    const parsed = readHighlitePayload({
      id: "message-1",
      color: "#FF7F50",
      message: {
        id: "message-1",
        userId: "1001",
        userName: "viewer",
        displayName: "Viewer",
        message: "подсвеченный текст",
        chatColor: "#FF7F50",
        isModerator: false,
        isVip: false,
        isBroadcaster: false,
      },
    });

    expect(parsed).not.toBeNull();
    expect(parsed!.id).toBe("message-1");
    expect(parsed!.color).toBe("#FF7F50");
    expect(parsed!.message.displayName).toBe("Viewer");
    expect(parsed!.message.message).toBe("подсвеченный текст");
  });

  it("берёт цвет из chatColor, если явного цвета нет", () => {
    const parsed = readHighlitePayload({
      id: "message-2",
      message: {
        userId: "1001",
        userName: "viewer",
        message: "текст",
        chatColor: "#51cf66",
      },
    });

    expect(parsed!.color).toBe("#51cf66");
  });

  it("подставляет белый, если цвета нет вовсе", () => {
    const parsed = readHighlitePayload({
      id: "message-3",
      message: { userId: "1001", userName: "viewer", message: "текст" },
    });

    expect(parsed!.color).toBe("#ffffff");
  });

  it("понимает старый строковый payload", () => {
    const parsed = readHighlitePayload({
      id: "message-4",
      color: "#845ef7",
      message: "строка вместо объекта",
    });

    expect(parsed).not.toBeNull();
    expect(parsed!.id).toBe("message-4");
    expect(parsed!.message.message).toBe("строка вместо объекта");
    expect(parsed!.message.displayName).toBe("");
    expect(parsed!.color).toBe("#845ef7");
  });

  it("возвращает null для мусора и пустого payload", () => {
    expect(readHighlitePayload(null)).toBeNull();
    expect(readHighlitePayload("строка")).toBeNull();
    expect(readHighlitePayload({})).toBeNull();
    expect(readHighlitePayload({ message: {} })).toBeNull();
    expect(readHighlitePayload({ message: "" })).toBeNull();
  });
});
