import subtitleSource from "./assets/2trai.srt?raw";

export interface SubtitleCue {
  startMs: number;
  endMs: number;
  lines: string[];
}

const TIMESTAMP_LINE =
  /^(\d{1,2}):(\d{2}):(\d{2})[,.](\d{1,3})\s*-->\s*(\d{1,2}):(\d{2}):(\d{2})[,.](\d{1,3})$/;

function parseTimestamp(
  hours: string,
  minutes: string,
  seconds: string,
  millis: string
): number {
  return (
    (Number(hours) * 3600 + Number(minutes) * 60 + Number(seconds)) * 1000 +
    Number(millis.padEnd(3, "0"))
  );
}

/**
 * Разбирает SRT в реплики. Битые блоки пропускаются, чтобы один мусорный
 * таймкод не ронял оверлей.
 */
export function parseSrt(source: string): SubtitleCue[] {
  const blocks = source
    .replace(/^\u{FEFF}/u, "")
    .replaceAll(/\r\n?/g, "\n")
    .split(/\n{2,}/);

  const cues: SubtitleCue[] = [];

  for (const rawBlock of blocks) {
    const lines = rawBlock.split("\n");
    const timeLineIndex = lines.findIndex(line => line.includes("-->"));

    if (timeLineIndex === -1) {
      continue;
    }

    const match = TIMESTAMP_LINE.exec(lines[timeLineIndex].trim());

    if (!match) {
      continue;
    }

    const [
      ,
      startHours,
      startMinutes,
      startSeconds,
      startMillis,
      endHours,
      endMinutes,
      endSeconds,
      endMillis,
    ] = match;
    const textLines = lines
      .slice(timeLineIndex + 1)
      .map(line => line.trim())
      .filter(Boolean);

    if (textLines.length === 0) {
      continue;
    }

    cues.push({
      startMs: parseTimestamp(
        startHours,
        startMinutes,
        startSeconds,
        startMillis
      ),
      endMs: parseTimestamp(endHours, endMinutes, endSeconds, endMillis),
      lines: textLines,
    });
  }

  return cues;
}

export function findCueAtTime(
  cues: readonly SubtitleCue[],
  timeMs: number
): SubtitleCue | undefined {
  for (const cue of cues) {
    if (timeMs >= cue.startMs && timeMs < cue.endMs) {
      return cue;
    }
  }

  return undefined;
}

export function replaceDisplayName(text: string, displayName: string): string {
  return text.replaceAll("{DisplayName}", () => displayName);
}

export function formatCueLines(
  cue: SubtitleCue,
  displayName: string
): string[] {
  return cue.lines.map(line => replaceDisplayName(line, displayName));
}

export const VIP_SUBTITLES = parseSrt(subtitleSource);
