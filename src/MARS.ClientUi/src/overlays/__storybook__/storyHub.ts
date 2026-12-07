import { FakeHubAdapter } from "@/shared/api/realtime/FakeHubAdapter";
import type { OverlayEventName } from "@/shared/api/realtime/overlayEvents";
import useFrogPrizesStore from "@/shared/stores/frogPrizesStore";
import useFumoPrizesStore from "@/shared/stores/fumoPrizesStore";
import useMikuPrizesStore from "@/shared/stores/mikuPrizesStore";
import useOverlayHubStore from "@/shared/stores/overlayHubStore";
import useWaifuPrizesStore from "@/shared/stores/waifuPrizesStore";

/**
 * Фальшивый оверлейный хаб для сторибука.
 *
 * Стори компонента не открывает настоящий SignalR: соединение с бэкендом в
 * сторибуке недоступно, а ждать его — значит показывать пустой экран. Вместо
 * этого стор оверлея стартует с `FakeHubAdapter`, который уже используется в
 * тестах, и события выдаются кнопкой «Активировать».
 */
export interface StoryHub {
  adapter: FakeHubAdapter;
  emit: (event: OverlayEventName, arguments_: unknown[]) => void;
}

/**
 * Поднимает стор оверлея на фальшивом адаптере и возвращает функцию выдачи
 * события.
 */
export function createStoryHub(): StoryHub {
  const adapter = new FakeHubAdapter();

  // Старт синхронно регистрирует обработчики очередей на шине; промис
  // завершается сразу, потому что фальшивому адаптеру нечего ждать.
  void useOverlayHubStore.getState().start(adapter);

  return {
    adapter,
    emit: (event, arguments_) => {
      (adapter.emit as unknown as (name: string, ...rest: unknown[]) => void)(
        event,
        ...arguments_
      );
    },
  };
}

/**
 * Возвращает сторы и шину в исходное состояние между стори.
 *
 * Без сброса состояние предыдущей стори (очередь алертов, загруженные призы)
 * протекает в следующую: Storybook перемонтирует компонент, но zustand-сторы
 * живут на уровне модуля.
 */
export function resetStoryState(): void {
  const overlayHub = useOverlayHubStore.getState();

  overlayHub.reset();

  useFrogPrizesStore.getState().clear();
  useFumoPrizesStore.getState().clear();
  useMikuPrizesStore.getState().clear();
  useWaifuPrizesStore.getState().clear();
}

/** Обработчики шины — экспорт для стори, которым нужен свой адаптер. */

export { buildOverlayBusHandlers as storyHubHandlers } from "@/shared/api/realtime/overlayEventBus";
