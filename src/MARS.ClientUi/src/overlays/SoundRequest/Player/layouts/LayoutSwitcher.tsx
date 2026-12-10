import { Check, LayoutGrid, X } from "lucide-react";
import { useCallback, useEffect, useId, useRef, useState } from "react";

import {
  LAYOUT_ORDER,
  LAYOUT_REGISTRY,
  type SoundRequestLayoutId,
} from "./layouts";
import styles from "./LayoutSwitcher.module.scss";

interface LayoutSwitcherProperties {
  currentLayout: SoundRequestLayoutId;
  onSelect: (layout: SoundRequestLayoutId) => void;
}

/**
 * Кнопка смены темы пульта.
 *
 * Висит поверх любой раскладки: у вариантов нет своих настроек, а общий
 * переключатель не заставляет каждую раскладку знать о существовании остальных
 * в разметке.
 */
export function LayoutSwitcher({
  currentLayout,
  onSelect,
}: LayoutSwitcherProperties) {
  const [isOpen, setIsOpen] = useState(false);
  const rootReference = useRef<HTMLDivElement>(null);
  const triggerReference = useRef<HTMLButtonElement>(null);
  const panelId = useId();

  const close = useCallback(() => setIsOpen(false), []);

  useEffect(() => {
    if (!isOpen) {
      return;
    }

    const handlePointerDown = (event: PointerEvent) => {
      if (!rootReference.current?.contains(event.target as Node)) {
        close();
      }
    };

    const handleKeyDown = (event: KeyboardEvent) => {
      if (event.key === "Escape") {
        close();
        triggerReference.current?.focus();
      }
    };

    document.addEventListener("pointerdown", handlePointerDown);
    document.addEventListener("keydown", handleKeyDown);

    return () => {
      document.removeEventListener("pointerdown", handlePointerDown);
      document.removeEventListener("keydown", handleKeyDown);
    };
  }, [close, isOpen]);

  const handleSelect = useCallback(
    (layout: SoundRequestLayoutId) => {
      onSelect(layout);
      close();
      triggerReference.current?.focus();
    },
    [close, onSelect]
  );

  return (
    <div
      className={styles.root}
      ref={rootReference}
      data-testid="sr-layout-switcher"
    >
      <button
        type="button"
        ref={triggerReference}
        className={styles.trigger}
        onClick={() => setIsOpen(open => !open)}
        aria-expanded={isOpen}
        aria-controls={panelId}
        aria-label={`Тема пульта: ${LAYOUT_REGISTRY[currentLayout].label}. Сменить тему`}
        title="Сменить тему пульта"
      >
        <LayoutGrid size={16} aria-hidden="true" />
        <span className={styles.triggerText}>
          {LAYOUT_REGISTRY[currentLayout].label}
        </span>
      </button>

      {isOpen && (
        <div
          className={styles.panel}
          id={panelId}
          role="group"
          aria-label="Выбор темы пульта"
        >
          <div className={styles.panelHeader}>
            <p className={styles.panelTitle}>Тема пульта</p>
            <button
              type="button"
              className={styles.closeButton}
              onClick={close}
              aria-label="Закрыть выбор темы"
            >
              <X size={14} aria-hidden="true" />
            </button>
          </div>

          <ul className={styles.list}>
            {LAYOUT_ORDER.map(layoutId => {
              const definition = LAYOUT_REGISTRY[layoutId];
              const isActive = layoutId === currentLayout;

              return (
                <li key={layoutId}>
                  <button
                    type="button"
                    className={`${styles.option} ${isActive ? styles.optionActive : ""}`}
                    onClick={() => handleSelect(layoutId)}
                    aria-pressed={isActive}
                    data-testid={`layout-option-${layoutId}`}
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
