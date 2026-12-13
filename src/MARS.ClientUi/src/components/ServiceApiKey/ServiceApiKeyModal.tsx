import { Button, Input, Modal } from "antd";
import { useCallback, useState } from "react";
import toast from "react-hot-toast";

import {
  clearServiceApiKey,
  normalizeServiceApiKey,
  setServiceApiKey,
} from "@/shared/api/serviceApiKey";
import { useServiceApiKey } from "@/shared/hooks";

import { useServiceApiKeyModal } from "./serviceApiKeyModalStore";

const INPUT_ID = "service-api-key-input";
const HINT_ID = "service-api-key-hint";
const ERROR_ID = "service-api-key-error";

interface ServiceApiKeyFormProperties {
  currentKey: string | null;
  onClose: () => void;
}

/**
 * Поля формы и действия.
 *
 * Отдельный компонент, потому что состояние черновика должно начинаться с
 * сохранённого ключа в момент открытия. Форма монтируется заново при каждом
 * открытии (см. `key`), и эффект «сбросить черновик» не нужен.
 */
const ServiceApiKeyForm = ({
  currentKey,
  onClose,
}: ServiceApiKeyFormProperties) => {
  const [draft, setDraft] = useState(currentKey ?? "");
  const [error, setError] = useState<string | null>(null);

  const handleSubmit = useCallback(
    (event: React.FormEvent<HTMLFormElement>) => {
      event.preventDefault();

      const value = normalizeServiceApiKey(draft);

      if (!value) {
        setError("Введите ключ доступа.");

        return;
      }

      setServiceApiKey(value);
      onClose();
      toast.success("Ключ доступа сохранён", { duration: 3000 });
    },
    [draft, onClose]
  );

  const handleDelete = useCallback(() => {
    clearServiceApiKey();
    onClose();
    toast("Ключ доступа удалён", { duration: 3000 });
  }, [onClose]);

  return (
    <form onSubmit={handleSubmit} className="flex flex-col gap-3 pt-2">
      <label
        htmlFor={INPUT_ID}
        className="text-[14px] font-medium text-[var(--site-text-primary)]"
      >
        Ключ (X-Api-Key)
      </label>
      <Input.Password
        id={INPUT_ID}
        value={draft}
        autoFocus
        onChange={event => {
          setDraft(event.target.value);
          setError(null);
        }}
        autoComplete="off"
        spellCheck={false}
        placeholder="Вставьте ключ из ServiceAuth:ApiKey"
        status={error ? "error" : undefined}
        aria-invalid={error ? true : undefined}
        aria-describedby={error ? `${HINT_ID} ${ERROR_ID}` : HINT_ID}
        data-testid="service-api-key-input"
      />
      {error && (
        <p
          id={ERROR_ID}
          role="alert"
          className="m-0 text-[13px] text-[var(--site-text-danger)]"
        >
          {error}
        </p>
      )}
      <p
        id={HINT_ID}
        className="m-0 text-[13px] leading-relaxed text-[var(--site-text-secondary)]"
      >
        Ключ хранится в localStorage этого браузера и отправляется в заголовке
        запросов к сервисам. Не вводите его на чужом или общем устройстве.
      </p>
      <p className="m-0 text-[13px] text-[var(--site-text-secondary)]">
        Текущее состояние:{" "}
        <strong className="font-semibold text-[var(--site-text-primary)]">
          {currentKey ? "ключ задан" : "ключ не задан"}
        </strong>
      </p>
      <div className="mt-1 flex flex-wrap items-center justify-between gap-2">
        <Button
          danger
          type="text"
          onClick={handleDelete}
          disabled={!currentKey}
          data-testid="service-api-key-delete"
        >
          Удалить ключ
        </Button>
        <div className="flex items-center gap-2">
          <Button onClick={onClose}>Отмена</Button>
          <Button type="primary" htmlType="submit">
            Сохранить
          </Button>
        </div>
      </div>
    </form>
  );
};

/**
 * Форма ключа доступа к сервисам.
 *
 * Поле — `Input.Password` с показом/скрытием и разрешённой вставкой: ключ
 * приходит из окружения или менеджера паролей, вводить его по символам руками
 * никто не должен. Метка видимая и связана с полем, ошибка объявляется
 * `role="alert"`.
 */
export default function ServiceApiKeyModal() {
  const { isOpen, close } = useServiceApiKeyModal();
  const currentKey = useServiceApiKey();

  return (
    <Modal
      open={isOpen}
      onCancel={close}
      title="Ключ доступа к сервисам"
      destroyOnHidden
      centered
      footer={null}
    >
      <ServiceApiKeyForm
        key={isOpen ? "open" : "closed"}
        currentKey={currentKey}
        onClose={close}
      />
    </Modal>
  );
}
