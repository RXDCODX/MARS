import {
  Alert,
  Avatar,
  Button,
  Modal,
  Select,
  Space,
  Switch,
  Table,
  Tag,
  Typography,
} from "antd";
import type { ColumnsType } from "antd/es/table";
import { Pencil, PlayCircle, Plus, RefreshCw, Trash2 } from "lucide-react";
import { useEffect, useMemo, useRef, useState } from "react";
import { useShallow } from "zustand/react/shallow";

import { MediaType } from "@/shared/api";
import { helloVideosApi, type HelloVideoUser } from "@/shared/api/helloVideos";
import { useAsyncResource } from "@/shared/hooks";

import { useHelloVideoStore } from "../../store/useHelloVideoStore";

const { Text } = Typography;

const editableMediaTypes = new Set<MediaType>([
  MediaType.Video,
  MediaType.Image,
  MediaType.Gif,
]);

const messageOf = (error: unknown): string =>
  error instanceof Error ? error.message : String(error);

const formatDate = (value?: string | null): string => {
  if (!value) {
    return "—";
  }

  const date = new Date(value);

  if (Number.isNaN(date.getTime()) || date.getFullYear() < 2001) {
    return "—";
  }

  return date.toLocaleString("ru-RU");
};

const statusOf = (user: HelloVideoUser) => {
  if (user.cooldownUntil && new Date(user.cooldownUntil) > new Date()) {
    return (
      <Tag color="orange">кулдаун до {formatDate(user.cooldownUntil)}</Tag>
    );
  }

  switch (user.lastAttemptStatus) {
    case "pending": {
      return <Tag color="processing">ожидает подтверждения</Tag>;
    }
    case "played": {
      return <Tag color="green">показано</Tag>;
    }
    case "failed": {
      return <Tag color="red">провал</Tag>;
    }
    default: {
      return <Tag>—</Tag>;
    }
  }
};

/**
 * Таб «Hello video» на странице Twitch-пользователей: привязка медиа к
 * зрителю, участие, ручной тест и статус последней попытки.
 */
export default function HelloVideoTab() {
  const users = useHelloVideoStore(useShallow(state => state.users));
  const isLoading = useHelloVideoStore(state => state.isLoading);
  const storeError = useHelloVideoStore(state => state.error);
  const load = useHelloVideoStore(state => state.load);
  const create = useHelloVideoStore(state => state.create);
  const update = useHelloVideoStore(state => state.update);
  const remove = useHelloVideoStore(state => state.remove);
  const test = useHelloVideoStore(state => state.test);

  const [editing, setEditing] = useState<HelloVideoUser | "new" | null>(null);
  const [twitchId, setTwitchId] = useState<string | undefined>();
  const [mediaInfoId, setMediaInfoId] = useState<string | undefined>();
  const [isEnabled, setIsEnabled] = useState(true);
  const [saving, setSaving] = useState(false);
  const [formError, setFormError] = useState<string | null>(null);
  const [notice, setNotice] = useState<string | null>(null);
  const [testingId, setTestingId] = useState<string | null>(null);

  const refreshTimer = useRef<
    ReturnType<typeof globalThis.setTimeout> | undefined
  >(undefined);

  const listResource = useAsyncResource(async () => {
    await load();

    return true;
  }, [load]);

  const mediaResource = useAsyncResource(
    signal => helloVideosApi.media(signal),
    []
  );
  const twitchUsersResource = useAsyncResource(
    signal => helloVideosApi.twitchUsers(signal),
    []
  );

  useEffect(
    () => () => {
      globalThis.clearTimeout(refreshTimer.current);
    },
    []
  );

  const mediaById = useMemo(
    () =>
      new Map(
        (mediaResource.data ?? []).map(media => [media.id, media] as const)
      ),
    [mediaResource.data]
  );

  const mediaOptions = useMemo(
    () =>
      (mediaResource.data ?? [])
        .filter(media => editableMediaTypes.has(media.fileInfo.type))
        .map(media => ({
          value: media.id,
          label:
            media.textInfo?.text?.trim() || media.fileInfo.fileName || media.id,
        })),
    [mediaResource.data]
  );

  const userOptions = useMemo(() => {
    const existing = new Set(users.map(user => user.twitchId));

    return (twitchUsersResource.data ?? [])
      .filter(user => editing !== "new" || !existing.has(user.twitchId))
      .map(user => ({
        value: user.twitchId,
        label: `${user.displayName} (@${user.userLogin})`,
      }));
  }, [editing, twitchUsersResource.data, users]);

  const openCreate = () => {
    setTwitchId(undefined);
    setMediaInfoId(undefined);
    setIsEnabled(true);
    setFormError(null);
    setEditing("new");
  };

  const openEdit = (user: HelloVideoUser) => {
    setTwitchId(user.twitchId);
    setMediaInfoId(user.mediaInfoId);
    setIsEnabled(user.isEnabled);
    setFormError(null);
    setEditing(user);
  };

  const handleSave = async () => {
    if (!mediaInfoId) {
      setFormError("Выберите медиа");
      return;
    }

    setSaving(true);
    setFormError(null);

    try {
      if (editing === "new") {
        if (!twitchId) {
          setFormError("Выберите пользователя Twitch");
          return;
        }

        await create({ twitchId, mediaInfoId, isEnabled });
      } else if (editing) {
        await update(editing.id, { mediaInfoId, isEnabled });
      }

      setEditing(null);
    } catch (error) {
      setFormError(messageOf(error));
    } finally {
      setSaving(false);
    }
  };

  const handleTest = async (user: HelloVideoUser) => {
    setTestingId(user.id);
    setNotice(null);

    try {
      const attemptId = await test(user.id);
      setNotice(
        `Тест отправлен (попытка ${attemptId}). Статус обновится примерно через 15 секунд.`
      );

      globalThis.clearTimeout(refreshTimer.current);
      refreshTimer.current = globalThis.setTimeout(() => {
        void load();
      }, 15_000);
    } catch (error) {
      setNotice(`Не удалось отправить тест: ${messageOf(error)}`);
    } finally {
      setTestingId(null);
    }
  };

  const handleDelete = async (user: HelloVideoUser) => {
    if (
      !globalThis.confirm(
        `Удалить hello-video для ${user.displayName ?? user.twitchId}?`
      )
    ) {
      return;
    }

    try {
      await remove(user.id);
    } catch (error) {
      setNotice(`Не удалось удалить: ${messageOf(error)}`);
    }
  };

  const columns: ColumnsType<HelloVideoUser> = [
    {
      title: "Пользователь",
      key: "user",
      render: (_, user) => (
        <Space>
          <Avatar src={user.profileImageUrl ?? undefined} size="small">
            {(user.displayName ?? user.twitchId).slice(0, 1).toUpperCase()}
          </Avatar>
          <div className="leading-tight">
            <div>{user.displayName ?? user.twitchId}</div>
            <Text type="secondary">@{user.userLogin ?? user.twitchId}</Text>
          </div>
        </Space>
      ),
    },
    {
      title: "Медиа",
      key: "media",
      render: (_, user) => {
        const media = mediaById.get(user.mediaInfoId);

        return media ? (
          <div className="leading-tight">
            <div>{media.textInfo?.text?.trim() || media.fileInfo.fileName}</div>
            <Text type="secondary">{media.fileInfo.fileName}</Text>
          </div>
        ) : (
          <Text type="secondary">{user.mediaInfoId}</Text>
        );
      },
    },
    {
      title: "Участие",
      key: "enabled",
      render: (_, user) =>
        user.isEnabled ? <Tag color="green">включён</Tag> : <Tag>выключен</Tag>,
    },
    {
      title: "Последнее приветствие",
      key: "lastTimeNotif",
      render: (_, user) => formatDate(user.lastTimeNotif),
    },
    {
      title: "Последняя попытка",
      key: "attempt",
      render: (_, user) => (
        <div className="leading-tight">
          {statusOf(user)}
          <div>
            <Text type="secondary">{formatDate(user.lastAttemptAt)}</Text>
          </div>
          {user.lastAttemptError && (
            <Text type="danger" title={user.lastAttemptError}>
              {user.lastAttemptError}
            </Text>
          )}
        </div>
      ),
    },
    {
      title: "Действия",
      key: "actions",
      render: (_, user) => (
        <Space wrap>
          <Button
            size="small"
            icon={<PlayCircle size={14} aria-hidden="true" />}
            loading={testingId === user.id}
            onClick={() => void handleTest(user)}
          >
            Тест
          </Button>
          <Button
            size="small"
            icon={<Pencil size={14} aria-hidden="true" />}
            onClick={() => openEdit(user)}
          >
            Изменить
          </Button>
          <Button
            size="small"
            danger
            icon={<Trash2 size={14} aria-hidden="true" />}
            onClick={() => void handleDelete(user)}
          >
            Удалить
          </Button>
        </Space>
      ),
    },
  ];

  const errorText = storeError || listResource.error?.message;

  if (errorText) {
    return (
      <Alert
        type="error"
        showIcon
        message="Ошибка загрузки hello-video"
        description={errorText}
        action={
          <Button size="small" onClick={listResource.retry}>
            Повторить
          </Button>
        }
      />
    );
  }

  return (
    <div className="flex flex-col gap-3" data-testid="hello-video-tab">
      <div className="flex flex-wrap items-center gap-2">
        <Button
          type="primary"
          size="small"
          icon={<Plus size={14} aria-hidden="true" />}
          onClick={openCreate}
        >
          Добавить
        </Button>
        <Button
          size="small"
          icon={<RefreshCw size={14} aria-hidden="true" />}
          loading={isLoading || listResource.loading}
          onClick={listResource.retry}
        >
          Обновить
        </Button>
      </div>

      {notice && (
        <Alert
          closable
          type="info"
          showIcon
          message={notice}
          onClose={() => setNotice(null)}
        />
      )}

      <Table<HelloVideoUser>
        rowKey="id"
        size="small"
        columns={columns}
        dataSource={users}
        loading={isLoading || listResource.loading}
        pagination={{ pageSize: 10, showSizeChanger: true }}
        locale={{ emptyText: "Пока никто не получает приветственное видео" }}
        scroll={{ x: true }}
      />

      <Modal
        title={
          editing === "new" ? "Добавить hello-video" : "Изменить hello-video"
        }
        open={editing !== null}
        onCancel={() => setEditing(null)}
        onOk={() => void handleSave()}
        confirmLoading={saving}
        okText="Сохранить"
        cancelText="Отмена"
      >
        <Space direction="vertical" className="w-full" size="middle">
          {formError && <Alert type="error" showIcon message={formError} />}

          <div>
            <div className="mb-1 text-sm opacity-70">Пользователь Twitch</div>
            <Select
              showSearch
              optionFilterProp="label"
              className="w-full"
              placeholder="Выберите пользователя"
              value={twitchId}
              onChange={setTwitchId}
              disabled={editing !== "new"}
              options={userOptions}
              loading={twitchUsersResource.loading}
            />
          </div>

          <div>
            <div className="mb-1 text-sm opacity-70">Медиа</div>
            <Select
              showSearch
              optionFilterProp="label"
              className="w-full"
              placeholder="Видео или картинка"
              value={mediaInfoId}
              onChange={setMediaInfoId}
              options={mediaOptions}
              loading={mediaResource.loading}
            />
          </div>

          <div className="flex items-center gap-2">
            <Switch checked={isEnabled} onChange={setIsEnabled} />
            <span>Участвует в hello-video</span>
          </div>
        </Space>
      </Modal>
    </div>
  );
}
