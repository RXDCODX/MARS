import "react-roulette-pro/dist/index.css";

import {
  CSSProperties,
  useCallback,
  useEffect,
  useMemo,
  useRef,
  useState,
} from "react";

import { PrizeType, TwitchUser } from "@/shared/api";
import animate from "@/shared/styles/animate.module.scss";
import { RoulettePro } from "@/shared/utils/reactRoulettePro";
import { buildRouletteSpinList } from "@/shared/utils/rouletteSpinList";

import styles2 from "../OBSCommon.module.scss";
import {
  ROULETTE_SIZE_PRESETS,
  RouletteSizePreset,
  RouletteSizeWithFill,
} from "./components/rouletteSizes";
import WaifuRoulettePrizeItem from "./components/WaifuRoulettePrizeItem";
import styles from "./WaifuAlerts.module.scss";

const LABEL_HEIGHT = 200;
const FILL_HEIGHT_RATIO = 0.85;

function getFillPreset(): RouletteSizePreset {
  const availableHeight = window.innerHeight - LABEL_HEIGHT;
  const referencePreset = ROULETTE_SIZE_PRESETS["xxxxl"];
  const ratio = referencePreset.width / referencePreset.height;
  const height = Math.max(
    Math.round(availableHeight * FILL_HEIGHT_RATIO),
    referencePreset.height
  );
  const width = Math.round(height * ratio);
  return { width, height };
}

interface Properties {
  rouletteIndex: number;
  prizes: PrizeType[];
  callback: () => void;
  shuffle: () => void;
  twitchUser: TwitchUser;
  color?: string;
  size?: RouletteSizeWithFill;
}

export default function WaifuRoulette({
  rouletteIndex,
  prizes,
  callback,
  twitchUser,
  color,
  shuffle,
  size = "l",
}: Properties) {
  const [rouletteStart, setRouletteStart] = useState(false);
  const rouletteDiv = useRef<HTMLDivElement>(null);
  const heightDiv = useRef<HTMLDivElement>(null);
  const [visible, setVisible] = useState(false);
  const [isExiting, setIsExiting] = useState(false);
  const startedRef = useRef(false);
  const completedRef = useRef(false);
  const startTimerRef = useRef<ReturnType<typeof setTimeout> | null>(null);
  const exitTimerRef = useRef<ReturnType<typeof setTimeout> | null>(null);
  const [trueColor] = useState<string>(
    color || twitchUser.chatColor || "white"
  );
  const [baseStyle] = useState<CSSProperties>({
    width: "100%",
    height: "100%",
    display: "flex",
    flexDirection: "column",
    alignItems: "center",
    justifyItems: "center",
    alignSelf: "center",
    animationDuration: "2.2s",
  });

  const preset = useMemo(
    () => (size === "fill" ? getFillPreset() : ROULETTE_SIZE_PRESETS[size]),
    [size]
  );

  // Библиотека показывает ровно те карточки, что ей передали, и не наполняет
  // ленту сама. Без размножения короткий каталог (3 приза в Storybook) даёт
  // «мёртвую» рулетку: три карточки, победитель почти в начале.
  const spinList = useMemo(
    () => buildRouletteSpinList(prizes, rouletteIndex),
    [prizes, rouletteIndex]
  );

  const designPlugin = useCallback(
    () => ({
      topChildren: null,
      bottomChildren: null,
      prizeItemWidth: preset.width,
      prizeItemHeight: preset.height,
      classes: {},
    }),
    [preset.width, preset.height]
  );

  useEffect(() => {
    startTimerRef.current = setTimeout(() => {
      if (!startedRef.current) {
        startedRef.current = true;
        setRouletteStart(true);
        setVisible(true);
      }
    }, 2200);

    return () => {
      if (startTimerRef.current) {
        clearTimeout(startTimerRef.current);
      }
    };
  }, []);

  useEffect(() => {
    if (!isExiting) {
      return;
    }

    exitTimerRef.current = setTimeout(() => {
      if (!completedRef.current) {
        completedRef.current = true;
        callback();
      }
    }, 1500);

    return () => {
      if (exitTimerRef.current) {
        clearTimeout(exitTimerRef.current);
      }
    };
  }, [isExiting, callback]);

  useEffect(() => {
    shuffle();
  }, [shuffle]);

  if (spinList.prizes.length === 0) {
    return null;
  }

  return (
    <div
      ref={rouletteDiv}
      className={
        " " +
        animate.animated +
        " " +
        (isExiting ? animate.fadeOut : animate.fadeIn)
      }
      onAnimationEnd={event => {
        if (event.target !== event.currentTarget) {
          return;
        }

        if (!startedRef.current) {
          startedRef.current = true;
          if (startTimerRef.current) {
            clearTimeout(startTimerRef.current);
            startTimerRef.current = null;
          }
          setRouletteStart(true);
          setVisible(true);
          return;
        }

        if (isExiting && !completedRef.current) {
          completedRef.current = true;
          if (exitTimerRef.current) {
            clearTimeout(exitTimerRef.current);
            exitTimerRef.current = null;
          }
          callback();
        }
      }}
      style={{ ...baseStyle, animationDuration: isExiting ? "1.5s" : "2.2s" }}
      data-testid="waifu-roulette"
    >
      <div
        ref={heightDiv}
        className={styles["smooth-box"]}
        style={{
          width: "100%",
          margin: "0 auto",
          ...(size === "fill" ? { flex: 1, minHeight: 0 } : { height: "100%" }),
          alignSelf: "center",
          position: "relative",
        }}
      >
        {visible && (
          <div
            style={{
              position: "absolute",
              top: "50%",
              left: "50%",
              width: "4px",
              height: `100%`,
              background: "orange",
              zIndex: 10,
              transform: "translate(-50%, -50%)",
              visibility: visible ? "visible" : "hidden",
            }}
          ></div>
        )}
        <RoulettePro
          start={rouletteStart}
          prizes={spinList.prizes}
          prizeIndex={spinList.prizeIndex}
          spinningTime={20}
          type="horizontal"
          options={{ withoutAnimation: true, stopInCenter: true }}
          designPlugin={designPlugin}
          prizeItemRenderFunction={prize => (
            <WaifuRoulettePrizeItem
              image={prize.image}
              text={prize.text}
              size={size}
              width={preset.width}
              height={preset.height}
            />
          )}
          onPrizeDefined={() => {
            setVisible(false);
            setIsExiting(true);
          }}
        />
      </div>
      <div
        className={
          styles["roulette-name-text"] + " " + styles2.textStrokeShadow
        }
        style={size === "fill" ? { flexShrink: 0 } : undefined}
      >
        <span>рулетка для</span>
        <div
          style={{
            display: "flex",
            alignItems: "center",
            justifyContent: "center",
            gap: "20px",
            marginTop: "10px",
            padding: "20px",
          }}
        >
          {twitchUser.profileImageUrl && (
            <img
              src={twitchUser.profileImageUrl}
              alt={twitchUser.displayName}
              style={{
                width: "80px",
                height: "80px",
                borderRadius: "50%",
                border: `4px solid ${trueColor}`,
                boxShadow: `0 0 20px ${trueColor}`,
              }}
            />
          )}
          <span style={{ color: trueColor, fontSize: "1.2em" }}>
            {twitchUser.displayName}
          </span>
        </div>
      </div>
    </div>
  );
}
