import { Badge, Button, Card, Popconfirm, Space, Switch } from "antd";
import type { ColumnsType } from "antd/es/table";
import { ArrowDown, ArrowUp, Plus, RefreshCw } from "lucide-react";
import { useCallback, useEffect, useMemo, useState } from "react";

import { DataTable, StateBlock } from "@/components/ui";
import type {
  LinkRuleDto,
  LinkRulePlatform,
  LinkRuleSaveRequest,
  LinkRulesSnapshot,
} from "@/shared/api/manual/linkRules";
import {
  DiscordLinkRulesApi,
  LinkRulesApi,
  TelegramLinkRulesApi,
} from "@/shared/api/manual/linkRules";
import { useAsyncResource } from "@/shared/hooks";
import { messageOf } from "@/shared/types/OperationResult";
import { useToastModal } from "@/shared/utils/ToastModal";

import { RuleFormModal } from "./components/RuleFormModal";
import {
  ACTION_LABELS,
  CHAT_SCOPE_LABELS,
  type LinkRulesClients,
  PLATFORM_LABELS,
  toSaveRequest,
} from "./linkRulesUi";

const PLATFORM_COLORS: Record<LinkRulePlatform, string> = {
  Telegram: "blue",
  Discord: "purple",
};

const LinkRulesPage: React.FC = () => {
  const { showToast } = useToastModal();

  const clients = useMemo<LinkRulesClients>(
    () => ({
      rules: new LinkRulesApi(),
      telegram: new TelegramLinkRulesApi(),
      discord: new DiscordLinkRulesApi(),
    }),
    []
  );

  const {
    data,
    loading,
    error: loadError,
    retry,
  } = useAsyncResource<LinkRulesSnapshot>(
    async signal => {
      const result = await clients.rules.linkRulesList({ signal });
      const snapshot = result.data.data;

      return {
        masterEnabled: Boolean(snapshot?.masterEnabled),
        rules: Array.isArray(snapshot?.rules) ? snapshot.rules : [],
      };
    },
    [clients]
  );

  const rules = useMemo(
    () => (data?.rules ?? []).toSorted((a, b) => a.order - b.order),
    [data]
  );

  const [masterEnabled, setMasterEnabled] = useState(false);
  const [savedMasterEnabled, setSavedMasterEnabled] = useState(false);
  const [savingMaster, setSavingMaster] = useState(false);

  const [busyIds, setBusyIds] = useState<ReadonlySet<string>>(new Set());
  const [formOpen, setFormOpen] = useState(false);
  const [editingRule, setEditingRule] = useState<LinkRuleDto>();

  useEffect(() => {
    if (!data) {
      return;
    }

    setMasterEnabled(data.masterEnabled);
    setSavedMasterEnabled(data.masterEnabled);
  }, [data]);

  // Подпись описывает сохранённое значение: несохранённое изменение видно по
  // активной кнопке «Сохранить», а до загрузки состояние неизвестно.
  let masterStatusText = "Проверяем состояние...";
  if (data) {
    masterStatusText = savedMasterEnabled ? "Фича включена" : "Фича выключена";
  }

  const setBusy = useCallback((id: string, isBusy: boolean) => {
    setBusyIds(previous => {
      const next = new Set(previous);
      if (isBusy) {
        next.add(id);
      } else {
        next.delete(id);
      }
      return next;
    });
  }, []);

  const openCreate = useCallback(() => {
    setEditingRule(undefined);
    setFormOpen(true);
  }, []);

  const openEdit = useCallback((rule: LinkRuleDto) => {
    setEditingRule(rule);
    setFormOpen(true);
  }, []);

  const closeForm = useCallback(() => {
    setFormOpen(false);
    setEditingRule(undefined);
  }, []);

  const defaultOrder = useMemo(
    () =>
      rules.length === 0 ? 0 : Math.max(...rules.map(rule => rule.order)) + 1,
    [rules]
  );

  const handleSaveMaster = async () => {
    setSavingMaster(true);
    try {
      await clients.rules.linkRulesMasterEnabledUpdate({
        enabled: masterEnabled,
      });
      setSavedMasterEnabled(masterEnabled);
      showToast({
        success: true,
        message: masterEnabled
          ? "Замена ссылок включена"
          : "Замена ссылок выключена",
      });
    } catch (error_) {
      showToast({
        success: false,
        message: messageOf(
          error_,
          "Не удалось сохранить состояние выключателя"
        ),
      });
    } finally {
      setSavingMaster(false);
    }
  };

  const handleToggleEnabled = useCallback(
    async (rule: LinkRuleDto) => {
      setBusy(rule.id, true);
      try {
        await clients.rules.linkRulesUpdate(
          rule.id,
          toSaveRequest(rule, { isEnabled: !rule.isEnabled })
        );
        showToast({
          success: true,
          message: `Правило «${rule.name}» ${rule.isEnabled ? "выключено" : "включено"}`,
        });
        retry();
      } catch (error_) {
        showToast({
          success: false,
          message: messageOf(error_, "Не удалось изменить правило"),
        });
      } finally {
        setBusy(rule.id, false);
      }
    },
    [clients, retry, setBusy, showToast]
  );

  const handleMove = useCallback(
    async (rule: LinkRuleDto, direction: -1 | 1) => {
      const index = rules.findIndex(item => item.id === rule.id);
      const neighbour = rules[index + direction];

      if (!neighbour) {
        return;
      }

      setBusy(rule.id, true);
      setBusy(neighbour.id, true);
      try {
        await Promise.all([
          clients.rules.linkRulesUpdate(
            rule.id,
            toSaveRequest(rule, { order: neighbour.order })
          ),
          clients.rules.linkRulesUpdate(
            neighbour.id,
            toSaveRequest(neighbour, { order: rule.order })
          ),
        ]);
        showToast({ success: true, message: "Порядок правил обновлён" });
        retry();
      } catch (error_) {
        showToast({
          success: false,
          message: messageOf(error_, "Не удалось изменить порядок правил"),
        });
      } finally {
        setBusy(rule.id, false);
        setBusy(neighbour.id, false);
      }
    },
    [clients, retry, rules, setBusy, showToast]
  );

  const handleDelete = useCallback(
    async (rule: LinkRuleDto) => {
      setBusy(rule.id, true);
      try {
        await clients.rules.linkRulesDelete(rule.id);
        showToast({ success: true, message: `Правило «${rule.name}» удалено` });
        retry();
      } catch (error_) {
        showToast({
          success: false,
          message: messageOf(error_, "Не удалось удалить правило"),
        });
      } finally {
        setBusy(rule.id, false);
      }
    },
    [clients, retry, setBusy, showToast]
  );

  // Ошибку сохранения показывает RuleFormModal у формы и режет её из тоста,
  // иначе на одно действие приходится два сообщения. Действия страницы
  // (удаление, переключатели, порядок) показывают отказ только тостом.
  const handleSaveRule = async (request: LinkRuleSaveRequest) => {
    if (editingRule) {
      await clients.rules.linkRulesUpdate(editingRule.id, request);
      showToast({
        success: true,
        message: `Правило «${request.name}» обновлено`,
      });
    } else {
      await clients.rules.linkRulesCreate(request);
      showToast({
        success: true,
        message: `Правило «${request.name}» создано`,
      });
    }

    closeForm();
    retry();
  };

  const columns = useMemo<ColumnsType<LinkRuleDto>>(
    () => [
      {
        title: "Порядок",
        key: "order",
        render: (_: unknown, record) => {
          const index = rules.findIndex(item => item.id === record.id);
          const isBusy = busyIds.has(record.id);

          return (
            <Space size={4}>
              <Button
                size="small"
                type="text"
                disabled={index <= 0 || isBusy}
                aria-label={`Поднять правило «${record.name}»`}
                icon={<ArrowUp size={14} aria-hidden="true" />}
                onClick={() => void handleMove(record, -1)}
              />
              <Button
                size="small"
                type="text"
                disabled={index >= rules.length - 1 || isBusy}
                aria-label={`Опустить правило «${record.name}»`}
                icon={<ArrowDown size={14} aria-hidden="true" />}
                onClick={() => void handleMove(record, 1)}
              />
              <span className="text-[var(--site-text-secondary)]">
                {record.order}
              </span>
            </Space>
          );
        },
      },
      {
        title: "Название",
        dataIndex: "name",
        key: "name",
      },
      {
        title: "Платформы",
        key: "platforms",
        render: (_: unknown, record) =>
          record.platforms.length === 0 ? (
            <span className="text-[var(--site-text-tertiary)]">—</span>
          ) : (
            <Space size={4} wrap>
              {record.platforms.map(platform => (
                <Badge key={platform} color={PLATFORM_COLORS[platform]}>
                  {PLATFORM_LABELS[platform]}
                </Badge>
              ))}
            </Space>
          ),
      },
      {
        title: "Действие",
        key: "action",
        render: (_: unknown, record) => ACTION_LABELS[record.action],
      },
      {
        title: "Область чатов",
        key: "chatScope",
        render: (_: unknown, record) =>
          record.chatScope === "All"
            ? CHAT_SCOPE_LABELS.All
            : `${CHAT_SCOPE_LABELS[record.chatScope]} (${record.chats.length})`,
      },
      {
        title: "Включено",
        key: "isEnabled",
        render: (_: unknown, record) => (
          <Switch
            size="small"
            checked={record.isEnabled}
            loading={busyIds.has(record.id)}
            aria-label={`Правило «${record.name}» включено`}
            onChange={() => void handleToggleEnabled(record)}
          />
        ),
      },
      {
        title: "Действия",
        key: "actions",
        render: (_: unknown, record) => (
          <Space>
            <Button size="small" onClick={() => openEdit(record)}>
              Изменить
            </Button>
            <Popconfirm
              title={`Удалить правило «${record.name}»?`}
              okText="Удалить"
              cancelText="Отмена"
              okButtonProps={{ danger: true }}
              onConfirm={() => void handleDelete(record)}
            >
              <Button size="small" danger disabled={busyIds.has(record.id)}>
                Удалить
              </Button>
            </Popconfirm>
          </Space>
        ),
      },
    ],
    [busyIds, handleDelete, handleMove, handleToggleEnabled, openEdit, rules]
  );

  return (
    <div className="mx-auto min-h-screen w-full max-w-[1200px] px-6 py-8">
      <div className="mb-2 flex flex-wrap items-center justify-between gap-2">
        <h1 className="m-0 text-[26px] leading-tight font-semibold tracking-tight">
          Правила ссылок
        </h1>
        <Button
          type="default"
          size="small"
          onClick={retry}
          loading={loading}
          aria-label="Обновить правила"
          icon={
            loading ? undefined : <RefreshCw size={14} aria-hidden="true" />
          }
        />
      </div>
      <p className="mt-0 mb-6 text-sm text-[var(--site-text-secondary)]">
        Регулярные выражения находят ссылки в сообщениях Telegram и Discord, а
        замена подставляет адрес из настроек. Правила применяются по порядку;
        общий выключатель отключает все правила сразу.
      </p>

      {loadError && !data ? (
        <Card>
          <StateBlock.Error
            title="Не удалось загрузить правила"
            subTitle={messageOf(loadError, "Неизвестная ошибка")}
            extra={<Button onClick={retry}>Повторить</Button>}
          />
        </Card>
      ) : (
        <>
          <Card className="mb-4">
            <div className="flex flex-wrap items-center justify-between gap-3 px-4 py-3">
              <div>
                <h2 className="m-0 text-[15px] font-semibold">
                  Общий выключатель
                </h2>
                <p className="mt-1 mb-0 text-xs text-[var(--site-text-secondary)]">
                  Пока выключатель снят, правила не применяются ни в Telegram,
                  ни в Discord.
                </p>
              </div>
              <div className="flex flex-wrap items-center gap-3">
                <Switch
                  id="link-rules-master-enabled"
                  checked={masterEnabled}
                  aria-label="Фича замены ссылок"
                  onChange={setMasterEnabled}
                />
                <span className="text-sm">{masterStatusText}</span>
                <Button
                  type="primary"
                  loading={savingMaster}
                  disabled={masterEnabled === savedMasterEnabled}
                  onClick={() => void handleSaveMaster()}
                >
                  Сохранить
                </Button>
              </div>
            </div>
          </Card>

          <Card>
            <div className="flex flex-wrap items-center justify-between gap-2 border-b border-[var(--site-border-primary)] px-4 py-3">
              <h2 className="m-0 text-[15px] font-semibold">Правила</h2>
              <Button
                type="primary"
                icon={<Plus size={14} aria-hidden="true" />}
                onClick={openCreate}
              >
                Создать правило
              </Button>
            </div>
            <div className="overflow-x-auto px-4 pt-3">
              {loading && rules.length === 0 ? (
                <StateBlock.Loading description="Загрузка правил..." />
              ) : rules.length === 0 ? (
                <StateBlock.Empty description="Правил пока нет" />
              ) : (
                <DataTable
                  columns={columns}
                  dataSource={rules}
                  rowKey="id"
                  pagination={false}
                  emptyText="Правил пока нет"
                />
              )}
            </div>
          </Card>
        </>
      )}

      {formOpen && (
        <RuleFormModal
          rule={editingRule}
          defaultOrder={defaultOrder}
          clients={clients}
          onClose={closeForm}
          onSubmit={handleSaveRule}
        />
      )}
    </div>
  );
};

export default LinkRulesPage;
