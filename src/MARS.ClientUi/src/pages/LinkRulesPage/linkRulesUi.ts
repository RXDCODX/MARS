import type {
  DiscordLinkRulesApi,
  LinkRuleAction,
  LinkRuleChatScope,
  LinkRuleDto,
  LinkRulePlatform,
  LinkRulesApi,
  LinkRuleSaveRequest,
  TelegramLinkRulesApi,
} from "@/shared/api/manual/linkRules";

export interface LinkRulesClients {
  rules: LinkRulesApi;
  telegram: TelegramLinkRulesApi;
  discord: DiscordLinkRulesApi;
}

export const PLATFORM_LABELS: Record<LinkRulePlatform, string> = {
  Telegram: "Telegram",
  Discord: "Discord",
};

export const ACTION_LABELS: Record<LinkRuleAction, string> = {
  Reply: "Ответ",
  DeleteAndPost: "Удалить и заменить",
  DeleteElseReply: "Удалить, иначе ответ",
};

export const CHAT_SCOPE_LABELS: Record<LinkRuleChatScope, string> = {
  All: "Все чаты",
  Whitelist: "Белый список",
  Blacklist: "Чёрный список",
};

export const PLATFORM_OPTIONS = (
  Object.keys(PLATFORM_LABELS) as LinkRulePlatform[]
).map(value => ({ value, label: PLATFORM_LABELS[value] }));

export const ACTION_OPTIONS = (
  Object.keys(ACTION_LABELS) as LinkRuleAction[]
).map(value => ({ value, label: ACTION_LABELS[value] }));

export const CHAT_SCOPE_OPTIONS = (
  Object.keys(CHAT_SCOPE_LABELS) as LinkRuleChatScope[]
).map(value => ({ value, label: CHAT_SCOPE_LABELS[value] }));

/** Тело сохранения из полученного правила; `overrides` — для toggle и порядка. */
export const toSaveRequest = (
  rule: LinkRuleDto,
  overrides: Partial<LinkRuleSaveRequest> = {}
): LinkRuleSaveRequest => ({
  name: rule.name,
  order: rule.order,
  isEnabled: rule.isEnabled,
  pattern: rule.pattern,
  replacement: rule.replacement,
  action: rule.action,
  platforms: [...rule.platforms],
  chatScope: rule.chatScope,
  ignoreBots: rule.ignoreBots,
  chats: rule.chats.map(chat => ({ ...chat })),
  ...overrides,
});

export interface ReplacementSegment {
  key: number;
  text: string;
  kind: "text" | "known" | "unknown" | "foreign";
}

const VARIABLE_TOKEN = /\{([^{}]*)\}/g;

/**
 * Разбивает строку замены на обычный текст и `{переменные}`.
 *
 * `knownVariables` — имена переменных без фигурных скобок, доступные всем
 * выбранным платформам (пересечение каталогов). `foreignVariables` — имена,
 * которые есть лишь у части платформ: их обработчик пропустит на остальных.
 * Всё, чего нет ни в одном наборе, считается опечаткой.
 */
export const tokenizeReplacement = (
  value: string,
  knownVariables: ReadonlySet<string>,
  foreignVariables?: ReadonlySet<string>
): ReplacementSegment[] => {
  const segments: ReplacementSegment[] = [];
  let lastIndex = 0;
  let key = 0;

  for (const match of value.matchAll(VARIABLE_TOKEN)) {
    if (match.index > lastIndex) {
      segments.push({
        key: key++,
        text: value.slice(lastIndex, match.index),
        kind: "text",
      });
    }

    let kind: ReplacementSegment["kind"] = "unknown";
    if (knownVariables.has(match[1])) {
      kind = "known";
    } else if (foreignVariables?.has(match[1])) {
      kind = "foreign";
    }

    segments.push({ key: key++, text: match[0], kind });
    lastIndex = match.index + match[0].length;
  }

  if (lastIndex < value.length) {
    segments.push({ key: key++, text: value.slice(lastIndex), kind: "text" });
  }

  return segments;
};
