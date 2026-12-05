import type { MenuProps } from "antd";
import { Dropdown } from "antd";
import { memo } from "react";

import { SWAGGER_ENTRIES } from "./headerNavigation";

const buildSwaggerItems = (): NonNullable<MenuProps["items"]> => {
  const items: NonNullable<MenuProps["items"]> = [];

  for (const entry of SWAGGER_ENTRIES) {
    if (entry.dividerBefore) {
      items.push({ key: `${entry.key}-divider`, type: "divider" });
    }
    items.push({
      key: entry.key,
      label: (
        <a
          href={entry.href}
          target="_blank"
          rel="noopener noreferrer"
          data-testid={entry.testId}
        >
          {entry.label}
        </a>
      ),
    });
  }

  return items;
};

const SWAGGER_ITEMS = buildSwaggerItems();

/** Выпадающий список Swagger UI всех сервисов стенда. */
const SwaggerMenu = memo(() => (
  <Dropdown
    menu={{ items: SWAGGER_ITEMS }}
    trigger={["hover", "click"]}
    placement="bottomLeft"
  >
    <button
      type="button"
      title="Swagger UI (список всех сервисов)"
      data-testid="nav-dropdown-swagger"
      className="rounded-lg px-2.5 py-1 text-sm font-medium text-[var(--site-text-primary)] transition-colors hover:bg-[var(--site-hover-bg)] focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[var(--site-focus-ring,var(--site-border-accent))] motion-reduce:transition-none"
    >
      Swagger <span aria-hidden="true">▾</span>
    </button>
  </Dropdown>
));
SwaggerMenu.displayName = "SwaggerMenu";

export default SwaggerMenu;
