/* eslint-disable unicorn/filename-case -- директории компонентов названы в PascalCase */
import { render } from "@testing-library/react";
import { afterEach, describe, expect, it } from "vitest";

import PageName from "./PageName";

const originalTitle = document.title;

afterEach(() => {
  document.title = originalTitle;
});

describe("PageName", () => {
  it("sets the document title and renders nothing", () => {
    const { container } = render(<PageName title="Пользователи" />);

    expect(document.title).toBe("Пользователи");
    expect(container).toBeEmptyDOMElement();
  });

  it("updates the title when the title prop changes", () => {
    const { rerender } = render(<PageName title="Первая" />);

    rerender(<PageName title="Вторая" />);

    expect(document.title).toBe("Вторая");
  });
});
