import { PrizeType } from "react-roulette-pro";
import { create } from "zustand";
import { devtools } from "zustand/middleware";

import {
  fetchRoulettePrizeCatalog,
  hydrateRoulettePrizeImages,
  type PrizeLoadStatus,
} from "@/shared/utils/rouletteImageCache";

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

export const useFrogPrizesStore = create<State & Actions>()(
  devtools(
    (set, get) => ({
      ...initialState,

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

      loadPrizes: async () => {
        if (get().status === "loading") {
          return;
        }
        set({ status: "loading", error: null });
        try {
          const prizes = await fetchRoulettePrizeCatalog("/api/WaifuRoll/prizes/frogs");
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

      shuffle: () => {
        const currentPrizes = get().prizes;
        const shuffled = [...currentPrizes].sort(() => Math.random() - 0.5);
        set({ prizes: shuffled });
      },

      clear: () => {
        set({ ...initialState });
      },
    }),
    { name: "FrogPrizesStore" }
  )
);

export default useFrogPrizesStore;