import { useMemo, useRef } from "react";

import { tokenizeReplacement } from "../linkRulesUi";

interface ReplacementFieldProperties {
  id: string;
  value: string;
  onChange: (value: string) => void;
  knownVariables: ReadonlySet<string>;
  placeholder?: string;
  describedBy?: string;
}

/**
 * Поле замены с подсветкой `{переменных}`.
 *
 * Подсветка живёт в слое под прозрачным текстом textarea: так курсор и
 * выделение остаются нативными, а цвет получают только известные (зелёные) и
 * неизвестные (красные) переменные. Неизвестные дополнительно перечислены
 * текстом, чтобы цвет не был единственным носителем смысла.
 */
export const ReplacementField = ({
  id,
  value,
  onChange,
  knownVariables,
  placeholder,
  describedBy,
}: ReplacementFieldProperties) => {
  const overlayReference = useRef<HTMLDivElement>(null);

  const segments = useMemo(
    () => tokenizeReplacement(value, knownVariables),
    [knownVariables, value]
  );

  const unknownVariables = useMemo(
    () =>
      segments
        .filter(segment => segment.kind === "unknown")
        .map(segment => segment.text),
    [segments]
  );

  return (
    <div>
      <div className="relative">
        <div
          ref={overlayReference}
          aria-hidden="true"
          data-testid="replacement-highlight"
          className="pointer-events-none absolute inset-0 z-0 overflow-hidden rounded-md border border-transparent px-[11px] py-[5px] font-mono text-sm leading-[22px] break-words whitespace-pre-wrap"
        >
          {value.length === 0 ? (
            <span className="text-[var(--site-text-tertiary)]">
              {placeholder}
            </span>
          ) : (
            segments.map(segment => (
              <span
                key={segment.key}
                data-kind={segment.kind}
                className={
                  segment.kind === "known"
                    ? "rounded bg-emerald-500/15 text-emerald-600"
                    : segment.kind === "unknown"
                      ? "rounded bg-red-500/15 text-red-600"
                      : "text-[var(--site-text-primary)]"
                }
              >
                {segment.text}
              </span>
            ))
          )}
        </div>
        <textarea
          id={id}
          value={value}
          rows={3}
          spellCheck={false}
          aria-describedby={describedBy}
          onChange={event => onChange(event.target.value)}
          onScroll={event => {
            const overlay = overlayReference.current;
            if (overlay) {
              overlay.scrollTop = event.currentTarget.scrollTop;
              overlay.scrollLeft = event.currentTarget.scrollLeft;
            }
          }}
          className="relative z-10 w-full resize-y rounded-md border border-[var(--site-border-primary)] bg-transparent px-[11px] py-[5px] font-mono text-sm leading-[22px] text-transparent caret-[var(--site-text-primary)] focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[var(--site-focus-border)]"
        />
      </div>
      {unknownVariables.length > 0 && (
        <p role="status" className="mt-1 text-xs text-red-600">
          Неизвестные переменные: {unknownVariables.join(", ")}
        </p>
      )}
    </div>
  );
};
