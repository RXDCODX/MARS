import type { ChannelRewardRecord } from "@/shared/api";
import type { UpdateCustomRewardDto } from "@/shared/api/types/data-contracts";

/**
 * Чистые операции страницы наград.
 *
 * Отбор, сортировка, черновики и сборка тела запроса не зависят от React, поэтому
 * проверяются тестами без рендера и не тонут в обработчиках компонентов.
 */

export const REWARD_TITLE_MAX_LENGTH = 45;
export const REWARD_PROMPT_MAX_LENGTH = 200;
export const DEFAULT_REWARD_COLOR = "#9146FF";

const REWARD_COLOR_PATTERN = /^#[0-9a-f]{6}$/i;

export const isValidRewardTitle = (value: string): boolean => {
  const trimmed = value.trim();

  return trimmed.length > 0 && trimmed.length <= REWARD_TITLE_MAX_LENGTH;
};

export const isValidRewardColor = (value: string): boolean =>
  REWARD_COLOR_PATTERN.test(value);

/** Поля награды, которые страница разрешает менять. */
export const EDITABLE_REWARD_FIELDS = [
  "title",
  "prompt",
  "backgroundColor",
  "isEnabled",
  "isMaxPerStreamEnabled",
  "maxPerStream",
  "isMaxPerUserPerStreamEnabled",
  "maxPerUserPerStream",
  "isGlobalCooldownEnabled",
  "globalCooldownSeconds",
  "shouldRedemptionsSkipRequestQueue",
] as const;

export type EditableRewardField = (typeof EDITABLE_REWARD_FIELDS)[number];

/**
 * Черновик награды: только изменённые пользователем поля.
 *
 * `null` у числового поля значит «очищено», и это отличается от «поле не
 * трогали» (`undefined`): пустое ограничение — законное значение, которое нужно
 * уметь сохранить. У промпта «очищено» — это пустая строка.
 */
export type RewardDraft = Partial<{
  title: string;
  prompt: string;
  backgroundColor: string;
  isEnabled: boolean;
  isMaxPerStreamEnabled: boolean;
  maxPerStream: number | null;
  isMaxPerUserPerStreamEnabled: boolean;
  maxPerUserPerStream: number | null;
  isGlobalCooldownEnabled: boolean;
  globalCooldownSeconds: number | null;
  shouldRedemptionsSkipRequestQueue: boolean;
}>;

export type RewardStatusFilter = "all" | "enabled" | "disabled";

export type RewardSort = "source" | "title" | "cost-asc" | "cost-desc";

export interface RewardSummary {
  total: number;
  enabled: number;
  disabled: number;
}

const rewardCollator = new Intl.Collator("ru-RU", {
  numeric: true,
  sensitivity: "base",
});

const costFormatter = new Intl.NumberFormat("ru-RU");

export const formatCost = (cost: number): string => costFormatter.format(cost);

/** Сводка по всему списку, а не по текущей выборке: счётчики не скачут от поиска. */
export const summarizeRewards = (
  rewards: readonly ChannelRewardRecord[]
): RewardSummary => {
  let enabled = 0;

  for (const reward of rewards) {
    if (reward.isEnabled) {
      enabled += 1;
    }
  }

  return {
    total: rewards.length,
    enabled,
    disabled: rewards.length - enabled,
  };
};

/** Поиск по названию и промпту; статус — отдельный фильтр. */
export const filterRewards = (
  rewards: readonly ChannelRewardRecord[],
  query: string,
  status: RewardStatusFilter
): ChannelRewardRecord[] => {
  const needle = query.trim().toLocaleLowerCase("ru-RU");

  return rewards.filter(reward => {
    if (status === "enabled" && !reward.isEnabled) {
      return false;
    }

    if (status === "disabled" && reward.isEnabled) {
      return false;
    }

    if (needle.length === 0) {
      return true;
    }

    const haystack = `${reward.title} ${reward.prompt ?? ""}`.toLocaleLowerCase(
      "ru-RU"
    );

    return haystack.includes(needle);
  });
};

/**
 * Сортировка копии списка.
 *
 * `source` сохраняет порядок Twitch: у наград есть авторский порядок, и менять
 * его молча нельзя. При равной стоимости порядок добирается по названию, иначе
 * сортировка «прыгала» бы между рендерами.
 */
export const sortRewards = (
  rewards: readonly ChannelRewardRecord[],
  sort: RewardSort
): ChannelRewardRecord[] => {
  if (sort === "source") {
    return [...rewards];
  }

  return [...rewards].toSorted((left, right) => {
    if (sort === "title") {
      return rewardCollator.compare(left.title, right.title);
    }

    const byCost =
      sort === "cost-asc" ? left.cost - right.cost : right.cost - left.cost;

    return byCost === 0
      ? rewardCollator.compare(left.title, right.title)
      : byCost;
  });
};

export const mergeRewardDraft = (
  reward: ChannelRewardRecord,
  draft: RewardDraft
): ChannelRewardRecord => {
  const merged: ChannelRewardRecord = { ...reward };

  if (draft.title !== undefined) merged.title = draft.title;
  if (draft.prompt !== undefined) merged.prompt = draft.prompt;
  if (draft.backgroundColor !== undefined) {
    merged.backgroundColor = draft.backgroundColor;
  }
  if (draft.isEnabled !== undefined) merged.isEnabled = draft.isEnabled;
  if (draft.isMaxPerStreamEnabled !== undefined) {
    merged.isMaxPerStreamEnabled = draft.isMaxPerStreamEnabled;
  }
  if (draft.maxPerStream !== undefined) {
    merged.maxPerStream = draft.maxPerStream ?? undefined;
  }
  if (draft.isMaxPerUserPerStreamEnabled !== undefined) {
    merged.isMaxPerUserPerStreamEnabled = draft.isMaxPerUserPerStreamEnabled;
  }
  if (draft.maxPerUserPerStream !== undefined) {
    merged.maxPerUserPerStream = draft.maxPerUserPerStream ?? undefined;
  }
  if (draft.isGlobalCooldownEnabled !== undefined) {
    merged.isGlobalCooldownEnabled = draft.isGlobalCooldownEnabled;
  }
  if (draft.globalCooldownSeconds !== undefined) {
    merged.globalCooldownSeconds = draft.globalCooldownSeconds ?? undefined;
  }
  if (draft.shouldRedemptionsSkipRequestQueue !== undefined) {
    merged.shouldRedemptionsSkipRequestQueue =
      draft.shouldRedemptionsSkipRequestQueue;
  }

  return merged;
};

const normalizeFieldValue = (
  field: EditableRewardField,
  value: ChannelRewardRecord[keyof ChannelRewardRecord] | null | undefined
): unknown => {
  const normalized = value ?? undefined;

  if (field === "title" && typeof normalized === "string") {
    return normalized.trim();
  }

  if (field === "prompt") {
    const trimmed = typeof normalized === "string" ? normalized.trim() : "";

    return trimmed === "" ? undefined : trimmed;
  }

  if (field === "backgroundColor" && typeof normalized === "string") {
    return normalized.toUpperCase();
  }

  return normalized;
};

/** Поля, которые в черновике действительно отличаются от сохранённого значения. */
export const changedRewardFields = (
  reward: ChannelRewardRecord,
  draft: RewardDraft
): EditableRewardField[] =>
  EDITABLE_REWARD_FIELDS.filter(field => {
    const next = draft[field];

    if (next === undefined) {
      return false;
    }

    return (
      normalizeFieldValue(field, next) !==
      normalizeFieldValue(field, reward[field])
    );
  });

export const hasUnsavedChanges = (
  reward: ChannelRewardRecord,
  draft: RewardDraft
): boolean => changedRewardFields(reward, draft).length > 0;

/**
 * Тело запроса на сохранение.
 *
 * Числа лимитов уходят только вместе с включённым лимитом: Twitch отвергает
 * `maxPerStream` при выключенном флаге. Выключение лимита не стирает число в
 * черновике, поэтому пользователь может вернуть его обратно без повторного ввода.
 */
export const toUpdateDto = (
  reward: ChannelRewardRecord,
  draft: RewardDraft
): UpdateCustomRewardDto => {
  const merged = mergeRewardDraft(reward, draft);

  return {
    title: merged.title,
    prompt: merged.prompt ?? "",
    ...(draft.backgroundColor !== undefined
      ? { backgroundColor: merged.backgroundColor }
      : {}),
    isEnabled: merged.isEnabled,
    isMaxPerStreamEnabled: merged.isMaxPerStreamEnabled,
    maxPerStream: merged.isMaxPerStreamEnabled
      ? merged.maxPerStream
      : undefined,
    isMaxPerUserPerStreamEnabled: merged.isMaxPerUserPerStreamEnabled,
    maxPerUserPerStream: merged.isMaxPerUserPerStreamEnabled
      ? merged.maxPerUserPerStream
      : undefined,
    isGlobalCooldownEnabled: merged.isGlobalCooldownEnabled,
    globalCooldownSeconds: merged.isGlobalCooldownEnabled
      ? merged.globalCooldownSeconds
      : undefined,
    shouldRedemptionsSkipRequestQueue: merged.shouldRedemptionsSkipRequestQueue,
  };
};

/**
 * Список из конверта ответа.
 *
 * `HttpClient` кладёт полезную нагрузку и в `data`, и в `result`, поэтому читать
 * нужно оба: пустой массив — законный ответ «наград нет», а не-массив —
 * расхождение контракта, и его нельзя выдавать за пустой список.
 */
export const readRewardsPayload = (body: unknown): ChannelRewardRecord[] => {
  const fallback = "Не удалось загрузить награды";

  if (typeof body !== "object" || body === null) {
    throw new TypeError(fallback);
  }

  const envelope = body as {
    data?: unknown;
    result?: unknown;
    message?: string | null;
  };

  const payload = envelope.result ?? envelope.data;

  if (!Array.isArray(payload)) {
    throw new TypeError(envelope.message ?? fallback);
  }

  return (payload as ChannelRewardRecord[]).filter(reward => !reward.isDeleted);
};
