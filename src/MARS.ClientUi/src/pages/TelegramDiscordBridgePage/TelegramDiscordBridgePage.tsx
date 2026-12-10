import { Alert, Badge, Button, Card, Input, Space, Tooltip } from "antd";
import type { ColumnsType } from "antd/es/table";
import { RefreshCw } from "lucide-react";
import { useCallback, useMemo, useState } from "react";

import { DataTable, StateBlock } from "@/components/ui";
import type {
  DiscordChannelOptionDto,
  TelegramChannelOptionDto,
  TelegramDiscordBindingCreateRequest,
  TelegramDiscordBindingDto,
  TelegramDiscordChannelStateDto,
} from "@/shared/api";
import { TelegramDiscordBridge } from "@/shared/api/http-clients/TelegramDiscordBridge";
import { useAsyncResource } from "@/shared/hooks";
import { useToastModal } from "@/shared/utils/ToastModal";

import {
  BindingFormModal,
  type ChannelPickerItem,
  ChannelPickerModal,
} from "./components";

interface BindingFormState {
  telegramChannelId: string;
  discordChannelId: string;
}

interface BridgeSnapshot {
  bindings: TelegramDiscordBindingDto[];
  states: TelegramDiscordChannelStateDto[];
}

interface ChannelOptionsSnapshot {
  telegram: TelegramChannelOptionDto[];
  discord: DiscordChannelOptionDto[];
}

const defaultForm: BindingFormState = {
  telegramChannelId: "",
  discordChannelId: "",
};

const selectId = (id: string) => (previous: BindingFormState) => ({
  ...previous,
  telegramChannelId: id,
});

const TelegramDiscordBridgePage: React.FC = () => {
  const { showToast } = useToastModal();
  const api = useMemo(() => new TelegramDiscordBridge(), []);

  const [form, setForm] = useState<BindingFormState>({ ...defaultForm });
  const [filter, setFilter] = useState("");
  const [statesFilter, setStatesFilter] = useState("");
  const [processingIds, setProcessingIds] = useState<ReadonlySet<string>>(
    new Set()
  );
  const [actionError, setActionError] = useState("");
  const [creating, setCreating] = useState(false);
  const [showCreateModal, setShowCreateModal] = useState(false);
  const [showTelegramPicker, setShowTelegramPicker] = useState(false);
  const [showDiscordPicker, setShowDiscordPicker] = useState(false);
  const [telegramSearch, setTelegramSearch] = useState("");
  const [discordSearch, setDiscordSearch] = useState("");

  const {
    data,
    loading,
    error: loadError,
    retry: reloadBridge,
  } = useAsyncResource<BridgeSnapshot>(
    async signal => {
      try {
        const [bindingsResult, statesResult] = await Promise.all([
          api.telegramDiscordBridgeBindingsList({ signal }),
          api.telegramDiscordBridgeStatesList({ signal }),
        ]);

        return {
          bindings: Array.isArray(bindingsResult.data.data)
            ? bindingsResult.data.data
            : [],
          states: Array.isArray(statesResult.data.data)
            ? statesResult.data.data
            : [],
        };
      } catch (error_) {
        if (!signal.aborted) {
          showToast({
            success: false,
            message:
              error_ instanceof Error
                ? error_.message
                : "Не удалось загрузить данные моста Telegram ↔ Discord",
          });
        }
        throw error_;
      }
    },
    [api, showToast]
  );

  const {
    data: channelOptions,
    loading: loadingChannelOptions,
    error: channelOptionsError,
    retry: reloadChannelOptions,
  } = useAsyncResource<ChannelOptionsSnapshot>(
    async signal => {
      try {
        const [telegramChannelsResult, discordChannelsResult] =
          await Promise.all([
            api.telegramDiscordBridgeTelegramChannelsList({ signal }),
            api.telegramDiscordBridgeDiscordChannelsList({ signal }),
          ]);

        return {
          telegram: Array.isArray(telegramChannelsResult.data.data)
            ? telegramChannelsResult.data.data
            : [],
          discord: Array.isArray(discordChannelsResult.data.data)
            ? discordChannelsResult.data.data
            : [],
        };
      } catch (error_) {
        if (!signal.aborted) {
          showToast({
            success: false,
            message:
              error_ instanceof Error
                ? error_.message
                : "Не удалось загрузить списки каналов",
          });
        }
        throw error_;
      }
    },
    [api, showToast]
  );

  const bindings = useMemo(() => data?.bindings ?? [], [data]);
  const states = useMemo(() => data?.states ?? [], [data]);
  const telegramChannels = useMemo(
    () => channelOptions?.telegram ?? [],
    [channelOptions]
  );
  const discordChannels = useMemo(
    () => channelOptions?.discord ?? [],
    [channelOptions]
  );

  const channelsErrorMessage = channelOptions
    ? undefined
    : channelOptionsError?.message;

  // Ключ приводится к строке: `TelegramChannelOptionDto.Id` — это `long` без
  // `WriteAsString`, на проводе приходит число, а идентификаторы Discord —
  // строки (snowflake не помещается в `Number`).
  const telegramChannelMap = useMemo(
    () =>
      new Map(
        telegramChannels.map(channel => [String(channel.id), channel.title])
      ),
    [telegramChannels]
  );

  const discordChannelMap = useMemo(
    () =>
      new Map(
        discordChannels.map(channel => [
          String(channel.id),
          `${channel.guildName} / #${channel.name}`,
        ])
      ),
    [discordChannels]
  );

  const filteredTelegramChannels = useMemo(() => {
    const query = telegramSearch.trim().toLowerCase();
    if (!query) {
      return telegramChannels;
    }
    return telegramChannels.filter(
      channel =>
        channel.title.toLowerCase().includes(query) ||
        String(channel.id).includes(query)
    );
  }, [telegramChannels, telegramSearch]);

  const filteredDiscordPickerChannels = useMemo(() => {
    const query = discordSearch.trim().toLowerCase();
    if (!query) {
      return discordChannels;
    }
    return discordChannels.filter(
      channel =>
        channel.name.toLowerCase().includes(query) ||
        channel.guildName.toLowerCase().includes(query) ||
        String(channel.id).includes(query)
    );
  }, [discordChannels, discordSearch]);

  const telegramPickerItems = useMemo<ChannelPickerItem[]>(
    () =>
      filteredTelegramChannels.map(channel => ({
        id: String(channel.id),
        title: channel.title,
        meta: `ID: ${channel.id}`,
      })),
    [filteredTelegramChannels]
  );

  const discordPickerItems = useMemo<ChannelPickerItem[]>(
    () =>
      filteredDiscordPickerChannels.map(channel => ({
        id: String(channel.id),
        title: channel.guildName,
        subtitle: channel.name,
        meta: `ID: ${channel.id}`,
      })),
    [filteredDiscordPickerChannels]
  );

  const selectedTelegramName = useMemo(
    () => telegramChannelMap.get(form.telegramChannelId) ?? "",
    [form.telegramChannelId, telegramChannelMap]
  );

  const selectedDiscordName = useMemo(
    () => discordChannelMap.get(form.discordChannelId) ?? "",
    [form.discordChannelId, discordChannelMap]
  );

  const filteredBindings = useMemo(() => {
    const query = filter.trim().toLowerCase();
    if (!query) {
      return bindings;
    }

    return bindings.filter(binding => {
      const telegramId = String(binding.telegramChannelId ?? "");
      const discordId = String(binding.discordChannelId ?? "");
      const telegramName = (
        telegramChannelMap.get(String(binding.telegramChannelId)) ?? ""
      ).toLowerCase();
      const discordName = (
        discordChannelMap.get(String(binding.discordChannelId)) ?? ""
      ).toLowerCase();

      return (
        telegramId.includes(query) ||
        discordId.includes(query) ||
        telegramName.includes(query) ||
        discordName.includes(query)
      );
    });
  }, [bindings, discordChannelMap, filter, telegramChannelMap]);

  const filteredStates = useMemo(() => {
    const query = statesFilter.trim();
    if (!query) {
      return states;
    }

    return states.filter(state =>
      String(state.telegramChannelId ?? "").includes(query)
    );
  }, [states, statesFilter]);

  const ensureChannelOptions = useCallback(() => {
    if (!channelOptions && !loadingChannelOptions) {
      reloadChannelOptions();
    }
  }, [channelOptions, loadingChannelOptions, reloadChannelOptions]);

  const setProcessing = useCallback((id: string, isProcessing: boolean) => {
    setProcessingIds(previous => {
      const next = new Set(previous);
      if (isProcessing) {
        next.add(id);
      } else {
        next.delete(id);
      }
      return next;
    });
  }, []);

  const openCreateModal = useCallback(() => {
    setActionError("");
    setShowCreateModal(true);
    ensureChannelOptions();
  }, [ensureChannelOptions]);

  const openTelegramPicker = useCallback(() => {
    setTelegramSearch("");
    setShowTelegramPicker(true);
    ensureChannelOptions();
  }, [ensureChannelOptions]);

  const openDiscordPicker = useCallback(() => {
    setDiscordSearch("");
    setShowDiscordPicker(true);
    ensureChannelOptions();
  }, [ensureChannelOptions]);

  const handleSelectTelegram = useCallback((id: string) => {
    setForm(selectId(id));
    setShowTelegramPicker(false);
  }, []);

  const handleSelectDiscord = useCallback((id: string) => {
    setForm(previous => ({ ...previous, discordChannelId: id }));
    setShowDiscordPicker(false);
  }, []);

  const handleCreateBinding = useCallback(
    async (event: React.FormEvent) => {
      event.preventDefault();
      setCreating(true);
      setActionError("");

      const telegramChannelId = Number(form.telegramChannelId);
      const discordChannelId = form.discordChannelId;
      const isValidIds =
        Number.isFinite(telegramChannelId) &&
        discordChannelId.length > 0 &&
        telegramChannelId !== 0;

      if (!isValidIds) {
        const message =
          "Не удалось создать привязку: выберите корректные Telegram и Discord каналы";
        setActionError(message);
        showToast({ success: false, message });
        setCreating(false);
        return;
      }

      const payload: TelegramDiscordBindingCreateRequest = {
        telegramChannelId,
        discordChannelId,
      };

      try {
        const result = await api.telegramDiscordBridgeBindingsCreate(payload);
        showToast(result.data);
        setForm({ ...defaultForm });
        setShowCreateModal(false);
        reloadBridge();
      } catch (error_) {
        const message =
          error_ instanceof Error
            ? error_.message
            : "Не удалось создать привязку";
        setActionError(message);
        showToast({ success: false, message });
      } finally {
        setCreating(false);
      }
    },
    [api, form, reloadBridge, showToast]
  );

  const handleDelete = useCallback(
    async (id?: string) => {
      if (!id) {
        return;
      }

      setProcessing(id, true);
      try {
        const result = await api.telegramDiscordBridgeBindingsDelete(id);
        showToast(result.data);
        reloadBridge();
      } catch (error_) {
        const message =
          error_ instanceof Error
            ? error_.message
            : "Не удалось удалить привязку";
        setActionError(message);
        showToast({ success: false, message });
      } finally {
        setProcessing(id, false);
      }
    },
    [api, reloadBridge, setProcessing, showToast]
  );

  const handleToggleEnabled = useCallback(
    async (binding: TelegramDiscordBindingDto) => {
      if (!binding.id) {
        return;
      }

      setProcessing(binding.id, true);
      try {
        const result = await api.telegramDiscordBridgeBindingsEnabledUpdate(
          binding.id,
          { isEnabled: !binding.isEnabled }
        );
        showToast(result.data);
        reloadBridge();
      } catch (error_) {
        const message =
          error_ instanceof Error
            ? error_.message
            : "Не удалось обновить статус привязки";
        setActionError(message);
        showToast({ success: false, message });
      } finally {
        setProcessing(binding.id, false);
      }
    },
    [api, reloadBridge, setProcessing, showToast]
  );

  const bindingColumns = useMemo<ColumnsType<TelegramDiscordBindingDto>>(
    () => [
      {
        title: "Канал Telegram",
        key: "telegram",
        render: (_: unknown, record) => (
          <>
            {telegramChannelMap.get(String(record.telegramChannelId)) ??
              "Неизвестный канал"}{" "}
            ({record.telegramChannelId})
          </>
        ),
      },
      {
        title: "Канал Discord",
        key: "discord",
        render: (_: unknown, record) => (
          <>
            {discordChannelMap.get(String(record.discordChannelId)) ??
              "Неизвестный канал"}{" "}
            ({record.discordChannelId})
          </>
        ),
      },
      {
        title: "Статус",
        key: "status",
        render: (_: unknown, record) => (
          <Badge color={record.isEnabled ? "green" : "default"}>
            {record.isEnabled ? "Включена" : "Выключена"}
          </Badge>
        ),
      },
      {
        title: "Ошибка",
        key: "lastError",
        render: (_: unknown, record) =>
          record.lastError ? (
            <Tooltip title={record.lastError}>
              <Badge
                color="red"
                text={
                  record.lastError.length > 50
                    ? `${record.lastError.slice(0, 50)}...`
                    : record.lastError
                }
              />
            </Tooltip>
          ) : (
            <Badge color="green" text="OK" />
          ),
      },
      {
        title: "Обновлено",
        dataIndex: "updatedAtUtc",
        key: "updatedAtUtc",
        render: (text: string) => new Date(text).toLocaleString(),
      },
      {
        title: "Действия",
        key: "actions",
        render: (_: unknown, record) => {
          const isProcessing = !!record.id && processingIds.has(record.id);
          return (
            <Space>
              <Button
                size="small"
                type="default"
                disabled={isProcessing}
                onClick={() => void handleToggleEnabled(record)}
              >
                {record.isEnabled ? "Выключить" : "Включить"}
              </Button>
              <Button
                size="small"
                danger
                disabled={isProcessing}
                onClick={() => void handleDelete(record.id)}
              >
                Удалить
              </Button>
            </Space>
          );
        },
      },
    ],
    [
      discordChannelMap,
      handleDelete,
      handleToggleEnabled,
      processingIds,
      telegramChannelMap,
    ]
  );

  const stateColumns = useMemo<ColumnsType<TelegramDiscordChannelStateDto>>(
    () => [
      {
        title: "ID Telegram-канала",
        dataIndex: "telegramChannelId",
        key: "telegramChannelId",
      },
      {
        title: "ID последнего обработанного сообщения",
        dataIndex: "lastProcessedMessageId",
        key: "lastProcessedMessageId",
      },
      {
        title: "Последнее обновление",
        dataIndex: "lastUpdatedUtc",
        key: "lastUpdatedUtc",
        render: (text: string) => new Date(text).toLocaleString(),
      },
    ],
    []
  );

  const isFatalLoadError = !!loadError && !data;

  return (
    <div className="mx-auto min-h-screen w-full max-w-[1200px] px-6 py-8">
      <div className="mb-6 flex flex-wrap items-center justify-between gap-2">
        <h1 className="m-0 text-[26px] leading-tight font-semibold tracking-tight">
          Мост Telegram ↔ Discord
        </h1>
        <div className="flex items-center gap-2">
          <Button type="primary" onClick={openCreateModal}>
            Создать мост
          </Button>
          <Button
            type="default"
            size="small"
            onClick={reloadBridge}
            loading={loading}
            aria-label="Обновить данные моста"
            icon={
              loading ? undefined : <RefreshCw size={14} aria-hidden="true" />
            }
          />
        </div>
      </div>

      {actionError && (
        <Alert
          type="error"
          message={actionError}
          closable
          onClose={() => setActionError("")}
          className="mb-3"
        />
      )}

      <BindingFormModal
        open={showCreateModal}
        creating={creating}
        loadingChannels={loadingChannelOptions}
        channelsError={channelsErrorMessage}
        telegramName={selectedTelegramName}
        discordName={selectedDiscordName}
        onClose={() => setShowCreateModal(false)}
        onSubmit={handleCreateBinding}
        onOpenTelegramPicker={openTelegramPicker}
        onOpenDiscordPicker={openDiscordPicker}
      />

      <ChannelPickerModal
        open={showTelegramPicker}
        title="Выберите Telegram-канал"
        testIdPrefix="telegram"
        searchPlaceholder="Поиск по названию канала"
        searchValue={telegramSearch}
        onSearchChange={setTelegramSearch}
        items={telegramPickerItems}
        selectedId={form.telegramChannelId}
        loading={loadingChannelOptions}
        error={channelsErrorMessage}
        onRetry={reloadChannelOptions}
        onSelect={handleSelectTelegram}
        onClose={() => setShowTelegramPicker(false)}
      />

      <ChannelPickerModal
        open={showDiscordPicker}
        title="Выберите Discord-канал"
        testIdPrefix="discord"
        searchPlaceholder="Поиск по названию канала или сервера"
        searchValue={discordSearch}
        onSearchChange={setDiscordSearch}
        items={discordPickerItems}
        selectedId={form.discordChannelId}
        loading={loadingChannelOptions}
        error={channelsErrorMessage}
        onRetry={reloadChannelOptions}
        onSelect={handleSelectDiscord}
        onClose={() => setShowDiscordPicker(false)}
      />

      {isFatalLoadError ? (
        <Card>
          <StateBlock.Error
            title="Не удалось загрузить данные моста"
            subTitle={loadError?.message}
            extra={<Button onClick={reloadBridge}>Повторить</Button>}
          />
        </Card>
      ) : (
        <>
          <Card className="mb-4">
            <div className="flex flex-wrap items-center justify-between gap-2 border-b border-[var(--site-border-primary)] px-4 py-3">
              <h2 className="m-0 text-[15px] font-semibold">Привязки</h2>
              <Input
                aria-label="Поиск привязок"
                className="max-w-80"
                placeholder="Поиск: ID, название Telegram, сервер/канал Discord"
                value={filter}
                onChange={event => setFilter(event.target.value)}
              />
            </div>
            <div className="overflow-x-auto px-4 pt-3">
              {loading ? (
                <StateBlock.Loading />
              ) : filteredBindings.length === 0 ? (
                <StateBlock.Empty description="Привязки по фильтру не найдены" />
              ) : (
                <DataTable
                  columns={bindingColumns}
                  dataSource={filteredBindings}
                  rowKey="id"
                  pagination={false}
                  emptyText="Привязок пока нет"
                />
              )}
            </div>
          </Card>

          <Card>
            <div className="flex flex-wrap items-center justify-between gap-2 border-b border-[var(--site-border-primary)] px-4 py-3">
              <h2 className="m-0 text-[15px] font-semibold">
                Состояние каналов
              </h2>
              <Input
                aria-label="Поиск по ID Telegram-канала"
                className="max-w-80"
                placeholder="Поиск по ID Telegram-канала"
                value={statesFilter}
                onChange={event => setStatesFilter(event.target.value)}
              />
            </div>
            <div className="overflow-x-auto px-4 pt-3">
              {loading ? (
                <StateBlock.Loading />
              ) : filteredStates.length === 0 ? (
                <StateBlock.Empty description="Состояния по фильтру не найдены" />
              ) : (
                <DataTable
                  columns={stateColumns}
                  dataSource={filteredStates}
                  rowKey={record =>
                    `${record.telegramChannelId}-${record.lastProcessedMessageId}`
                  }
                  pagination={false}
                  emptyText="Состояний пока нет"
                />
              )}
            </div>
          </Card>
        </>
      )}
    </div>
  );
};

export default TelegramDiscordBridgePage;
