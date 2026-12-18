import { useCallback, useEffect, useReducer, useState } from "react";
import { Textfit } from "react-textfit";
import { useShallow } from "zustand/react/shallow";

import type { ChatMessage } from "@/shared/api";
import { readHighlitePayload } from "@/shared/api/realtime/highlitePayload";
import { useOverlayEvent } from "@/shared/api/realtime/useOverlayEvent";
import EmoteText from "@/components/EmoteText";
import InjectStyles from "@/components/InjectStyles";
import animate from "@/shared/styles/animate.module.scss";
import useTwitchStore from "@/shared/stores/twitchStore";
import {
  getNotWhiteColor,
  getRandomFace,
  isWhiteColor,
  replaceBadges,
  type FaceAsset,
} from "@/shared/utils";

import commonStyles from "../OBSCommon.module.scss";
import styles from "./Message.module.scss";

/**
 * Время жизни плашки.
 *
 * В DEV дольше намеренно: стори и локальная отладка не должны требовать
 * повторной активации каждые семь секунд.
 */
const MESSAGE_LIFETIME_MS = import.meta.env.DEV ? 12_000 : 7000;

/** Длительность затухания перед удалением плашки. */
const FADE_OUT_MS = 1000;

const DEFAULT_COLOR = "#ffffff";

enum StateStatus {
  add = 0,
  remove = 1,
}

export interface HighliteMessageProps {
  id: string;
  message: ChatMessage;
  color: string;
  face: FaceAsset;
}

interface State {
  queue: HighliteMessageProps[];
  current?: HighliteMessageProps;
  isShowing: boolean;
}

function reducer(
  state: State,
  action: { type: StateStatus; payload: HighliteMessageProps }
): State {
  switch (action.type) {
    case StateStatus.add: {
      // Доставка RabbitMQ/Wolverine — at-least-once, а ключ рендера — id
      // сообщения. Без проверки дубль дал бы две одинаковые плашки и
      // повторяющийся DOM id.
      const isDuplicate =
        state.current?.id === action.payload.id ||
        state.queue.some(message => message.id === action.payload.id);

      if (isDuplicate) {
        return state;
      }

      if (!state.isShowing) {
        return {
          queue: state.queue,
          current: action.payload,
          isShowing: true,
        };
      }

      return { ...state, queue: [...state.queue, action.payload] };
    }

    case StateStatus.remove: {
      const [next, ...rest] = state.queue;

      if (next === undefined) {
        return { queue: [], current: undefined, isShowing: false };
      }

      return { queue: rest, current: next, isShowing: true };
    }

    default: {
      return state;
    }
  }
}

export default function Message() {
  const [{ current }, dispatch] = useReducer(reducer, {
    queue: [],
    current: undefined,
    isShowing: false,
  });
  const [leavingId, setLeavingId] = useState<string | null>(null);
  const badges = useTwitchStore(useShallow(state => state.badges));
  const isLeaving = current !== undefined && leavingId === current.id;

  useOverlayEvent("Highlite", payload => {
    const parsed = readHighlitePayload(payload);

    if (parsed !== null) {
      dispatch({
        type: StateStatus.add,
        payload: { ...parsed, face: getRandomFace() },
      });
    }
  });

  const handleRemove = useCallback((message: HighliteMessageProps) => {
    dispatch({ type: StateStatus.remove, payload: message });
  }, []);

  // Показ: таймер до начала затухания. Класс живёт в состоянии, а не в DOM,
  // иначе любой ре-рендер React перезаписал бы `className` и плашка зависла.
  useEffect(() => {
    setLeavingId(null);

    if (current === undefined) {
      return;
    }

    const timer = setTimeout(
      () => setLeavingId(current.id),
      MESSAGE_LIFETIME_MS
    );

    return () => clearTimeout(timer);
  }, [current]);

  // Затухание: удаляем плашку после анимации. Отдельный таймер — страховка от
  // того, что `animationend` не придёт (вкладка в фоне, reduced motion).
  useEffect(() => {
    if (!isLeaving || current === undefined) {
      return;
    }

    const timer = setTimeout(() => handleRemove(current), FADE_OUT_MS);

    return () => clearTimeout(timer);
  }, [current, handleRemove, isLeaving]);

  return (
    <>
      <InjectStyles
        styles={`
          :root {
            --calculated-height: calc(100vh / 29);
          }
        `}
        id="highlite-message-styles"
      />
      {current !== undefined && (
        <div
          key={current.id}
          id={current.id}
          className={`${styles.container} ${
            isLeaving ? animate.fadeOut : animate.fadeIn
          } ${animate.animated}`}
          data-testid="highlite-message-content"
        >
          <div className={styles["buble-image"]}>
            {current.face.type === "image" && (
              <img alt={`Face: ${current.face.name}`} src={current.face.url} />
            )}
            {current.face.type === "video" && (
              <video src={current.face.url} autoPlay loop muted playsInline />
            )}
          </div>

          <div
            className={`${styles.bubble} ${styles.right}`}
            style={{
              background: `linear-gradient(135deg, ${
                isWhiteColor(current.color) ? getNotWhiteColor() : DEFAULT_COLOR
              }, ${current.color}) border-box`,
            }}
          >
            <div className={styles.talktext}>
              <div className={styles.icons}>
                <Textfit
                  min={1}
                  max={1500}
                  mode="single"
                  forceSingleModeWidth
                  style={{ fontWeight: "bold", color: current.color }}
                  className={`${styles.name} ${commonStyles.textStrokeShadow}`}
                >
                  {current.message.displayName.length > 0
                    ? `${current.message.displayName}:`
                    : ""}
                </Textfit>
                <div>{replaceBadges(badges, current.message)}</div>
              </div>
              <Textfit
                min={1}
                max={1500}
                mode="multi"
                className={`${styles.emotes} ${commonStyles.textStrokeShadow}`}
              >
                <EmoteText
                  text={current.message.message}
                  emoteClassName={`${styles.emote} emote`}
                />
              </Textfit>
            </div>
            <div
              className={styles.expireTimer}
              style={{ animationDuration: `${MESSAGE_LIFETIME_MS}ms` }}
            />
          </div>
        </div>
      )}
    </>
  );
}
