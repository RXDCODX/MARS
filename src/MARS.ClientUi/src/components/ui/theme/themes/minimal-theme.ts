import type { ConfigProviderProps } from "antd";
import { theme } from "antd";
import { useMemo } from "react";

/**
 * Минимальная нейтральная тема AntD.
 *
 * Это новый стиль по умолчанию: почти монохромная zinc-основа, один
 * приглушённый индиго-слейт акцент и hairline-границы. Семантические цвета
 * остаются только для настоящих статусов. Тема не добавляет декоративных
 * классов поверх компонентов — вся визуальная система живёт в токенах, поэтому
 * примитивы `components/ui/*` и страницы получают одинаковые радиусы, границы,
 * отступы и типографику.
 */
const lightTokens = {
  colorPrimary: "#4c5b7d",
  colorSuccess: "#15803d",
  colorWarning: "#b45309",
  colorError: "#b91c1c",
  colorInfo: "#1e40af",
  // Hover/active links darken the base accent instead of lightening it, so
  // they stay >= 4.5:1 on white.
  colorLink: "#4c5b7d",
  colorLinkHover: "#3d4a66",
  colorLinkActive: "#2f3a50",
  colorText: "#18181b",
  colorTextBase: "#18181b",
  colorTextSecondary: "#52525b",
  colorTextTertiary: "#71717a",
  colorBgBase: "#ffffff",
  colorBgContainer: "#ffffff",
  colorBgElevated: "#ffffff",
  colorBgLayout: "#fafafa",
  colorBorder: "#e4e4e7",
  colorBorderSecondary: "#f0f0f1",
  colorFill: "#f4f4f5",
  colorFillSecondary: "#f4f4f5",
  colorFillTertiary: "#fafafa",
  colorFillQuaternary: "#fafafa",
};

const darkTokens = {
  // Solid primary controls keep white text, so the accent must stay dark
  // enough for WCAG AA (>= 4.5:1). Hover/active are explicit: the default
  // light-tinted derivations would drop contrast below the threshold.
  colorPrimary: "#55648a",
  colorPrimaryHover: "#4c5a7e",
  colorPrimaryActive: "#42506f",
  colorSuccess: "#4ade80",
  colorWarning: "#fbbf24",
  colorError: "#f87171",
  // Links and accents stay light so they read on the dark background.
  // Explicit hover/active avoid the derived `#505665` (2.71:1 on #09090b).
  colorInfo: "#9aa7c7",
  colorLink: "#9aa7c7",
  colorLinkHover: "#b6c0da",
  colorLinkActive: "#93a0c2",
  colorText: "#f4f4f5",
  colorTextBase: "#f4f4f5",
  colorTextSecondary: "#a1a1aa",
  colorTextTertiary: "#8f8f98",
  colorBgBase: "#09090b",
  colorBgContainer: "#111113",
  colorBgElevated: "#17171a",
  colorBgLayout: "#09090b",
  colorBorder: "#27272a",
  colorBorderSecondary: "#1f1f22",
  colorFill: "#18181b",
  colorFillSecondary: "#1c1c1f",
  colorFillTertiary: "#161618",
  colorFillQuaternary: "#141416",
};

export const MINIMAL_FONT_FAMILY =
  'system-ui, -apple-system, "Segoe UI", Roboto, "Helvetica Neue", Arial, "Noto Sans", sans-serif';

const radius = 10;
const radiusLg = 12;
const radiusSm = 6;
const controlHeight = 36;

export const useMinimalTheme = (isDark: boolean): ConfigProviderProps => {
  const colors = isDark ? darkTokens : lightTokens;

  return useMemo<ConfigProviderProps>(() => {
    const focusRing = isDark
      ? "0 0 0 3px rgb(154 167 199 / 32%)"
      : "0 0 0 3px rgb(76 91 125 / 24%)";

    return {
      theme: {
        algorithm: isDark ? theme.darkAlgorithm : theme.defaultAlgorithm,
        token: {
          ...colors,
          fontFamily: MINIMAL_FONT_FAMILY,
          fontSize: 14,
          fontWeightStrong: 600,
          lineWidth: 1,
          lineWidthBold: 1,
          borderRadius: radius,
          borderRadiusLG: radiusLg,
          borderRadiusSM: radiusSm,
          controlHeight,
          controlHeightSM: controlHeight - 6,
          controlHeightLG: controlHeight + 8,
          boxShadow: isDark
            ? "0 1px 2px rgb(0 0 0 / 40%)"
            : "0 1px 2px rgb(24 24 27 / 4%)",
          boxShadowSecondary: isDark
            ? "0 8px 24px rgb(0 0 0 / 55%)"
            : "0 6px 16px rgb(24 24 27 / 8%)",
        },
        components: {
          Button: {
            borderRadius: radiusSm,
            fontWeight: 500,
            primaryShadow: "none",
            defaultShadow: "none",
            dangerShadow: "none",
          },
          Card: {
            boxShadow: "none",
            colorBgContainer: colors.colorBgContainer,
            borderRadiusLG: radiusLg,
            headerBg: colors.colorBgContainer,
            headerFontSize: 14,
            headerFontSizeSM: 13,
            headerHeight: 48,
            headerHeightSM: 40,
          },
          Modal: {
            boxShadowSecondary: isDark
              ? "0 8px 24px rgb(0 0 0 / 55%)"
              : "0 6px 16px rgb(24 24 27 / 8%)",
            borderRadiusLG: radiusLg,
          },
          Input: {
            activeShadow: focusRing,
            activeBorderColor: colors.colorPrimary,
            hoverBorderColor: colors.colorBorder,
            borderRadius: radiusSm,
          },
          Select: {
            optionActiveBg: colors.colorFillSecondary,
            optionSelectedBg: colors.colorFill,
            borderRadius: radiusSm,
          },
          Table: {
            headerBg: colors.colorFillTertiary,
            rowHoverBg: colors.colorFillSecondary,
            borderColor: colors.colorBorderSecondary,
            headerSortActiveBg: colors.colorFill,
            headerSortHoverBg: colors.colorFillSecondary,
          },
          Tabs: {
            itemSelectedColor: colors.colorText,
            itemHoverColor: colors.colorText,
            inkBarColor: colors.colorPrimary,
          },
          Menu: {
            itemBorderRadius: radiusSm,
            itemBg: "transparent",
            itemHoverBg: colors.colorFillSecondary,
            itemSelectedBg: colors.colorFill,
            itemColor: colors.colorTextSecondary,
            itemHoverColor: colors.colorText,
            itemSelectedColor: colors.colorText,
            horizontalItemSelectedColor: colors.colorText,
            horizontalItemHoverColor: colors.colorText,
            activeBarBorderWidth: 0,
          },
        },
      },
    };
  }, [colors, isDark]);
};
