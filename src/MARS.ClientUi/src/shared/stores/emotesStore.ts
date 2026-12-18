import { create } from "zustand";
import { devtools } from "zustand/middleware";

import { getApiBaseUrl } from "@/shared/api/api-config";
import {
  type EmoteCatalogItem,
  resolveEmoteMap,
  type ResolvedEmote,
} from "@/shared/emotes/emoteText";

export type EmoteLoadStatus = "idle" | "loading" | "ready" | "error";

interface Actions {
  ensureLoaded: () => Promise<void>;
  reset: () => void;
}

interface State {
  status: EmoteLoadStatus;
  error: string | null;
  emotes: Map<string, ResolvedEmote>;
}

interface EmoteCatalogResponse {
  success?: boolean;
  errorMessage?: string;
  data?: EmoteCatalogItem[];
  result?: EmoteCatalogItem[];
}

let loadPromise: Promise<void> | null = null;

const initialState: State = {
  status: "idle",
  error: null,
  emotes: new Map(),
};

export const useEmotesStore = create<State & Actions>()(
  devtools(
    (set, get) => ({
      ...initialState,

      ensureLoaded: () => {
        if (get().status === "ready") {
          return Promise.resolve();
        }

        if (loadPromise) {
          return loadPromise;
        }

        set({ status: "loading", error: null });

        loadPromise = (async () => {
          try {
            const response = await fetch(
              `${getApiBaseUrl()}/api/Twitch/emotes`,
              {
                headers: { Accept: "application/json" },
              }
            );
            if (!response.ok) {
              throw new Error(
                `Не удалось загрузить эмодзи (${response.status})`
              );
            }

            const payload = (await response.json()) as EmoteCatalogResponse;
            if (payload?.success === false) {
              throw new Error(
                payload.errorMessage ?? "Не удалось загрузить эмодзи"
              );
            }

            const items = Array.isArray(payload?.data)
              ? payload.data
              : Array.isArray(payload?.result)
                ? payload.result
                : [];
            set({
              emotes: resolveEmoteMap(items, getApiBaseUrl()),
              status: "ready",
              error: null,
            });
          } catch (error) {
            set({
              status: "error",
              error:
                error instanceof Error
                  ? error.message
                  : "Не удалось загрузить эмодзи",
            });
          } finally {
            loadPromise = null;
          }
        })();

        return loadPromise;
      },

      reset: () => {
        loadPromise = null;
        set({ ...initialState, emotes: new Map() });
      },
    }),
    { name: "EmotesStore" }
  )
);

export default useEmotesStore;
