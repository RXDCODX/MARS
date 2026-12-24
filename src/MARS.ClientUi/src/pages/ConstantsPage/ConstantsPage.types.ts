import type { ConstantCatalogEntry } from "@/shared/api/types/data-contracts";

/** Что показывать в таблице. */
export type ConstantFilter = "all" | "overridden" | "default" | "orphan";

/**
 * Строка каталога, обогащённая переопределением.
 *
 * Каталог отдаёт значение из `.constants` и текущее переопределение, но не
 * время его изменения: `updatedAt` приходит из отдельного списка
 * переопределений и склеивается по ключу.
 */
export interface ConstantRow extends ConstantCatalogEntry {
  /** Время изменения переопределения, если оно известно. */
  updatedAt?: string;
  /** Значение, которое получат сервисы: переопределение или `.constants`. */
  effectiveValue: string;
  isOverridden: boolean;
  orphan: boolean;
}

/** Поля, по которым ищет строка поиска. */
export const SEARCH_FIELDS = [
  "key",
  "description",
  "csharpReference",
  "value",
  "effectiveValue",
] as const;
