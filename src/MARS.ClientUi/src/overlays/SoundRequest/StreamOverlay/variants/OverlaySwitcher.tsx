import { Check, Layers, X } from "lucide-react";
import { useCallback, useEffect, useId, useRef, useState } from "react";

import {
  OVERLAY_ORDER,
  OVERLAY_REGISTRY,
  type StreamOverlayVariantId,
} from "./registry";
import styles from "./OverlaySwitcher.module.scss";

interface OverlaySwitcherProperties {
  currentVariant: StreamOverlayVariantId;
  onSelect: (variant: StreamOverlayVariantId) => void;
}

/** Сколько миллисекунд кнопка остаётся видимой без движения мыши. */
const IDLE_HIDE_MS = 2500;

/**
 * Переключатель вариантов оверлея.
 *
 * Кнопка живёт поверх кадра, но гаснет через 2,5 секунды бездействия и
 * возвращается при движении мыши или фокусе. В OBS курсора нет, поэтому в
 * захват она не попадает, а настраивать вариант можно прямо на месте.
 */
export function OverlaySwitcher({
  currentVariant,
  onSelect,
}: OverlaySwitcherProperties) {
  const [isOpen, setIsOpen] = useState(false);
  const [isVisible, setIsVisible] = useState(true);
  const rootReference = useRef<HTMLDivElement>(null);
  const triggerReference = useRef<HTMLButtonElement>(null);
  const hideTimerReference = useRef<ReturnType<typeof setTimeout> | null>(null);
  const panelId = useId();

  const show = useCallback(() => {
    setIsVisible(true);

    if (hideTimerReference.current) {
      clearTimeout(hideTimerReference.current);
    }

    hideTimerReference.current = setTimeout(() => {
      setIsVisible(false);
      setIsOpen(false);
    }, IDLE_HIDE_MS);
  }, []);

  useEffect(() => {
    show();

    const handleActivity = () => show();

    window.addEventListener("pointermove", handleActivity);
    window.addEventListener("pointerdown", handleActivity);
    window.addEventListener("keydown", handleActivity);
    window.addEventListener("focusin", handleActivity);

    return () => {
      if (hideTimerReference.current) {
        clearTimeout(hideTimerReference.current);
      }

      window.removeEventListener("pointermove", handleActivity);
      window.removeEventListener("pointerdown", handleActivity);
      window.removeEventListener("keydown", handleActivity);
      window.removeEventListener("focusin", handleActivity);
    };
  }, [show]);

  useEffect(() => {
    if (!isOpen) {
      return;
    }

    const handlePointerDown = (event: PointerEvent) => {
      if (!rootReference.current?.contains(event.target as Node)) {
        setIsOpen(false);
      }
    };

    const handleKeyDown = (event: KeyboardEvent) => {
      if (event.key === "Escape") {
        setIsOpen(false);
        triggerReference.current?.focus();
      }
    };

    document.addEventListener("pointerdown", handlePointerDown);
    document.addEventListener("keydown", handleKeyDown);

    return () => {
      document.removeEventListener("pointerdown", handlePointerDown);
      document.removeEventListener("keydown", handleKeyDown);
    };
  }, [isOpen]);

  const handleSelect = useCallback(
    (variant: StreamOverlayVariantId) => {
      onSelect(variant);
      setIsOpen(false);
      show();
    },
    [onSelect, show]
  );

  return (
    <div
      className={`${styles.root} ${isVisible ? styles.rootVisible : ""}`}
      ref={rootReference}
      data-testid="sr-overlay-switcher"
    >
      <button
        type="button"
        ref={triggerReference}
        className={styles.trigger}
        onClick={() => setIsOpen(open => !open)}
        aria-expanded={isOpen}
        aria-controls={panelId}
        aria-label={`Оформление оверлея: ${OVERLAY_REGISTRY[currentVariant].label}. Сменить`}
        title="Сменить оформление оверлея"
      >
        <Layers size={15} aria-hidden="true" />
        <span className={styles.triggerText}>
          {OVERLAY_REGISTRY[currentVariant].label}
        </span>
      </button>

      {isOpen && (
        <div
          className={styles.panel}
          id={panelId}
          role="group"
          aria-label="Варианты оформления оверлея"
        >
          <div className={styles.panelHeader}>
            <p className={styles.panelTitle}>Оформление оверлея</p>
            <button
              type="button"
              className={styles.closeButton}
              onClick={() => setIsOpen(false)}
              aria-label="Закрыть список вариантов"
            >
              <X size={14} aria-hidden="true" />
            </button>
          </div>

          <ul className={styles.list}>
            {OVERLAY_ORDER.map(variantId => {
              const definition = OVERLAY_REGISTRY[variantId];
              const isActive = variantId === currentVariant;

              return (
                <li key={variantId}>
                  <button
                    type="button"
                    className={`${styles.option} ${isActive ? styles.optionActive : ""}`}
                    onClick={() => handleSelect(variantId)}
                    aria-pressed={isActive}
                    data-testid={`overlay-option-${variantId}`}
                  >
                    <span
                      className={styles.swatch}
                      style={{ background: definition.accent }}
                      aria-hidden="true"
                    />
                    <span className={styles.optionText}>
                      <span className={styles.optionLabel}>
                        {definition.label}
                      </span>
                      <span className={styles.optionHint}>
                        {definition.hint}
                      </span>
                    </span>
                    {isActive ? (
                      <Check
                        size={15}
                        className={styles.check}
                        aria-hidden="true"
                      />
                    ) : null}
                  </button>
                </li>
              );
            })}
          </ul>
        </div>
      )}
    </div>
  );
}
