/* eslint-disable unicorn/filename-case -- helper назван по хуку useSiteColors */
import { afterEach, describe, expect, it } from "vitest";

import { PageLoader } from "@/components/LazyLoader";
import { useSiteColors } from "@/shared/utils/useSiteColors";
import {
  readSiteColorVariables,
  readThemeDom,
  renderWithTheme,
  resetThemeEnvironment,
} from "@/tests/themeColors";

/**
 * Потребители `var(--site-*)`.
 *
 * jsdom не вычисляет переменные из `global.scss`, поэтому проверяется то, что
 * действительно можно проверить: компонент кладёт в inline-стиль семантическую
 * переменную, а не литеральный цвет, и эта переменная определена в обоих
 * блоках стилей. Вместе с тестом `global.scss` это и означает «цвет следует
 * теме».
 */

const SITE_VARIABLE_REFERENCE = /var\((--site-[\w-]+)\)/g;

const expectDefinedInBothThemes = (name: string): void => {
  const { light, dark } = readSiteColorVariables();

  expect(light[name], `${name} в :root`).toBeTruthy();
  expect(dark[name], `${name} в [data-theme="dark"]`).toBeTruthy();
};

function SiteColorProbe() {
  const colors = useSiteColors();

  return (
    <div>
      <div data-testid="card" style={colors.utils.getCardStyle()} />
      <div
        data-testid="danger-text"
        style={colors.utils.getTextStyle("danger")}
      />
      <div
        data-testid="accent-background"
        style={colors.utils.getBackgroundStyle("accent")}
      />
      <div
        data-testid="success-button"
        style={colors.utils.getButtonStyle("success")}
      />
    </div>
  );
}

afterEach(() => {
  resetThemeEnvironment();
});

describe("PageLoader", () => {
  it("берёт цвет текста из семантической переменной, определённой в обеих темах", () => {
    const { container } = renderWithTheme(<PageLoader />, { mode: "dark" });
    const wrapper = container.firstElementChild as HTMLElement;

    const reference = wrapper.style.color;
    const match = /^var\((--site-[\w-]+)\)$/.exec(reference);

    if (!match) {
      throw new Error(`PageLoader не использовал var(--site-*): ${reference}`);
    }

    expect(match[1]).toBe("--site-text-primary");
    expectDefinedInBothThemes(match[1]);
    expect(readThemeDom().bodyTheme).toBe("dark");
  });
});

describe("useSiteColors в разметке", () => {
  it("строит inline-стили из переменных, а не из литеральных цветов", () => {
    const { getByTestId } = renderWithTheme(<SiteColorProbe />, {
      mode: "light",
    });

    const styles = [
      getByTestId("card").getAttribute("style") ?? "",
      getByTestId("danger-text").getAttribute("style") ?? "",
      getByTestId("accent-background").getAttribute("style") ?? "",
      getByTestId("success-button").getAttribute("style") ?? "",
    ].join(" ");

    const referenced = Array.from(
      styles.matchAll(SITE_VARIABLE_REFERENCE),
      match => match[1]
    );

    expect(referenced.length).toBeGreaterThan(0);
    for (const name of referenced) {
      expectDefinedInBothThemes(name);
    }

    // Ни hex, ни rgb() в собранных стилях быть не должно: иначе цвет
    // перестал бы следовать теме.
    expect(styles).not.toMatch(/#[0-9a-f]{3,8}\b/i);
    expect(styles).not.toMatch(/\brgba?\(/i);
  });

  it("не меняет имена переменных при смене темы", () => {
    const light = renderWithTheme(<SiteColorProbe />, { mode: "light" });
    const lightStyle = light.getByTestId("card").getAttribute("style");
    light.unmount();

    const dark = renderWithTheme(<SiteColorProbe />, { mode: "dark" });
    const darkStyle = dark.getByTestId("card").getAttribute("style");

    expect(darkStyle).toBe(lightStyle);
    expect(readThemeDom().bodyTheme).toBe("dark");
  });
});
