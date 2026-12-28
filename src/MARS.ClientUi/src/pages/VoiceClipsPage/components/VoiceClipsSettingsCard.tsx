/* eslint-disable unicorn/filename-case -- каталог страницы назван по компоненту, как остальные страницы */
import { Checkbox, Slider } from "antd";
import { Save, Send } from "lucide-react";
import { useId, useMemo, useRef, useState } from "react";

import { Alert, Button, Card } from "@/components/ui";
import type {
  TestVoiceClipNotificationRequest,
  UpdateVoiceClipSettingsRequest,
  VoiceClipLanguage,
  VoiceClipNotificationTestResponse,
  VoiceClipNotificationTestResultDto,
  VoiceClipSettingsDto,
} from "@/shared/api/manual/voiceClips";
import { messageOf } from "@/shared/types/OperationResult";

import {
  MAX_COOLDOWN_SECONDS,
  MAX_SENSITIVITY,
  MAX_VOICE_CLIP_NOTIFICATION_TEMPLATE_LENGTH,
  MAX_VOICE_CLIP_PHRASE_LENGTH,
  MAX_VOICE_CLIP_PHRASES,
  MIN_COOLDOWN_SECONDS,
  MIN_SENSITIVITY,
  parsePhrasesInput,
  settingsToForm,
  validateSettingsForm,
  type VoiceClipSettingsFormValues,
} from "../voiceClipsUi";

interface VoiceClipsSettingsCardProperties {
  settings: VoiceClipSettingsDto;
  onSave: (
    request: UpdateVoiceClipSettingsRequest
  ) => Promise<VoiceClipSettingsDto>;
  onTestNotification: (
    request: TestVoiceClipNotificationRequest
  ) => Promise<VoiceClipNotificationTestResponse>;
}

type NotificationTestState =
  | { kind: "results"; results: VoiceClipNotificationTestResultDto[] }
  | { kind: "error"; text: string };

const notificationResultTitle = (
  result: VoiceClipNotificationTestResultDto
): string => {
  const channel =
    result.channel === "twitch"
      ? "Twitch"
      : result.channel === "telegram"
        ? "Telegram"
        : `Неизвестный канал (${result.channel})`;

  return `${channel}: ${result.success ? "успешно" : "ошибка"}`;
};

const inputClass =
  "w-full rounded-md border border-[var(--site-border-primary)] bg-[var(--site-bg-primary)] px-3 py-2 text-sm text-[var(--site-text-primary)] focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[var(--site-focus-ring,var(--site-border-accent))] disabled:opacity-60";

const VoiceClipsSettingsCard: React.FC<VoiceClipsSettingsCardProperties> = ({
  settings,
  onSave,
  onTestNotification,
}) => {
  const [values, setValues] = useState<VoiceClipSettingsFormValues>(() =>
    settingsToForm(settings)
  );
  const [errors, setErrors] = useState<string[]>([]);
  const [saving, setSaving] = useState(false);
  const [testingNotification, setTestingNotification] = useState(false);
  const [notificationTest, setNotificationTest] =
    useState<NotificationTestState>();
  const [saveMessage, setSaveMessage] = useState<{
    kind: "success" | "error";
    text: string;
  }>();
  const testRequestReference = useRef(0);
  const ids = useId();
  const phrasesId = `${ids}-phrases`;
  const phrasesHintId = `${ids}-phrases-hint`;
  const phrasesErrorId = `${ids}-phrases-error`;
  const languageId = `${ids}-language`;
  const cooldownId = `${ids}-cooldown`;
  const cooldownHintId = `${ids}-cooldown-hint`;
  const sensitivityLabelId = `${ids}-sensitivity-label`;
  const twitchTemplateId = `${ids}-twitch-template`;
  const twitchTemplateHintId = `${ids}-twitch-template-hint`;
  const telegramTemplateId = `${ids}-telegram-template`;
  const telegramTemplateHintId = `${ids}-telegram-template-hint`;

  const phraseCount = useMemo(
    () => parsePhrasesInput(values.phrasesText).phrases.length,
    [values.phrasesText]
  );

  const updateValues = (patch: Partial<VoiceClipSettingsFormValues>) => {
    testRequestReference.current += 1;
    setValues(previous => ({ ...previous, ...patch }));
    setErrors([]);
    setSaveMessage(undefined);
    setNotificationTest(undefined);
    setTestingNotification(false);
  };

  const handleSubmit = async (event: React.FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    if (saving) return;

    const validation = validateSettingsForm(values);
    setErrors(validation.errors);
    setSaveMessage(undefined);

    if (!validation.request) return;

    setSaving(true);
    try {
      const saved = await onSave(validation.request);
      testRequestReference.current += 1;
      setValues(settingsToForm(saved));
      setTestingNotification(false);
      setSaveMessage({ kind: "success", text: "Настройки сохранены." });
    } catch (error) {
      setSaveMessage({
        kind: "error",
        text: messageOf(error, "Не удалось сохранить настройки."),
      });
    } finally {
      setSaving(false);
    }
  };

  const handleTestNotification = async () => {
    if (testingNotification) return;

    const requestId = ++testRequestReference.current;
    const validation = validateSettingsForm(values);
    const testErrors = [...validation.errors];
    if (!values.notifyTwitchChat && !values.notifyTelegram) {
      testErrors.push("Выберите хотя бы один канал для тестового уведомления.");
    }

    setErrors(testErrors);
    setSaveMessage(undefined);
    setNotificationTest(undefined);

    if (testErrors.length > 0 || !validation.request) {
      setTestingNotification(false);
      return;
    }

    setTestingNotification(true);
    try {
      const response = await onTestNotification({
        notifyTwitchChat: values.notifyTwitchChat,
        notifyTelegram: values.notifyTelegram,
        twitchNotificationTemplate: values.twitchNotificationTemplate,
        telegramNotificationTemplate: values.telegramNotificationTemplate,
      });
      if (testRequestReference.current !== requestId) return;
      setNotificationTest({ kind: "results", results: response.results });
    } catch (error) {
      if (testRequestReference.current !== requestId) return;
      setNotificationTest({
        kind: "error",
        text: messageOf(error, "Не удалось отправить тестовое уведомление."),
      });
    } finally {
      if (testRequestReference.current === requestId) {
        setTestingNotification(false);
      }
    }
  };

  const phrasesInvalid = errors.some(error => error.includes("фраз"));
  const twitchTemplateErrorIds = errors.flatMap((error, index) =>
    error.startsWith("Шаблон для чата Twitch") ? [`${ids}-error-${index}`] : []
  );
  const telegramTemplateErrorIds = errors.flatMap((error, index) =>
    error.startsWith("Шаблон для Telegram") ? [`${ids}-error-${index}`] : []
  );
  const isTwitchTemplateInvalid = twitchTemplateErrorIds.length > 0;
  const isTelegramTemplateInvalid = telegramTemplateErrorIds.length > 0;

  return (
    <Card data-testid="voice-clips-settings-card">
      <h2 className="m-0 text-[17px] font-semibold">Настройки фраз</h2>
      <p className="mt-2 mb-4 text-sm leading-relaxed text-[var(--site-text-secondary)]">
        Ключевые фразы, язык распознавания, серверный кулдаун и чувствительность
        сопоставления сохраняются в MARS и применяются к прослушиванию без
        перезапуска (кроме смены языка).
      </p>

      <form onSubmit={event => void handleSubmit(event)} noValidate>
        <div className="flex flex-col gap-4">
          <div>
            <div className="mb-1 flex flex-wrap items-baseline justify-between gap-2">
              <label
                htmlFor={phrasesId}
                className="text-sm font-medium text-[var(--site-text-primary)]"
              >
                Ключевые фразы
              </label>
              <span
                className="text-xs text-[var(--site-text-secondary)]"
                aria-live="polite"
              >
                Фраз: {phraseCount} / {MAX_VOICE_CLIP_PHRASES}
              </span>
            </div>
            <textarea
              id={phrasesId}
              value={values.phrasesText}
              onChange={event =>
                updateValues({ phrasesText: event.currentTarget.value })
              }
              rows={6}
              aria-invalid={phrasesInvalid || undefined}
              aria-describedby={
                phrasesInvalid
                  ? `${phrasesHintId} ${phrasesErrorId}`
                  : phrasesHintId
              }
              className={`${inputClass} resize-y font-mono`}
              placeholder={"запусти клип\nеще одна фраза"}
            />
            <p
              id={phrasesHintId}
              className="mt-1.5 mb-0 text-xs leading-relaxed text-[var(--site-text-secondary)]"
            >
              Одна фраза на строку. До {MAX_VOICE_CLIP_PHRASES} фраз, до{" "}
              {MAX_VOICE_CLIP_PHRASE_LENGTH} символов на фразу. При сохранении
              пробелы по краям убираются, пустые строки и дубли без учёта
              регистра отбрасываются.
            </p>
          </div>

          <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
            <div>
              <label
                htmlFor={languageId}
                className="mb-1 block text-sm font-medium text-[var(--site-text-primary)]"
              >
                Язык распознавания
              </label>
              <select
                id={languageId}
                value={values.language}
                onChange={event =>
                  updateValues({
                    language: event.currentTarget.value as VoiceClipLanguage,
                  })
                }
                className={inputClass}
              >
                <option value="ru">Русский</option>
                <option value="en">English</option>
              </select>
              <p className="mt-1.5 mb-0 text-xs text-[var(--site-text-secondary)]">
                Язык выбирается вручную и не определяется автоматически.
              </p>
            </div>

            <div>
              <label
                htmlFor={cooldownId}
                className="mb-1 block text-sm font-medium text-[var(--site-text-primary)]"
              >
                Кулдаун, секунд
              </label>
              <input
                id={cooldownId}
                type="number"
                min={MIN_COOLDOWN_SECONDS}
                max={MAX_COOLDOWN_SECONDS}
                step={1}
                value={values.cooldownSeconds ?? ""}
                onChange={event => {
                  const number = event.currentTarget.valueAsNumber;
                  updateValues({
                    cooldownSeconds: Number.isNaN(number) ? undefined : number,
                  });
                }}
                aria-describedby={cooldownHintId}
                className={inputClass}
              />
              <p
                id={cooldownHintId}
                className="mt-1.5 mb-0 text-xs text-[var(--site-text-secondary)]"
              >
                От {MIN_COOLDOWN_SECONDS} до {MAX_COOLDOWN_SECONDS} секунд между
                авто-триггерами. 0 — без кулдауна.
              </p>
            </div>
          </div>

          <div>
            <div className="mb-1 flex items-baseline justify-between gap-2">
              <span
                id={sensitivityLabelId}
                className="text-sm font-medium text-[var(--site-text-primary)]"
              >
                Чувствительность сопоставления
              </span>
              <span className="text-xs text-[var(--site-text-secondary)]">
                {values.sensitivity} / {MAX_SENSITIVITY}
              </span>
            </div>
            <Slider
              min={MIN_SENSITIVITY}
              max={MAX_SENSITIVITY}
              step={1}
              value={values.sensitivity}
              onChange={value =>
                updateValues({
                  sensitivity: Array.isArray(value) ? (value[0] ?? 0) : value,
                })
              }
              tooltip={{ formatter: value => String(value ?? 0) }}
              marks={{ 0: "Точнее", 100: "Шире" }}
              aria-label="Чувствительность сопоставления"
              aria-labelledby={sensitivityLabelId}
            />
            <p className="mt-1 mb-0 text-xs leading-relaxed text-[var(--site-text-secondary)]">
              При 0 допускается только точное совпадение слов, выше — мелкие
              ошибки распознавания. Слишком широкая чувствительность ловит
              похожие слова.
            </p>
          </div>

          <div className="border-t border-[var(--site-border-primary)] pt-4">
            <h3 className="m-0 text-[15px] font-semibold">
              Уведомления о клипах
            </h3>
            <p className="mt-1.5 mb-3 text-xs leading-relaxed text-[var(--site-text-secondary)]">
              Уведомление о созданном клипе можно отправлять в чат Twitch и в
              Telegram администраторам.
            </p>

            <div className="flex flex-col gap-2">
              <Checkbox
                checked={values.notifyTwitchChat}
                onChange={event =>
                  updateValues({ notifyTwitchChat: event.target.checked })
                }
                data-testid="voice-clips-notify-twitch"
              >
                Отправлять в чат Twitch
              </Checkbox>
              <Checkbox
                checked={values.notifyTelegram}
                onChange={event =>
                  updateValues({ notifyTelegram: event.target.checked })
                }
                data-testid="voice-clips-notify-telegram"
              >
                Отправлять в Telegram (ЛС администраторам)
              </Checkbox>
            </div>

            <div className="mt-4 flex flex-col gap-4">
              <div>
                <label
                  htmlFor={twitchTemplateId}
                  className="mb-1 block text-sm font-medium text-[var(--site-text-primary)]"
                >
                  Шаблон для чата Twitch
                </label>
                <textarea
                  id={twitchTemplateId}
                  value={values.twitchNotificationTemplate}
                  onChange={event =>
                    updateValues({
                      twitchNotificationTemplate: event.currentTarget.value,
                    })
                  }
                  rows={4}
                  aria-invalid={isTwitchTemplateInvalid || undefined}
                  aria-describedby={[
                    twitchTemplateHintId,
                    ...twitchTemplateErrorIds,
                  ].join(" ")}
                  className={`${inputClass} resize-y font-mono`}
                />
                <p
                  id={twitchTemplateHintId}
                  className="mt-1.5 mb-0 text-xs leading-relaxed text-[var(--site-text-secondary)]"
                >
                  Доступные переменные: {"{phrase}"}, {"{clipUrl}"},{" "}
                  {"{editUrl}"}, {"{clipId}"}, {"{source}"} (голос или вручную),{" "}
                  {"{createdAt}"} (UTC, например 28.12.2026 18:30 UTC). Не более{" "}
                  {MAX_VOICE_CLIP_NOTIFICATION_TEMPLATE_LENGTH} символов.
                </p>
              </div>

              <div>
                <label
                  htmlFor={telegramTemplateId}
                  className="mb-1 block text-sm font-medium text-[var(--site-text-primary)]"
                >
                  Шаблон для Telegram
                </label>
                <textarea
                  id={telegramTemplateId}
                  value={values.telegramNotificationTemplate}
                  onChange={event =>
                    updateValues({
                      telegramNotificationTemplate: event.currentTarget.value,
                    })
                  }
                  rows={4}
                  aria-invalid={isTelegramTemplateInvalid || undefined}
                  aria-describedby={[
                    telegramTemplateHintId,
                    ...telegramTemplateErrorIds,
                  ].join(" ")}
                  className={`${inputClass} resize-y font-mono`}
                />
                <p
                  id={telegramTemplateHintId}
                  className="mt-1.5 mb-0 text-xs leading-relaxed text-[var(--site-text-secondary)]"
                >
                  Доступные переменные: {"{phrase}"}, {"{clipUrl}"},{" "}
                  {"{editUrl}"}, {"{clipId}"}, {"{source}"} (голос или вручную),{" "}
                  {"{createdAt}"} (UTC, например 28.12.2026 18:30 UTC). Telegram
                  поддерживает HTML: {"<b>…</b>"} и{" "}
                  {'<a href="{clipUrl}">…</a>'}. Не более{" "}
                  {MAX_VOICE_CLIP_NOTIFICATION_TEMPLATE_LENGTH} символов.
                </p>
              </div>
            </div>

            <div className="mt-4 flex flex-wrap items-center gap-3">
              <Button
                variant="outline-primary"
                htmlType="button"
                loading={testingNotification}
                disabled={testingNotification}
                icon={<Send size={15} aria-hidden="true" />}
                onClick={() => void handleTestNotification()}
                data-testid="voice-clips-notification-test-button"
              >
                Отправить тестовое уведомление
              </Button>
              <span className="text-xs text-[var(--site-text-secondary)]">
                Тест берёт текущие значения формы и ничего не сохраняет.
              </span>
            </div>

            {notificationTest?.kind === "error" && (
              <Alert
                variant="danger"
                showIcon
                role="alert"
                data-testid="voice-clips-notification-test-error"
                title="Не удалось отправить тестовое уведомление"
                description={notificationTest.text}
              />
            )}

            {notificationTest?.kind === "results" && (
              <div
                className="mt-3 flex flex-col gap-2"
                data-testid="voice-clips-notification-test-results"
              >
                {notificationTest.results.map((result, index) => (
                  <Alert
                    key={`${result.channel}-${index}`}
                    variant={result.success ? "success" : "danger"}
                    showIcon
                    role={result.success ? "status" : "alert"}
                    data-testid={`voice-clips-notification-test-result-${result.channel}`}
                    title={notificationResultTitle(result)}
                    description={result.message}
                  />
                ))}
              </div>
            )}
          </div>

          {errors.length > 0 && (
            <Alert
              variant="danger"
              showIcon
              role="alert"
              data-testid="voice-clips-settings-errors"
              title="Проверьте настройки"
              description={
                <ul className="m-0 list-disc pl-4">
                  {errors.map((error, index) => (
                    <li key={error} id={`${ids}-error-${index}`}>
                      {error}
                    </li>
                  ))}
                </ul>
              }
            />
          )}

          {saveMessage && (
            <Alert
              variant={saveMessage.kind === "success" ? "success" : "danger"}
              showIcon
              role={saveMessage.kind === "error" ? "alert" : "status"}
              data-testid="voice-clips-settings-message"
              title={
                saveMessage.kind === "success"
                  ? "Сохранено"
                  : "Не удалось сохранить"
              }
              description={saveMessage.text}
            />
          )}

          <div className="flex flex-wrap items-center gap-3">
            <Button
              type="primary"
              htmlType="submit"
              loading={saving}
              disabled={saving}
              icon={<Save size={15} aria-hidden="true" />}
            >
              Сохранить
            </Button>
            {errors.length > 0 && (
              <span id={phrasesErrorId} className="text-xs">
                Исправьте ошибки в форме и повторите сохранение.
              </span>
            )}
          </div>
        </div>
      </form>
    </Card>
  );
};

export default VoiceClipsSettingsCard;
