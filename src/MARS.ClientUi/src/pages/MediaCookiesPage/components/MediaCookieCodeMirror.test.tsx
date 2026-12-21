import { EditorView } from "@codemirror/view";
import { screen, waitFor } from "@testing-library/react";
import { beforeAll, describe, expect, it, vi } from "vitest";

import { renderWithProviders } from "@/tests/renderWithProviders";

import MediaCookieCodeMirror from "./MediaCookieCodeMirror";

beforeAll(() => {
  // jsdom не реализует геометрию Range/Element, которую CodeMirror вызывает при
  // измерении строк; для проверки пропсов и onChange нужны пустые rect-ы.
  Object.defineProperties(Range.prototype, {
    getClientRects: { configurable: true, value: () => [] },
    getBoundingClientRect: {
      configurable: true,
      value: () => new DOMRect(),
    },
  });
  Object.defineProperties(HTMLElement.prototype, {
    getClientRects: { configurable: true, value: () => [] },
  });
});

describe("MediaCookieCodeMirror", () => {
  it("показывает код, синхронизирует пропсы и сообщает о правках", async () => {
    const onChange = vi.fn();

    const { rerender } = renderWithProviders(
      <MediaCookieCodeMirror
        value="return 1;"
        onChange={onChange}
        ariaLabel="Код userscript"
        ariaDescribedBy="hint count"
        minHeight={300}
      />
    );

    const content = await screen.findByLabelText("Код userscript");
    expect(content).toHaveTextContent("return 1;");
    expect(content).toHaveAttribute("aria-describedby", "hint count");

    const view = EditorView.findFromDOM(content as HTMLElement);
    expect(view).toBeDefined();
    expect(view?.state.readOnly).toBe(false);

    rerender(
      <MediaCookieCodeMirror
        value="return 2;"
        onChange={onChange}
        ariaLabel="Код userscript"
        minHeight={300}
      />
    );

    await waitFor(() => expect(content).toHaveTextContent("return 2;"));
    expect(content).not.toHaveAttribute("aria-describedby");

    const current = EditorView.findFromDOM(content as HTMLElement);
    current?.dispatch({
      changes: { from: current.state.doc.length, insert: "x" },
    });

    expect(onChange).toHaveBeenCalledTimes(1);
    expect(onChange).toHaveBeenLastCalledWith("return 2;x");
  });

  it("рендерит ревизию только для чтения с отдельным описанием", async () => {
    renderWithProviders(
      <MediaCookieCodeMirror
        value="return 2;"
        readOnly
        ariaLabel="Ревизия 2"
        ariaDescribedBy="revision-hint"
        minHeight={260}
      />
    );

    const content = await screen.findByLabelText("Ревизия 2");
    expect(content).toHaveAttribute("aria-describedby", "revision-hint");
    expect(content).toHaveAttribute("contenteditable", "false");
    expect(EditorView.findFromDOM(content as HTMLElement)?.state.readOnly).toBe(
      true
    );
  });
});
