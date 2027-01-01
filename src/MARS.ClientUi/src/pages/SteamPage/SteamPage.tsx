import {
  Badge,
  Button,
  Card,
  Popconfirm,
  Space,
  Switch,
  Table,
  Tag,
  Tooltip,
} from "antd";
import type { ColumnsType } from "antd/es/table";
import { Pencil, Plus, RefreshCw, Trash2, UserPlus } from "lucide-react";
import { useCallback, useMemo, useState } from "react";

import { StateBlock } from "@/components/ui";
import type {
  SteamStreamerDto,
  SteamStreamerRequest,
  SteamTargetDto,
  SteamTargetRequest,
} from "@/shared/api/steam";
import { useAsyncResource } from "@/shared/hooks";
import { messageOf } from "@/shared/types/OperationResult";
import { useToastModal } from "@/shared/utils/ToastModal";

import SteamAccountCard from "./components/SteamAccountCard";
import StreamerFormModal from "./components/StreamerFormModal";
import TargetFormModal from "./components/TargetFormModal";
import styles from "./SteamPage.module.scss";
import { useSteamHub } from "./store/useSteamHub";
import { useSteamStore } from "./store/useSteamStore";
import {
  collectTargets,
  describeTargetCheck,
  describeTargetRoute,
  describeTargetStatus,
  isTargetNotFriends,
  type TargetRow,
} from "./steamUi";

type StreamerModalState =
  | { mode: "create" }
  | { mode: "edit"; streamer: SteamStreamerDto }
  | null;

interface TargetModalState {
  target?: SteamTargetDto;
  streamerId?: number;
}

const SteamPage: React.FC = () => {
  const { showToast } = useToastModal();
  const load = useSteamStore(state => state.load);
  const streamers = useSteamStore(state => state.streamers);
  const targetStates = useSteamStore(state => state.targetStates);
  const settings = useSteamStore(state => state.settings);
  const updateSettings = useSteamStore(state => state.updateSettings);
  const createStreamer = useSteamStore(state => state.createStreamer);
  const updateStreamer = useSteamStore(state => state.updateStreamer);
  const deleteStreamer = useSteamStore(state => state.deleteStreamer);
  const createTarget = useSteamStore(state => state.createTarget);
  const updateTarget = useSteamStore(state => state.updateTarget);
  const deleteTarget = useSteamStore(state => state.deleteTarget);
  const inviteTarget = useSteamStore(state => state.inviteTarget);
  const resolve = useSteamStore(state => state.resolve);

  const {
    loading,
    error: loadError,
    retry,
  } = useAsyncResource(async () => {
    await load();
  }, [load]);

  useSteamHub();

  const [streamerModal, setStreamerModal] = useState<StreamerModalState>(null);
  const [targetModal, setTargetModal] = useState<TargetModalState | null>(null);
  const [invitingTargetId, setInvitingTargetId] = useState<number | null>(null);
  const [savingSettings, setSavingSettings] = useState(false);

  const targetRows = useMemo(() => collectTargets(streamers), [streamers]);
  const totalTargets = targetRows.length;

  const handleSaveStreamer = async (request: SteamStreamerRequest) => {
    if (streamerModal?.mode === "edit") {
      await updateStreamer(streamerModal.streamer.id, request);
      showToast({
        success: true,
        message: `Стример ${request.twitchLogin} обновлён`,
      });
    } else {
      await createStreamer(request);
      showToast({
        success: true,
        message: `Стример ${request.twitchLogin} добавлен`,
      });
    }

    setStreamerModal(null);
  };

  const handleDeleteStreamer = async (streamer: SteamStreamerDto) => {
    try {
      await deleteStreamer(streamer.id);
      showToast({
        success: true,
        message: `Стример ${streamer.twitchLogin} удалён`,
      });
    } catch (error) {
      showToast({
        success: false,
        message: messageOf(error, "Не удалось удалить стримера"),
      });
    }
  };

  const handleSaveTarget = async (
    streamerId: number,
    request: SteamTargetRequest
  ) => {
    if (targetModal?.target) {
      await updateTarget(targetModal.target.id, request);
      showToast({ success: true, message: "Цель обновлена" });
    } else {
      await createTarget(streamerId, request);
      showToast({ success: true, message: "Цель добавлена" });
    }

    setTargetModal(null);
  };

  const handleDeleteTarget = async (target: SteamTargetDto) => {
    try {
      await deleteTarget(target.id);
      showToast({ success: true, message: "Цель удалена" });
    } catch (error) {
      showToast({
        success: false,
        message: messageOf(error, "Не удалось удалить цель"),
      });
    }
  };

  const handleInviteTarget = useCallback(
    async (targetId: number) => {
      if (invitingTargetId !== null) {
        return;
      }

      setInvitingTargetId(targetId);
      try {
        const message = await inviteTarget(targetId);
        showToast({ success: true, message });
      } catch (error) {
        showToast({
          success: false,
          message: messageOf(error, "Не удалось отправить запрос в друзья"),
        });
      } finally {
        setInvitingTargetId(null);
      }
    },
    [inviteTarget, invitingTargetId, showToast]
  );

  const handleForwardLobbyInvitesChange = async (isForwarding: boolean) => {
    setSavingSettings(true);
    try {
      const updated = await updateSettings({
        forwardLobbyInvites: isForwarding,
      });
      showToast({
        success: true,
        message: updated.forwardLobbyInvites
          ? "Пересылка приглашений включена"
          : "Пересылка приглашений выключена",
      });
    } catch (error) {
      showToast({
        success: false,
        message: messageOf(error, "Не удалось сохранить настройки"),
      });
    } finally {
      setSavingSettings(false);
    }
  };

  const streamerColumns = useMemo<ColumnsType<SteamStreamerDto>>(
    () => [
      {
        title: "Twitch",
        key: "twitchLogin",
        render: (_, streamer) => (
          <Space size={6} wrap>
            <span className={styles.strong}>{streamer.twitchLogin}</span>
            {!streamer.isEnabled && <Tag>выключен</Tag>}
          </Space>
        ),
      },
      {
        title: "Discord",
        key: "discord",
        render: (_, streamer) => {
          const parts = [
            streamer.discordGuildId && `сервер ${streamer.discordGuildId}`,
            streamer.discordChannelId && `канал ${streamer.discordChannelId}`,
          ].filter(Boolean);

          return parts.length > 0 ? (
            <span className={styles.secondary}>{parts.join(" · ")}</span>
          ) : (
            <span className={styles.secondary}>—</span>
          );
        },
      },
      {
        title: "Целей",
        key: "targets",
        width: 90,
        render: (_, streamer) => streamer.targets.length,
      },
      {
        title: "Действия",
        key: "actions",
        width: 200,
        render: (_, streamer) => (
          <Space>
            <Button
              size="small"
              icon={<Pencil size={13} aria-hidden="true" />}
              onClick={() => setStreamerModal({ mode: "edit", streamer })}
            >
              Изменить
            </Button>
            <Popconfirm
              title={`Удалить стримера ${streamer.twitchLogin}?`}
              description="Его цели тоже будут удалены."
              okText="Удалить"
              cancelText="Отмена"
              okButtonProps={{ danger: true }}
              onConfirm={() => void handleDeleteStreamer(streamer)}
            >
              <Button
                danger
                size="small"
                icon={<Trash2 size={13} aria-hidden="true" />}
              >
                Удалить
              </Button>
            </Popconfirm>
          </Space>
        ),
      },
    ],
    // Колбэки удаления и открытия формы меняются вместе с модалкой.
    // eslint-disable-next-line react-hooks/exhaustive-deps
    [streamerModal]
  );

  const targetColumns = useMemo<ColumnsType<TargetRow>>(
    () => [
      {
        title: "Стример",
        key: "streamer",
        render: (_, row) => (
          <Space size={6} wrap>
            <span className={styles.strong}>{row.streamer.twitchLogin}</span>
            {!row.streamer.isEnabled && <Tag>стример выключен</Tag>}
          </Space>
        ),
      },
      {
        title: "SteamID64",
        key: "steamId64",
        render: (_, row) => (
          <span className={styles.mono}>{row.target.steamId64}</span>
        ),
      },
      {
        title: "Appid",
        key: "appIds",
        render: (_, row) =>
          row.target.appIds.length > 0 ? (
            <span className={styles.mono}>{row.target.appIds.join(", ")}</span>
          ) : (
            <span className={styles.secondary}>—</span>
          ),
      },
      {
        title: "Маршрут",
        key: "discordUserId",
        width: 130,
        render: (_, row) => {
          const route = describeTargetRoute(row.target, row.streamer);

          return (
            <Tooltip title={route.tooltip}>
              <Tag color={route.label === "Discord" ? "blue" : undefined}>
                {route.label}
              </Tag>
            </Tooltip>
          );
        },
      },
      {
        title: "Состояние",
        key: "status",
        width: 140,
        render: (_, row) => {
          const status = describeTargetStatus(
            targetStates[row.target.id]?.status
          );
          const tag = <Tag color={status.color}>{status.text}</Tag>;

          return status.tooltip ? (
            <Tooltip title={status.tooltip}>{tag}</Tooltip>
          ) : (
            tag
          );
        },
      },
      {
        title: "Проверка",
        key: "check",
        width: 200,
        render: (_, row) => {
          const check = describeTargetCheck(targetStates[row.target.id]?.check);

          return (
            <Tooltip title={check.tooltip}>
              <Badge status={check.color} text={check.text} />
            </Tooltip>
          );
        },
      },
      {
        title: "Цель",
        key: "isEnabled",
        width: 110,
        render: (_, row) =>
          row.target.isEnabled ? (
            <Tag color="success">включена</Tag>
          ) : (
            <Tag>выключена</Tag>
          ),
      },
      {
        title: "Незаходимые",
        key: "sendNonJoinableLobbies",
        width: 130,
        render: (_, row) => (
          <span className={styles.secondary}>
            {row.target.sendNonJoinableLobbies ? "отправлять" : "пропускать"}
          </span>
        ),
      },
      {
        title: "Шаблон",
        key: "messageTemplate",
        width: 220,
        render: (_, row) => {
          const template = row.target.messageTemplate;

          return template ? (
            <Tooltip title={template}>
              <span className={styles.templatePreview}>{template}</span>
            </Tooltip>
          ) : (
            <span className={styles.secondary}>по умолчанию</span>
          );
        },
      },
      {
        title: "Действия",
        key: "actions",
        width: 340,
        render: (_, row) => (
          <Space>
            {isTargetNotFriends(targetStates[row.target.id]?.status) && (
              <Button
                size="small"
                icon={<UserPlus size={13} aria-hidden="true" />}
                disabled={invitingTargetId !== null}
                loading={invitingTargetId === row.target.id}
                onClick={() => void handleInviteTarget(row.target.id)}
              >
                Пригласить
              </Button>
            )}
            <Button
              size="small"
              icon={<Pencil size={13} aria-hidden="true" />}
              onClick={() => setTargetModal({ target: row.target })}
            >
              Изменить
            </Button>
            <Popconfirm
              title="Удалить цель?"
              description="Сообщения о её лобби перестанут приходить в Discord."
              okText="Удалить"
              cancelText="Отмена"
              okButtonProps={{ danger: true }}
              onConfirm={() => void handleDeleteTarget(row.target)}
            >
              <Button
                danger
                size="small"
                icon={<Trash2 size={13} aria-hidden="true" />}
              >
                Удалить
              </Button>
            </Popconfirm>
          </Space>
        ),
      },
    ],
    // eslint-disable-next-line react-hooks/exhaustive-deps
    [targetStates, invitingTargetId, handleInviteTarget]
  );

  const openTargetCreate = () => {
    if (streamers.length === 0) {
      showToast({ success: false, message: "Сначала добавьте стримера" });
      return;
    }

    setTargetModal({ streamerId: streamers[0].id });
  };

  return (
    <div className={styles.pageWrapper}>
      <div className={styles.header}>
        <div>
          <h1>Steam</h1>
          <p>
            Сервис следит за лобби Steam у выбранных стримеров и отправляет
            ссылки в Discord. Аккаунт нужен как источник presence, цели задают
            игры и получателей.
          </p>
        </div>
        <Button
          onClick={retry}
          loading={loading}
          aria-label="Обновить данные Steam"
          icon={
            loading ? undefined : <RefreshCw size={14} aria-hidden="true" />
          }
        >
          Обновить
        </Button>
      </div>

      {loadError && !loading ? (
        <Card>
          <StateBlock.Error
            title="Не удалось загрузить данные Steam"
            subTitle={messageOf(
              loadError,
              "Сервис не ответил. Проверьте подключение к Gateway и сервисный ключ."
            )}
            extra={<Button onClick={retry}>Повторить</Button>}
          />
        </Card>
      ) : (
        <>
          <SteamAccountCard />

          <Card className={styles.sectionCard}>
            <div className={styles.cardHeader}>
              <div>
                <h2 className={styles.cardTitle}>
                  Стримеры
                  <span className={styles.count}>{streamers.length}</span>
                </h2>
                <p className={styles.cardHint}>
                  Discord-сервер и канал, куда уходят сообщения о лобби.
                </p>
              </div>
              <Button
                type="primary"
                onClick={() => setStreamerModal({ mode: "create" })}
                icon={<Plus size={14} aria-hidden="true" />}
              >
                Добавить стримера
              </Button>
            </div>

            {loading && streamers.length === 0 ? (
              <StateBlock.Loading description="Загрузка стримеров..." />
            ) : streamers.length === 0 ? (
              <StateBlock.Empty description="Стримеров пока нет. Добавьте первого, чтобы настроить цели." />
            ) : (
              <div className={styles.tableWrapper}>
                <Table
                  rowKey="id"
                  size="middle"
                  columns={streamerColumns}
                  dataSource={streamers}
                  pagination={false}
                  scroll={{ x: 760 }}
                />
              </div>
            )}
          </Card>

          <Card className={styles.sectionCard}>
            <div className={styles.cardHeader}>
              <div>
                <h2 className={styles.cardTitle}>
                  Цели
                  <span className={styles.count}>{totalTargets}</span>
                </h2>
                <p className={styles.cardHint}>
                  Кого и какие игры отслеживать. Состояние обновляется в
                  реальном времени через хаб.
                </p>
              </div>
              <Space wrap>
                <Space size={8}>
                  <span
                    id="steam-forward-invites-label"
                    className={styles.settingsLabel}
                  >
                    Пересылать приглашения из ЛС
                  </span>
                  <Tooltip
                    title={
                      settings === null ? "Настройки не загружены" : undefined
                    }
                  >
                    <span>
                      <Switch
                        aria-labelledby="steam-forward-invites-label"
                        checked={settings?.forwardLobbyInvites ?? false}
                        disabled={savingSettings || settings === null}
                        loading={savingSettings}
                        onChange={isForwarding =>
                          void handleForwardLobbyInvitesChange(isForwarding)
                        }
                      />
                    </span>
                  </Tooltip>
                </Space>
                <Button
                  type="primary"
                  onClick={openTargetCreate}
                  icon={<Plus size={14} aria-hidden="true" />}
                >
                  Добавить цель
                </Button>
              </Space>
            </div>

            {loading && targetRows.length === 0 ? (
              <StateBlock.Loading description="Загрузка целей..." />
            ) : targetRows.length === 0 ? (
              <StateBlock.Empty
                description={
                  streamers.length === 0
                    ? "Цели появятся после того, как вы добавите стримера."
                    : "Целей пока нет. Добавьте SteamID64 и игры, за которыми нужно следить."
                }
              />
            ) : (
              <div className={styles.tableWrapper}>
                <Table
                  rowKey={row => row.target.id}
                  size="middle"
                  columns={targetColumns}
                  dataSource={targetRows}
                  pagination={false}
                  scroll={{ x: 1650 }}
                />
              </div>
            )}
          </Card>
        </>
      )}

      {streamerModal && (
        <StreamerFormModal
          streamer={
            streamerModal.mode === "edit" ? streamerModal.streamer : undefined
          }
          onClose={() => setStreamerModal(null)}
          onSubmit={handleSaveStreamer}
        />
      )}

      {targetModal && (
        <TargetFormModal
          target={targetModal.target}
          streamers={streamers}
          initialStreamerId={targetModal.streamerId}
          onClose={() => setTargetModal(null)}
          onResolve={resolve}
          onSubmit={handleSaveTarget}
        />
      )}
    </div>
  );
};

export default SteamPage;
