import { CSSProperties, useCallback, useEffect, useRef, useState } from "react";
import { Textfit } from "react-textfit";

import { KeyWordText } from "@/components/KeyWordText";
import { MediaDto, Obs } from "@/shared/api";
import { getCoordinates, getRandomRotation } from "@/shared/utils";

import common from "../../OBSCommon.module.scss";
import { reportAlertFailed } from "../ack/alertAck";
import {
  type PeelBackMask,
  snapshotVisualMask,
} from "../Animations/StickerPeel/peelBackMask";
import { StickerPeelSurface } from "../Animations/StickerPeel/StickerPeel";
import styles from "./Media.module.scss";
import { getMediaFrameStyle } from "./mediaFrameStyle";
import { useAlertLifecycle } from "./useAlertLifecycle";
import { usePeelExit } from "./usePeelExit";

interface Properties {
  callBack: () => void;
  mediaInfo: MediaDto;
}

export function Image({ mediaInfo: MediaInfo, callBack }: Properties) {
  const mediaInfo = MediaInfo.mediaInfo;
  const fileInfo = mediaInfo.fileInfo;
  const id = mediaInfo.id;
  const metaInfo = mediaInfo.metaInfo;
  const textInfo = mediaInfo.textInfo;
  const positionInfo = mediaInfo.positionInfo;
  const imageReference = useRef<HTMLImageElement>(null);

  const isFreezeRequired = mediaInfo.metaInfo.isFreezeRequired;

  const freeze = useCallback(() => {
    if (isFreezeRequired) {
      new Obs().obsFreezeCreate().catch(() => {});
    }
  }, [isFreezeRequired]);

  const unfreeze = useCallback(() => {
    if (isFreezeRequired) {
      new Obs().obsUnfreezeCreate().catch(() => {});
    }
  }, [isFreezeRequired]);

  const handleExitComplete = useCallback(() => {
    unfreeze();
    callBack();
  }, [callBack, unfreeze]);

  const { isExiting, startExit } = usePeelExit(handleExitComplete);
  const [backMask, setBackMask] = useState<PeelBackMask>();

  const beginExit = useCallback(() => {
    if (!startExit()) {
      return;
    }
    setBackMask(snapshotVisualMask(imageReference.current ?? undefined));
  }, [startExit]);

  useEffect(() => {
    const timer = setTimeout(beginExit, metaInfo.duration * 1000);
    return () => clearTimeout(timer);
  }, [beginExit, metaInfo.duration]);

  const reference = useRef<HTMLDivElement>(null);

  useAlertLifecycle({
    mediaInfo: MediaInfo,
    containerRef: reference,
    isEnabled: positionInfo.randomCoordinates,
  });

  const [containerStyle, setContainerStyle] = useState<CSSProperties>({
    display: "inline-flex",
    flexDirection: "column",
    alignItems: "center",
    justifyContent: "flex-start",
    gap: "8px",
    position: "absolute",
    visibility: "hidden",
  });

  const [imageStyle, setImageStyle] = useState<CSSProperties>({
    maxWidth: positionInfo.width + "px",
    maxHeight: positionInfo.height + "px",
    visibility: "hidden",
  });

  const frameStyle = getMediaFrameStyle(MediaInfo);
  const mergeTransformStyles = (
    coordinates: CSSProperties,
    rotation: CSSProperties
  ): CSSProperties => {
    const coordinatesTransform = coordinates.transform?.toString() ?? "";
    const rotationTransform = rotation.transform?.toString() ?? "";
    const transform = [coordinatesTransform, rotationTransform]
      .filter(Boolean)
      .join(" ");

    return {
      ...coordinates,
      ...rotation,
      ...(transform && { transform }),
    };
  };

  return (
    <div
      ref={reference}
      className={styles["imageContainer"]}
      style={containerStyle}
      data-testid="pyro-alert-image"
    >
      <StickerPeelSurface
        backMask={backMask}
        frontClassName={styles.imageStack}
        isExiting={isExiting}
      >
        {positionInfo.isProportion ? (
          <img
            ref={imageReference}
            id={id}
            src={fileInfo.filePath}
            key={id}
            alt={"IMAGE ERROR"}
            className={styles.media}
            style={{ ...imageStyle, ...frameStyle }}
            onLoad={event => {
              const cords = getCoordinates(
                event.currentTarget,
                mediaInfo,
                true,
                id
              );
              const rotation = getRandomRotation(mediaInfo);
              const size = { ...imageStyle };
              setContainerStyle(() => ({
                ...mergeTransformStyles(cords, rotation),
                visibility: "visible",
              }));
              setImageStyle(() => ({
                ...size,
                visibility: "visible",
              }));
              freeze();
            }}
            onError={e => {
              console.log(e);
              reportAlertFailed(MediaInfo, "image-error");
            }}
            onErrorCapture={e => {
              console.log(e);
              reportAlertFailed(MediaInfo, "image-error");
            }}
          />
        ) : (
          <img
            ref={imageReference}
            id={id}
            src={fileInfo.filePath}
            key={id}
            alt={"IMAGE ERROR"}
            className={styles.media}
            style={{ ...imageStyle, ...frameStyle }}
            onError={e => {
              console.log(
                "%c" + e,
                "color: #7289DA; -webkit-text-stroke: 2px black; font-size: 72px; font-weight: bold;"
              );
            }}
            onErrorCapture={e => {
              console.log(e);
            }}
            onLoad={event => {
              const cords = getCoordinates(
                event.currentTarget,
                mediaInfo,
                true,
                id
              );
              const rotation = getRandomRotation(mediaInfo);
              const size = { ...imageStyle };
              setContainerStyle(() => ({
                ...mergeTransformStyles(cords, rotation),
                visibility: "visible",
              }));
              setImageStyle(() => ({
                ...size,
                visibility: "visible",
              }));
              freeze();
            }}
          />
        )}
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
