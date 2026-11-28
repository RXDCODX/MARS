import { PrizeType } from "react-roulette-pro";
import { create } from "zustand";
import { devtools } from "zustand/middleware";

import { PrizeLoadStatus, fetchRoulettePrizeCatalog } from "@/shared/utils/roulettePrizeCatalog";
import { hydrateRoulettePrizeImages } from "@/shared/utils/waifuRouletteImageCache";

interface Actions {
  addPrizes: (prizes: PrizeType[]) => void;
  loadPrizes: () => Promise<void>;
  shuffle: () => void;
  clear: () => void;
}

interface State {
  prizes: PrizeType[];
  status: PrizeLoadStatus;
  error: string | null;
}

const initialState: State = {
  prizes: [],
  status: "idle",
  error: null,
};

/**
 * Store для управления призами рулетки вайфу
 */
export const useWaifuPrizesStore = create<State & Actions>()(
  devtools(
    (set, get) => ({
      ...initialState,

      /**
       * Добавляет новые призы, исключая дубликаты
       */
      addPrizes: (newPrizes: PrizeType[]) => {
        const currentPrizes = get().prizes;

        const prizesToAdd = newPrizes.filter(newPrize =>
          currentPrizes.every(existing => existing.id !== newPrize.id)
        );

        if (prizesToAdd.length === 0) {
          return;
        }

        set({ prizes: [...currentPrizes, ...prizesToAdd] });
      },

      /**
       * Загружает каталог призов и конвертирует изображения в data:base64.
       */
      loadPrizes: async () => {
        if (get().status === "loading") {
          return;
        }

        set({ status: "loading", error: null });

        try {
          const prizes = await fetchRoulettePrizeCatalog(
            "/api/WaifuRoll/prizes/waifus"
          );
          const hydratedPrizes = await hydrateRoulettePrizeImages(prizes);
          set({ prizes: hydratedPrizes, status: "ready", error: null });
        } catch (error) {
          set({
            prizes: [],
            status: "error",
            error: error instanceof Error ? error.message : "Prize catalog could not be loaded.",
          });
        }
      },

      /**
       * Перемешивает призы в случайном порядке
       */
      shuffle: () => {
        const currentPrizes = get().prizes;
        const shuffled = [...currentPrizes].sort(() => Math.random() - 0.5);
        set({ prizes: shuffled });
      },

      /**
       * Очищает все призы
       */
      clear: () => {
        set({ ...initialState });
      },
    }),
    { name: "WaifuPrizesStore" }
  )
);

export default useWaifuPrizesStore;