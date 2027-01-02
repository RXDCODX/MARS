import { createComponent } from "@lit/react";
import { TGSPlayer } from "@lottiefiles/lottie-player/dist/tgs-player";
import { useCallback, useEffect, useRef, useState } from "react";
// eslint-disable-next-line no-restricted-imports
import react from "react";
import { Textfit } from "react-textfit";

import { KeyWordText } from "@/components/KeyWordText";
import { MediaDto, Obs } from "@/shared/api";
import { getCoordinates, getRandomRotation } from "@/shared/utils";

import common from "../../OBSCommon.module.scss";
import {
  type PeelBackMask,
  snapshotSvgMask,
} from "../Animations/StickerPeel/peelBackMask";
import { StickerPeelSurface } from "../Animations/StickerPeel/StickerPeel";
import styles from "./Media.module.scss";
import { getMediaFrameStyle } from "./mediaFrameStyle";
import { useAlertLifecycle } from "./useAlertLifecycle";
import { usePeelExit } from "./usePeelExit";

const Player = createComponent({
  elementClass: TGSPlayer,
  react: react,
  tagName: "tgs-player",
  displayName: "tgs-player",
});

interface Properties {
  callBack: () => void;
  mediaInfo: MediaDto;
}

export default function TelegramSticker({ mediaInfo, callBack }: Properties) {
  const {
    id: Id,
    metaInfo,
    positionInfo,
    textInfo,
    fileInfo,
  } = mediaInfo.mediaInfo;
  const frameStyle = getMediaFrameStyle(mediaInfo);

  const [style, setStyle] = useState<React.CSSProperties>(
    positionInfo.isProportion
      ? {
          maxWidth: positionInfo.width + "px",
          maxHeight: positionInfo.height + "px",
        }
      : {
          width: positionInfo.width + "px",
          height: positionInfo.height + "px",
          maxHeight: "max-content",
        }
  );
  const [backMask, setBackMask] = useState<PeelBackMask>();

  const elementReference = useRef<HTMLDivElement>(null);

  useAlertLifecycle({
    mediaInfo,
    containerRef: elementReference,
    isEnabled: positionInfo.randomCoordinates,
  });

  const isFreezeRequired = metaInfo.isFreezeRequired;

  useEffect(() => {
    if (isFreezeRequired) {
      new Obs().obsFreezeCreate().catch(() => {});
    }
  }, [isFreezeRequired]);

  const handleExitComplete = useCallback(() => {
    if (isFreezeRequired) {
      new Obs().obsUnfreezeCreate().catch(() => {});
    }
    callBack();
  }, [callBack, isFreezeRequired]);

  const { isExiting, startExit } = usePeelExit(handleExitComplete);

  const beginExit = useCallback(() => {
    if (!startExit()) {
      return;
    }

    const player = elementReference.current?.querySelector("tgs-player");

    if (player instanceof HTMLElement) {
      setBackMask(snapshotSvgMask(player));
    }
  }, [startExit]);

  useEffect(() => {
    const timer = setTimeout(beginExit, metaInfo.duration * 1000);
    return () => clearTimeout(timer);
  }, [beginExit, metaInfo.duration]);

  useEffect(() => {
    if (!elementReference.current) {
      return;
    }

    const cords = getCoordinates(
      elementReference.current,
      mediaInfo.mediaInfo,
      true,
      Id
    );
    const rotation = getRandomRotation(mediaInfo.mediaInfo);
    setStyle(previous => ({
      ...previous,
      ...cords,
      ...rotation,
      visibility: "visible",
    }));
  }, [mediaInfo.mediaInfo, Id]);

  return (
    <div
      id={Id}
      key={Id}
      className={styles.media}
      style={style}
      ref={elementReference}
      data-testid="pyro-alert-sticker"
    >
      <StickerPeelSurface backMask={backMask} isExiting={isExiting}>
        <Player
          autoplay
          loop
          src={fileInfo.filePath}
          style={{ width: "320px", height: "320px", ...frameStyle }}
          background="transparent"
        />
        {textInfo.text !== "" && (
          <Textfit
            className={`${common.textStrokeShadow} ${styles.alertText}`}
            mode="multi"
            min={30}
            style={{
              justifyContent: "center",
              display: "flex",
              width: "100%",
              maxWidth: positionInfo.width + "px",
            }}
          >
            <KeyWordText
              keyWordColor={textInfo.keyWordsColor}
              textColor={textInfo.textColor}
              classNameForKeyWordedSpan={styles.key_word}
              keySymbol={textInfo.keyWordSybmolDelimiter ?? "#"}
              isQuouted
              keyWordedString={textInfo.text ?? ""}
            />
          </Textfit>
        )}
      </StickerPeelSurface>
    </div>
  );
}
