import { lazy, Suspense } from "react";

import type { MediaCookieCodeEditorProperties } from "../userscriptUi";

const LazyCodeMirror = lazy(() => import("./MediaCookieCodeMirror"));

/**
 * Ленивая обёртка редактора кода с читаемой заглушкой на время загрузки
 * CodeMirror 6.
 */
const MediaCookieCodeEditor = (properties: MediaCookieCodeEditorProperties) => (
  <div className="overflow-hidden rounded-lg border border-[var(--site-border-primary)]">
    <Suspense
      fallback={
        <div
          role="status"
          aria-live="polite"
          className="flex min-h-[160px] items-center justify-center bg-[var(--site-bg-secondary)] px-3 py-4 text-xs text-[var(--site-text-secondary)]"
        >
          Загрузка редактора кода...
        </div>
      }
    >
      <LazyCodeMirror {...properties} />
    </Suspense>
  </div>
);

export default MediaCookieCodeEditor;
