import { fireEvent, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { MemoryRouter, Route, Routes } from "react-router-dom";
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

const renderLinkedStatusCard = (to?: string) =>
  renderWithTheme(
    <MemoryRouter initialEntries={["/"]}>
      <Routes>
        <Route
          path="/"
          element={
            <StatusCard
              title="Discord Gateway"
              state="Подключено"
              description="Проба: OK · 37 мс"
              icon="🛰️"
              tone="ok"
              dataTestId="status-discord"
              to={to}
            />
          }
        />
        <Route
          path="/discord"
          element={<div data-testid="discord-route">Страница Discord</div>}
        />
      </Routes>
    </MemoryRouter>,
    { mode: "light" }
  );

describe("StatusCard со ссылкой", () => {
  afterEach(() => {
    resetThemeEnvironment();
  });

  it("делает всю карточку ссылкой и сохраняет доступное имя и aria-label", () => {
    renderLinkedStatusCard("/discord");

    const link = screen.getByRole("link", {
      name: /Discord Gateway: Подключено\. Проба: OK · 37 мс/,
    });
    expect(link).toHaveAttribute("href", "/discord");
    expect(link).toContainElement(screen.getByTestId("status-discord"));
    expect(
      screen.getByLabelText("Discord Gateway: Подключено. Проба: OK · 37 мс")
    ).toBe(link);
    expect(link.tabIndex).toBe(0);
    expect(link.className).toContain("focus-visible:outline");
  });

  it("переходит на /discord по клику и с клавиатуры", async () => {
    const user = userEvent.setup();
    renderLinkedStatusCard("/discord");

    const link = screen.getByRole("link", { name: /Discord Gateway/ });
    link.focus();
    expect(document.activeElement).toBe(link);

    await user.keyboard("{Enter}");
    expect(screen.getByTestId("discord-route")).toBeTruthy();
  });

  it("переходит по клику мышью", () => {
    renderLinkedStatusCard("/discord");

    fireEvent.click(screen.getByRole("link", { name: /Discord Gateway/ }));

    expect(screen.getByTestId("discord-route")).toBeTruthy();
  });

  it("без to остаётся неинтерактивной карточкой без ссылки", () => {
    renderLinkedStatusCard(undefined);

    expect(screen.queryByRole("link")).toBeNull();
    expect(screen.getByTestId("status-discord")).toBeTruthy();
  });
});
