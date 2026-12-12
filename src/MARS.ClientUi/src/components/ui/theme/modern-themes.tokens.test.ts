import { renderHook } from "@testing-library/react";
import type { ConfigProviderProps } from "antd";
import { theme } from "antd";
import { describe, expect, it } from "vitest";

import { useGeekTheme } from "./themes/geekTheme";
import { useMinimalTheme } from "./themes/minimal-theme";
import { useModernTheme } from "./themes/modernThemes";

/**
 * Декоративные стили и их палитры.
 *
 * `nord` (семейство `MODERN_ANTD_STYLES`) и `geek` — разные ветки
 * `useAntdTheme`, и обе обязаны давать собственные цвета. Иначе выбор стиля
 * менял бы только радиусы, а «оформление» оставалось бы прежним.
 */

type ThemeToken = NonNullable<
  NonNullable<ConfigProviderProps["theme"]>["token"]
>;

const tokensOf = (properties: ConfigProviderProps): ThemeToken => {
  const token = properties.theme?.token;

  if (!token) {
    throw new Error("стиль вернул конфигурацию без токенов");
  }

  return token;
};

const minimalLight = () =>
  tokensOf(renderHook(() => useMinimalTheme(false)).result.current);

describe("useModernTheme: nord", () => {
  it("даёт собственный светлый акцент и фон", () => {
    const nord = tokensOf(
      renderHook(() => useModernTheme("nord", false)).result.current
    );
    const minimal = minimalLight();

    expect(nord.colorPrimary).toBe("#5E81AC");
    expect(nord.colorBgContainer).toBe("#FFFFFF");
    expect(nord.colorPrimary).not.toBe(minimal.colorPrimary);
  });

  it("переключает палитру и алгоритм вместе с темой", () => {
    const light = renderHook(() => useModernTheme("nord", false)).result
      .current;
    const dark = renderHook(() => useModernTheme("nord", true)).result.current;

    expect(tokensOf(light).colorPrimary).toBe("#5E81AC");
    expect(tokensOf(dark).colorPrimary).toBe("#88C0D0");
    expect(light.theme?.algorithm).toBe(theme.defaultAlgorithm);
    expect(dark.theme?.algorithm).toBe(theme.darkAlgorithm);
  });
});

describe("декоративные стили не делят одну палитру", () => {
  it("sakura и nord различаются акцентом", () => {
    const nord = tokensOf(
      renderHook(() => useModernTheme("nord", false)).result.current
    );
    const sakura = tokensOf(
      renderHook(() => useModernTheme("sakura", false)).result.current
    );

    expect(sakura.colorPrimary).toBe("#D65A83");
    expect(sakura.colorPrimary).not.toBe(nord.colorPrimary);
    expect(sakura.colorBgBase).not.toBe(nord.colorBgBase);
  });
});

describe("useGeekTheme", () => {
  it("всегда использует тёмный алгоритм и свою неоновую палитру", () => {
    const forLightTheme = renderHook(() => useGeekTheme(false)).result.current;
    const forDarkTheme = renderHook(() => useGeekTheme(true)).result.current;

    expect(forLightTheme.theme?.algorithm).toBe(theme.darkAlgorithm);
    expect(forDarkTheme.theme?.algorithm).toBe(theme.darkAlgorithm);

    const geek = tokensOf(forLightTheme);
    expect(geek.colorPrimary).toBe("#39ff14");
    expect(geek.colorBgBase).toBe("#0a0a0a");
    expect(geek.colorPrimary).not.toBe(minimalLight().colorPrimary);
  });
});
