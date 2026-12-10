import type { MenuProps } from "antd";
import { Dropdown } from "antd";
import { memo } from "react";
import { Link } from "react-router-dom";

import styles from "./Header.module.scss";
import type { NavigationGroup, NavigationItem } from "./headerNavigation";

// Иконки-эмодзи из данных навигации больше не рисуются: минимальная шапка
// держит только текстовые подписи. Сами данные и маршруты не меняются.
const buildLinkLabel = (item: NavigationItem) => (
  <Link to={item.path} data-testid={`nav-link-${item.path}`}>
    {item.label}
  </Link>
);

const buildDropdownItems = (
  items: readonly (NavigationItem | NavigationGroup)[]
): NonNullable<MenuProps["items"]> =>
  items.map(item =>
    "children" in item
      ? {
          key: item.label,
          label: item.label,
          children: item.children.map(child => ({
            key: child.path,
            label: buildLinkLabel(child),
          })),
        }
      : {
          key: item.path,
          label: buildLinkLabel(item),
        }
  );

interface HeaderDropdownProperties {
  label: string;
  testId: string;
  items: NonNullable<MenuProps["items"]>;
}

const HeaderDropdown = memo(
  ({ label, testId, items }: HeaderDropdownProperties) => (
    <Dropdown
      menu={{ items }}
      trigger={["hover", "click"]}
      placement="bottomLeft"
    >
      <button
        type="button"
        data-testid={testId}
        className="rounded-md px-2.5 py-1.5 text-[14px] font-medium text-[var(--site-text-secondary)] transition-colors hover:bg-[var(--site-hover-bg)] hover:text-[var(--site-text-primary)] focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[var(--site-focus-ring,var(--site-border-accent))] motion-reduce:transition-none"
      >
        {label} <span aria-hidden="true">▾</span>
      </button>
    </Dropdown>
  )
);
HeaderDropdown.displayName = "HeaderDropdown";

interface DesktopNavigationProperties {
  sitePages: readonly NavigationItem[];
  obsComponents: readonly NavigationGroup[];
  controlRoomPages: readonly NavigationItem[];
}

/**
 * Горизонтальная навигация для широких экранов. Меню открываются и по
 * наведению, и по клику/Enter, поэтому остаются доступны с клавиатуры.
 */
const DesktopNavigation = memo(
  ({
    sitePages,
    obsComponents,
    controlRoomPages,
  }: DesktopNavigationProperties) => (
    <nav
      aria-label="Основная навигация"
      className={`${styles.desktopNav} items-center gap-1`}
    >
      <HeaderDropdown
        label="Страницы сайта"
        testId="nav-dropdown-site"
        items={buildDropdownItems(sitePages)}
      />
      <HeaderDropdown
        label="OBS"
        testId="nav-dropdown-obs"
        items={buildDropdownItems(obsComponents)}
      />
      <HeaderDropdown
        label="Управление"
        testId="nav-dropdown-control"
        items={buildDropdownItems(controlRoomPages)}
      />
    </nav>
  )
);
DesktopNavigation.displayName = "DesktopNavigation";

export default DesktopNavigation;
