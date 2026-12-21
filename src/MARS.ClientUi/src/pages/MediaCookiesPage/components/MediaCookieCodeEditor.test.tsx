import { screen, waitFor } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";

import { renderWithProviders } from "@/tests/renderWithProviders";

import type { MediaCookieCodeEditorProperties } from "../userscriptUi";
import MediaCookieCodeEditor from "./MediaCookieCodeEditor";

const lazyModule = vi.hoisted(() => Promise.withResolvers<unknown>());

vi.mock("./MediaCookieCodeMirror", () => lazyModule.promise);

describe("MediaCookieCodeEditor", () => {
  it("показывает заглушку, пока ленивый редактор загружается, затем рендерит его", async () => {
    renderWithProviders(
      <MediaCookieCodeEditor value="return 1;" ariaLabel="Код userscript" />
    );

    expect(screen.getByRole("status")).toHaveTextContent(
      "Загрузка редактора кода..."
    );

    lazyModule.resolve({
      default: (properties: MediaCookieCodeEditorProperties) => (
        <textarea
          aria-label={properties.ariaLabel}
          aria-describedby={properties.ariaDescribedBy}
          value={properties.value}
          readOnly={properties.readOnly}
          onChange={event => properties.onChange?.(event.currentTarget.value)}
        />
      ),
    });

    const editor = await screen.findByLabelText("Код userscript");
    expect(editor).toHaveValue("return 1;");
    await waitFor(() => expect(screen.queryByRole("status")).toBeNull());
  });
});
