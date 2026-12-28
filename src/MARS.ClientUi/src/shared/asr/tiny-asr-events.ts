import type { AsrEvent, AsrWord } from "./types";

interface RawWord {
  text?: unknown;
  start?: unknown;
  end?: unknown;
  join?: unknown;
}

interface RawEvent {
  type?: unknown;
  words?: unknown;
  open?: unknown;
  tail?: unknown;
}

function toFiniteNumber(value: unknown): number {
  return typeof value === "number" && Number.isFinite(value) ? value : 0;
}

function toWord(raw: unknown): AsrWord | undefined {
  if (!raw || typeof raw !== "object") return undefined;
  const word = raw as RawWord;
  if (typeof word.text !== "string") return undefined;
  const converted: AsrWord = {
    text: word.text,
    start: toFiniteNumber(word.start),
    end: toFiniteNumber(word.end),
  };
  if (word.join === true) converted.join = true;
  return converted;
}

function toWords(raw: unknown): AsrWord[] {
  if (!Array.isArray(raw)) return [];
  const words: AsrWord[] = [];
  for (const item of raw) {
    const word = toWord(item);
    if (word) words.push(word);
  }
  return words;
}

function parseEvent(item: unknown): AsrEvent | undefined {
  if (!item || typeof item !== "object") return undefined;
  const event = item as RawEvent;
  if (event.type === "commit") {
    return { type: "commit", words: toWords(event.words) };
  }
  if (event.type === "replace") {
    return { type: "replace", words: toWords(event.words) };
  }
  if (event.type === "partial") {
    return {
      type: "partial",
      open: toWords(event.open),
      tail: toWords(event.tail),
    };
  }
  return undefined;
}

/**
 * Разбирает JSON-массив событий tinyasr. Служебные события (`eou` и
 * незнакомые) отбрасываются: UI работает только с commit/replace/partial.
 */
export function parseTinyAsrEvents(json: string): AsrEvent[] {
  const parsed: unknown = JSON.parse(json || "[]");
  if (!Array.isArray(parsed)) return [];

  const events: AsrEvent[] = [];
  for (const item of parsed) {
    const event = parseEvent(item);
    if (event) events.push(event);
  }
  return events;
}
