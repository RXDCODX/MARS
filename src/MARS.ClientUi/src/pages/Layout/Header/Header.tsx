import { DatabaseOutlined, MenuOutlined } from "@ant-design/icons";
import { Button } from "antd";
import {
  Suspense,
  useCallback,
  useEffect,
  useMemo,
  useRef,
  useState,
} from "react";
import { Link, useLocation } from "react-router-dom";

import ThemeToggle from "@/components/ThemeToggle";

import DesktopNavigation from "./DesktopNavigation";
import styles from "./Header.module.scss";
import {
  CONTROL_ROOM_PAGES,
  isActivePath,
  OBS_COMPONENTS,
  SITE_PAGES,
} from "./headerNavigation";
import MobileNavigation from "./MobileNavigation";
import {
  ServiceApiKeyButton,
  ServiceApiKeyMenuItem,
} from "./ServiceApiKeyEntry";
import SwaggerMenu from "./SwaggerMenu";

const HeaderBrand = () => (
  <Link
    to="/"
    data-testid="nav-logo"
    aria-label="MARS — на главную"
    className="flex items-center gap-2.5 rounded-lg px-1 py-1 no-underline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[var(--site-focus-ring,var(--site-border-accent))]"
  >
    <span
      aria-hidden="true"
      className="flex h-7 w-7 items-center justify-center rounded-md bg-[var(--site-text-primary)] text-[13px] font-semibold text-[var(--site-bg-primary)]"
    >
      M
    </span>
    <span className="text-[15px] font-semibold tracking-tight text-[var(--site-text-primary)]">
      MARS
    </span>
  </Link>
);

/**
 * Шапка сайта: бренд, основная навигация, сервисные ссылки и мобильное меню.
 * Мобильное меню закрывается по Escape, при смене маршрута и при переходе
 * на десктопную ширину, а фокус возвращается на кнопку-переключатель.
 */
const Header: React.FC = () => {
  const location = useLocation();
  const [mobileOpen, setMobileOpen] = useState(false);
  const mobileButtonReference = useRef<HTMLButtonElement>(null);
  const mobilePanelReference = useRef<HTMLDivElement>(null);

  const isActive = useCallback(
    (path: string) => isActivePath(location.pathname, path),
    [location.pathname]
  );

  const closeMobile = useCallback(() => setMobileOpen(false), []);

  const toggleMobile = useCallback(() => {
    setMobileOpen(current => !current);
  }, []);

  // Клиентская смена маршрута закрывает мобильное меню. Правка состояния
  // выполняется в рендере (а не в эффекте), чтобы не запускать каскадный рендер.
  const [renderedPathname, setRenderedPathname] = useState(location.pathname);

  if (renderedPathname !== location.pathname) {
    setRenderedPathname(location.pathname);

    if (mobileOpen) {
      setMobileOpen(false);
    }
  }

  useEffect(() => {
    if (!mobileOpen || typeof matchMedia !== "function") {
      return;
    }

    const desktopQuery = matchMedia("(min-width: 1025px)");
    const handleDesktopChange = (event: MediaQueryListEvent) => {
      if (event.matches) {
        setMobileOpen(false);
      }
    };

    desktopQuery.addEventListener("change", handleDesktopChange);
    return () =>
      desktopQuery.removeEventListener("change", handleDesktopChange);
  }, [mobileOpen]);

  useEffect(() => {
    if (!mobileOpen) {
      return;
    }

    const frame = requestAnimationFrame(() => {
      mobilePanelReference.current?.focus();
    });

    const handleKeyDown = (event: KeyboardEvent) => {
      if (event.key !== "Escape") {
        return;
      }

      closeMobile();
      mobileButtonReference.current?.focus();
    };

    document.addEventListener("keydown", handleKeyDown);
    return () => {
      cancelAnimationFrame(frame);
      document.removeEventListener("keydown", handleKeyDown);
    };
  }, [mobileOpen, closeMobile]);

  const desktopNavigation = useMemo(
    () => (
      <DesktopNavigation
        sitePages={SITE_PAGES}
        obsComponents={OBS_COMPONENTS}
        controlRoomPages={CONTROL_ROOM_PAGES}
      />
    ),
    []
  );

  return (
    <header
      data-testid="navbar"
      className="sticky top-0 z-[1030] border-b border-[var(--site-border-primary)] bg-[var(--site-bg-primary)]"
    >
      <div className="mx-auto flex max-w-[1200px] items-center justify-between gap-6 px-5 py-2.5">
        <HeaderBrand />

        <Button
          ref={mobileButtonReference}
          type="text"
          icon={<MenuOutlined />}
          onClick={toggleMobile}
          className={styles.mobileToggle}
          data-testid="nav-mobile-toggle"
          aria-label={mobileOpen ? "Закрыть меню" : "Открыть меню"}
          aria-expanded={mobileOpen}
          aria-controls="mobile-navigation"
        />

        {desktopNavigation}

        <div className={`${styles.desktopNav} items-center gap-2`}>
          <Suspense fallback={undefined}>
            <ThemeToggle />
          </Suspense>
          <SwaggerMenu />
          <ServiceApiKeyButton />
          <Button
            type="text"
            size="small"
            icon={<DatabaseOutlined />}
            href="/storage-ui/index.html"
            target="_blank"
            rel="noopener noreferrer"
            title="MediaStorage UI"
            aria-label="Открыть MediaStorage UI"
            data-testid="nav-link-mediastorage"
          >
            MediaStorage
          </Button>
        </div>
      </div>

      {mobileOpen && (
        <div
          id="mobile-navigation"
          ref={mobilePanelReference}
          tabIndex={-1}
          className={`${styles.mobilePanel} border-t border-[var(--site-border-primary)] bg-[var(--site-bg-secondary)] px-4 py-3`}
        >
          <MobileNavigation isActive={isActive} onLinkClick={closeMobile} />
          <div className="mt-3 flex flex-col gap-1 border-t border-[var(--site-border-primary)] pt-3">
            <ServiceApiKeyMenuItem onBeforeOpen={closeMobile} />
            <div className="mt-2 flex justify-center gap-2">
              <Suspense fallback={undefined}>
                <ThemeToggle />
              </Suspense>
            </div>
          </div>
        </div>
      )}
    </header>
  );
};

export default Header;
