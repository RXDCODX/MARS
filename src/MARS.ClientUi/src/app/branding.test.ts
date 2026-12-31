import { existsSync, readFileSync } from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";

import { describe, expect, it } from "vitest";

const projectRoot = path.resolve(
  path.dirname(fileURLToPath(import.meta.url)),
  "../.."
);

const readProjectFile = (relativePath: string) =>
  readFileSync(path.join(projectRoot, relativePath), "utf8");

interface WebManifest {
  name: string;
  short_name: string;
  start_url: string;
  scope: string;
  display: string;
  background_color: string;
  theme_color: string;
  icons: Array<{ src: string; sizes: string; type: string }>;
}

describe("branding", () => {
  it("index.html подключает бренд-иконки, manifest и theme-color", () => {
    const html = readProjectFile("index.html");

    expect(html).toContain(
      '<link rel="icon" type="image/svg+xml" href="/favicon.svg" />'
    );
    expect(html).toContain(
      '<link rel="icon" type="image/png" sizes="32x32" href="/favicon-32.png" />'
    );
    expect(html).toContain(
      '<link rel="icon" type="image/png" sizes="16x16" href="/favicon-16.png" />'
    );
    expect(html).toContain(
      '<link rel="apple-touch-icon" href="/apple-touch-icon.png" />'
    );
    expect(html).toContain(
      '<link rel="manifest" href="/manifest.webmanifest" />'
    );
    expect(html).toContain('<meta name="theme-color" content="#0D1117" />');
    expect(html).not.toContain("favicon.ico");
  });

  it("manifest.webmanifest — валидный PWA-манифест MARS", () => {
    const manifest = JSON.parse(
      readProjectFile("public/manifest.webmanifest")
    ) as WebManifest;

    expect(manifest.name).toBe("MARS");
    expect(manifest.short_name).toBe("MARS");
    expect(manifest.start_url).toBe("/");
    expect(manifest.scope).toBe("/");
    expect(manifest.display).toBe("standalone");
    expect(manifest.background_color).toBe("#0D1117");
    expect(manifest.theme_color).toBe("#0D1117");
    expect(manifest.icons).toEqual(
      expect.arrayContaining([
        { src: "/icon-192.png", sizes: "192x192", type: "image/png" },
        { src: "/icon-512.png", sizes: "512x512", type: "image/png" },
      ])
    );
  });

  it("файлы бренд-иконок лежат в public и src/assets", () => {
    for (const file of [
      "favicon.svg",
      "favicon-16.png",
      "favicon-32.png",
      "apple-touch-icon.png",
      "icon-192.png",
      "icon-512.png",
      "manifest.webmanifest",
    ]) {
      expect(existsSync(path.join(projectRoot, "public", file))).toBe(true);
    }

    expect(existsSync(path.join(projectRoot, "src/assets/mars-icon.svg"))).toBe(
      true
    );
    expect(existsSync(path.join(projectRoot, "src/assets/favicon.ico"))).toBe(
      false
    );
  });
});
