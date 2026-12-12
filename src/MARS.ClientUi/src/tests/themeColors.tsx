/* eslint-disable unicorn/filename-case, react-refresh/only-export-components -- тестовый helper: имя в camelCase и побочные экспорты, HMR не участвует */
import { readFileSync } from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";

import { render, screen } from "@testing-library/react";
import { theme as antdTheme } from "antd";
import type { ReactElement } from "react";
import { useEffect } from "react";
import { vi } from "vitest";

import type { AntdStyle } from "@/components/ui";
import { useAntdStyle } from "@/components/ui";
import type { Theme } from "@/contexts/Theme";
import { useTheme } from "@/contexts/Theme";

import { Providers } from "./renderWithProviders";

/**
 * Проверки цвета темы на честных сигналах.
 *
 * jsdom не подключает `global.scss` и не вычисляет `var(--site-*)`, поэтому
 * тест не может утверждать «фон стал #fff». Вместо этого проверяется то, что
 * реально производит приложение:
 *
 * 1. `data-bs-theme` / `data-theme` / `localStorage["theme"]` — что тема
 *    доехала до DOM и переключение сохранилось;
 * 2. токены AntD через `theme.useToken()` внутри настоящего `Providers` —
 *    что светлая и тёмная палитры действительно разные;
 * 3. имена `var(--site-*)` из `useSiteColors()` плюс статическая проверка
 *    `global.scss`, что такой имя определено и в `:root`, и в тёмном блоке.
 *
 * Так «тема меняет цвета» становится проверяемым без браузера, и при этом ни
 * один тест не притворяется, что jsdom умеет CSS-каскад.
 */

const THEME_STORAGE_KEY = "theme";
const ANTD_STYLE_STORAGE_KEY = "antd-style";
const PREFERS_DARK_QUERY = "(prefers-color-scheme: dark)";

/** Разрешённая тема, которую приложение пишет в атрибуты документа. */
export type ThemeMode = "light" | "dark";

export interface MatchMediaController {
  /** Текущее «системное» предпочтение, которое видит `ThemeProvider`. */
  mediaQueryList: MediaQueryList;
  /** Меняет системное предпочтение и рассылает `change`, как это делает ОС. */
  setPreference: (isSystemDark: boolean) => void;
}

const createMediaQueryList = (
  query: string,
  isInitialMatch: boolean,
  listeners: Set<(event: MediaQueryListEvent) => void>
): MediaQueryList => {
  let isMatches = isInitialMatch;

  const list = {
    get matches() {
      return isMatches;
    },
    media: query,
    onchange: undefined,
    addEventListener: (
      type: string,
      listener: (event: MediaQueryListEvent) => void
    ) => {
      if (type === "change") listeners.add(listener);
    },
    removeEventListener: (
      _type: string,
      listener: (event: MediaQueryListEvent) => void
    ) => {
      listeners.delete(listener);
    },
    // Устаревший API, который `ThemeProvider` поддерживает для Safari < 14.
    addListener: (listener: (event: MediaQueryListEvent) => void) =>
      listeners.add(listener),
    removeListener: (listener: (event: MediaQueryListEvent) => void) =>
      listeners.delete(listener),
    dispatchEvent: () => true,
  } as unknown as MediaQueryList;

  const setMatches = (isNextMatch: boolean) => {
    isMatches = isNextMatch;
  };

  return Object.assign(list, { setMatches });
};

/**
 * Ставит `matchMedia`, который отвечает на `prefers-color-scheme` заданным
 * значением, а на служебные запросы AntD (ширины брейкпоинтов) — «не совпало»,
 * чтобы адаптивные компоненты не переключались в мобильную раскладку.
 */
export function installMatchMediaMock(
  isSystemDark: boolean
): MatchMediaController {
  const listeners = new Set<(event: MediaQueryListEvent) => void>();
  const mediaQueryList = createMediaQueryList(
    PREFERS_DARK_QUERY,
    isSystemDark,
    listeners
  );
  const neutralList = createMediaQueryList(
    "(min-width: 0px)",
    false,
    new Set()
  );

  vi.stubGlobal("matchMedia", (query: string) =>
    query.includes("prefers-color-scheme") ? mediaQueryList : neutralList
  );

  const setPreference = (isNextMatch: boolean) => {
    (
      mediaQueryList as unknown as {
        setMatches: (isNextMatch: boolean) => void;
      }
    ).setMatches(isNextMatch);
    const event = { matches: isNextMatch } as MediaQueryListEvent;
    for (const listener of listeners) {
      listener(event);
    }
  };

  return { mediaQueryList, setPreference };
}

/**
 * Сбрасывает всё, что тема могла оставить после себя: атрибуты документа,
 * ключи `localStorage` и подмену `matchMedia`.
 *
 * Вызывается в `afterEach`, чтобы следующий тест не унаследовал тёмную тему
 * от предыдущего — иначе проверка «по умолчанию светло» проходит/падает в
 * зависимости от порядка файлов.
 */
export function resetThemeEnvironment(): void {
  localStorage.removeItem(THEME_STORAGE_KEY);
  localStorage.removeItem(ANTD_STYLE_STORAGE_KEY);
  delete document.documentElement.dataset.bsTheme;
  delete document.body.dataset.theme;
  vi.unstubAllGlobals();
}

export interface RenderWithThemeOptions {
  /** Разрешённая тема; также становится предпочтением, если не задан `preference`. */
  mode?: ThemeMode;
  /** Предпочтение пользователя: `light` / `dark` / `system`. */
  preference?: Theme;
  /** Что отвечает система на `prefers-color-scheme: dark`. */
  isSystemDark?: boolean;
  /** Декоративный AntD-стиль, который выставляется уже после монтирования. */
  antdStyle?: AntdStyle;
}

/** Применяет декоративный стиль так же, как это сделал бы пользователь. */
function AntdStyleApplier({ style }: { style: AntdStyle }) {
  const { setAntdStyle } = useAntdStyle();

  useEffect(() => {
    setAntdStyle(style);
  }, [setAntdStyle, style]);

  return <></>;
}

/**
 * Рендер внутри настоящих провайдеров приложения с заданной темой.
 *
 * `preference` и `isSystemDark` разделены намеренно: «Системная» тема при
 * тёмной ОС и жёстко выбранная тёмная тема ведут себя по-разному в
 * `localStorage`, хотя в DOM дают одинаковый `data-theme`.
 */
export function renderWithTheme(
  ui: ReactElement,
  options: RenderWithThemeOptions = {}
) {
  const preference = options.preference ?? options.mode ?? "light";
  const isSystemDark = options.isSystemDark ?? preference === "dark";

  localStorage.removeItem(THEME_STORAGE_KEY);
  localStorage.removeItem(ANTD_STYLE_STORAGE_KEY);
  localStorage.setItem(THEME_STORAGE_KEY, preference);

  const matchMedia = installMatchMediaMock(isSystemDark);

  const result = render(
    <>
      {options.antdStyle ? (
        <AntdStyleApplier style={options.antdStyle} />
      ) : undefined}
      {ui}
    </>,
    { wrapper: Providers }
  );

  return { ...result, matchMedia };
}

/** Снимок того, что тема и AntD положили в DOM. */
export interface ThemeDomSnapshot {
  documentTheme: string | undefined;
  bodyTheme: string | undefined;
  storedPreference: string | null;
}

/** Читает атрибуты, на которые опираются `global.scss` и Bootstrap. */
export function readThemeDom(): ThemeDomSnapshot {
  return {
    documentTheme: document.documentElement.dataset.bsTheme,
    bodyTheme: document.body.dataset.theme,
    storedPreference: localStorage.getItem(THEME_STORAGE_KEY),
  };
}

/**
 * Ключи токенов, на которые реально опираются компоненты.
 * Список короткий намеренно: это контракт палитры, а не весь `AliasToken`.
 */
export const TOKEN_KEYS = [
  "colorPrimary",
  "colorBgContainer",
  "colorBgBase",
  "colorText",
  "colorBorder",
  "colorSuccess",
  "colorWarning",
  "colorError",
  "colorTextTertiary",
] as const;

export type TokenKey = (typeof TOKEN_KEYS)[number];

export type TokenSnapshot = Record<TokenKey, string> & {
  resolvedTheme: string;
};

const TOKEN_ATTRIBUTES: Record<TokenKey, string> = {
  colorPrimary: "data-color-primary",
  colorBgContainer: "data-color-bg-container",
  colorBgBase: "data-color-bg-base",
  colorText: "data-color-text",
  colorBorder: "data-color-border",
  colorSuccess: "data-color-success",
  colorWarning: "data-color-warning",
  colorError: "data-color-error",
  colorTextTertiary: "data-color-text-tertiary",
};

/** Пробник внутри провайдеров: складывает токены в data-атрибуты. */
function TokenProbe() {
  const { token } = antdTheme.useToken();
  const { resolvedTheme } = useTheme();

  const attributes: Record<string, string> = {
    "data-resolved-theme": resolvedTheme,
  };
  for (const key of TOKEN_KEYS) {
    attributes[TOKEN_ATTRIBUTES[key]] = token[key];
  }

  return <div data-testid="token-probe" {...attributes} />;
}

/** Читает снимок токенов из уже отрендеренного пробника. */
export function readTokenSnapshot(container?: HTMLElement): TokenSnapshot {
  const probe = container
    ? container.querySelector<HTMLElement>('[data-testid="token-probe"]')
    : screen.queryByTestId("token-probe");

  if (!probe) {
    throw new Error("TokenProbe не отрендерен: вызовите renderTokenProbe()");
  }

  const snapshot = {
    resolvedTheme: probe.dataset.resolvedTheme ?? "",
  } as TokenSnapshot;

  for (const key of TOKEN_KEYS) {
    snapshot[key] = probe.getAttribute(TOKEN_ATTRIBUTES[key]) ?? "";
  }

  return snapshot;
}

/**
 * Рендерит пробник токенов внутри `Providers`.
 *
 * `read()` читает значения из собственного контейнера, поэтому два пробника
 * (светлый и тёмный) в одном тесте не перепутаются.
 */
export function renderTokenProbe(options: RenderWithThemeOptions = {}) {
  const result = renderWithTheme(<TokenProbe />, options);

  return {
    ...result,
    read: () => readTokenSnapshot(result.container),
  };
}

/** Значения `--site-*` из двух блоков `global.scss`. */
export interface SiteColorVariables {
  light: Record<string, string>;
  dark: Record<string, string>;
}

/** Исходник `global.scss` для проверок структуры (например, правил `body`). */
export const readGlobalStylesSource = (): string =>
  readFileSync(GLOBAL_SCSS_PATH, "utf8");

const GLOBAL_SCSS_PATH = path.resolve(
  path.dirname(fileURLToPath(import.meta.url)),
  "../app/global.scss"
);

const SITE_VARIABLE_DECLARATION = /^\s*(--site-[\w-]+)\s*:\s*(.+?);\s*$/;

/** Вырезает тело CSS-блока по селектору, считая вложенные фигурные скобки. */
const extractCssBlock = (source: string, selector: string): string => {
  const selectorIndex = source.indexOf(selector);
  if (selectorIndex === -1) {
    throw new Error(`В global.scss нет блока ${selector}`);
  }

  const blockStart = source.indexOf("{", selectorIndex);
  let depth = 0;

  for (let index = blockStart; index < source.length; index += 1) {
    const character = source[index];
    if (character === "{") {
      depth += 1;
    } else if (character === "}") {
      depth -= 1;
      if (depth === 0) {
        return source.slice(blockStart + 1, index);
      }
    }
  }

  throw new Error(`Блок ${selector} в global.scss не закрыт`);
};

const parseSiteVariables = (block: string): Record<string, string> => {
  const variables: Record<string, string> = {};

  for (const line of block.split("\n")) {
    const match = SITE_VARIABLE_DECLARATION.exec(line);
    if (match) {
      variables[match[1]] = match[2].trim();
    }
  }

  return variables;
};

/**
 * Парсит `global.scss` как обычный файл.
 *
 * Это статический контракт, а не мок: оба блока обязаны существовать в
 * исходнике, иначе тема «переключилась» в DOM, но цветов для неё нет.
 */
export function readSiteColorVariables(): SiteColorVariables {
  const source = readFileSync(GLOBAL_SCSS_PATH, "utf8");

  return {
    light: parseSiteVariables(extractCssBlock(source, ":root")),
    dark: parseSiteVariables(extractCssBlock(source, '[data-theme="dark"]')),
  };
}
