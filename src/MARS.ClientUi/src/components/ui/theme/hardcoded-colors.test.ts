import { readFileSync } from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";

import { describe, expect, it } from "vitest";

/**
 * Курируемый список: компоненты, которые обязаны брать цвет из токенов темы.
 *
 * Это не поиск по всему репозиторию (он был бы красным из-за оверлеев с
 * пользовательскими предустановками цвета), а короткий контракт для файлов,
 * которые уже переведены на токены. Новый файл с литеральным цветом сюда не
 * попадёт сам — список расширяют осознанно.
 */
const TOKEN_DRIVEN_FILES = [
  "src/pages/WelcomePage/components/StatusCard.tsx",
  "src/components/ui/StateBlock/StateBlock.tsx",
] as const;

const PROJECT_ROOT = path.resolve(
  path.dirname(fileURLToPath(import.meta.url)),
  "../../../.."
);

// #rgb, #rrggbb, #rrggbbaa, rgb()/rgba() — всё, что фиксирует цвет в обход темы.
const HARD_CODED_COLOUR = /#[0-9a-f]{3,8}\b|\brgba?\([^)]*\)/i;

describe("токен-ориентированные компоненты не фиксируют цвет", () => {
  it.each(TOKEN_DRIVEN_FILES)("%s не содержит литеральных цветов", file => {
    const source = readFileSync(path.join(PROJECT_ROOT, file), "utf8");

    expect(source.length).toBeGreaterThan(0);
    expect(source).not.toMatch(HARD_CODED_COLOUR);
  });
});
