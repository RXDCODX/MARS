const VIDEO_ID_PATTERN = /^[\w-]{11}$/;

/**
 * Прямой URL или видео-ID добавляются без поиска — так же, как раньше работало
 * поле «название или ссылка». Всё остальное уходит в поиск.
 */
export function isDirectTrackInput(value: string): boolean {
  const trimmed = value.trim();

  if (!trimmed) {
    return false;
  }

  if (VIDEO_ID_PATTERN.test(trimmed)) {
    return true;
  }

  try {
    const url = new URL(trimmed);
    return url.protocol === "http:" || url.protocol === "https:";
  } catch {
    return false;
  }
}

/** Длительность ролика в формате `mm:ss` (или `h:mm:ss` для часов). */
export function formatResultDuration(totalSeconds: number): string {
  if (!Number.isFinite(totalSeconds) || totalSeconds <= 0) {
    return "0:00";
  }

  const whole = Math.floor(totalSeconds);
  const hours = Math.floor(whole / 3600);
  const minutes = Math.floor((whole % 3600) / 60);
  const seconds = String(whole % 60).padStart(2, "0");

  if (hours > 0) {
    return `${hours}:${String(minutes).padStart(2, "0")}:${seconds}`;
  }

  return `${minutes}:${seconds}`;
}
