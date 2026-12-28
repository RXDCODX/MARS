/* eslint-disable unicorn/filename-case -- имя файла задано контрактом фичи */
export interface MatchableWord {
  text: string;
}

export interface KeywordMatch {
  /** Фраза в исходном виде из настроек. */
  phrase: string;
  /** Индекс первого слова потока (включительно). */
  startIndex: number;
  /** Индекс последнего слова потока (включительно). */
  endIndex: number;
}

export const DEFAULT_KEYWORD_SENSITIVITY = 70;

interface CompiledPhrase {
  original: string;
  tokens: string[];
}

interface StreamToken {
  text: string;
  wordIndex: number;
}

interface NormalizedWords {
  norms: string[];
  tokens: StreamToken[];
}

/** Приводит текст к сравнимому виду: нижний регистр, ё→е, без пунктуации, одиночные пробелы. */
export function normalizeKeywordText(text: string): string {
  return text
    .toLowerCase()
    .replaceAll("ё", "е")
    .replaceAll(/[^\p{L}\p{N}]+/gu, " ")
    .trim()
    .replaceAll(/\s+/g, " ");
}

export function tokenizeKeywordText(text: string): string[] {
  const normalized = normalizeKeywordText(text);
  return normalized ? normalized.split(" ") : [];
}

function clampSensitivity(sensitivity: number): number {
  if (!Number.isFinite(sensitivity)) return 0;
  return Math.min(100, Math.max(0, sensitivity));
}

/**
 * Допустимое число правок в слове. Формула:
 *   s = clamp(sensitivity, 0..100) / 100
 *   edits = min(floor(len / 3), floor(len * 0.4 * s))
 * при len < 3 или s = 0 — только точное совпадение.
 * То есть при 0 ошибок нет вообще; при 100 разрешается до 40% длины, но не
 * больше трети слова, а слова из 1–2 символов всегда сравниваются точно,
 * чтобы короткие слова не ловили всё подряд.
 */
export function maxWordEdits(length: number, sensitivity: number): number {
  const normalizedSensitivity = clampSensitivity(sensitivity);
  if (normalizedSensitivity === 0 || length < 3) return 0;
  const ratio = normalizedSensitivity / 100;
  return Math.min(
    Math.floor(length / 3),
    Math.floor(length * 0.4 * ratio + 1e-9)
  );
}

function editDistance(
  left: string,
  right: string,
  maxDistance: number
): number {
  if (left === right) return 0;
  if (Math.abs(left.length - right.length) > maxDistance) {
    return maxDistance + 1;
  }

  let previous: number[] = Array.from(
    { length: right.length + 1 },
    (_, index) => index
  );
  let current: number[] = Array.from({ length: right.length + 1 }, () => 0);

  for (let row = 1; row <= left.length; row += 1) {
    current[0] = row;
    let rowMin = current[0];
    for (let column = 1; column <= right.length; column += 1) {
      const substitution = left[row - 1] === right[column - 1] ? 0 : 1;
      const value = Math.min(
        previous[column] + 1,
        current[column - 1] + 1,
        previous[column - 1] + substitution
      );
      current[column] = value;
      if (value < rowMin) rowMin = value;
    }
    if (rowMin > maxDistance) return maxDistance + 1;
    [previous, current] = [current, previous];
  }

  return previous[right.length];
}

/** Сравнение одного нормализованного слова с учётом чувствительности. */
export function isWordMatch(
  recognized: string,
  expected: string,
  sensitivity: number
): boolean {
  if (recognized === expected) return true;
  if (!recognized || !expected) return false;
  const maxEdits = maxWordEdits(expected.length, sensitivity);
  if (maxEdits === 0) return false;
  return editDistance(recognized, expected, maxEdits) <= maxEdits;
}

function compilePhrases(phrases: ReadonlyArray<string>): CompiledPhrase[] {
  const compiled: CompiledPhrase[] = [];
  const seen = new Set<string>();
  for (const phrase of phrases) {
    if (typeof phrase !== "string") continue;
    const tokens = tokenizeKeywordText(phrase);
    if (tokens.length === 0) continue;
    const key = tokens.join(" ");
    if (seen.has(key)) continue;
    seen.add(key);
    compiled.push({ original: phrase, tokens });
  }
  return compiled;
}

function buildTokens(
  words: ReadonlyArray<MatchableWord>,
  baseWordIndex: number
): NormalizedWords {
  const norms: string[] = [];
  const tokens: StreamToken[] = [];
  for (const [index, word] of words.entries()) {
    const parts = tokenizeKeywordText(word.text);
    norms.push(parts.join(" "));
    for (const part of parts) {
      tokens.push({ text: part, wordIndex: baseWordIndex + index });
    }
  }
  return { norms, tokens };
}

function isPhraseMatchAt(
  tokens: ReadonlyArray<StreamToken>,
  start: number,
  phrase: CompiledPhrase,
  sensitivity: number
): boolean {
  for (let offset = 0; offset < phrase.tokens.length; offset += 1) {
    const token = tokens[start + offset];
    if (!token) return false;
    if (!isWordMatch(token.text, phrase.tokens[offset], sensitivity)) {
      return false;
    }
  }
  return true;
}

function matchKey(match: KeywordMatch): string {
  return `${match.phrase}\u{0}${match.startIndex}\u{0}${match.endIndex}`;
}

function sortMatches(matches: ReadonlyArray<KeywordMatch>): KeywordMatch[] {
  return matches.toSorted(
    (left, right) =>
      left.startIndex - right.startIndex ||
      left.endIndex - right.endIndex ||
      left.phrase.localeCompare(right.phrase)
  );
}

function findMatchesForPhrase(
  tokens: ReadonlyArray<StreamToken>,
  phrase: CompiledPhrase,
  sensitivity: number
): KeywordMatch[] {
  const matches: KeywordMatch[] = [];
  const lastStart = tokens.length - phrase.tokens.length;
  for (let start = 0; start <= lastStart; start += 1) {
    if (!isPhraseMatchAt(tokens, start, phrase, sensitivity)) continue;
    matches.push({
      phrase: phrase.original,
      startIndex: tokens[start].wordIndex,
      endIndex: tokens[start + phrase.tokens.length - 1].wordIndex,
    });
  }
  return matches;
}

/** Все совпадения по полному массиву слов (тестовый режим, подсветка). */
export function findAllMatches(
  words: ReadonlyArray<MatchableWord>,
  phrases: ReadonlyArray<string>,
  sensitivity: number = DEFAULT_KEYWORD_SENSITIVITY
): KeywordMatch[] {
  const compiled = compilePhrases(phrases);
  if (compiled.length === 0 || words.length === 0) return [];
  const { tokens } = buildTokens(words, 0);
  if (tokens.length === 0) return [];

  const found = compiled.flatMap(phrase =>
    findMatchesForPhrase(tokens, phrase, sensitivity)
  );
  const matches: KeywordMatch[] = [];
  const seen = new Set<string>();
  for (const match of found) {
    const key = matchKey(match);
    if (!seen.has(key)) {
      seen.add(key);
      matches.push(match);
    }
  }

  return sortMatches(matches);
}

function isOverlapAt(
  existing: ReadonlyArray<string>,
  existingOffset: number,
  incoming: ReadonlyArray<string>,
  length: number
): boolean {
  for (let index = 0; index < length; index += 1) {
    if (existing[existingOffset + index] !== incoming[index]) return false;
  }
  return true;
}

/**
 * Совпадение конца существующего потока с началом новой порции слов:
 * так повторно переданный коммит или пересечение partial/final не
 * добавляют слова дважды. Совпадение ищется по нормализованным словам
 * (включая пустые), от самой длинной перекрывающейся части.
 */
function findOverlap(
  existing: ReadonlyArray<string>,
  incoming: ReadonlyArray<string>
): number {
  if (existing.length === 0 || incoming.length === 0) return 0;
  const maxLength = Math.min(existing.length, incoming.length);
  for (let length = maxLength; length >= 1; length -= 1) {
    const existingOffset = existing.length - length;
    if (isOverlapAt(existing, existingOffset, incoming, length)) {
      return length;
    }
  }
  return 0;
}

function phraseMatchEndingAt(
  tokens: ReadonlyArray<StreamToken>,
  end: number,
  phrase: CompiledPhrase,
  sensitivity: number
): KeywordMatch | undefined {
  const start = end - phrase.tokens.length + 1;
  if (start < 0) return undefined;
  if (!isPhraseMatchAt(tokens, start, phrase, sensitivity)) return undefined;
  return {
    phrase: phrase.original,
    startIndex: tokens[start].wordIndex,
    endIndex: tokens[end].wordIndex,
  };
}

/**
 * Потоковый матчер для коммитов ASR. Хранит все слова сессии, поэтому фраза,
 * начавшаяся в одном коммите и закончившаяся в следующем, находится.
 * Совпадение возвращается один раз (по фразе и индексам слов); пересечение
 * с уже обработанным хвостом отсекается до добавления слов.
 */
export class KeywordStreamMatcher {
  private readonly phrases: CompiledPhrase[];
  private readonly sensitivity: number;
  private readonly words: string[] = [];
  private readonly tokens: StreamToken[] = [];
  private readonly emitted = new Set<string>();

  constructor(
    phrases: ReadonlyArray<string>,
    sensitivity: number = DEFAULT_KEYWORD_SENSITIVITY
  ) {
    this.phrases = compilePhrases(phrases);
    this.sensitivity = clampSensitivity(sensitivity);
  }

  addCommit(words: ReadonlyArray<MatchableWord>): KeywordMatch[] {
    if (this.phrases.length === 0 || words.length === 0) return [];

    const incoming = buildTokens(words, 0);
    const overlap = findOverlap(this.words, incoming.norms);
    if (overlap >= incoming.norms.length) return [];

    const baseWordIndex = this.words.length;
    const firstNewTokenIndex = this.tokens.length;

    for (let index = overlap; index < incoming.norms.length; index += 1) {
      this.words.push(incoming.norms[index]);
    }
    for (const token of incoming.tokens) {
      if (token.wordIndex >= overlap) {
        this.tokens.push({
          text: token.text,
          wordIndex: baseWordIndex + (token.wordIndex - overlap),
        });
      }
    }

    if (this.tokens.length === firstNewTokenIndex) return [];

    const matches: KeywordMatch[] = [];
    for (let end = firstNewTokenIndex; end < this.tokens.length; end += 1) {
      for (const phrase of this.phrases) {
        const match = phraseMatchEndingAt(
          this.tokens,
          end,
          phrase,
          this.sensitivity
        );
        if (match) {
          const key = matchKey(match);
          if (!this.emitted.has(key)) {
            this.emitted.add(key);
            matches.push(match);
          }
        }
      }
    }

    return sortMatches(matches);
  }

  reset(): void {
    this.words.length = 0;
    this.tokens.length = 0;
    this.emitted.clear();
  }
}
