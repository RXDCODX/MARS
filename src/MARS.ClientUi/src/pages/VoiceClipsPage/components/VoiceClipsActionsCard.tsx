/* eslint-disable unicorn/filename-case -- каталог страницы назван по компоненту, как остальные страницы */
import { RotateCcw, Video } from "lucide-react";
import { useState } from "react";

import { Alert, Button, Card } from "@/components/ui";
import { messageOf } from "@/shared/types/OperationResult";

import { formatDuration } from "../voiceClipsUi";

interface VoiceClipsActionsCardProperties {
  cooldownRemainingSeconds: number;
  cooldownSeconds: number;
  onResetCooldown: () => Promise<void>;
  onManualClip: () => Promise<string>;
}

interface ActionMessage {
  kind: "success" | "error";
  text: string;
}

const VoiceClipsActionsCard: React.FC<VoiceClipsActionsCardProperties> = ({
  cooldownRemainingSeconds,
  cooldownSeconds,
  onResetCooldown,
  onManualClip,
}) => {
  const [resettingCooldown, setResettingCooldown] = useState(false);
  const [cooldownMessage, setCooldownMessage] = useState<ActionMessage>();
  const [creatingManualClip, setCreatingManualClip] = useState(false);
  const [manualMessage, setManualMessage] = useState<ActionMessage>();

  const isCooldownActive = cooldownRemainingSeconds > 0;

  const handleResetCooldown = async () => {
    if (resettingCooldown) return;

    setResettingCooldown(true);
    setCooldownMessage(undefined);
    try {
      await onResetCooldown();
      setCooldownMessage({ kind: "success", text: "Кулдаун сброшен." });
    } catch (error) {
      setCooldownMessage({
        kind: "error",
        text: messageOf(error, "Не удалось сбросить кулдаун."),
      });
    } finally {
      setResettingCooldown(false);
    }
  };

  const handleManualClip = async () => {
    if (creatingManualClip) return;

    setCreatingManualClip(true);
    setManualMessage(undefined);
    try {
      const text = await onManualClip();
      setManualMessage({ kind: "success", text });
    } catch (error) {
      setManualMessage({
        kind: "error",
        text: messageOf(error, "Не удалось создать клип."),
      });
    } finally {
      setCreatingManualClip(false);
    }
  };

  return (
    <Card data-testid="voice-clips-actions-card">
      <h2 className="m-0 text-[17px] font-semibold">Кулдаун и ручной клип</h2>
      <p className="mt-2 mb-4 text-sm leading-relaxed text-[var(--site-text-secondary)]">
        Авто-триггеры по фразам ограничены серверным кулдауном. Ручной клип
        создаётся сразу и кулдаун не расходует.
      </p>

      <div className="flex flex-col gap-4">
        <section aria-labelledby="voice-clips-cooldown-heading">
          <h3
            id="voice-clips-cooldown-heading"
            className="m-0 text-sm font-medium text-[var(--site-text-primary)]"
          >
            Серверный кулдаун
          </h3>
          <p
            className="mt-1 mb-2 text-sm text-[var(--site-text-secondary)]"
            role="timer"
            aria-live="off"
            data-testid="voice-clips-cooldown-value"
          >
            {isCooldownActive
              ? `Осталось: ${formatDuration(cooldownRemainingSeconds)}`
              : "Кулдаун не активен"}
            {cooldownSeconds > 0 ? ` (настроено ${cooldownSeconds} с)` : ""}
          </p>
          <Button
            type="default"
            variant="outline-primary"
            size="sm"
            onClick={() => void handleResetCooldown()}
            loading={resettingCooldown}
            disabled={resettingCooldown}
            icon={
              resettingCooldown ? undefined : (
                <RotateCcw size={14} aria-hidden="true" />
              )
            }
          >
            Сбросить КД
          </Button>
          {cooldownMessage && (
            <Alert
              className="mt-3"
              variant={
                cooldownMessage.kind === "success" ? "success" : "danger"
              }
              showIcon
              role={cooldownMessage.kind === "error" ? "alert" : "status"}
              data-testid="voice-clips-cooldown-message"
              description={cooldownMessage.text}
            />
          )}
        </section>

        <section
          aria-labelledby="voice-clips-manual-heading"
          className="border-t border-[var(--site-border-primary)] pt-4"
        >
          <h3
            id="voice-clips-manual-heading"
            className="m-0 text-sm font-medium text-[var(--site-text-primary)]"
          >
            Ручной клип
          </h3>
          <p className="mt-1 mb-2 text-sm leading-relaxed text-[var(--site-text-secondary)]">
            Создаёт нативный клип Twitch с фразой «Ручной клип».
          </p>
          <Button
            type="primary"
            size="sm"
            onClick={() => void handleManualClip()}
            loading={creatingManualClip}
            disabled={creatingManualClip}
            icon={
              creatingManualClip ? undefined : (
                <Video size={14} aria-hidden="true" />
              )
            }
          >
            Сделать клип
          </Button>
          {manualMessage && (
            <Alert
              className="mt-3"
              variant={manualMessage.kind === "success" ? "success" : "danger"}
              showIcon
              role={manualMessage.kind === "error" ? "alert" : "status"}
              data-testid="voice-clips-manual-message"
              description={manualMessage.text}
            />
          )}
        </section>
      </div>
    </Card>
  );
};

export default VoiceClipsActionsCard;
