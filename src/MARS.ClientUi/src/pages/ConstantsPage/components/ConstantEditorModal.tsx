import { Alert, Button, Input, Modal, Popconfirm } from "antd";
import { useState } from "react";

import styles from "../ConstantsPage.module.scss";
import type { ConstantRow } from "../ConstantsPage.types";
import { formatDateTime } from "../utils/formatDateTime";
import ConstantStatusTag from "./ConstantStatusTag";

/** Предел длины значения на стороне Admin API. */
const MAX_VALUE_LENGTH = 4000;

interface ConstantEditorFormProperties {
  row: ConstantRow;
  saving: boolean;
  resetting: boolean;
  onClose: () => void;
  onSave: (row: ConstantRow, value: string) => Promise<boolean>;
  onReset: (row: ConstantRow) => void;
}

/**
 * Содержимое редактора.
 *
 * Монтируется только при открытом окне и заново на каждое открытие: черновик
 * значения и отметка «отправляли» живут здесь, а не сбрасываются эффектом при
 * смене строки.
 */
const ConstantEditorForm = ({
  row,
  saving,
  resetting,
  onClose,
  onSave,
  onReset,
}: ConstantEditorFormProperties) => {
  const [value, setValue] = useState(row.overrideValue ?? "");
  const [submitted, setSubmitted] = useState(false);

  const trimmedValue = value.trim();
  const defaultText = row.value?.trim() ?? "";
  const isTooLong = value.length > MAX_VALUE_LENGTH;
  const isEmpty = trimmedValue.length === 0;
  const errorMessage = isEmpty
    ? submitted
      ? "Значение не может быть пустым"
      : ""
    : isTooLong
      ? `Значение длиннее ${MAX_VALUE_LENGTH} символов`
      : "";
  const isSameAsDefault =
    !row.orphan && !isEmpty && trimmedValue === defaultText;

  const handleSave = async () => {
    setSubmitted(true);

    if (isEmpty || isTooLong) {
      return;
    }

    await onSave(row, trimmedValue);
  };

  return (
    <div className={styles.editor}>
      <dl className={styles.facts}>
        <dt>Ключ</dt>
        <dd>
          <code>{row.key}</code>
        </dd>
        <dt>Статус</dt>
        <dd>
          <ConstantStatusTag row={row} />
        </dd>
        <dt>Описание</dt>
        <dd>{row.description || "—"}</dd>
        <dt>Где в C#</dt>
        <dd>
          <code>{row.csharpReference || "—"}</code>
        </dd>
        <dt>По умолчанию</dt>
        <dd>
          <code>{row.value ?? "—"}</code>
        </dd>
        <dt>Текущее</dt>
        <dd>
          <code>{row.effectiveValue || "—"}</code>
        </dd>
        {row.updatedAt && (
          <>
            <dt>Обновлено</dt>
            <dd>{formatDateTime(row.updatedAt)}</dd>
          </>
        )}
      </dl>

      {row.orphan && (
        <Alert
          className={styles.editorAlert}
          type="warning"
          showIcon
          title="Ключа нет в .constants"
          description="Переопределение осталось от прежней версии каталога: его можно удалить или поправить значение."
        />
      )}

      <label htmlFor="constant-override-value" className={styles.fieldLabel}>
        Значение переопределения
      </label>
      <Input.TextArea
        id="constant-override-value"
        rows={3}
        value={value}
        onChange={event => setValue(event.target.value)}
        placeholder={
          row.value ? `По умолчанию: ${row.value}` : "Введите значение"
        }
        status={errorMessage ? "error" : undefined}
        aria-invalid={errorMessage.length > 0}
        aria-describedby={`constant-override-help${
          errorMessage ? " constant-override-error" : ""
        }`}
      />
      <p id="constant-override-help" className={styles.help}>
        Пустое значение не сохраняется.{" "}
        {row.isOverridden
          ? "Сброс удалит переопределение."
          : "Сохранение создаст переопределение."}
      </p>
      {errorMessage && (
        <p
          id="constant-override-error"
          className={styles.fieldError}
          role="alert"
        >
          {errorMessage}
        </p>
      )}
      {isSameAsDefault && (
        <Alert
          className={styles.editorAlert}
          type="warning"
          showIcon
          title="Совпадает со значением по умолчанию"
          description="Переопределение ничего не изменит, пока значение не станет другим."
        />
      )}

      <div className={styles.modalFooter}>
        {row.isOverridden && (
          <Popconfirm
            title={
              row.orphan
                ? "Удалить переопределение?"
                : "Сбросить переопределение?"
            }
            description={
              row.orphan
                ? "Ключа нет в .constants: запись останется только в базе."
                : `Вернётся значение из .constants: ${row.value ?? "пусто"}.`
            }
            okText={row.orphan ? "Удалить" : "Сбросить"}
            cancelText="Отмена"
            okButtonProps={{ danger: row.orphan }}
            onConfirm={() => onReset(row)}
          >
            <Button danger={row.orphan} loading={resetting} disabled={saving}>
              {row.orphan ? "Удалить" : "Сбросить"}
            </Button>
          </Popconfirm>
        )}
        <div className={styles.modalActions}>
          <Button onClick={onClose} disabled={saving}>
            Отмена
          </Button>
          <Button
            type="primary"
            loading={saving}
            onClick={() => void handleSave()}
          >
            Сохранить
          </Button>
        </div>
      </div>
    </div>
  );
};

interface ConstantEditorModalProperties {
  row?: ConstantRow;
  saving: boolean;
  resetting: boolean;
  onClose: () => void;
  onSave: (row: ConstantRow, value: string) => Promise<boolean>;
  onReset: (row: ConstantRow) => void;
}

const ConstantEditorModal = ({
  row,
  saving,
  resetting,
  onClose,
  onSave,
  onReset,
}: ConstantEditorModalProperties) => (
  <Modal
    open={Boolean(row)}
    title="Редактирование константы"
    onCancel={onClose}
    width={640}
    destroyOnHidden
    footer={false}
    afterOpenChange={open => {
      if (open) {
        document
          .querySelector<HTMLElement>("#constant-override-value")
          ?.focus();
      }
    }}
  >
    {row && (
      <ConstantEditorForm
        row={row}
        saving={saving}
        resetting={resetting}
        onClose={onClose}
        onSave={onSave}
        onReset={onReset}
      />
    )}
  </Modal>
);

export default ConstantEditorModal;
