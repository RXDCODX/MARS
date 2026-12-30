import { useCallback, useMemo } from "react";

import type { YouTubeSearchResultDto as YouTubeSearchResult } from "@/shared/api";
import { SoundRequest } from "@/shared/api";
import { defaultApiConfig } from "@/shared/api/api-config";
import { useToastModal } from "@/shared/utils/ToastModal";

const SEARCH_LIMIT = 10;
const SEARCH_FAILED_MESSAGE =
  "Не удалось выполнить поиск. Проверьте подключение и попробуйте снова.";
const ADD_FAILED_MESSAGE = "Произошла ошибка при добавлении трека";

export interface AddTrackSearchOutcome {
  results: YouTubeSearchResult[];
  error?: string;
  aborted?: boolean;
}

export interface AddTrackSearchOptions {
  signal?: AbortSignal;
}

function isAbortError(error: unknown): boolean {
  if (typeof error !== "object" || error === null) {
    return false;
  }

  const candidate = error as { name?: unknown; code?: unknown };

  return (
    candidate.name === "AbortError" ||
    candidate.name === "CanceledError" ||
    candidate.code === "ERR_CANCELED"
  );
}

/**
 * Хук для работы с добавлением трека.
 *
 * Поиск отдаёт результат, а не бросает исключение: модальное окно показывает
 * ошибку рядом со списком и позволяет повторить запрос. Добавление оставляет
 * прежний контракт — `true` только при успехе, а сообщение пользователю
 * приходит через общий ToastModal.
 */
export function useAddTrackModal() {
  const { showToast } = useToastModal();
  const soundRequestApi = useMemo(() => new SoundRequest(defaultApiConfig), []);

  const search = useCallback(
    async (
      query: string,
      options: AddTrackSearchOptions = {}
    ): Promise<AddTrackSearchOutcome> => {
      const trimmed = query.trim();

      if (!trimmed) {
        return { results: [] };
      }

      const signal = options.signal;

      if (signal?.aborted) {
        return { results: [], aborted: true };
      }

      try {
        const response = await soundRequestApi.soundRequestSearchList(
          {
            query: trimmed,
            limit: SEARCH_LIMIT,
          },
          { signal }
        );

        if (signal?.aborted) {
          return { results: [], aborted: true };
        }

        const payload = response.data;

        if (payload?.success === false) {
          return {
            results: [],
            error:
              payload.errorMessage ?? payload.message ?? SEARCH_FAILED_MESSAGE,
          };
        }

        const results = payload?.data ?? payload?.result ?? [];

        return {
          results: Array.isArray(results) ? results : [],
        };
      } catch (error) {
        if (signal?.aborted || isAbortError(error)) {
          return { results: [], aborted: true };
        }

        console.error("Ошибка при поиске треков:", error);
        return { results: [], error: SEARCH_FAILED_MESSAGE };
      }
    },
    [soundRequestApi]
  );

  const addTrack = useCallback(
    async (queryOrVideoId: string) => {
      const value = queryOrVideoId.trim();

      if (!value) {
        return false;
      }

      try {
        const response = await soundRequestApi.soundRequestAddTrackCreate({
          query: value,
        });

        showToast(response.data);

        // Очередь обновится автоматически через SignalR
        return response.data?.success !== false;
      } catch (error) {
        console.error("Ошибка при добавлении трека:", error);
        showToast({
          success: false,
          message: ADD_FAILED_MESSAGE,
        });
        return false;
      }
    },
    [soundRequestApi, showToast]
  );

  return {
    search,
    addTrack,
  };
}
