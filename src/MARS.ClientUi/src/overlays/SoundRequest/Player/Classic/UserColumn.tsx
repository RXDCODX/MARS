import {
  type JSX,
  memo,
  type RefObject,
  type UIEventHandler,
  useMemo,
} from "react";
import { useShallow } from "zustand/react/shallow";

import {
  usePlayerTransport,
  useQueueActions,
  useWaitEstimator,
} from "../hooks";
import {
  StreamerConsoleViewMode,
  usePlayerStore,
} from "../stores/usePlayerStore";
import styles from "./SoundRequestPlayerClassic.module.scss";
import { UserItem } from "./UserItem";

interface UserColumnProperties {
  scrollListRef?: RefObject<HTMLDivElement>;
  onScroll?: UIEventHandler<HTMLDivElement>;
}

function UserColumnComponent({
  scrollListRef,
  onScroll,
}: UserColumnProperties) {
  // Получаем данные напрямую из стора - ТОЛЬКО нужные поля
  const {
    currentTrack,
    currentQueueItem,
    currentQueueItemId,
    queue,
    history,
    viewMode,
  } = usePlayerStore(
    useShallow(state => ({
      currentTrack: state.playerState?.currentQueueItem?.track || null,
      currentQueueItem: state.playerState?.currentQueueItem,
      currentQueueItemId: state.playerState?.currentQueueItem?.id,
      queue: state.queue,
      history: state.history,
      viewMode: state.viewMode,
    }))
  );

  const transport = usePlayerTransport();
  const waitFor = useWaitEstimator(
    transport.durationSeconds,
    transport.elapsedSeconds
  );

  // Получаем обработчики из хука
  const { handleItemHover } = useQueueActions(styles.pairHovered);

  // Используем переименованные переменные
  const current = currentTrack;

  // Очередь без текущего трека
  const queueWithoutCurrent = useMemo(
    () => queue.filter(x => x.id !== currentQueueItemId),
    [queue, currentQueueItemId]
  );
  const renderUsersList = useMemo(() => {
    const userItems: JSX.Element[] = [];

    switch (viewMode) {
      case StreamerConsoleViewMode.Default: {
        // Обычный режим: текущий пользователь -> пользователи очереди (до 8)
        if (current) {
          userItems.push(
            <UserItem
              key={`current-user-${
                currentQueueItem?.requestedByTwitchId + "_" + current.id
              }`}
              requestedByTwitchId={currentQueueItem?.requestedByTwitchId}
              requestedByDisplayName={currentQueueItem?.requestedByDisplayName}
              lastTimePlays={
                currentQueueItem?.requestedAt ?? current.lastTimePlays
              }
              trackId={current.id}
              isCurrent
              waitLabel={waitFor(currentQueueItem)}
              onMouseEnter={() => handleItemHover(current.id, true)}
              onMouseLeave={() => handleItemHover(current.id, false)}
            />
          );
        }
        queueWithoutCurrent.forEach(q => {
          if (q.track) {
            userItems.push(
              <UserItem
                key={`queue-user-${q.id}`}
                requestedByTwitchId={q.requestedByTwitchId}
                requestedByDisplayName={q.requestedByDisplayName}
                lastTimePlays={q.requestedAt}
                waitLabel={waitFor(q)}
                trackId={q.track.id}
                onMouseEnter={() => handleItemHover(q.track?.id, true)}
                onMouseLeave={() => handleItemHover(q.track?.id, false)}
              />
            );
          }
        });
        break;
      }

      case StreamerConsoleViewMode.WithHistory: {
        // История -> текущий трек -> вся очередь
        history.toReversed().forEach((item, index) => {
          if (item.track) {
            userItems.push(
              <UserItem
                key={`history-user-${item.id}-${index}`}
                requestedByTwitchId={item.requestedByTwitchId}
                requestedByDisplayName={item.requestedByDisplayName}
                lastTimePlays={item.requestedAt}
                trackId={item.track.id}
                onMouseEnter={() => handleItemHover(item.track?.id, true)}
                onMouseLeave={() => handleItemHover(item.track?.id, false)}
              />
            );
          }
        });
        if (current) {
          userItems.push(
            <UserItem
              key={`current-user-${
                currentQueueItem?.requestedByTwitchId + "_" + current.id
              }`}
              requestedByTwitchId={currentQueueItem?.requestedByTwitchId}
              requestedByDisplayName={currentQueueItem?.requestedByDisplayName}
              lastTimePlays={
                currentQueueItem?.requestedAt ?? current.lastTimePlays
              }
              trackId={current.id}
              isCurrent
              waitLabel={waitFor(currentQueueItem)}
              onMouseEnter={() => handleItemHover(current.id, true)}
              onMouseLeave={() => handleItemHover(current.id, false)}
            />
          );
        }
        queueWithoutCurrent.forEach(q => {
          if (q.track) {
            userItems.push(
              <UserItem
                key={`queue-user-${q.id}`}
                requestedByTwitchId={q.requestedByTwitchId}
                requestedByDisplayName={q.requestedByDisplayName}
                lastTimePlays={q.requestedAt}
                waitLabel={waitFor(q)}
                trackId={q.track.id}
                onMouseEnter={() => handleItemHover(q.track?.id, true)}
                onMouseLeave={() => handleItemHover(q.track?.id, false)}
              />
            );
          }
        });
        break;
      }

      case StreamerConsoleViewMode.Reversed: {
        // Обратный режим: история -> текущий пользователь; column-reverse
        // переворачивает визуальный порядок так же, как в колонке треков.
        history.toReversed().forEach((item, index) => {
          if (item.track) {
            userItems.push(
              <UserItem
                key={`history-user-${item.id}-${index}`}
                requestedByTwitchId={item.requestedByTwitchId}
                requestedByDisplayName={item.requestedByDisplayName}
                lastTimePlays={item.requestedAt}
                trackId={item.track.id}
                onMouseEnter={() => handleItemHover(item.track?.id, true)}
                onMouseLeave={() => handleItemHover(item.track?.id, false)}
              />
            );
          }
        });
        if (current) {
          userItems.push(
            <UserItem
              key={`current-user-${
                currentQueueItem?.requestedByTwitchId + "_" + current.id
              }`}
              requestedByTwitchId={currentQueueItem?.requestedByTwitchId}
              requestedByDisplayName={currentQueueItem?.requestedByDisplayName}
              lastTimePlays={
                currentQueueItem?.requestedAt ?? current.lastTimePlays
              }
              trackId={current.id}
              isCurrent
              waitLabel={waitFor(currentQueueItem)}
              onMouseEnter={() => handleItemHover(current.id, true)}
              onMouseLeave={() => handleItemHover(current.id, false)}
            />
          );
        }
        break;
      }
    }

    return userItems;
  }, [
    viewMode,
    current,
    currentQueueItem,
    queueWithoutCurrent,
    history,
    handleItemHover,
    waitFor,
  ]);

  return (
    <div
      className={`${styles.rightCol} ${viewMode === StreamerConsoleViewMode.Reversed ? styles.reversedMode : ""}`}
    >
      <div
        ref={scrollListRef}
        className={styles.scrollList}
        onScroll={onScroll}
      >
        {renderUsersList}
      </div>
    </div>
  );
}

// Экспортируем мемоизированную версию для оптимизации
export const UserColumn = memo(UserColumnComponent);
