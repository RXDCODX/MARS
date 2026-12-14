import { Alert, Form, Input, Modal, Switch } from "antd";
import { useState } from "react";

import type {
  SteamStreamerDto,
  SteamStreamerRequest,
} from "@/shared/api/steam";
import { messageOf } from "@/shared/types/OperationResult";

interface StreamerFormValues {
  twitchLogin: string;
  discordGuildId?: string;
  discordChannelId?: string;
  isEnabled: boolean;
}

interface StreamerFormModalProps {
  streamer?: SteamStreamerDto;
  onClose: () => void;
  onSubmit: (request: SteamStreamerRequest) => Promise<void>;
}

const optionalId = (value?: string): string | null =>
  value?.trim() ? value.trim() : null;

const StreamerFormModal: React.FC<StreamerFormModalProps> = ({
  streamer,
  onClose,
  onSubmit,
}) => {
  const [form] = Form.useForm<StreamerFormValues>();
  const [isSaving, setIsSaving] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const handleFinish = async (values: StreamerFormValues) => {
    setIsSaving(true);
    setError(null);

    try {
      await onSubmit({
        twitchLogin: values.twitchLogin.trim(),
        twitchId: streamer?.twitchId ?? null,
        discordGuildId: optionalId(values.discordGuildId),
        discordChannelId: optionalId(values.discordChannelId),
        isEnabled: values.isEnabled,
      });
    } catch (error_) {
      setError(
        messageOf(error_, "Не удалось сохранить стримера. Попробуйте ещё раз.")
      );
    } finally {
      setIsSaving(false);
    }
  };

  return (
    <Modal
      open
      title={streamer ? "Изменить стримера" : "Новый стример"}
      okText="Сохранить"
      cancelText="Отмена"
      confirmLoading={isSaving}
      onOk={() => form.submit()}
      onCancel={onClose}
    >
      {error && (
        <Alert
          type="error"
          showIcon
          message="Стример не сохранён"
          description={error}
          style={{ marginBottom: 16 }}
        />
      )}

      <Form
        form={form}
        layout="vertical"
        requiredMark="optional"
        initialValues={{
          twitchLogin: streamer?.twitchLogin ?? "",
          discordGuildId: streamer?.discordGuildId ?? "",
          discordChannelId: streamer?.discordChannelId ?? "",
          isEnabled: streamer?.isEnabled ?? true,
        }}
        onFinish={values => void handleFinish(values)}
      >
        <Form.Item
          name="twitchLogin"
          label="Логин Twitch"
          rules={[
            { required: true, message: "Введите логин стримера в Twitch" },
            {
              pattern: /^[a-zA-Z0-9_]{3,25}$/,
              message:
                "Логин Twitch: 3–25 символов, латиница, цифры и подчёркивание",
            },
          ]}
        >
          <Input placeholder="Например: pyro" autoComplete="off" />
        </Form.Item>

        <Form.Item
          name="discordGuildId"
          label="Discord: сервер"
          tooltip="ID сервера, куда сервис отправляет сообщения о лобби."
          rules={[
            {
              validator: (_, value?: string) =>
                !value?.trim() || /^\d{5,25}$/.test(value.trim())
                  ? Promise.resolve()
                  : Promise.reject(
                      new Error("ID сервера Discord — только цифры")
                    ),
            },
          ]}
        >
          <Input
            placeholder="Например: 123456789012345678"
            inputMode="numeric"
          />
        </Form.Item>

        <Form.Item
          name="discordChannelId"
          label="Discord: канал"
          tooltip="ID канала по умолчанию. Канал проверки голоса задаётся отдельно на сервисе."
          rules={[
            {
              validator: (_, value?: string) =>
                !value?.trim() || /^\d{5,25}$/.test(value.trim())
                  ? Promise.resolve()
                  : Promise.reject(
                      new Error("ID канала Discord — только цифры")
                    ),
            },
          ]}
        >
          <Input
            placeholder="Например: 123456789012345678"
            inputMode="numeric"
          />
        </Form.Item>

        <Form.Item
          name="isEnabled"
          label="Стример включён"
          valuePropName="checked"
          extra="Выключенный стример не проверяется, даже если у целей всё настроено."
        >
          <Switch />
        </Form.Item>
      </Form>
    </Modal>
  );
};

export default StreamerFormModal;
