import { describe, expect, it } from "vitest";

import {
  findAllMatches,
  isWordMatch,
  KeywordStreamMatcher,
  maxWordEdits,
  normalizeKeywordText,
  tokenizeKeywordText,
} from "./keywordMatcher";

const words = (...texts: string[]) => texts.map(text => ({ text }));

describe("keywordMatcher normalization", () => {
  it("lowercases, replaces ё with е, strips punctuation and collapses spaces", () => {
    expect(normalizeKeywordText("  Ёжик,  В Тумане!!! ")).toBe("ежик в тумане");
    expect(normalizeKeywordText("Hello—world... 42")).toBe("hello world 42");
  });

  it("returns an empty string for empty or punctuation-only text", () => {
    expect(normalizeKeywordText("")).toBe("");
    expect(normalizeKeywordText("!!! ... —")).toBe("");
    expect(tokenizeKeywordText("  ")).toEqual([]);
    expect(tokenizeKeywordText("Привет, мир!")).toEqual(["привет", "мир"]);
  });
});

describe("keywordMatcher fuzzy word matching", () => {
  it("requires exact match at sensitivity 0", () => {
    expect(isWordMatch("привет", "привет", 0)).toBe(true);
    expect(isWordMatch("превет", "привет", 0)).toBe(false);
    expect(isWordMatch("привет", "привет", 100)).toBe(true);
  });

  it("allows edits once sensitivity is high enough", () => {
    expect(isWordMatch("превет", "привет", 70)).toBe(true);
    expect(isWordMatch("превод", "привет", 70)).toBe(false);
    expect(isWordMatch("привет", "приве", 100)).toBe(true);
    expect(isWordMatch("привет", "приве", 20)).toBe(false);
  });

  it("never fuzzes one- and two-letter words", () => {
    expect(maxWordEdits(1, 100)).toBe(0);
    expect(maxWordEdits(2, 100)).toBe(0);
    expect(isWordMatch("но", "он", 100)).toBe(false);
    expect(isWordMatch("я", "а", 0)).toBe(false);
  });

  it("caps edits by word length and sensitivity", () => {
    expect(maxWordEdits(3, 70)).toBe(0);
    expect(maxWordEdits(3, 100)).toBe(1);
    expect(maxWordEdits(4, 70)).toBe(1);
    expect(maxWordEdits(6, 100)).toBe(2);
    expect(maxWordEdits(10, 100)).toBe(3);
    expect(maxWordEdits(10, 150)).toBe(3);
    expect(maxWordEdits(10, -50)).toBe(0);
  });
});

describe("findAllMatches", () => {
  it("finds normalized exact phrases with word indices and original phrase", () => {
    expect(
      findAllMatches(
        words("Привет,", "МИР!", "как", "дела"),
        ["Привет мир", "как   дела!!!"],
        0
      )
    ).toEqual([
      { phrase: "Привет мир", startIndex: 0, endIndex: 1 },
      { phrase: "как   дела!!!", startIndex: 2, endIndex: 3 },
    ]);
  });

  it("matches ё/е and ignores punctuation inside words", () => {
    expect(
      findAllMatches(words("ёжик", "в", "тумане"), ["Ежик в тумане"], 0)
    ).toEqual([{ phrase: "Ежик в тумане", startIndex: 0, endIndex: 2 }]);
  });

  it("finds multi-word phrase in the middle and fuzzy variant by sensitivity", () => {
    const stream = words("это", "превет", "мир", "друзья");
    expect(findAllMatches(stream, ["привет мир"], 0)).toEqual([]);
    expect(findAllMatches(stream, ["привет мир"], 70)).toEqual([
      { phrase: "привет мир", startIndex: 1, endIndex: 2 },
    ]);
  });

  it("ignores empty phrase list, empty phrases and punctuation-only phrases", () => {
    const stream = words("привет", "мир");
    expect(findAllMatches(stream, [], 100)).toEqual([]);
    expect(findAllMatches(stream, ["", " ".repeat(3), "!!!"], 100)).toEqual([]);
    expect(findAllMatches([], ["привет"], 100)).toEqual([]);
  });

  it("skips punctuation-only ASR words when matching and highlighting", () => {
    expect(
      findAllMatches(words("Привет", "—", "мир"), ["привет мир"], 0)
    ).toEqual([{ phrase: "привет мир", startIndex: 0, endIndex: 2 }]);
  });

  it("deduplicates identical normalized phrases in settings", () => {
    expect(findAllMatches(words("привет"), ["Привет", "привет!"], 0)).toEqual([
      { phrase: "Привет", startIndex: 0, endIndex: 0 },
    ]);
  });
});

describe("KeywordStreamMatcher", () => {
  it("catches a phrase spanning two commits once", () => {
    const matcher = new KeywordStreamMatcher(["привет мир"], 0);
    expect(matcher.addCommit(words("Привет,"))).toEqual([]);
    expect(matcher.addCommit(words("мир"))).toEqual([
      { phrase: "привет мир", startIndex: 0, endIndex: 1 },
    ]);
  });

  it("catches a phrase spanning the boundary of later commits", () => {
    const matcher = new KeywordStreamMatcher(["мир дела"], 0);
    expect(matcher.addCommit(words("привет", "мир"))).toEqual([]);
    expect(matcher.addCommit(words("дела"))).toEqual([
      { phrase: "мир дела", startIndex: 1, endIndex: 2 },
    ]);
  });

  it("returns a new match for repeated identical incremental commits", () => {
    const matcher = new KeywordStreamMatcher(["привет мир"], 0);
    const commit = words("привет", "мир");
    expect(matcher.addCommit(commit)).toEqual([
      { phrase: "привет мир", startIndex: 0, endIndex: 1 },
    ]);
    expect(matcher.addCommit(commit)).toEqual([
      { phrase: "привет мир", startIndex: 2, endIndex: 3 },
    ]);
  });

  it("matches a repeated phrase followed by extra words", () => {
    const matcher = new KeywordStreamMatcher(["запусти клип"], 0);
    expect(matcher.addCommit(words("запусти", "клип"))).toEqual([
      { phrase: "запусти клип", startIndex: 0, endIndex: 1 },
    ]);
    expect(matcher.addCommit(words("запусти", "клип", "пожалуйста"))).toEqual([
      { phrase: "запусти клип", startIndex: 2, endIndex: 3 },
    ]);
  });

  it("supports fuzzy matching and sensitivity changes", () => {
    const stream = words("превет", "мир");
    const strict = new KeywordStreamMatcher(["привет мир"], 0);
    expect(strict.addCommit(stream)).toEqual([]);

    const fuzzy = new KeywordStreamMatcher(["привет мир"], 70);
    expect(fuzzy.addCommit(stream)).toEqual([
      { phrase: "привет мир", startIndex: 0, endIndex: 1 },
    ]);
  });

  it("ignores empty phrases and can be reset for a new session", () => {
    const matcher = new KeywordStreamMatcher(["", "  ", "да"], 0);
    expect(matcher.addCommit(words("нет"))).toEqual([]);
    expect(matcher.addCommit(words("да"))).toEqual([
      { phrase: "да", startIndex: 1, endIndex: 1 },
    ]);
    matcher.reset();
    expect(matcher.addCommit(words("да"))).toEqual([
      { phrase: "да", startIndex: 0, endIndex: 0 },
    ]);
  });

  it("returns empty results for an empty phrase list", () => {
    const matcher = new KeywordStreamMatcher([], 100);
    expect(matcher.addCommit(words("что", "угодно"))).toEqual([]);
  });
});

describe("keywordMatcher edge cases", () => {
  it("handles non-finite sensitivity, empty words and punctuation-only streams", () => {
    expect(maxWordEdits(5, NaN)).toBe(0);
    expect(maxWordEdits(5, Infinity)).toBe(0);
    expect(isWordMatch("", "привет", 70)).toBe(false);
    expect(isWordMatch("привет", "", 70)).toBe(false);
    expect(findAllMatches(words("!!!", "—"), ["привет"], 0)).toEqual([]);
  });

  it("skips non-string phrases and commits without tokens", () => {
    const matcher = new KeywordStreamMatcher(
      [undefined as unknown as string, "привет"],
      0
    );
    expect(matcher.addCommit(words("привет"))).toEqual([
      { phrase: "привет", startIndex: 0, endIndex: 0 },
    ]);
    expect(matcher.addCommit(words("!!!", "—"))).toEqual([]);
  });
});
