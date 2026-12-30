/* eslint-disable unicorn/filename-case -- каталог страницы назван по компоненту, как остальные страницы */
import "./MediaInfoPage.scss";

import { Alert, Button, Flex, Form, InputNumber } from "antd";
import { useCallback, useEffect, useMemo, useRef, useState } from "react";
import { Link } from "react-router-dom";

import {
  type UpdateVoiceActivationSettingsRequest,
  VoiceActivationApi,
} from "@/shared/api/manual/voiceActivation";
import { messageOf } from "@/shared/types/OperationResult";

import { VoiceActivationControls } from "./components/VoiceActivationControls";
import { useVoiceActivationPause } from "./useVoiceActivationPause";

type VoiceActivationFormValues = {
  globalCooldownSeconds: number | undefined;
  perAlertCooldownSeconds: number | undefined;
  transcriptWindowWords: number | undefined;
};

const DEFAULT_FORM_VALUES: VoiceActivationFormValues = {
  globalCooldownSeconds: 5,
  perAlertCooldownSeconds: 30,
  transcriptWindowWords: 20,
};

const MIN_COOLDOWN_SECONDS = 0;
const MAX_COOLDOWN_SECONDS = 3600;
const MIN_TRANSCRIPT_WINDOW_WORDS = 5;
const MAX_TRANSCRIPT_WINDOW_WORDS = 100;

function isIntegerInRange(
  value: number | undefined,
  min: number,
  max: number
): value is number {
  return (
    value !== undefined &&
    Number.isSafeInteger(value) &&
    value >= min &&
    value <= max
  );
}

export const MediaInfoVoicePage: React.FC = () => {
  const api = useMemo(() => new VoiceActivationApi(), []);
  const status = useVoiceActivationPause();
  const [formValues, setFormValues] =
    useState<VoiceActivationFormValues>(DEFAULT_FORM_VALUES);
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState<string>();
  const [success, setSuccess] = useState<string>();
  const initializedReference = useRef(false);
  const loadingInitial = status.loading && !status.settings;

  useEffect(() => {
    const settings = status.settings;
    if (!settings || initializedReference.current) return;
    initializedReference.current = true;
    setFormValues({
      globalCooldownSeconds: settings.globalCooldownSeconds,
      perAlertCooldownSeconds: settings.perAlertCooldownSeconds,
      transcriptWindowWords: settings.transcriptWindowWords,
    });
  }, [status.settings]);

  const handleSubmit = useCallback(
    async (event: React.FormEvent<HTMLFormElement>) => {
      event.preventDefault();
      if (loadingInitial) return;
      const errors: string[] = [];

      if (
        !isIntegerInRange(
          formValues.globalCooldownSeconds,
          MIN_COOLDOWN_SECONDS,
          MAX_COOLDOWN_SECONDS
        )
      ) {
        errors.push(
          `Общий кулдаун: целое число от ${MIN_COOLDOWN_SECONDS} до ${MAX_COOLDOWN_SECONDS} сек.`
        );
      }
      if (
        !isIntegerInRange(
          formValues.perAlertCooldownSeconds,
          MIN_COOLDOWN_SECONDS,
          MAX_COOLDOWN_SECONDS
        )
      ) {
        errors.push(
          `Кулдаун повтора: целое число от ${MIN_COOLDOWN_SECONDS} до ${MAX_COOLDOWN_SECONDS} сек.`
        );
      }
      if (
        !isIntegerInRange(
          formValues.transcriptWindowWords,
          MIN_TRANSCRIPT_WINDOW_WORDS,
          MAX_TRANSCRIPT_WINDOW_WORDS
        )
      ) {
        errors.push(
          `Окно последних слов: целое число от ${MIN_TRANSCRIPT_WINDOW_WORDS} до ${MAX_TRANSCRIPT_WINDOW_WORDS}.`
        );
      }

      if (errors.length > 0) {
        setError(errors.join(" "));
        setSuccess(undefined);
        return;
      }

      const request: UpdateVoiceActivationSettingsRequest = {
        globalCooldownSeconds: formValues.globalCooldownSeconds as number,
        perAlertCooldownSeconds: formValues.perAlertCooldownSeconds as number,
        transcriptWindowWords: formValues.transcriptWindowWords as number,
      };

      setSaving(true);
      setError(undefined);
      setSuccess(undefined);
      try {
        const saved = await api.updateSettings(request);
        status.applySettings(saved);
        setFormValues({
          globalCooldownSeconds: saved.globalCooldownSeconds,
          perAlertCooldownSeconds: saved.perAlertCooldownSeconds,
          transcriptWindowWords: saved.transcriptWindowWords,
        });
        setSuccess("Настройки голосовой активации сохранены.");
      } catch (saveError) {
        setError(
          messageOf(
            saveError,
            "Не удалось сохранить настройки голосовой активации."
          )
        );
      } finally {
        setSaving(false);
      }
    },
    [api, formValues, loadingInitial, status]
  );

  return (
    <div
      className="media-info-page media-info-voice-page"
      data-testid="media-info-voice-page"
    >
      <header className="media-info-header">
        <div className="header-copy">
          <h1>Голосовая активация медиа</h1>
          <p className="header-description">
            Кулдауны и окно распознавания для голосовых алертов.
          </p>
        </div>

        <div className="header-actions">
          <Link to="/media-info">
            <Button data-testid="button-back-to-media-list">
              К списку медиа
            </Button>
          </Link>
        </div>
      </header>

      <section className="card-shell media-info-voice-status">
        <VoiceActivationControls status={status} />
      </section>

      {error && (
        <Alert
          type="error"
          message={error}
          closable
          onClose={() => setError(undefined)}
          style={{ marginBottom: 16 }}
          data-testid="voice-activation-save-error"
        />
      )}

      {success && (
        <Alert
          type="success"
          message={success}
          closable
          onClose={() => setSuccess(undefined)}
          style={{ marginBottom: 16 }}
          data-testid="voice-activation-save-success"
        />
      )}

      <section className="card-shell editor-shell">
        <form className="editor-form" onSubmit={handleSubmit}>
          <div className="editor-form-header">
            <div>
              <h2>Настройки голосовой активации</h2>
              <p>
                Изменения применяются к распознаванию речи на оверлее и влияют
                на все голосовые алерты.
              </p>
            </div>
          </div>

          <div className="form-section-card">
            <Flex gap={14} wrap="wrap">
              <Form.Item
                label="Общий кулдаун между любыми голосовыми алертами, сек"
                layout="vertical"
                style={{ flex: 1, minWidth: 240 }}
              >
                <InputNumber
                  min={MIN_COOLDOWN_SECONDS}
                  max={MAX_COOLDOWN_SECONDS}
                  precision={0}
                  disabled={loadingInitial}
                  value={formValues.globalCooldownSeconds}
                  onChange={value =>
                    setFormValues(previous => ({
                      ...previous,
                      globalCooldownSeconds:
                        typeof value === "number" ? value : undefined,
                    }))
                  }
                  style={{ width: "100%" }}
                  data-testid="input-global-cooldown"
                />
              </Form.Item>

              <Form.Item
                label="Кулдаун повтора той же записи, сек"
                layout="vertical"
                style={{ flex: 1, minWidth: 240 }}
              >
                <InputNumber
                  min={MIN_COOLDOWN_SECONDS}
                  max={MAX_COOLDOWN_SECONDS}
                  precision={0}
                  disabled={loadingInitial}
                  value={formValues.perAlertCooldownSeconds}
                  onChange={value =>
                    setFormValues(previous => ({
                      ...previous,
                      perAlertCooldownSeconds:
                        typeof value === "number" ? value : undefined,
                    }))
                  }
                  style={{ width: "100%" }}
                  data-testid="input-per-alert-cooldown"
                />
              </Form.Item>

              <Form.Item
                label="Окно последних слов"
                layout="vertical"
                style={{ flex: 1, minWidth: 200 }}
              >
                <InputNumber
                  min={MIN_TRANSCRIPT_WINDOW_WORDS}
                  max={MAX_TRANSCRIPT_WINDOW_WORDS}
                  precision={0}
                  disabled={loadingInitial}
                  value={formValues.transcriptWindowWords}
                  onChange={value =>
                    setFormValues(previous => ({
                      ...previous,
                      transcriptWindowWords:
                        typeof value === "number" ? value : undefined,
                    }))
                  }
                  style={{ width: "100%" }}
                  data-testid="input-transcript-window-words"
                />
              </Form.Item>
            </Flex>
          </div>

          <Flex
            gap={12}
            wrap="wrap"
            justify="flex-end"
            className="editor-footer-actions"
          >
            <Button
              type="primary"
              htmlType="submit"
              loading={saving}
              disabled={loadingInitial}
              data-testid="button-save-voice-activation"
            >
              {saving ? "Сохраняем..." : "Сохранить"}
            </Button>
            <Link to="/media-info">
              <Button data-testid="button-cancel-voice-activation">
                К списку медиа
              </Button>
            </Link>
          </Flex>
        </form>
      </section>
    </div>
  );
};
