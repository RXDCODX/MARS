import { useCallback, useEffect, useReducer, useRef } from "react";
import { Textfit } from "react-textfit";
import { useShallow } from "zustand/react/shallow";

import type { ChatMessage } from "@/shared/api";
import { normalizeChatMessage } from "@/shared/api/realtime/chatMessage";
import { readHighliteText } from "@/shared/api/realtime/highliteMessage";
import { useOverlayEvent } from "@/shared/api/realtime/useOverlayEvent";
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

const asRecord = (value: unknown): Record<string, unknown> | undefined =>
  value !== null && typeof value === "object" && !Array.isArray(value)
    ? (value as Record<string, unknown>)
    : undefined;

/**
 * Разбирает ветку события в сообщение чата.
 *
 * На проводе лежит `{ id, message: ChatMessageEvent, color }`. Старый формат
 * (`message` — строка текста) остаётся рабочим: при откате сервера плашка
 * покажет текст без ника, а не пропадёт целиком.
 */
function readHighlitePayload(payload: unknown): HighliteMessageProps | null {
  const branch = asRecord(payload);

  if (branch === undefined) {
    return null;
  }

  const branchId = typeof branch.id === "string" ? branch.id : undefined;
  const rawMessage = branch.message;
  const decoded = asRecord(rawMessage) ?? readHighliteText(rawMessage);

  const normalized =
    normalizeChatMessage(rawMessage, branchId) ??
    normalizeChatMessage({ message: decoded }, branchId) ??
    normalizeChatMessage({ message: readHighliteText(rawMessage) }, branchId);

  if (normalized === null) {
    return null;
  }

  // `normalizeChatMessage` берёт ник из `userName`, а событие присылает
  // отдельное `displayName`. Показываем отображаемое имя, если оно есть.
  const decodedRecord = asRecord(rawMessage);

  if (
    decodedRecord !== undefined &&
    typeof decodedRecord.displayName === "string" &&
    decodedRecord.displayName.length > 0
  ) {
    normalized.displayName = decodedRecord.displayName;
  }

  const color =
    typeof branch.color === "string" && branch.color.length > 0
      ? branch.color
      : normalized.hexColor || DEFAULT_COLOR;

  return {
    id: branchId ?? normalized.id,
    message: normalized,
    color,
    face: getRandomFace(),
  };
}

export default function Message() {
  const [{ current }, dispatch] = useReducer(reducer, {
    queue: [],
    current: undefined,
    isShowing: false,
  });
  const badges = useTwitchStore(useShallow(state => state.badges));
  const containerReference = useRef<HTMLDivElement>(null);

  useOverlayEvent("Highlite", payload => {
    const parsed = readHighlitePayload(payload);

    if (parsed !== null) {
      dispatch({ type: StateStatus.add, payload: parsed });
    }
  });

  const handleRemove = useCallback((message: HighliteMessageProps) => {
    dispatch({ type: StateStatus.remove, payload: message });
  }, []);

  useEffect(() => {
    const element = containerReference.current;

    if (current === undefined || element === null) {
      return;
    }

    const timer = setTimeout(() => {
      element.addEventListener("animationend", () => handleRemove(current), {
        once: true,
      });
      element.className = `${styles.container} ${animate.fadeOut} ${animate.animated}`;
    }, MESSAGE_LIFETIME_MS);

    return () => clearTimeout(timer);
  }, [current, handleRemove]);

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
          className={`${styles.container} ${animate.fadeIn} ${animate.animated}`}
          ref={containerReference}
          data-testid="highlite-message-content"
        >
          <div className={styles["buble-image"]}>
            {current.face.type === "image" && (
              <img
                alt={`Face: ${current.face.name}`}
                src={current.face.url}
              />
            )}
            {current.face.type === "video" && (
              <video
                src={current.face.url}
                autoPlay
                loop
                muted
                playsInline
              />
            )}
          </div>

          <div
            className={`${styles.bubble} ${styles.right}`}
            style={{
              background: `linear-gradient(135deg, ${
                isWhiteColor(current.color)
                  ? getNotWhiteColor()
                  : DEFAULT_COLOR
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
                  {current.message.displayName}:
                </Textfit>
                <div>{replaceBadges(badges, current.message)}</div>
              </div>
              <Textfit
                min={1}
                max={1500}
                mode="multi"
                className={`${styles.emotes} ${commonStyles.textStrokeShadow}`}
              >
                {current.message.message}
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
