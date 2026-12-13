import { KeyOutlined } from "@ant-design/icons";

/**
 * Содержимое тостов о ключе доступа.
 *
 * Тост — это `aria-live`-уведомление, а не форма: действие вынесено в кнопку,
 * которая открывает модалку. Так в live-регионе нет поля ввода, и скринридер
 * не читает форму, которую пользователь ещё не выбрал.
 */

const TOAST_CLASS =
  "pointer-events-auto flex w-[min(360px,calc(100vw-32px))] flex-col gap-3 rounded-xl border border-[var(--site-border-primary)] bg-[var(--site-bg-card)] p-4 text-[14px] text-[var(--site-text-primary)] shadow-[var(--site-shadow-heavy)]";

const TEXT_CLASS = "m-0 leading-relaxed";

const BUTTON_BASE =
  "inline-flex min-h-9 items-center justify-center rounded-md px-3 text-[13px] font-medium transition-colors focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[var(--site-focus-ring)] motion-reduce:transition-none";

const PRIMARY_BUTTON = `${BUTTON_BASE} bg-[var(--site-bg-accent)] text-white hover:opacity-90 active:opacity-80`;

const SECONDARY_BUTTON = `${BUTTON_BASE} border border-[var(--site-border-secondary)] text-[var(--site-text-primary)] hover:bg-[var(--site-hover-bg)]`;

interface PromptProperties {
  onOpen: () => void;
  onSnooze: () => void;
}

/** Напоминание на главной: ключ не задан. */
export const ServiceApiKeyPromptToast = ({
  onOpen,
  onSnooze,
}: PromptProperties) => (
  <div
    role="group"
    aria-label="Ключ доступа к сервисам"
    className={TOAST_CLASS}
  >
    <p className={TEXT_CLASS}>
      Сервисы приложения требуют ключ доступа. Укажите его, чтобы открыть
      админские разделы.
    </p>
    <div className="flex flex-wrap items-center gap-2">
      <button type="button" onClick={onOpen} className={PRIMARY_BUTTON}>
        <KeyOutlined aria-hidden="true" className="mr-1.5" />
        Указать ключ
      </button>
      <button type="button" onClick={onSnooze} className={SECONDARY_BUTTON}>
        Позже
      </button>
    </div>
  </div>
);

interface RejectedProperties {
  onOpen: () => void;
  onDismiss: () => void;
}

/** Сервис отклонил сохранённый ключ. */
export const ServiceApiKeyRejectedToast = ({
  onOpen,
  onDismiss,
}: RejectedProperties) => (
  <div role="group" aria-label="Ключ доступа отклонён" className={TOAST_CLASS}>
    <p className={TEXT_CLASS}>
      Сервис отклонил ключ доступа. Проверьте значение и сохраните его заново.
    </p>
    <div className="flex flex-wrap items-center gap-2">
      <button type="button" onClick={onOpen} className={PRIMARY_BUTTON}>
        Указать ключ
      </button>
      <button type="button" onClick={onDismiss} className={SECONDARY_BUTTON}>
        Закрыть
      </button>
    </div>
  </div>
);
