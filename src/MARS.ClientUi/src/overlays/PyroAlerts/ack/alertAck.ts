import type { MediaDto } from "@/shared/api";
import { useOverlayHubStore } from "@/shared/stores/overlayHubStore";

/**
 * Подтверждение проигрывания медиа-алерта.
 *
 * Сервер отправляет событие с `correlationId` и ждёт две фазы: `started`
 * (примитив смонтирован) и `played`/`failed`. Идентификатор живёт в конверте,
 * а не в `mediaInfo.id`: оверлей перезаписывает медиа-id случайным uuid перед
 * рендером.
 */
export type AckableMedia = MediaDto & { correlationId?: string };

type FinalStage = "played" | "failed";

type TrackedStage = "queued" | "started" | FinalStage;

const MAX_TRACKED = 50;

const tracked = new Map<string, { stage: TrackedStage; error?: string }>();

const trim = () => {
  while (tracked.size > MAX_TRACKED) {
    const oldest = tracked.keys().next().value;

    if (oldest === undefined) {
      return;
    }

    tracked.delete(oldest);
  }
};

export const getCorrelationId = (media: MediaDto): string | undefined =>
  (media as AckableMedia).correlationId;

export type IncomingClaim =
  | { kind: "play" }
  | { kind: "ignore" }
  | { kind: "replay"; stage: FinalStage; error?: string };

/**
 * Решает, что делать с входящим событием.
 *
 * Повтор с тем же `correlationId` (сервер ретраит по таймауту) не играется
 * заново: терминальный результат переотправляется, а показ, который уже идёт,
 * игнорируется — иначе медленный ack давал бы двойное видео и звук.
 */
export const claimIncoming = (correlationId?: string): IncomingClaim => {
  if (!correlationId) {
    return { kind: "play" };
  }

  const existing = tracked.get(correlationId);

  if (!existing) {
    tracked.set(correlationId, { stage: "queued" });
    trim();
    return { kind: "play" };
  }

  if (existing.stage === "played" || existing.stage === "failed") {
    return { kind: "replay", stage: existing.stage, error: existing.error };
  }

  return { kind: "ignore" };
};

export const reportAlertStarted = (media: MediaDto) => {
  transition(media, "started", ["queued", "started"]);
};

export const reportAlertPlayed = (media: MediaDto) => {
  transition(media, "played", ["queued", "started"]);
};

export const reportAlertFailed = (media: MediaDto, error: string) => {
  transition(media, "failed", ["queued", "started"], error);
};

export const replayAlertResult = (
  correlationId: string,
  stage: FinalStage,
  error?: string
) => {
  send(correlationId, stage, error);
};

/** Сбрасывает память о подтверждениях (тесты и перезапуск оверлея). */
export const resetAlertAckTracking = () => {
  tracked.clear();
};

const transition = (
  media: MediaDto,
  stage: TrackedStage,
  allowedFrom: TrackedStage[],
  error?: string
) => {
  const correlationId = getCorrelationId(media);

  if (!correlationId) {
    return;
  }

  const current = tracked.get(correlationId);

  if (!current || !allowedFrom.includes(current.stage)) {
    return;
  }

  if (current.stage === "played" || current.stage === "failed") {
    return;
  }

  tracked.set(correlationId, { stage, error });

  send(correlationId, stage, error);
};

const send = (correlationId: string, stage: TrackedStage, error?: string) => {
  if (stage === "queued") {
    return;
  }

  try {
    void useOverlayHubStore
      .getState()
      .invoke("ReportAlertPlayback", correlationId, "Alert", stage, error)
      .catch(() => {
        // Соединение могло закрыться между показом и отчётом. Повторная
        // регистрация не нужна: сервер закроет попытку по таймауту.
      });
  } catch {
    // invoke бросает синхронно, если хаба ещё нет: отчёт не критичен.
  }
};
