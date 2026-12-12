/* eslint-disable unicorn/filename-case -- директории компонентов названы в PascalCase */
import { screen } from "@testing-library/react";
import { afterEach, describe, expect, it } from "vitest";

import {
  renderTokenProbe,
  renderWithTheme,
  resetThemeEnvironment,
  type ThemeMode,
  type TokenKey,
  type TokenSnapshot,
} from "@/tests/themeColors";

import type { StatusTone } from "./StatusCard";
import StatusCard from "./StatusCard";

/**
 * `StatusCard` — единственный production-потребитель `theme.useToken()`.
 *
 * Тон кодируется цветом точки и текстом, поэтому проверяются оба канала:
 * цвет точки берётся из нужного токена и меняется вместе с темой, а состояние
 * остаётся доступным как текст (`aria-label`).
 */

const TONE_TO_TOKEN: Record<StatusTone, TokenKey> = {
  ok: "colorSuccess",
  warning: "colorWarning",
  error: "colorError",
  neutral: "colorTextTertiary",
};

const TONES: StatusTone[] = ["ok", "warning", "error", "neutral"];

/**
 * Приводит цвет к виду, который вернёт jsdom для inline-стиля: `#15803d` и
 * `rgb(21, 128, 61)` — один и тот же цвет, и сравнивать их строками нельзя.
 * Тот же парсер, что применит React к `style`, даёт общий вид.
 */
const canonicalColor = (value: string): string => {
  const probe = document.createElement("span");
  probe.style.backgroundColor = value;
  return probe.style.backgroundColor;
};

const tokensFor = (mode: ThemeMode): TokenSnapshot => {
  const probe = renderTokenProbe({ mode });
  const snapshot = probe.read();
  probe.unmount();
  return snapshot;
};

const toneColor = (tone: StatusTone, mode: ThemeMode): string => {
  const { getByTestId, unmount } = renderWithTheme(
    <StatusCard
      title="Статус"
      state="Работает"
      icon="dot"
      tone={tone}
      dataTestId={`status-${tone}`}
    />,
    { mode }
  );

  const dot = getByTestId(`status-${tone}`).querySelector<HTMLElement>(
    '[aria-hidden="true"]'
  );

  if (!dot) {
    throw new Error("StatusCard не отрендерил цветную точку");
  }

  const colour = dot.style.backgroundColor;
  unmount();
  return colour;
};

afterEach(() => {
  resetThemeEnvironment();
});

describe("StatusCard следует токенам темы", () => {
  it("красит точку токеном, соответствующим тону", () => {
    const tokens = tokensFor("light");

    for (const tone of TONES) {
      expect(toneColor(tone, "light"), `тон ${tone}`).toBe(
        canonicalColor(tokens[TONE_TO_TOKEN[tone]])
      );
    }
  });

  it("меняет цвет каждого тона между светлой и тёмной темой", () => {
    for (const tone of TONES) {
      expect(toneColor(tone, "dark"), `тон ${tone}`).not.toBe(
        toneColor(tone, "light")
      );
    }
  });

  it("не путает нейтральный тон с ошибкой", () => {
    expect(toneColor("neutral", "light")).not.toBe(toneColor("error", "light"));
  });

  it("дублирует тон текстом, а не только цветом", () => {
    renderWithTheme(
      <StatusCard
        title="Twitch"
        state="Ошибка"
        icon="dot"
        tone="error"
        description="Нет соединения"
        dataTestId="status-twitch"
      />,
      { mode: "light" }
    );

    expect(
      screen.getByLabelText("Twitch: Ошибка. Нет соединения")
    ).toBeTruthy();
  });
});
