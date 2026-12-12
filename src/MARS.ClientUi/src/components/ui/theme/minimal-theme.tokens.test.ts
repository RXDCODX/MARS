import { renderHook } from "@testing-library/react";
import type { ConfigProviderProps } from "antd";
import { theme } from "antd";
import { describe, expect, it } from "vitest";

import { useMinimalTheme } from "./themes/minimal-theme";

/**
 * Палитра минимальной темы.
 *
 * Это источник значений для `ConfigProvider`, поэтому если светлый и тёмный
 * наборы совпадут, никакой тест на DOM этого не заметит: атрибут темы
 * переключится, а цвета останутся прежними. Здесь сравниваются сами токены.
 */

type ThemeToken = NonNullable<
  NonNullable<ConfigProviderProps["theme"]>["token"]
>;

const tokensOf = (properties: ConfigProviderProps): ThemeToken => {
  const token = properties.theme?.token;

  if (!token) {
    throw new Error("useMinimalTheme вернул конфигурацию без токенов");
  }

  return token;
};

const PALETTE_KEYS = [
  "colorPrimary",
  "colorBgContainer",
  "colorText",
  "colorBorder",
] as const;

describe("useMinimalTheme", () => {
  it("даёт разные значения ядра палитры для светлой и тёмной темы", () => {
    const light = tokensOf(
      renderHook(() => useMinimalTheme(false)).result.current
    );
    const dark = tokensOf(
      renderHook(() => useMinimalTheme(true)).result.current
    );

    for (const key of PALETTE_KEYS) {
      expect(light[key], `светлый ${key}`).toBeTruthy();
      expect(dark[key], `тёмный ${key}`).toBeTruthy();
      expect(dark[key], `${key} обязан отличаться`).not.toBe(light[key]);
    }
  });

  it("переключает алгоритм AntD вместе с темой", () => {
    const light = renderHook(() => useMinimalTheme(false)).result.current;
    const dark = renderHook(() => useMinimalTheme(true)).result.current;

    expect(light.theme?.algorithm).toBe(theme.defaultAlgorithm);
    expect(dark.theme?.algorithm).toBe(theme.darkAlgorithm);
  });

  it("отдаёт семантические цвета, которыми пользуется StatusCard", () => {
    const light = tokensOf(
      renderHook(() => useMinimalTheme(false)).result.current
    );
    const dark = tokensOf(
      renderHook(() => useMinimalTheme(true)).result.current
    );

    expect(light.colorSuccess).toBe("#15803d");
    expect(dark.colorSuccess).toBe("#4ade80");
    expect(light.colorWarning).toBe("#b45309");
    expect(dark.colorWarning).toBe("#fbbf24");
    expect(light.colorError).toBe("#b91c1c");
    expect(dark.colorError).toBe("#f87171");
    expect(light.colorTextTertiary).toBe("#71717a");
    expect(dark.colorTextTertiary).toBe("#8f8f98");
  });
});
