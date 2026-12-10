import { useCallback, useMemo, useState } from "react";

import { SoundRequest } from "@/shared/api";
import { defaultApiConfig } from "@/shared/api/api-config";
import { useToastModal } from "@/shared/utils/ToastModal";

import { usePlayerStore } from "../stores/usePlayerStore";

export interface QueueCommands {
  handleDeleteFromQueue: (queueItemId: string) => Promise<void>;
  handlePlayNow: (queueItemId: string) => Promise<void>;
  handleMoveTo: (queueItemId: string, newPosition: number) => Promise<void>;
  handleMoveUp: (queueItemId: string) => void;
  handleMoveDown: (queueItemId: string) => void;
  deletingId: string | null;
  playingNowId: string | null;
}

/**
 * Команды очереди без привязки к оформлению.
 *
 * Удаление, немедленный запуск и перестановка меняют один и тот же стор, но
 * раньше были зашиты в `useQueueActions` вместе с css-классом подсветки пары
 * строк из десктопной раскладки. Раскладкам нужны команды, а не чужой класс.
 */
export const useQueueCommands = (): QueueCommands => {
  const [deletingId, setDeletingId] = useState<string | null>(null);
  const [playingNowId, setPlayingNowId] = useState<string | null>(null);
  const { showToast } = useToastModal();
  const soundRequestApi = useMemo(() => new SoundRequest(defaultApiConfig), []);

  const handleDeleteFromQueue = useCallback(
    async (queueItemId: string) => {
      if (deletingId) return;

      setDeletingId(queueItemId);

      const previousQueue = [...usePlayerStore.getState().queue];
      usePlayerStore.getState().removeFromQueue(queueItemId);

      try {
        const response =
          await soundRequestApi.soundRequestQueueDelete(queueItemId);

        if (!response.data.success) {
          usePlayerStore.getState().rollbackQueue(previousQueue);
          showToast({
            success: false,
            message: response.data.message || "Не удалось удалить трек",
          });
        }
      } catch (error) {
        usePlayerStore.getState().rollbackQueue(previousQueue);
        console.error("Ошибка при удалении трека:", error);
        showToast({
          success: false,
          message: "Произошла ошибка при удалении трека",
        });
      } finally {
        setDeletingId(null);
      }
    },
    [deletingId, soundRequestApi, showToast]
  );

  const handlePlayNow = useCallback(
    async (queueItemId: string) => {
      if (playingNowId) return;

      setPlayingNowId(queueItemId);

      try {
        const response =
          await soundRequestApi.soundRequestPlayNowCreate(queueItemId);

        showToast({
          success: response.data.success,
          message:
            response.data.message ||
            (response.data.success
              ? "Трек запущен"
              : "Не удалось запустить трек"),
        });
      } catch (error) {
        console.error("Ошибка при немедленном воспроизведении трека:", error);
        showToast({
          success: false,
          message: "Произошла ошибка при запуске трека",
        });
      } finally {
        setPlayingNowId(null);
      }
    },
    [playingNowId, soundRequestApi, showToast]
  );

  const handleMoveTo = useCallback(
    async (queueItemId: string, newPosition: number) => {
      const previousQueue = [...usePlayerStore.getState().queue];
      const index = previousQueue.findIndex(item => item.id === queueItemId);

      if (index === -1) return;

      const item = previousQueue[index];
      const updated = [...previousQueue];
      updated.splice(index, 1);
      const position = Math.max(0, Math.min(newPosition, updated.length));
      updated.splice(position, 0, item);
      usePlayerStore.getState().setQueue(updated);

      try {
        const response = await soundRequestApi.soundRequestQueueReorderCreate({
          queueItemId,
          newPosition: position,
        } as never);

        if (!response.data.success) {
          usePlayerStore.getState().rollbackQueue(previousQueue);
          showToast({
            success: false,
            message: response.data.message || "Не удалось переместить трек",
          });
        }
      } catch (error) {
        console.error("Ошибка при перемещении трека:", error);
        usePlayerStore.getState().rollbackQueue(previousQueue);
        showToast({
          success: false,
          message: "Произошла ошибка при перемещении трека",
        });
      }
    },
    [soundRequestApi, showToast]
  );

  const handleMoveUp = useCallback(
    (queueItemId: string) => {
      const queue = usePlayerStore.getState().queue;
      const index = queue.findIndex(item => item.id === queueItemId);

      if (index <= 0) return;

      void handleMoveTo(queueItemId, index - 1);
    },
    [handleMoveTo]
  );

  const handleMoveDown = useCallback(
    (queueItemId: string) => {
      const queue = usePlayerStore.getState().queue;
      const index = queue.findIndex(item => item.id === queueItemId);

      if (index === -1 || index >= queue.length - 1) return;

      void handleMoveTo(queueItemId, index + 1);
    },
    [handleMoveTo]
  );

  return {
    handleDeleteFromQueue,
    handlePlayNow,
    handleMoveTo,
    handleMoveUp,
    handleMoveDown,
    deletingId,
    playingNowId,
  };
};
