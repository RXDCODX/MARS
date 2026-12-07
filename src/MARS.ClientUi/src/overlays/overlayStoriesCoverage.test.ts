import { readdirSync, readFileSync } from "node:fs";
import { dirname, join } from "node:path";
import { fileURLToPath } from "node:url";

import { describe, expect, it } from "vitest";

/**
 * Каждый оверлей обязан иметь историю, помеченную тегом `overlay`.
 *
 * Иначе новый оверлей молча выпадает из браузерного гейта: тест его не увидит,
 * а в галерее он появится или нет — по желанию автора. Тег `overlay` включает
 * историю в `npx vitest run --project storybook`, поэтому проверка связывает
 * каталог оверлея и его попадание в прогон.
 */
const overlaysDirectory = dirname(fileURLToPath(import.meta.url));
const SERVICE_DIRECTORIES = new Set(["__storybook__"]);

function collectStoryFiles(directory: string): string[] {
  const files: string[] = [];

  for (const entry of readdirSync(directory, { withFileTypes: true })) {
    const fullPath = join(directory, entry.name);

    if (entry.isDirectory()) {
      files.push(...collectStoryFiles(fullPath));
      continue;
    }

    if (entry.name.endsWith(".stories.tsx")) {
      files.push(fullPath);
    }
  }

  return files;
}

function hasOverlayTag(filePath: string): boolean {
  const source = readFileSync(filePath, "utf8");

  return /tags:\s*\[[^\]]*"overlay"/.test(source);
}

describe("покрытие оверлеев историями", () => {
  it("находит каталоги оверлеев", () => {
    const directories = readdirSync(overlaysDirectory, { withFileTypes: true })
      .filter(
        entry => entry.isDirectory() && !SERVICE_DIRECTORIES.has(entry.name)
      )
      .map(entry => entry.name);

    expect(directories.length).toBeGreaterThan(20);
  });

  it("у каждого оверлея есть история с тегом overlay", () => {
    const missing = readdirSync(overlaysDirectory, { withFileTypes: true })
      .filter(
        entry => entry.isDirectory() && !SERVICE_DIRECTORIES.has(entry.name)
      )
      .map(entry => entry.name)
      .filter(name => {
        const storyFiles = collectStoryFiles(join(overlaysDirectory, name));

        return !storyFiles.some(hasOverlayTag);
      });

    expect(missing).toEqual([]);
  });
});
