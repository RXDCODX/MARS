import { Check } from "lucide-react";
import { useEffect, useState } from "react";
import { Link, useLocation } from "react-router-dom";

import { StreamerConsole } from "../Console/StreamerConsole";
import {
  LAYOUT_ORDER,
  LAYOUT_REGISTRY,
  useSelectedLayout,
} from "../Player/layouts";
import { StreamOverlay } from "../StreamOverlay/StreamOverlay";
import {
  OVERLAY_ORDER,
  OVERLAY_REGISTRY,
  useSelectedOverlay,
} from "../StreamOverlay/variants";
import styles from "./Launcher.module.scss";

function SoundRequestOverlayPage() {
  const location = useLocation();
  const parameters = new URLSearchParams(location.search);
  const primaryValue = parameters.get("primary");
  const isPrimary =
    parameters.has("primary") &&
    primaryValue !== "0" &&
    primaryValue !== "false";

  return <StreamOverlay isPrimary={isPrimary} />;
}

function SoundRequestConsolePage() {
  return <StreamerConsole />;
}

/**
 * Экран `/sr`: выбор источника и темы.
 *
 * Хуки темы живут здесь, а не в `SoundRequestLauncher`: на `/sr/player` и
 * `/sr/tracklist` они не нужны, и лишний запрос `ConstantOverride` на каждом
 * открытии источника OBS только грел бы сеть.
 */
function SoundRequestStartScreen() {
  const { layout, setLayout } = useSelectedLayout();
  const { variant: overlayVariant, setVariant: setOverlayVariant } =
    useSelectedOverlay();

  // Для /sr и любого неизвестного пути — выбор: оверлей эфира, пульт и темы
  return (
    <div className={styles["choose-path"]} data-testid="obs-choose-path">
      <Link
        to={`/sr/player?overlay=${overlayVariant}&primary`}
        className={styles.column}
        data-testid="link-video-screen"
      >
        <span className={styles.labelGroup}>
          <span className={styles.label}>Оверлей в OBS</span>
          <span className={styles.labelHint}>
            то, что видит зритель: видео и плашка с треком
          </span>
        </span>
      </Link>

      <Link
        to={`/sr/tracklist?layout=${layout}`}
        className={styles.column}
        data-testid="link-tracklist"
      >
        <span className={styles.labelGroup}>
          <span className={styles.label}>Пульт стримера</span>
          <span className={styles.labelHint}>
            очередь, управление и настройки
          </span>
        </span>
      </Link>

      <section
        className={styles.themeColumn}
        aria-labelledby="sr-theme-title"
        data-testid="choose-theme"
      >
        <h1 className={styles.themeTitle} id="sr-theme-title">
          Темы
        </h1>
        <p className={styles.themeHint}>
          Выбор сохраняется в браузере и на сервере, поэтому пульт и источник
          OBS открываются с одной темой.
        </p>

        <div
          className={styles.themeGroup}
          role="group"
          aria-labelledby="sr-theme-layout-title"
        >
          <h2 className={styles.themeGroupTitle} id="sr-theme-layout-title">
            Тема пульта
          </h2>

          <ul className={styles.themeList}>
            {LAYOUT_ORDER.map(layoutId => {
              const definition = LAYOUT_REGISTRY[layoutId];
              const isActive = layoutId === layout;

              return (
                <li key={layoutId}>
                  <button
                    type="button"
                    className={`${styles.themeOption} ${
                      isActive ? styles.themeOptionActive : ""
                    }`}
                    onClick={() => setLayout(layoutId)}
                    aria-pressed={isActive}
                    data-testid={`choose-theme-${layoutId}`}
                  >
                    <span
                      className={styles.themeSwatch}
                      style={{ background: definition.accent }}
                      aria-hidden="true"
                    />
                    <span className={styles.themeText}>
                      <span className={styles.themeLabel}>
                        {definition.label}
                      </span>
                      <span className={styles.themeOptionHint}>
                        {definition.hint}
                      </span>
                    </span>
                    {isActive ? (
                      <Check
                        size={15}
                        className={styles.themeCheck}
                        aria-hidden="true"
                      />
                    ) : null}
                  </button>
                </li>
              );
            })}
          </ul>
        </div>

        <div
          className={styles.themeGroup}
          role="group"
          aria-labelledby="sr-theme-overlay-title"
        >
          <h2 className={styles.themeGroupTitle} id="sr-theme-overlay-title">
            Тема оверлея
          </h2>

          <ul className={styles.themeList}>
            {OVERLAY_ORDER.map(variantId => {
              const definition = OVERLAY_REGISTRY[variantId];
              const isActive = variantId === overlayVariant;

              return (
                <li key={variantId}>
                  <button
                    type="button"
                    className={`${styles.themeOption} ${
                      isActive ? styles.themeOptionActive : ""
                    }`}
                    onClick={() => setOverlayVariant(variantId)}
                    aria-pressed={isActive}
                    data-testid={`choose-overlay-${variantId}`}
                  >
                    <span
                      className={styles.themeSwatch}
                      style={{ background: definition.accent }}
                      aria-hidden="true"
                    />
                    <span className={styles.themeText}>
                      <span className={styles.themeLabel}>
                        {definition.label}
                      </span>
                      <span className={styles.themeOptionHint}>
                        {definition.hint}
                      </span>
                    </span>
                    {isActive ? (
                      <Check
                        size={15}
                        className={styles.themeCheck}
                        aria-hidden="true"
                      />
                    ) : null}
                  </button>
                </li>
              );
            })}
          </ul>
        </div>

        <p className={styles.themeSelected} aria-live="polite">
          Пульт: {LAYOUT_REGISTRY[layout].label} · оверлей:{" "}
          {OVERLAY_REGISTRY[overlayVariant].label}
        </p>
      </section>
    </div>
  );
}

const SoundRequestLauncher: React.FC = () => {
  const location = useLocation();
  const [isInitialized, setIsInitialized] = useState(false);

  useEffect(() => {
    setIsInitialized(true);
  }, []);

  if (!isInitialized) {
    return null;
  }

  const path = location.pathname;

  if (path === "/sr/player") {
    return <SoundRequestOverlayPage />;
  }

  if (path === "/sr/tracklist") {
    return <SoundRequestConsolePage />;
  }

  return <SoundRequestStartScreen />;
};

export default SoundRequestLauncher;
export { SoundRequestLauncher };
