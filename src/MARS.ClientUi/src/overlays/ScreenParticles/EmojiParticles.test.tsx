import { render } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";

import ConfettiImage, { getBase64 } from "./EmojiParticles";

class FakeXhr {
  static last: FakeXhr | null = null;
  status = 200;
  statusText = "OK";
  response: unknown = null;
  responseType = "";
  private listeners = new Map<string, Array<() => void>>();
  onloadend: (() => void) | null = null;
  onerror: (() => void) | null = null;
  constructor() {
    FakeXhr.last = this;
  }
  addEventListener(event: string, cb: () => void) {
    const list = this.listeners.get(event) ?? [];
    list.push(cb);
    this.listeners.set(event, list);
  }
  trigger(event: string) {
    for (const cb of this.listeners.get(event) ?? []) cb();
    if (event === "load") this.onloadend?.();
  }
  open() {}
  send() {
    this.response = new Blob(["x"], { type: "image/png" });
    this.trigger("load");
  }
}

describe("EmojiParticles getBase64", () => {
  afterEach(() => {
    vi.unstubAllGlobals();
  });

  it("читает успешный ответ в data url", async () => {
    vi.stubGlobal("XMLHttpRequest", FakeXhr);
    await expect(getBase64("https://example.com/a.png")).resolves.toContain(
      "data:image/png;base64,"
    );
  });

  it("отклоняет при HTTP-ошибке", async () => {
    vi.stubGlobal(
      "XMLHttpRequest",
      class extends FakeXhr {
        send() {
          this.status = 404;
          this.statusText = "Not Found";
          this.trigger("load");
        }
      }
    );
    await expect(getBase64("https://example.com/missing.png")).rejects.toThrow(
      "Not Found"
    );
  });

  it("рендерится в пустоту без парсеров twitch-стора", () => {
    const { container } = render(<ConfettiImage input="hello" />);
    expect(container.innerHTML).toBe("");
  });
});
