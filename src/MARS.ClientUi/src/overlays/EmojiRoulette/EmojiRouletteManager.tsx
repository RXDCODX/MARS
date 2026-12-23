import { useCallback, useEffect, useReducer, useState } from "react";

import { type TwitchUser } from "@/shared/api";
import {
  readBranch,
  readNumberField,
  readObjectField,
  readStringField,
} from "@/shared/api/realtime/overlayPayload";
import { useOverlayEvent } from "@/shared/api/realtime/useOverlayEvent";
import Announce from "@/shared/utils/Announce/Announce";

import EmojiRoulette, {
  type EmojiRouletteOutcome,
  type EmojiRouletteResult,
  type EmojiRouletteSlot,
} from "./EmojiRoulette";

type Action =
  | { type: "ENQUEUE"; payload: EmojiRouletteRequest }
  | { type: "DEQUEUE" }
  | { type: "START_PLAY" };

interface EmojiRouletteRequest extends EmojiRouletteResult {
  id: string;
}

interface State {
  queue: EmojiRouletteRequest[];
  playing: boolean;
  current: EmojiRouletteRequest | null;
}

const initialState: State = {
  queue: [],
  playing: false,
  current: null,
};

const OUTCOMES: readonly EmojiRouletteOutcome[] = [
  "Miss",
  "SameEmoji",
  "Jackpot",
];

function readOutcome(payload: unknown): EmojiRouletteOutcome | undefined {
  const value = readStringField(payload, "outcome");

  return OUTCOMES.find(outcome => outcome === value);
}

function readSlots(payload: unknown): EmojiRouletteSlot[] | undefined {
  const slots = readBranch(payload)?.slots;

  if (!Array.isArray(slots) || slots.length !== 3) {
    return undefined;
  }

  const parsed: EmojiRouletteSlot[] = [];

  for (const slot of slots) {
    if (slot === null || typeof slot !== "object" || Array.isArray(slot)) {
      return undefined;
    }

    const { provider, scope, emoteId, name } = slot as Record<string, unknown>;

    if (
      [provider, scope, emoteId, name].some(
        value => typeof value !== "string" || value.length === 0
      )
    ) {
      return undefined;
    }

    parsed.push({
      provider: provider as string,
      scope: scope as string,
      emoteId: emoteId as string,
      name: name as string,
    });
  }

  return parsed;
}

/** Разбирает событие хаба; неизвестная форма даёт `null` и не играет. */
function parseEvent(payload: unknown): EmojiRouletteResult | null {
  const slots = readSlots(payload);
  const outcome = readOutcome(payload);
  const refundedPoints = readNumberField(payload, "refundedPoints");
  const refundedRedemptions = readNumberField(payload, "refundedRedemptions");

  if (
    slots === undefined ||
    outcome === undefined ||
    refundedPoints === undefined ||
    refundedRedemptions === undefined
  ) {
    return null;
  }

  const user = readObjectField(payload, "user") as unknown as
    | TwitchUser
    | undefined;

  return {
    user: user ?? null,
    slots,
    outcome,
    refundedPoints,
    refundedRedemptions,
  };
}

function reducer(state: State, action: Action): State {
  switch (action.type) {
    case "ENQUEUE": {
      return { ...state, queue: [...state.queue, action.payload] };
    }
    case "DEQUEUE": {
      const [, ...rest] = state.queue;

      return {
        ...state,
        queue: rest,
        current: rest.length > 0 ? rest[0] : null,
        playing: rest.length > 0,
      };
    }
    case "START_PLAY": {
      if (state.playing) {
        return state;
      }

      const next = state.current ?? state.queue[0] ?? null;

      return {
        ...state,
        playing: next !== null,
        current: next,
      };
    }
    default: {
      return state;
    }
  }
}

export default function EmojiRouletteManager() {
  const [state, dispatch] = useReducer(reducer, initialState);
  const [isAnnounced, setIsAnnounced] = useState(false);
  // Стабильная ссылка: иначе приход нового события перезапускал бы таймер текущего.
  const handleComplete = useCallback(() => dispatch({ type: "DEQUEUE" }), []);

  // Стабильный обработчик: подписка на шину не пересоздаётся на каждый рендер.
  const handleEvent = useCallback(
    (payload: unknown) => {
      const result = parseEvent(payload);

      if (result === null) {
        return;
      }

      dispatch({
        type: "ENQUEUE",
        payload: {
          ...result,
          id: `${result.outcome}-${Date.now()}-${Math.random()}`,
        },
      });
    },
    [dispatch]
  );

  useOverlayEvent("EmojiRoulette", handleEvent);

  useEffect(() => {
    if (!state.playing && state.queue.length > 0) {
      dispatch({ type: "START_PLAY" });
    }
  }, [state.queue, state.playing]);

  return (
    <>
      {!isAnnounced && (
        <Announce title="EmojiRoulette" callback={() => setIsAnnounced(true)} />
      )}
      <div
        style={{ width: "100%", height: "100%" }}
        data-testid="obs-emoji-roulette"
      >
        {state.playing && state.current && (
          <EmojiRoulette
            key={state.current.id}
            result={state.current}
            onComplete={handleComplete}
          />
        )}
      </div>
    </>
  );
}
