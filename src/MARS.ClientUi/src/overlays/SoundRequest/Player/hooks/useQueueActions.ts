import { useCallback } from "react";

import styles from "../Classic/SoundRequestPlayerClassic.module.scss";

import { useQueueCommands } from "./useQueueCommands";

/**
 * Команды очереди плюс подсветка пары строк в десктопной раскладке.
 *
 * Подсветка нужна только колонкам `TrackColumn`/`UserColumn`: они ищут пару по
 * `data-track-id`. Команды лежат в `useQueueCommands`, потому что раскладкам
 * они нужны без этого css-класса.
 */
export const useQueueActions = () => {
  const commands = useQueueCommands();

  const handleItemHover = useCallback(
    (trackId: string | undefined, isEnter: boolean) => {
      if (!trackId) return;

      const items = document.querySelectorAll(
        `[data-track-id="${CSS.escape(trackId)}"]`
      );
      items.forEach(item => {
        item.classList.toggle(styles.pairHovered, isEnter);
      });
    },
    []
  );

  return {
    ...commands,
    handleItemHover,
    handleReorder: commands.handleMoveTo,
  };
};
