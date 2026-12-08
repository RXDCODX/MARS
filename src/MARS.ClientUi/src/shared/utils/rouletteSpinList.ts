import type { PrizeType } from "react-roulette-pro";

/**
 * Минимальная длина ленты перед победителем, в карточках.
 *
 * `react-roulette-pro` не размножает призы сам: сколько карточек передали,
 * столько он и покажет. На каталоге из трёх призов лента получается шириной в
 * три карточки, победитель стоит почти в начале, и «прокрутка» сдвигает ленту
 * на пару сотен пикселей за 20 секунд — визуально рулетка мертва. Поэтому лента
 * до победителя должна быть явно длиннее любого экрана.
 */
export const ROULETTE_MIN_TRAVEL_ITEMS = 24;

/** Сколько карточек обязано остаться справа от победителя после остановки. */
export const ROULETTE_TAIL_ITEMS = 8;

export interface RouletteSpinList {
  prizes: PrizeType[];
  prizeIndex: number;
}

function modulo(value: number, size: number): number {
  return ((value % size) + size) % size;
}

function clamp(value: number, min: number, max: number): number {
  return Math.min(Math.max(value, min), max);
}

/**
 * Поворачивает каталог так, чтобы `prizes[target]` остался тем же призом.
 * Порядок карточек меняется, набор — нет, и дубликаты не нужны.
 */
function rotate(prizes: PrizeType[], start: number): PrizeType[] {
  return prizes.map((_, index) => prizes[modulo(start + index, prizes.length)]);
}

/**
 * Готовит ленту для рулетки и индекс победителя в ней.
 *
 * Каталог призов в проде и в Storybook разного размера: у жаб, фум и мику это
 * три картинки, у вайфу — десятки. Библиотека ожидает, что вызывающий код сам
 * наполнит ленту (см. README: «Make sure you pass enough prize items for
 * correct spinning»), поэтому здесь:
 *
 * - длинный каталог поворачивается, чтобы победитель стоял не в начале и
 *   справа от него остался запас карточек;
 * - короткий каталог повторяется с уникальными id, пока лента не станет
 *   достаточно длинной;
 * - возвращённый `prizeIndex` всегда указывает на того же приза, что и входной.
 */
export function buildRouletteSpinList(
  prizes: PrizeType[],
  prizeIndex: number
): RouletteSpinList {
  if (prizes.length === 0) {
    return { prizes: [], prizeIndex: -1 };
  }

  const catalogSize = prizes.length;
  const winner = modulo(prizeIndex, catalogSize);
  const longestTarget = catalogSize - 1 - ROULETTE_TAIL_ITEMS;

  if (longestTarget >= ROULETTE_MIN_TRAVEL_ITEMS) {
    const target = clamp(
      Math.floor(catalogSize / 2),
      ROULETTE_MIN_TRAVEL_ITEMS,
      longestTarget
    );

    return {
      prizes: rotate(prizes, winner - target),
      prizeIndex: target,
    };
  }

  const copies = Math.max(
    2,
    Math.ceil(
      (ROULETTE_MIN_TRAVEL_ITEMS + ROULETTE_TAIL_ITEMS + 1) / catalogSize
    )
  );
  const repeated: PrizeType[] = [];

  for (let copy = 0; copy < copies; copy += 1) {
    for (const prize of prizes) {
      repeated.push({ ...prize, id: `${copy}:${String(prize.id)}` });
    }
  }

  // Берём самое позднее вхождение победителя, оставляя после него хвост ленты.
  const lastAllowed = repeated.length - 1 - ROULETTE_TAIL_ITEMS;

  return {
    prizes: repeated,
    prizeIndex: lastAllowed - modulo(lastAllowed - winner, catalogSize),
  };
}
