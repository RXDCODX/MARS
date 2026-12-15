import { beforeEach, describe, expect, it, vi } from "vitest";

import { logger } from "./logger";

describe("logger", () => {
  beforeEach(() => {
    vi.spyOn(console, "log").mockImplementation(() => {});
  });

  it.each([0, 1, 2, 3, 4, 5, 6])(
    "уровень %s логируется с именем и цветом",
    level => {
      logger.log(level, "hello");
      expect(console.log).toHaveBeenCalledWith(
        expect.stringContaining("%c"),
        expect.stringContaining("color:"),
        "color: inherit;",
        "hello"
      );
    }
  );

  it("неизвестный уровень", () => {
    (logger.log as (l: number, m: unknown) => void)(99, "mystery");
    expect(console.log).toHaveBeenCalledWith(
      "%cUnknown level:",
      "color: red;",
      "mystery"
    );
  });

  it("объект передаётся отдельным аргументом", () => {
    const payload = { a: 1 };
    (logger.log as (l: number, m: unknown) => void)(2, payload);
    expect(console.log).toHaveBeenCalledWith(
      expect.stringContaining("Information"),
      expect.anything(),
      payload
    );
  });

  it("JSON-строка парсится в объект", () => {
    logger.log(2, '{"x":42}');
    expect(console.log).toHaveBeenCalledWith(
      expect.stringContaining("Information"),
      expect.anything(),
      { x: 42 }
    );
  });

  it("JSON внутри строки извлекается", () => {
    logger.log(3, 'prefix {"k":"v"} suffix');
    expect(console.log).toHaveBeenCalledWith(
      expect.stringContaining("Warning"),
      expect.anything(),
      { k: "v" }
    );
  });

  it("не-строка приводится через toString, null — через String", () => {
    (logger.log as (l: number, m: unknown) => void)(2, 123);
    expect(console.log).toHaveBeenCalledWith(
      expect.anything(),
      expect.anything(),
      "color: inherit;",
      "123"
    );

    (logger.log as (l: number, m: unknown) => void)(2, null);
    expect(console.log).toHaveBeenCalledWith(
      expect.anything(),
      expect.anything(),
      "color: inherit;",
      "null"
    );
  });
});
