import { closeSync, openSync, readFileSync, readSync, statSync } from "node:fs";
import path from "node:path";

import { describe, expect, it } from "vitest";

const assetsDirectory = `${path.resolve(process.cwd(), "public", "tinyasr")}${path.sep}`;

function firstBytes(fileName: string, count: number): number[] {
  const descriptor = openSync(`${assetsDirectory}${fileName}`, "r");
  try {
    const buffer = Buffer.alloc(count);
    readSync(descriptor, buffer, 0, count, 0);
    return [...buffer];
  } finally {
    closeSync(descriptor);
  }
}

describe("vendored tinyasr assets", () => {
  it("contains real wasm files with the wasm magic header", () => {
    for (const fileName of ["tinyasr.wasm", "tinyasr-relaxed.wasm"]) {
      expect(statSync(`${assetsDirectory}${fileName}`).size).toBeGreaterThan(
        100_000
      );
      expect(firstBytes(fileName, 4)).toEqual([0x00, 0x61, 0x73, 0x6d]);
    }
  });

  it("contains gzip-compressed VAD and en-ru-uk model", () => {
    const vadSize = statSync(`${assetsDirectory}silero_vad.onnx.gz`).size;
    const modelSize = statSync(`${assetsDirectory}en-ru-uk.tzf.gz`).size;
    expect(vadSize).toBeGreaterThan(1_000_000);
    expect(modelSize).toBeGreaterThan(10_000_000);
    for (const fileName of ["silero_vad.onnx.gz", "en-ru-uk.tzf.gz"]) {
      expect(firstBytes(fileName, 2)).toEqual([0x1f, 0x8b]);
    }
  });

  it("includes GPLv3 license and notice with pinned tinyasr commit", () => {
    const license = readFileSync(`${assetsDirectory}LICENSE`, "utf8");
    const notice = readFileSync(`${assetsDirectory}NOTICE.md`, "utf8");
    expect(license).toContain("GNU GENERAL PUBLIC LICENSE");
    expect(license).toContain("Version 3");
    expect(notice).toContain("39021c5372df3d311c9968583c60331e03ab097b");
    expect(notice).toContain("GPL-3.0-or-later");
  });
});
