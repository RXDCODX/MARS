import { useEffect, useReducer, useRef, useState } from "react";

import { readNumberField } from "@/shared/api/realtime/overlayPayload";
import { useOverlayEvent } from "@/shared/api/realtime/useOverlayEvent";
import Announce from "@/shared/utils/Announce/Announce";

import styles from "./ADHDLayout.module.scss";
import { ADHDPage } from "./ADHDPage";
import { ExplosionVideo } from "./components/ExplosionVideo";
import { useAdhdConfig } from "./store/adhdLayoutStore";

interface ADHDState {
  isVisible: boolean;
  duration: number;
  elapsedTime: number;
  isPermanent: boolean;
  explosionTrigger: number;
}

type ADHDAction =
  | { type: "SHOW"; payload: { duration: number } }
  | { type: "SHOW_PERMANENT" }
  | { type: "HIDE" }
  | { type: "TICK" }
  | { type: "EXPLODE" };

const adhdReducer = (state: ADHDState, action: ADHDAction): ADHDState => {
  switch (action.type) {
    case "SHOW": {
      return {
        isVisible: true,
        duration: action.payload.duration,
        elapsedTime: 0,
        isPermanent: false,
        explosionTrigger: state.explosionTrigger,
      };
    }
    case "SHOW_PERMANENT": {
      // Повторный вызов без параметра — выключение перманентного режима
      if (state.isVisible && state.isPermanent) {
        return {
          ...initialState,
          explosionTrigger: state.explosionTrigger,
        };
      }

      return {
        isVisible: true,
        duration: 0,
        elapsedTime: 0,
        isPermanent: true,
        explosionTrigger: state.explosionTrigger,
      };
    }
    case "HIDE": {
      // Взрыв переживает скрытие раскладки и новый сеанс ADHD
      return {
        ...initialState,
        explosionTrigger: state.explosionTrigger,
      };
    }
    case "TICK": {
      const nextElapsed = state.elapsedTime + 1;

      return {
        ...state,
        elapsedTime: state.isPermanent
          ? nextElapsed
          : Math.min(nextElapsed, state.duration),
      };
    }
    case "EXPLODE": {
      return {
        ...state,
        explosionTrigger: state.explosionTrigger + 1,
      };
    }
    default: {
      return state;
    }
  }
};

const initialState: ADHDState = {
  isVisible: false,
  duration: 0,
  elapsedTime: 0,
  isPermanent: false,
  explosionTrigger: 0,
};

// Функция форматирования времени в формат MM:SS
const formatTime = (seconds: number): string => {
  const safeSeconds = Math.max(0, seconds);
  const minutes = Math.floor(safeSeconds / 60);
  const remainingSeconds = safeSeconds % 60;
  return `${minutes.toString().padStart(2, "0")}:${remainingSeconds
    .toString()
    .padStart(2, "0")}`;
};

export function ADHDController() {
  const [announced, setAnnounced] = useState<boolean>(false);
  const [state, dispatch] = useReducer(adhdReducer, initialState);
  const intervalReference = useRef<NodeJS.Timeout | undefined>(undefined);
  const config = useAdhdConfig();

  const handleMessage = (payload: unknown) => {
    // Сервер присылает содержимое ветки oneof: { seconds }.
    // Раньше хук отдавал «голое» значение, и компонент подписывался на adhd,
    // тогда как сервер слал Adhd — расхождение держалось только на
    // регистронезависимом резолвере SignalR. Теперь форма проверяется типами и
    // разбирается явно.
    const seconds = readNumberField(payload, "seconds");

    if (seconds !== undefined && seconds > 0) {
      const duration = import.meta.env.DEV ? 10 : seconds;
      dispatch({ type: "SHOW", payload: { duration } });
    } else {
      // Без параметра — перманентный toggle оверлея
      dispatch({ type: "SHOW_PERMANENT" });
    }
  };

  // Подписка на события хаба оверлея
  useOverlayEvent("Adhd", handleMessage);

  // Тикаем каждую секунду, пока оверлей видим
  useEffect(() => {
    if (!state.isVisible) {
      return;
    }

    intervalReference.current = setInterval(() => {
      dispatch({ type: "TICK" });
    }, 1000);

    return () => {
      if (!intervalReference.current) {
        return;
      }

      clearInterval(intervalReference.current);
      intervalReference.current = undefined;
    };
  }, [state.isVisible]);

  // Обработка окончания времени в timed режиме — взрыв и скрытие
  useEffect(() => {
    if (
      !(
        state.isVisible &&
        !state.isPermanent &&
        state.elapsedTime >= state.duration
      )
    ) {
      return;
    }

    // Когда время истекло, показываем взрыв локально: серверного метода
    // `ExplosionGo` у хаба нет, вызов уходил в пустоту. Само событие
    // `Explosion` (сервер → клиент) приходит отдельно, если продюсер
    // появится (см. план, п. 3.4).
    dispatch({ type: "EXPLODE" });

    // Не скрываем сразу, ждем 2 секунды
    const hideTimer = setTimeout(() => {
      dispatch({ type: "HIDE" });
    }, 2000);

    return () => {
      clearTimeout(hideTimer);
    };
  }, [state.isVisible, state.isPermanent, state.elapsedTime, state.duration]);

  return (
    <>
      {!announced && (
        <Announce title={"ADHD"} callback={() => setAnnounced(true)} />
      )}
      <ExplosionVideo trigger={state.explosionTrigger} />
      {state.isVisible && (
        <div className={styles.adhdControllerContainer} data-testid="obs-adhd">
          <ADHDPage />
          {config.showTimer && (
            <div className={styles.timerOverlay} data-testid="adhd-timer">
              <div className={styles.timerContent}>
                <span
                  className={`${styles.timerValue} ${
                    state.isPermanent
                      ? styles.timerStopwatch
                      : styles.timerCountdown
                  }`}
                  data-testid="text-adhd-timer-value"
                >
                  {formatTime(
                    state.isPermanent
                      ? state.elapsedTime
                      : state.duration - state.elapsedTime
                  )}
                </span>
              </div>
            </div>
          )}
        </div>
      )}
    </>
  );
}
