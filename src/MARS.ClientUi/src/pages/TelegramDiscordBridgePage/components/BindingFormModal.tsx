import { Alert, Button, Modal, Spin } from "antd";
import { memo } from "react";

interface BindingFormModalProps {
  open: boolean;
  creating: boolean;
  loadingChannels: boolean;
  channelsError?: string;
  telegramName: string;
  discordName: string;
  onClose: () => void;
  onSubmit: (event: React.FormEvent) => void;
  onOpenTelegramPicker: () => void;
  onOpenDiscordPicker: () => void;
}

const BindingFormModal = memo(
  ({
    open,
    creating,
    loadingChannels,
    channelsError,
    telegramName,
    discordName,
    onClose,
    onSubmit,
    onOpenTelegramPicker,
    onOpenDiscordPicker,
  }: BindingFormModalProps) => (
    <Modal
      open={open}
      onCancel={onClose}
      title="Создать привязку"
      footer={null}
      centered
    >
      {channelsError && (
        <Alert
          type="error"
          className="mb-3"
          message={`Не удалось загрузить списки каналов: ${channelsError}`}
        />
      )}

      {loadingChannels && (
        <div
          className="mb-3 flex items-center gap-2"
          role="status"
          aria-live="polite"
        >
          <Spin size="small" />
          <span className="text-sm text-[var(--site-text-secondary)]">
            Загрузка каналов...
          </span>
        </div>
      )}

      <form onSubmit={onSubmit}>
        <div className="grid grid-cols-[repeat(auto-fit,minmax(220px,1fr))] gap-3">
          <div>
            <label
              htmlFor="bridge-telegram-channel"
              className="mb-1 block text-sm font-medium"
            >
              Telegram-канал
            </label>
            <Button
              id="bridge-telegram-channel"
              block
              disabled={loadingChannels || creating}
              onClick={onOpenTelegramPicker}
              data-testid="button-open-telegram-picker"
            >
              {telegramName || "Выберите Telegram-канал"}
            </Button>
          </div>

          <div>
            <label
              htmlFor="bridge-discord-channel"
              className="mb-1 block text-sm font-medium"
            >
              Discord-канал
            </label>
            <Button
              id="bridge-discord-channel"
              block
              disabled={loadingChannels || creating}
              onClick={onOpenDiscordPicker}
              data-testid="button-open-discord-picker"
            >
              {discordName || "Выберите Discord-канал"}
            </Button>
          </div>
        </div>

        <div className="mt-4 flex justify-end gap-2">
          <Button type="default" onClick={onClose} disabled={creating}>
            Отмена
          </Button>
          <Button type="primary" htmlType="submit" loading={creating}>
            Создать
          </Button>
        </div>
      </form>
    </Modal>
  )
);

BindingFormModal.displayName = "BindingFormModal";

export default BindingFormModal;
