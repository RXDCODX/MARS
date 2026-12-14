import { useMemo, useRef } from "react";

import { tokenizeReplacement } from "../linkRulesUi";

interface ReplacementFieldProperties {
  id: string;
  value: string;
  onChange: (value: string) => void;
  knownVariables: ReadonlySet<string>;
  /** Имя переменной → пояснение, почему она сработает не на всех платформах. */
  foreignWarnings?: ReadonlyMap<string, string>;
  placeholder?: string;
  describedBy?: string;
}

const SEGMENT_CLASSES = {
  text: "text-[var(--site-text-primary)]",
  known: "rounded bg-emerald-500/15 text-emerald-600",
  unknown: "rounded bg-red-500/15 text-red-600",
  foreign: "rounded bg-amber-500/15 text-amber-600",
} as const;

/**
 * Поле замены с подсветкой `{переменных}`.
 *
 * Подсветка живёт в слое под прозрачным текстом textarea: так курсор и
 * выделение остаются нативными, а цвет получают только известные (зелёные),
 * чужие для части платформ (жёлтые) и неизвестные (красные) переменные.
 * Неизвестные и чужие дополнительно перечислены текстом, чтобы цвет не был
 * единственным носителем смысла.
 */
export const ReplacementField = ({
  id,
  value,
  onChange,
  knownVariables,
  foreignWarnings,
  placeholder,
  describedBy,
}: ReplacementFieldProperties) => {
  const overlayReference = useRef<HTMLDivElement>(null);

  const foreignVariables = useMemo(
    () => new Set(foreignWarnings?.keys()),
    [foreignWarnings]
  );

  const segments = useMemo(
    () => tokenizeReplacement(value, knownVariables, foreignVariables),
    [foreignVariables, knownVariables, value]
  );

  const unknownVariables = useMemo(
    () =>
      segments
        .filter(segment => segment.kind === "unknown")
        .map(segment => segment.text),
    [segments]
  );

  const foreignMessages = useMemo(() => {
    const messages = new Set<string>();
    for (const segment of segments) {
      if (segment.kind !== "foreign") {
        continue;
      }

      const message = foreignWarnings?.get(segment.text.slice(1, -1));
      if (message) {
        messages.add(message);
      }
    }
    return [...messages];
  }, [foreignWarnings, segments]);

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
                className={SEGMENT_CLASSES[segment.kind]}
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
      {foreignMessages.map(message => (
        <p key={message} role="status" className="mt-1 text-xs text-amber-600">
          {message}
        </p>
      ))}
    </div>
  );
};
