import { render, screen } from "@testing-library/react";
import { describe, expect, it } from "vitest";

import ContentPart from "./ContentPart";

const message = {} as never;

describe("ContentPart", () => {
  it("text: заменяет ссылки стабом", () => {
    render(
      <ContentPart
        part={
          {
            type: "text",
            content: "смотри https://example.com/x и ftp://f.test/a конец",
          } as never
        }
        message={message}
      />
    );
    expect(screen.getAllByText("ссылка").length).toBeGreaterThan(0);
    expect(screen.getByText(/смотри/)).toBeTruthy();
  });

  it("text без ссылок рендерит как есть", () => {
    render(
      <ContentPart
        part={{ type: "text", content: "просто текст" } as never}
        message={message}
      />
    );
    expect(screen.getByText("просто текст")).toBeTruthy();
  });

  it("link рендерит стаб ссылки", () => {
    render(
      <ContentPart
        part={{ type: "link", content: "https://example.com" } as never}
        message={message}
      />
    );
    expect(screen.getByText("ссылка")).toBeTruthy();
  });

  it("остальные типы не рендерятся", () => {
    const { container } = render(
      <ContentPart
        part={{ type: "image", content: "x" } as never}
        message={message}
      />
    );
    expect(container.innerHTML).toBe("");
  });
});
