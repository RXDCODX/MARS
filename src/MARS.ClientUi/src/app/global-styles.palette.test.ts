import { describe, expect, it } from "vitest";

import {
  readGlobalStylesSource,
  readSiteColorVariables,
} from "@/tests/themeColors";

/**
 * Контракт `global.scss`.
 *
 * jsdom не загружает стили, поэтому единственный честный способ проверить, что
 * тёмная тема вообще существует, — разобрать сам файл. Если переменная есть
 * только в `:root`, то в `[data-theme="dark"]` она унаследуется светлой, и
 * «переключение темы» ничего не изменит. Этот тест ловит именно такой разрыв.
 */

// Ядро палитры: цвета, на которые опираются страницы и оверлеи. Список
// фиксированный, потому что проверка «все значения разные» на всей палитре
// была бы ложной — часть токенов (тени, градиент) совпадает намеренно.
const CORE_PALETTE = [
  "--site-text-primary",
  "--site-text-secondary",
  "--site-text-accent",
  "--site-bg-primary",
  "--site-bg-card",
  "--site-bg-tertiary",
  "--site-border-primary",
  "--site-border-secondary",
] as const;

describe("global.scss: светлая и тёмная палитры", () => {
  it("объявляет каждую переменную --site-* в обоих блоках", () => {
    const { light, dark } = readSiteColorVariables();

    const lightOnly = Object.keys(light).filter(
      name => !Object.hasOwn(dark, name)
    );
    const darkOnly = Object.keys(dark).filter(
      name => !Object.hasOwn(light, name)
    );

    expect(lightOnly).toEqual([]);
    expect(darkOnly).toEqual([]);
    expect(Object.keys(light)).toHaveLength(Object.keys(dark).length);
  });

  it("содержит достаточно переменных, чтобы контракт не был пустым", () => {
    const { light, dark } = readSiteColorVariables();

    // 40 переменных в каждом блоке на момент написания; порог ниже, чтобы
    // добавление новых токенов не требовало правки теста.
    expect(Object.keys(light).length).toBeGreaterThanOrEqual(30);
    expect(Object.keys(dark).length).toBeGreaterThanOrEqual(30);
  });

  it("меняет ядро палитры между светлой и тёмной темой", () => {
    const { light, dark } = readSiteColorVariables();

    for (const name of CORE_PALETTE) {
      expect(light[name], `светлое значение ${name}`).toBeTruthy();
      expect(dark[name], `тёмное значение ${name}`).toBeTruthy();
      expect(dark[name], `${name} обязан отличаться в тёмной теме`).not.toBe(
        light[name]
      );
    }

    expect(light).not.toEqual(dark);
  });

  it("привязывает цвета к data-theme, который пишет ThemeProvider", () => {
    const source = readGlobalStylesSource();

    // Селектор тёмной темы — это ровно то, что `ThemeContext` выставляет на
    // `document.body.dataset.theme`. Если атрибут переименуют, темная тема
    // перестанет применяться, а сам тест на DOM останется зелёным.
    expect(source).toContain('[data-theme="dark"]');
    expect(source).toContain("--site-text-primary");
  });

  it("красит body семантическими переменными, а не жёсткими цветами", () => {
    const source = readGlobalStylesSource();
    const bodyStart = source.indexOf("\nbody {");
    const bodyBlock = source.slice(bodyStart, source.indexOf("\n}", bodyStart));

    expect(bodyBlock).toContain("color: var(--site-text-primary)");
    expect(bodyBlock).toContain("background-color: var(--site-bg-primary)");
  });
});
