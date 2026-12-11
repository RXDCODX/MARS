import { useCallback } from "react";

import { useQueueCommands } from "./useQueueCommands";

/**
 * Команды очереди плюс подсветка пары строк в десктопной раскладке.
 *
 * Подсветка нужна только колонкам `TrackColumn`/`UserColumn`: они ищут пару по
 * `data-track-id`. Класс подсветки приходит параметром из `Classic`, поэтому
 * общий хук не тянет чужой `.module.scss`: мобильный `QueueList` использует
 * только команды и не должен грузить стили другой раскладки.
 */
export const useQueueActions = (pairHoverClassName?: string) => {
  const commands = useQueueCommands();

  const handleItemHover = useCallback(
    (trackId: string | undefined, isEnter: boolean) => {
      if (!trackId || !pairHoverClassName) return;

      const items = document.querySelectorAll(
        `[data-track-id="${CSS.escape(trackId)}"]`
      );
      items.forEach(item => {
        item.classList.toggle(pairHoverClassName, isEnter);
      });
    },
    [pairHoverClassName]
  );

  return {
    ...commands,
    handleItemHover,
    handleReorder: commands.handleMoveTo,
  };
};
