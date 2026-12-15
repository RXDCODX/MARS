import { describe, expect, it } from "vitest";

import { formatDateTime } from "./formatDateTime";

describe("formatDateTime", () => {
  it("возвращает прочерк для пустого значения", () => {
    expect(formatDateTime()).toBe("-");
    expect(formatDateTime("")).toBe("-");
  });

  it("форматирует дату", () => {
    expect(formatDateTime("2020-01-01T00:00:00Z")).not.toBe("-");
  });
});
