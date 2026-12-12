/* eslint-disable unicorn/filename-case -- директории компонентов названы в PascalCase */
import { render, screen } from "@testing-library/react";
import { describe, expect, it } from "vitest";

import { KeyWordText } from "./index";

describe("KeyWordText", () => {
  it("highlights a word wrapped in the key symbol", () => {
    render(
      <KeyWordText
        keyWordedString="Привет #мир# сегодня"
        keySymbol="#"
        classNameForKeyWordedSpan="key_word"
        keyWordColor="red"
      />
    );

    const keyword = screen.getByText("мир") as HTMLElement;

    expect(keyword.className).toBe("key_word");
    expect(keyword.style.color).toBe("red");
    expect(screen.getByText(/Привет/)).toBeTruthy();
    expect(screen.getByText(/сегодня/)).toBeTruthy();
  });

  it("supports a custom key symbol", () => {
    render(
      <KeyWordText
        keyWordedString="a @b@ c"
        keySymbol="@"
        classNameForKeyWordedSpan="key_word"
      />
    );

    expect(screen.getByText("b").className).toBe("key_word");
  });

  it("highlights a quoted phrase between two symbols", () => {
    render(
      <KeyWordText
        keyWordedString="смотри #очень важно# дальше"
        keySymbol="#"
        classNameForKeyWordedSpan="key_word"
        isQuouted
      />
    );

    expect(screen.getByText("очень важно").className).toBe("key_word");
  });

  it("colours the plain text with textColor", () => {
    const { container } = render(
      <KeyWordText
        keyWordedString="обычный текст"
        keySymbol="#"
        classNameForKeyWordedSpan="key_word"
        textColor="silver"
      />
    );

    expect(container.firstElementChild).toHaveStyle({
      color: "rgb(192, 192, 192)",
    });
  });

  it("renders an unterminated keyword as plain text", () => {
    render(
      <KeyWordText
        keyWordedString="Привет #мир"
        keySymbol="#"
        classNameForKeyWordedSpan="key_word"
      />
    );

    expect(screen.getByText("#мир").className).toBe("");
  });

  it("renders nothing when the key symbol is not a single character", () => {
    const { container } = render(
      <KeyWordText
        keyWordedString="Привет #мир#"
        keySymbol="##"
        classNameForKeyWordedSpan="key_word"
      />
    );

    expect(container).toBeEmptyDOMElement();
  });

  it("renders nothing for an empty string", () => {
    const { container } = render(
      <KeyWordText
        keyWordedString=""
        keySymbol="#"
        classNameForKeyWordedSpan="key_word"
      />
    );

    expect(container).toBeEmptyDOMElement();
  });
});
