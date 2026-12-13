import { Alert, Button, Checkbox, Input, Modal } from "antd";
import { useCallback, useMemo, useState } from "react";

import { StateBlock } from "@/components/ui";
import type {
  LinkRuleChatRefDto,
  LinkRulePlatform,
} from "@/shared/api/manual/linkRules";
import { useAsyncResource } from "@/shared/hooks";
import { messageOf } from "@/shared/types/OperationResult";

import { type LinkRulesClients, PLATFORM_LABELS } from "../linkRulesUi";

interface ChatPickerModalProperties {
  platforms: LinkRulePlatform[];
  selected: LinkRuleChatRefDto[];
  clients: LinkRulesClients;
  onClose: () => void;
  onConfirm: (chats: LinkRuleChatRefDto[]) => void;
}

const chatKey = (chat: LinkRuleChatRefDto) =>
  `${chat.platform}:${chat.externalId}`;

/**
 * Пикер чатов выбранных платформ.
 *
 * Грузит `/chats` Telegram и `/channels` Discord только для тех платформ,
 * которые отмечены в правиле: незачем дёргать сервис, чьи чаты всё равно не
 * попадут в правило.
 */
export const ChatPickerModal = ({
  platforms,
  selected,
  clients,
  onClose,
  onConfirm,
}: ChatPickerModalProperties) => {
  const [query, setQuery] = useState("");
  const [selection, setSelection] = useState<Map<string, LinkRuleChatRefDto>>(
    () => new Map(selected.map(chat => [chatKey(chat), chat]))
  );

  const { data, loading, error, retry } = useAsyncResource<
    LinkRuleChatRefDto[]
  >(
    async signal => {
      const requests: Promise<LinkRuleChatRefDto[]>[] = [];

      if (platforms.includes("Telegram")) {
        requests.push(
          (async () => {
            const result = await clients.telegram.telegramLinkRulesChatsList({
              signal,
            });

            return (result.data.data ?? []).map(chat => ({
              platform: "Telegram" as const,
              externalId: chat.id,
              title: chat.title,
            }));
          })()
        );
      }

      if (platforms.includes("Discord")) {
        requests.push(
          (async () => {
            const result = await clients.discord.discordLinkRulesChannelsList({
              signal,
            });

            return (result.data.data ?? []).map(channel => ({
              platform: "Discord" as const,
              externalId: channel.id,
              title: channel.title,
            }));
          })()
        );
      }

      const groups = await Promise.all(requests);

      return groups.flat();
    },
    [clients, platforms]
  );

  const filtered = useMemo(() => {
    const options = data ?? [];
    const normalized = query.trim().toLowerCase();

    if (!normalized) {
      return options;
    }

    return options.filter(
      chat =>
        chat.title.toLowerCase().includes(normalized) ||
        chat.externalId.includes(normalized)
    );
  }, [data, query]);

  const toggle = useCallback((chat: LinkRuleChatRefDto) => {
    setSelection(previous => {
      const next = new Map(previous);
      const key = chatKey(chat);
      if (next.has(key)) {
        next.delete(key);
      } else {
        next.set(key, chat);
      }
      return next;
    });
  }, []);

  const selectedCount = selection.size;

  return (
    <Modal
      open
      onCancel={onClose}
      title="Выбор чатов"
      centered
      okText={`Добавить${selectedCount > 0 ? ` (${selectedCount})` : ""}`}
      cancelText="Отмена"
      // eslint-disable-next-line unicorn/prefer-spread -- Array.from читается яснее, чем toArray() в этой версии TS
      onOk={() => onConfirm(Array.from(selection.values()))}
      data-testid="chat-picker-modal"
    >
      <label
        htmlFor="link-rules-chat-search"
        className="mb-1 block text-sm font-medium"
      >
        Поиск чатов
      </label>
      <Input
        id="link-rules-chat-search"
        value={query}
        allowClear
        placeholder="Название или ID"
        onChange={event => setQuery(event.target.value)}
        className="mb-3"
      />

      {error && (
        <Alert
          type="error"
          className="mb-3"
          message={`Не удалось загрузить чаты: ${messageOf(error, "неизвестная ошибка")}`}
          action={
            <Button size="small" onClick={retry}>
              Повторить
            </Button>
          }
        />
      )}

      {loading ? (
        <StateBlock.Loading description="Загрузка чатов..." />
      ) : filtered.length === 0 ? (
        <StateBlock.Empty description="Чаты не найдены" />
      ) : (
        <div className="grid max-h-[360px] grid-cols-[repeat(auto-fill,minmax(220px,1fr))] gap-2 overflow-y-auto p-0.5">
          {filtered.map(chat => {
            const key = chatKey(chat);
            return (
              <label
                key={key}
                className="flex cursor-pointer items-start gap-2 rounded-lg border border-[var(--site-border-primary)] px-3 py-2 hover:border-[var(--site-border-accent)]"
              >
                <Checkbox
                  checked={selection.has(key)}
                  onChange={() => toggle(chat)}
                />
                <span className="min-w-0">
                  <span className="block truncate text-sm font-semibold text-[var(--site-text-primary)]">
                    {chat.title}
                  </span>
                  <span className="block truncate text-xs text-[var(--site-text-tertiary)]">
                    {PLATFORM_LABELS[chat.platform]} · ID: {chat.externalId}
                  </span>
                </span>
              </label>
            );
          })}
        </div>
      )}
    </Modal>
  );
};
