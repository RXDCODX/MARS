import { defaultKeymap, history, historyKeymap } from "@codemirror/commands";
import { javascript } from "@codemirror/lang-javascript";
import {
  HighlightStyle,
  indentUnit,
  syntaxHighlighting,
} from "@codemirror/language";
import { Annotation, EditorState } from "@codemirror/state";
import {
  drawSelection,
  EditorView,
  highlightActiveLine,
  keymap,
  lineNumbers,
} from "@codemirror/view";
import { tags } from "@lezer/highlight";
import { useEffect, useRef } from "react";

import type { MediaCookieCodeEditorProperties } from "../userscriptUi";

const ExternalSync = Annotation.define<boolean>();

const SITE_EDITOR_THEME = EditorView.theme({
  "&": {
    minHeight: "320px",
    maxHeight: "480px",
    backgroundColor: "var(--site-bg-secondary)",
    color: "var(--site-text-primary)",
    fontSize: "12px",
    borderRadius: "0",
  },
  "&.cm-focused": {
    outline: "2px solid var(--site-focus-border)",
    outlineOffset: "-2px",
  },
  ".cm-scroller": {
    fontFamily:
      'ui-monospace, SFMono-Regular, Menlo, Monaco, Consolas, "Liberation Mono", "Courier New", monospace',
    lineHeight: "1.6",
    overflow: "auto",
  },
  ".cm-content": {
    caretColor: "var(--site-text-primary)",
    padding: "8px 0",
  },
  ".cm-gutters": {
    backgroundColor: "var(--site-bg-secondary)",
    color: "var(--site-text-tertiary)",
    borderRight: "1px solid var(--site-border-primary)",
  },
  ".cm-activeLine": {
    backgroundColor: "var(--site-hover-bg)",
  },
  ".cm-activeLineGutter": {
    backgroundColor: "var(--site-hover-bg)",
    color: "var(--site-text-primary)",
  },
  ".cm-cursor": {
    borderLeftColor: "var(--site-text-primary)",
  },
  ".cm-selectionBackground, &.cm-focused .cm-selectionBackground, ::selection":
    {
      backgroundColor: "var(--site-hover-border)",
    },
});

const SITE_HIGHLIGHT_STYLE = HighlightStyle.define([
  { tag: tags.keyword, color: "var(--site-text-accent)", fontWeight: "600" },
  {
    tag: [tags.controlKeyword, tags.operatorKeyword],
    color: "var(--site-text-accent)",
  },
  {
    tag: [tags.string, tags.special(tags.string)],
    color: "var(--site-text-success)",
  },
  { tag: tags.regexp, color: "var(--site-text-success)" },
  {
    tag: [tags.number, tags.bool, tags.null],
    color: "var(--site-text-warning)",
  },
  {
    tag: [tags.comment, tags.lineComment, tags.blockComment],
    color: "var(--site-text-tertiary)",
    fontStyle: "italic",
  },
  {
    tag: [tags.definition(tags.variableName), tags.function(tags.variableName)],
    color: "var(--site-text-info)",
  },
  {
    tag: [tags.propertyName, tags.typeName, tags.className],
    color: "var(--site-text-accent)",
  },
  {
    tag: [tags.operator, tags.punctuation],
    color: "var(--site-text-secondary)",
  },
  { tag: tags.variableName, color: "var(--site-text-primary)" },
  { tag: tags.invalid, color: "var(--site-text-danger)" },
]);

/**
 * Тонкая обёртка CodeMirror 6. Загружается лениво из `MediaCookieCodeEditor`,
 * чтобы редактор не попадал в основной чанк страницы.
 */
const MediaCookieCodeMirror = ({
  value,
  onChange,
  readOnly = false,
  ariaLabel,
  ariaDescribedBy,
  minHeight = 320,
}: MediaCookieCodeEditorProperties) => {
  const containerReference = useRef<HTMLDivElement>(null);
  const viewReference = useRef<EditorView>();
  const onChangeReference = useRef(onChange);

  onChangeReference.current = onChange;

  useEffect(() => {
    const container = containerReference.current;

    if (!container) {
      return;
    }

    const view = new EditorView({
      parent: container,
      state: EditorState.create({
        doc: value,
        extensions: [
          lineNumbers(),
          highlightActiveLine(),
          drawSelection(),
          history(),
          indentUnit.of("  "),
          javascript(),
          syntaxHighlighting(SITE_HIGHLIGHT_STYLE, { fallback: true }),
          keymap.of([...defaultKeymap, ...historyKeymap]),
          EditorView.lineWrapping,
          EditorState.readOnly.of(readOnly),
          EditorView.editable.of(!readOnly),
          SITE_EDITOR_THEME,
          EditorView.theme({
            "&": { minHeight: `${minHeight}px` },
          }),
          EditorView.contentAttributes.of({ "aria-label": ariaLabel }),
          EditorView.updateListener.of(update => {
            if (
              update.docChanged &&
              update.transactions.every(
                transaction => !transaction.annotation(ExternalSync)
              )
            ) {
              onChangeReference.current?.(update.state.doc.toString());
            }
          }),
        ],
      }),
    });

    viewReference.current = view;

    return () => {
      view.destroy();
      viewReference.current = undefined;
    };
    // Редактор создаётся один раз; внешние пропсы синхронизируются эффектами ниже.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, []);

  useEffect(() => {
    const view = viewReference.current;

    if (!view) {
      return;
    }

    const current = view.state.doc.toString();

    if (current !== value) {
      view.dispatch({
        changes: { from: 0, to: view.state.doc.length, insert: value },
        annotations: ExternalSync.of(true),
      });
    }
  }, [value]);

  useEffect(() => {
    const content = viewReference.current?.contentDOM;

    if (!content) {
      return;
    }

    content.setAttribute("aria-label", ariaLabel);

    if (ariaDescribedBy) {
      content.setAttribute("aria-describedby", ariaDescribedBy);
    } else {
      content.toggleAttribute("aria-describedby", false);
    }
  }, [ariaLabel, ariaDescribedBy]);

  return <div ref={containerReference} className="w-full" />;
};

export default MediaCookieCodeMirror;
