import { Alert, Form, Input, Modal, Select, Switch } from "antd";
import { useState } from "react";

import type {
  SteamStreamerDto,
  SteamTargetDto,
  SteamTargetRequest,
} from "@/shared/api/steam";
import { messageOf } from "@/shared/types/OperationResult";

import {
  formatAppIds,
  isDiscordUserId,
  isSteamId64,
  parseAppIds,
} from "../steamUi";

interface TargetFormValues {
  streamerId: number;
  steamInput: string;
  appIds: string;
  discordUserId?: string;
  isEnabled: boolean;
  sendNonJoinableLobbies: boolean;
  messageTemplate?: string;
}

interface TargetFormModalProps {
  target?: SteamTargetDto;
  streamers: SteamStreamerDto[];
  initialStreamerId?: number;
  onClose: () => void;
  onResolve: (input: string) => Promise<string>;
  onSubmit: (streamerId: number, request: SteamTargetRequest) => Promise<void>;
}

const TargetFormModal: React.FC<TargetFormModalProps> = ({
  target,
  streamers,
  initialStreamerId,
  onClose,
  onResolve,
  onSubmit,
}) => {
  const [form] = Form.useForm<TargetFormValues>();
  const [isSaving, setIsSaving] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const handleFinish = async (values: TargetFormValues) => {
    setIsSaving(true);
    setError(null);

    try {
      const input = values.steamInput.trim();
      const steamId64 = isSteamId64(input) ? input : await onResolve(input);

      if (!isSteamId64(steamId64)) {
        throw new Error(
          "Не удалось получить SteamID64. Проверьте ссылку на профиль."
        );
      }

      const appIds = parseAppIds(values.appIds);

      await onSubmit(values.streamerId, {
        steamId64,
        discordUserId: values.discordUserId?.trim() || null,
        appIds,
        isEnabled: values.isEnabled,
        messageTemplate: values.messageTemplate?.trim() || null,
        sendNonJoinableLobbies: values.sendNonJoinableLobbies,
      });
    } catch (error_) {
      setError(
        messageOf(error_, "Не удалось сохранить цель. Попробуйте ещё раз.")
      );
    } finally {
      setIsSaving(false);
    }
  };

  return (
    <Modal
      open
      title={target ? "Изменить цель" : "Новая цель"}
      okText="Сохранить"
      cancelText="Отмена"
      confirmLoading={isSaving}
      onOk={() => form.submit()}
      onCancel={onClose}
      width={640}
    >
      {error && (
        <Alert
          type="error"
          showIcon
          message="Цель не сохранена"
          description={error}
          style={{ marginBottom: 16 }}
        />
      )}

      <Form
        form={form}
        layout="vertical"
        requiredMark="optional"
        initialValues={{
          streamerId: target?.streamerId ?? initialStreamerId,
          steamInput: target?.steamId64 ?? "",
          appIds: formatAppIds(target?.appIds ?? []),
          discordUserId: target?.discordUserId ?? "",
          isEnabled: target?.isEnabled ?? true,
          sendNonJoinableLobbies: target?.sendNonJoinableLobbies ?? true,
          messageTemplate: target?.messageTemplate ?? "",
        }}
        onFinish={values => void handleFinish(values)}
      >
        <Form.Item
          name="streamerId"
          label="Стример"
          rules={[{ required: true, message: "Выберите стримера" }]}
        >
          <Select
            placeholder="Выберите стримера"
            disabled={Boolean(target)}
            options={streamers.map(streamer => ({
              value: streamer.id,
              label: `${streamer.twitchLogin}${streamer.isEnabled ? "" : " (выключен)"}`,
            }))}
          />
        </Form.Item>

        <Form.Item
          name="steamInput"
          label="SteamID64 или ссылка на профиль"
          tooltip="Ссылку вида steamcommunity.com/profiles/… сервис превратит в SteamID64."
          rules={[
            {
              required: true,
              message: "Введите SteamID64 или ссылку на профиль",
            },
          ]}
        >
          <Input
            placeholder="76561198000000000 или https://steamcommunity.com/id/…"
            autoComplete="off"
          />
        </Form.Item>

        <Form.Item
          name="appIds"
          label="Appid игр через запятую"
          tooltip="Лобби других игр игнорируются."
          rules={[
            {
              validator: (_, value: string) => {
                try {
                  return parseAppIds(value ?? "").length > 0
                    ? Promise.resolve()
                    : Promise.reject(
                        new Error("Укажите хотя бы один appid игры")
                      );
                } catch (error) {
                  return Promise.reject(error);
                }
              },
            },
          ]}
        >
          <Input placeholder="Например: 730, 440" autoComplete="off" />
        </Form.Item>

        <Form.Item
          name="discordUserId"
          label="Discord user ID (снежинка)"
          tooltip="ID пользователя Discord, 17–20 цифр. По нему проверяется голосовой канал и выбирается получатель."
          extra="Пусто — сообщение уходит в Twitch: маршрут через Discord выключен."
          rules={[
            {
              validator: (_, value?: string) => {
                const trimmed = value?.trim() ?? "";

                if (!trimmed || isDiscordUserId(trimmed)) {
                  return Promise.resolve();
                }

                return Promise.reject(
                  new Error("Discord user ID — 17–20 цифр (снежинка)")
                );
              },
            },
          ]}
        >
          <Input
            placeholder="Например: 123456789012345678"
            inputMode="numeric"
            autoComplete="off"
          />
        </Form.Item>

        <Form.Item
          name="isEnabled"
          label="Цель включена"
          valuePropName="checked"
        >
          <Switch />
        </Form.Item>

        <Form.Item
          name="sendNonJoinableLobbies"
          label="Отправлять незаходимые лобби"
          valuePropName="checked"
          extra="Выключите, чтобы пропускать лобби, куда нельзя войти без приглашения."
        >
          <Switch />
        </Form.Item>

        <Form.Item
          name="messageTemplate"
          label="Шаблон сообщения"
          tooltip="Пустое поле — шаблон сервиса «🎮 {game}: лобби открыто — {link}»."
          extra="Подстановки: {game}, {appid}, {lobbyId}, {link}, {role}, {members}, {max}, {status}."
        >
          <Input.TextArea
            autoSize={{ minRows: 3, maxRows: 8 }}
            placeholder="🎮 {game}: лобби открыто — {link}"
          />
        </Form.Item>
      </Form>
    </Modal>
  );
};

export default TargetFormModal;
