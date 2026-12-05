import { useCallback, useState } from "react";
import { Link } from "react-router-dom";

import {
  CONTROL_ROOM_PAGES,
  type NavigationItem,
  OBS_COMPONENTS,
  SITE_PAGES,
} from "./headerNavigation";

interface MobileSection {
  key: string;
  label: string;
  items: readonly NavigationItem[];
}

const MOBILE_SECTIONS: readonly MobileSection[] = [
  { key: "site", label: "Страницы сайта", items: SITE_PAGES },
  {
    key: "obs",
    label: "OBS Компоненты",
    items: OBS_COMPONENTS.flatMap(group => group.children),
  },
  { key: "control", label: "Управление", items: CONTROL_ROOM_PAGES },
];

interface MobileNavigationProperties {
  isActive: (path: string) => boolean;
  onLinkClick: () => void;
}

/**
 * Аккордеон мобильного меню. Кнопки-заголовки объявляют `aria-expanded` и
 * `aria-controls`, ссылки помечают текущий маршрут через `aria-current`.
 */
const MobileNavigation = ({
  isActive,
  onLinkClick,
}: MobileNavigationProperties) => {
  const [openSection, setOpenSection] = useState<string>();

  const toggleSection = useCallback((key: string) => {
    setOpenSection(current => (current === key ? undefined : key));
  }, []);

  return (
    <nav aria-label="Мобильная навигация" className="flex flex-col gap-1">
      {MOBILE_SECTIONS.map(section => {
        const isOpen = openSection === section.key;
        const panelId = `mobile-section-${section.key}`;

        return (
          <div key={section.key}>
            <button
              type="button"
              onClick={() => toggleSection(section.key)}
              aria-expanded={isOpen}
              aria-controls={panelId}
              className="flex w-full items-center justify-between rounded-lg px-3 py-2 text-left text-sm font-medium text-[var(--site-text-primary)] transition-colors hover:bg-[var(--site-hover-bg)] focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[var(--site-focus-ring,var(--site-border-accent))] motion-reduce:transition-none"
            >
              {section.label}
              <span
                aria-hidden="true"
                className={`text-xs transition-transform motion-reduce:transition-none ${
                  isOpen ? "rotate-180" : "rotate-0"
                }`}
              >
                ▾
              </span>
            </button>
            {isOpen && (
              <div
                id={panelId}
                className="my-1 ml-4 border-l-2 border-[var(--site-border-primary)] pl-3"
              >
                {section.items.map(item => {
                  const active = isActive(item.path);
                  return (
                    <Link
                      key={item.path}
                      to={item.path}
                      onClick={onLinkClick}
                      aria-current={active ? "page" : undefined}
                      className={`block rounded-lg px-3 py-1.5 text-sm no-underline transition-colors focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[var(--site-focus-ring,var(--site-border-accent))] motion-reduce:transition-none ${
                        active
                          ? "bg-[var(--site-hover-bg)] text-[var(--site-text-accent)]"
                          : "text-[var(--site-text-primary)] hover:bg-[var(--site-hover-bg)]"
                      }`}
                    >
                      {item.icon && (
                        <span aria-hidden="true" className="mr-2">
                          {item.icon}
                        </span>
                      )}
                      {item.label}
                    </Link>
                  );
                })}
              </div>
            )}
          </div>
        );
      })}
    </nav>
  );
};

export default MobileNavigation;
