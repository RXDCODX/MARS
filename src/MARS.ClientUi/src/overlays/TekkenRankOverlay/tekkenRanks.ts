export interface TekkenRank {
  id: number;
  name: string;
  iconFile: string;
  /** Очки входа в ранг для поддерживаемой цепочки прогресса. */
  minPoints: number | null;
  /** Верхняя граница ранга (порог следующего ранга − 1). */
  maxPoints: number | null;
  nextRankId: number | null;
}

interface RankProgressThreshold {
  minPoints: number;
  maxPoints: number | null;
  nextRankId: number | null;
}

const RANK_NAMES = [
  "Beginner",
  "1st dan",
  "2nd dan",
  "Fighter",
  "Strategist",
  "Combatant",
  "Brawler",
  "Ranger",
  "Cavalry",
  "Warrior",
  "Assailant",
  "Dominator",
  "Vanquisher",
  "Destroyer",
  "Eliminator",
  "Garyu",
  "Shinryu",
  "Tenryu",
  "Mighty Ruler",
  "Flame Ruler",
  "Battle Ruler",
  "Fujin",
  "Raijin",
  "Kishin",
  "Bushin",
  "Tekken King",
  "Tekken Emperor",
  "Tekken God",
  "Tekken God Supreme",
  "God of Destruction",
  "God of Destruction I",
  "God of Destruction II",
  "God of Destruction III",
  "God of Destruction IV",
  "God of Destruction V",
  "God of Destruction VI",
  "God of Destruction VII",
  "God of Destruction ∞",
] as const;

const RANK_ICON_FILES = [
  "T_UI_CMN_RNK_L_nyumonsei.png",
  "T_UI_CMN_RNK_L_shodan.png",
  "T_UI_CMN_RNK_L_2dan.png",
  "T_UI_CMN_RNK_L_yushi.png",
  "T_UI_CMN_RNK_L_sakushi.png",
  "T_UI_CMN_RNK_L_toushi.png",
  "T_UI_CMN_RNK_L_garou.png",
  "T_UI_CMN_RNK_L_arawashi.png",
  "T_UI_CMN_RNK_L_mouzou.png",
  "T_UI_CMN_RNK_L_gouken.png",
  "T_UI_CMN_RNK_L_jaken.png",
  "T_UI_CMN_RNK_L_kaiken.png",
  "T_UI_CMN_RNK_L_shura.png",
  "T_UI_CMN_RNK_L_rasetsu.png",
  "T_UI_CMN_RNK_L_raketsu.png",
  "T_UI_CMN_RNK_L_garyu.png",
  "T_UI_CMN_RNK_L_shinryu.png",
  "T_UI_CMN_RNK_L_tenryu.png",
  "T_UI_CMN_RNK_L_kentei.png",
  "T_UI_CMN_RNK_L_entei.png",
  "T_UI_CMN_RNK_L_sentei.png",
  "T_UI_CMN_RNK_L_fujin.png",
  "T_UI_CMN_RNK_L_raijin.png",
  "T_UI_CMN_RNK_L_kijin.png",
  "T_UI_CMN_RNK_L_bushin.png",
  "T_UI_CMN_RNK_L_tekkenou.png",
  "T_UI_CMN_RNK_L_tekkenhaou.png",
  "T_UI_CMN_RNK_L_tekkenshin.png",
  "T_UI_CMN_RNK_L_tekkenshingoku.png",
  "T_UI_CMN_RNK_L_hakaishin.png",
  "T_UI_CMN_RNK_L_hakaishin01.png",
  "T_UI_CMN_RNK_L_hakaishin02.png",
  "T_UI_CMN_RNK_L_hakaishin03.png",
  "T_UI_CMN_RNK_L_hakaishin04.png",
  "T_UI_CMN_RNK_L_hakaishin05.png",
  "T_UI_CMN_RNK_L_hakaishin06.png",
  "T_UI_CMN_RNK_L_hakaishin07.png",
  "T_UI_CMN_RNK_L_hakaishin08.png",
] as const;

/** Season 3: пороги поддерживаемой цепочки Tekken God Supreme → God of Destruction ∞. */
const RANK_PROGRESSION: Readonly<Record<number, RankProgressThreshold>> = {
  28: { minPoints: 237_000, maxPoints: 252_999, nextRankId: 29 },
  29: { minPoints: 253_000, maxPoints: 274_999, nextRankId: 30 },
  30: { minPoints: 275_000, maxPoints: 294_999, nextRankId: 31 },
  31: { minPoints: 295_000, maxPoints: 314_999, nextRankId: 32 },
  32: { minPoints: 315_000, maxPoints: 334_999, nextRankId: 33 },
  33: { minPoints: 335_000, maxPoints: 354_999, nextRankId: 34 },
  34: { minPoints: 355_000, maxPoints: 374_999, nextRankId: 35 },
  35: { minPoints: 375_000, maxPoints: 399_999, nextRankId: 36 },
  36: { minPoints: 400_000, maxPoints: 429_999, nextRankId: 37 },
  37: { minPoints: 430_000, maxPoints: null, nextRankId: null },
};

export const TEKKEN_PROGRESSION_START_RANK_ID = 28;
export const TEKKEN_MAX_RANK_ID = 37;

export const TEKKEN_RANKS: readonly TekkenRank[] = RANK_NAMES.map(
  (name, id) => {
    const threshold = RANK_PROGRESSION[id];

    return {
      id,
      name,
      iconFile: RANK_ICON_FILES[id] ?? "generic.svg",
      minPoints: threshold?.minPoints ?? null,
      maxPoints: threshold?.maxPoints ?? null,
      nextRankId: threshold?.nextRankId ?? null,
    };
  }
);

export const TEKKEN_RANKS_BY_ID: ReadonlyMap<number, TekkenRank> = new Map(
  TEKKEN_RANKS.map(rank => [rank.id, rank])
);

export const TEKKEN_RANKS_BY_NAME: ReadonlyMap<string, TekkenRank> = new Map(
  TEKKEN_RANKS.map(rank => [rank.name, rank])
);

export function findTekkenRankById(
  rankId: number | null | undefined
): TekkenRank | null {
  if (rankId === null || rankId === undefined) {
    return null;
  }

  return TEKKEN_RANKS_BY_ID.get(rankId) ?? null;
}

export function findTekkenRankByName(
  name: string | null | undefined
): TekkenRank | null {
  if (!name) {
    return null;
  }

  return TEKKEN_RANKS_BY_NAME.get(name.trim()) ?? null;
}
