import { describe, expect, it } from "vitest";

import { resolveTinyAsrAssetsBaseUrl, TinyAsrEngine } from "./TinyAsrEngine";
import { AsrError } from "./types";

describe("resolveTinyAsrAssetsBaseUrl", () => {
  it("resolves tinyasr/ relative to an absolute base URL", () => {
    expect(resolveTinyAsrAssetsBaseUrl("https://example.test/app/")).toBe(
      "https://example.test/app/tinyasr/"
    );
    expect(resolveTinyAsrAssetsBaseUrl("https://example.test/")).toBe(
      "https://example.test/tinyasr/"
    );
  });

  it("resolves root base against the current origin", () => {
    expect(resolveTinyAsrAssetsBaseUrl("/")).toBe(
      `${location.origin}/tinyasr/`
    );
  });
});

describe("TinyAsrEngine lifecycle guards", () => {
  it("rejects operations after dispose", async () => {
    const engine = new TinyAsrEngine();
    engine.dispose();

    await expect(engine.init()).rejects.toMatchObject({
      name: "AsrError",
      code: "disposed",
    });
    await expect(engine.start("ru")).rejects.toBeInstanceOf(AsrError);
    expect(() => engine.push(new Float32Array(640))).not.toThrow();
    await expect(engine.finish()).resolves.toBeUndefined();
  });

  it("rejects unsupported language before touching the worker", async () => {
    const engine = new TinyAsrEngine();
    try {
      await expect(engine.start("de" as "ru")).rejects.toMatchObject({
        code: "session",
      });
    } finally {
      engine.dispose();
    }
  });
});
