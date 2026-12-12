/* eslint-disable unicorn/filename-case -- имя файла описывает компонент-пробник */
import { waitFor } from "@testing-library/react";
import { afterEach, describe, expect, it } from "vitest";

import {
  readThemeDom,
  renderTokenProbe,
  resetThemeEnvironment,
  TOKEN_KEYS,
} from "@/tests/themeColors";

/**
 * Интеграция темы и AntD-токенов.
 *
 * `theme.useToken()` читается внутри настоящего `Providers`, поэтому тест
 * проверяет тот же путь, что и `StatusCard`: `ThemeProvider` → `ConfigProvider`
 * → токены. jsdom не вычисляет CSS, но токены — это обычные значения в памяти,
 * поэтому сравнение светлого и тёмного наборов честное.
 */

afterEach(() => {
  resetThemeEnvironment();
});

const PALETTE_KEYS = [
  "colorPrimary",
  "colorBgContainer",
  "colorText",
  "colorBorder",
] as const;

describe("AntD-токены внутри Providers", () => {
  it("отдаёт заполненный снимок токенов, а не пустые атрибуты", () => {
    const probe = renderTokenProbe({ mode: "light" });
    const tokens = probe.read();

    for (const key of TOKEN_KEYS) {
      expect(tokens[key], `токен ${key}`).toBeTruthy();
    }
    expect(tokens.resolvedTheme).toBe("light");
  });

  it("различает светлую и тёмную палитру по ключевым токенам", () => {
    const lightProbe = renderTokenProbe({ mode: "light" });
    const light = lightProbe.read();
    lightProbe.unmount();

    const darkProbe = renderTokenProbe({ mode: "dark" });
    const dark = darkProbe.read();

    for (const key of PALETTE_KEYS) {
      expect(dark[key], `${key} обязан отличаться`).not.toBe(light[key]);
    }

    expect(light.resolvedTheme).toBe("light");
    expect(dark.resolvedTheme).toBe("dark");
  });

  it("переносит разрешённую тему в атрибуты документа", () => {
    renderTokenProbe({ mode: "dark" });

    const dom = readThemeDom();
    expect(dom.documentTheme).toBe("dark");
    expect(dom.bodyTheme).toBe("dark");
    expect(dom.storedPreference).toBe("dark");
  });

  it("применяет nord из конфигурации стилей, не меняя светлую тему", async () => {
    const probe = renderTokenProbe({ mode: "light", antdStyle: "nord" });

    await waitFor(() => {
      // AntD нормализует цвет к нижнему регистру.
      expect(probe.read().colorPrimary.toLowerCase()).toBe("#5e81ac");
    });

    expect(probe.read().resolvedTheme).toBe("light");
    expect(readThemeDom().bodyTheme).toBe("light");
  });

  it("geek переводит светлую тему в тёмную и берёт свою палитру", async () => {
    const minimalProbe = renderTokenProbe({ mode: "dark" });
    const minimalDark = minimalProbe.read();
    minimalProbe.unmount();

    const geekProbe = renderTokenProbe({ mode: "light", antdStyle: "geek" });

    await waitFor(() => {
      expect(geekProbe.read().resolvedTheme).toBe("dark");
    });

    const geek = geekProbe.read();
    // Алгоритм AntD выводит из seed-цвета собственные значения, поэтому
    // сравниваем набор с минимальной тёмной темой, а не с литералом из
    // `geekTheme.ts`.
    expect(geek.colorPrimary).not.toBe(minimalDark.colorPrimary);
    expect(geek.colorText).not.toBe(minimalDark.colorText);
    expect(geek.colorBgBase).not.toBe(minimalDark.colorBgBase);
    expect(readThemeDom().bodyTheme).toBe("dark");
    expect(readThemeDom().storedPreference).toBe("dark");
  });
});
