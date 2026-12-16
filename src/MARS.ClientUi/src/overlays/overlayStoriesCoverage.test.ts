import { readdirSync, readFileSync } from "node:fs";
import { basename, dirname, join } from "node:path";
import { fileURLToPath } from "node:url";

import { describe, expect, it } from "vitest";

/**
 * Каждый оверлей обязан иметь историю, помеченную тегом `overlay`.
 *
 * Иначе новый оверлей молча выпадает из браузерного гейта: тест его не увидит,
 * а в галерее он появится или нет — по желанию автора. Тег `overlay` включает
 * историю в `npx vitest run --project storybook`, поэтому проверка связывает
 * каталог оверлея и его попадание в прогон.
 *
 * Проверяется именно история самого оверлея — `<Каталог>.stories.tsx`, — а не
 * любая история в каталоге: рядом лежат истории подкомпонентов, и тег на них
 * не должен закрывать пропавшую историю оверлея.
 */
const overlaysDirectory = dirname(fileURLToPath(import.meta.url));

/** Служебные каталоги, которые не являются оверлеями. */
const SERVICE_DIRECTORIES = new Set(["__storybook__"]);

/**
 * Оверлеи, чья главная история названа по компоненту, а не по каталогу.
 */
const STORY_NAME_OVERRIDES = new Map([
  ["ScreenParticles", "Manager"],
  ["SoundRequest", "Launcher"],
  ["Tekken", "TekkenOverlay"],
]);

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

function overlayDirectories(): string[] {
  return readdirSync(overlaysDirectory, { withFileTypes: true })
    .filter(
      entry => entry.isDirectory() && !SERVICE_DIRECTORIES.has(entry.name)
    )
    .map(entry => entry.name);
}

describe("покрытие оверлеев историями", () => {
  it("находит каталоги оверлеев", () => {
    const directories = overlayDirectories();

    expect(directories.length).toBeGreaterThan(0);
    expect(directories).toContain("ADHDLayout");
  });

  it("у каждого оверлея есть своя история с тегом overlay", () => {
    const missing = overlayDirectories()
      .map(name => {
        const storyName = STORY_NAME_OVERRIDES.get(name) ?? name;
        const expectedFile = `${storyName}.stories.tsx`;
        const found = collectStoryFiles(join(overlaysDirectory, name))
          .filter(filePath => basename(filePath) === expectedFile)
          .some(hasOverlayTag);

        return found
          ? null
          : `${name} (ожидался ${expectedFile} с тегом overlay)`;
      })
      .filter((value): value is string => value !== null);

    expect(missing).toEqual([]);
  });
});
