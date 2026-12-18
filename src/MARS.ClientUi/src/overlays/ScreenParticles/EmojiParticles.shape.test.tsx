import { fireEvent, render, screen, waitFor } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import useEmotesStore from "@/shared/stores/emotesStore";

import ConfettiImage, { getBase64 } from "./EmojiParticles";

const captured = vi.hoisted(() => ({
  options: null as Record<string, unknown> | null,
  drawArguments: null as unknown[] | null,
  canvasSize: null as [number, number] | null,
}));

vi.mock("react-canvas-confetti/dist/presets/fireworks", () => ({
  default: ({
    decorateOptions,
  }: {
    decorateOptions: () => Record<string, unknown>;
  }) => (
    <div
      data-testid="fireworks"
      onClick={() => {
        captured.options = decorateOptions();
      }}
    />
  ),
}));

class FakeXhr {
  status = 200;
  statusText = "OK";
  response: unknown = null;
  responseType = "";
  onerror: (() => void) | null = null;
  private listeners = new Map<string, Array<() => void>>();
  addEventListener(event: string, cb: () => void) {
    const list = this.listeners.get(event) ?? [];
    list.push(cb);
    this.listeners.set(event, list);
  }
  trigger(event: string) {
    for (const cb of this.listeners.get(event) ?? []) cb();
    if (event === "error") this.onerror?.();
  }
  open() {}
  send() {
    this.response = new Blob(["x"], { type: "image/png" });
    this.trigger("load");
  }
}

class FakeImage {
  naturalWidth = 20;
  naturalHeight = 10;
  private listeners = new Map<string, Array<() => void>>();
  private source = "";
  set src(value: string) {
    this.source = value;
    queueMicrotask(() => {
      for (const cb of this.listeners.get("load") ?? []) cb();
    });
  }
  get src() {
    return this.source;
  }
  addEventListener(event: string, cb: () => void) {
    const list = this.listeners.get(event) ?? [];
    list.push(cb);
    this.listeners.set(event, list);
  }
}

class FakeOffscreenCanvas {
  constructor(width: number, height: number) {
    captured.canvasSize = [width, height];
  }
  getContext() {
    return {
      drawImage: (...arguments_: unknown[]) => {
        captured.drawArguments = arguments_;
      },
    };
  }
  transferToImageBitmap() {
    return { bitmap: true };
  }
}

describe("EmojiParticles shapeFromImage", () => {
  beforeEach(() => {
    captured.options = null;
    captured.drawArguments = null;
    captured.canvasSize = null;
    useEmotesStore.setState({
      status: "ready",
      error: null,
      emotes: new Map([
        [
          "Kappa",
          {
            provider: "7tv",
            scope: "channel",
            emoteId: "1",
            name: "Kappa",
            flags: 0,
            animated: false,
            zeroWidth: false,
            width: null,
            height: null,
            imageUrl: "https://example.test/kappa.png",
          },
        ],
      ]),
    });
    vi.stubGlobal("XMLHttpRequest", FakeXhr);
    vi.stubGlobal("Image", FakeImage);
    vi.stubGlobal("OffscreenCanvas", FakeOffscreenCanvas);
  });

  afterEach(() => {
    vi.unstubAllGlobals();
  });

  it("builds a bitmap shape from the parsed emote image and exposes decorateOptions", async () => {
    render(<ConfettiImage input="Kappa" />);

    await waitFor(() => {
      expect(screen.getByTestId("fireworks")).toBeTruthy();
    });

    expect(captured.canvasSize).toEqual([100, 50]);
    expect(captured.drawArguments?.slice(1)).toEqual([
      0, 0, 20, 10, 0, 0, 100, 50,
    ]);

    fireEvent.click(screen.getByTestId("fireworks"));
    const options = captured.options as {
      shapes: Array<Record<string, unknown>>;
      scalar: number;
      spread: number;
      origin: { x: number; y: number };
    };
    expect(options).toBeTruthy();
    expect(options.scalar).toBe(10);
    expect(options.spread).toBe(360);
    expect(options.origin.x).toBeGreaterThanOrEqual(0);
    expect(options.origin.x).toBeLessThanOrEqual(1);
    expect(options.shapes).toHaveLength(1);
    expect(options.shapes[0]).toMatchObject({
      type: "bitmap",
      bitmap: { bitmap: true },
      matrix: [0.1, 0, 0, 0.1, -5, -2.5],
    });
  });

  it("rejects when the request itself fails", async () => {
    vi.stubGlobal(
      "XMLHttpRequest",
      class extends FakeXhr {
        send() {
          this.trigger("error");
        }
      }
    );
    await expect(getBase64("https://example.test/x.png")).rejects.toThrow(
      "Failed to send request"
    );
  });

  it("rejects when reading the response blob fails", async () => {
    class ErrorReader {
      onloadend: (() => void) | null = null;
      onerror: (() => void) | null = null;
      readAsDataURL() {
        this.onerror?.();
      }
    }
    vi.stubGlobal("FileReader", ErrorReader);
    await expect(getBase64("https://example.test/x.png")).rejects.toThrow(
      "Failed to read file"
    );
  });

  it("rejects when the reader produces no result", async () => {
    class NullReader {
      result: string | null = null;
      onloadend: (() => void) | null = null;
      onerror: (() => void) | null = null;
      readAsDataURL() {
        this.onloadend?.();
      }
    }
    vi.stubGlobal("FileReader", NullReader);
    await expect(getBase64("https://example.test/x.png")).rejects.toThrow(
      "Failed to read file"
    );
  });
});
