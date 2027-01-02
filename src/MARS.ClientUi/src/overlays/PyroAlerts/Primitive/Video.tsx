import { useCallback, useEffect, useMemo, useRef, useState } from "react";
import { Textfit } from "react-textfit";

import { KeyWordText } from "@/components/KeyWordText";
import {
  MediaDto,
  MediaFileInfo,
  MediaInfo,
  MediaMetaInfo,
  MediaPositionInfo,
  MediaStylesInfo,
  MediaTextInfo,
  Obs,
} from "@/shared/api";
import { useOverlayHubInvoke } from "@/shared/api/realtime/useOverlayHubInvoke";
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

declare global {
  interface Window {
    webkitAudioContext?: typeof AudioContext;
  }
}

interface Properties {
  callback: () => void;
  MediaInfo: MediaDto;
  isHighPrior?: boolean;
}

function getVideoDisplaySize(
  videoWidth: number,
  videoHeight: number,
  positionInfo: Pick<
    MediaPositionInfo,
    "isUseOriginalWidthAndHeight" | "isProportion" | "width" | "height"
  >
): { width: number; height: number } | undefined {
  if (videoWidth <= 0 || videoHeight <= 0) {
    return undefined;
  }

  if (positionInfo.isUseOriginalWidthAndHeight) {
    return { width: videoWidth, height: videoHeight };
  }

  if (!positionInfo.isProportion) {
    return { width: positionInfo.width, height: positionInfo.height };
  }

  const maxWidth = positionInfo.width > 0 ? positionInfo.width : videoWidth;
  const maxHeight = positionInfo.height > 0 ? positionInfo.height : videoHeight;
  const scale = Math.min(maxWidth / videoWidth, maxHeight / videoHeight);

  return { width: videoWidth * scale, height: videoHeight * scale };
}

export function Video({ MediaInfo, callback, isHighPrior }: Properties) {
  const { fileInfo, id, positionInfo, textInfo, metaInfo } =
    MediaInfo.mediaInfo;
  const frameStyle = getMediaFrameStyle(MediaInfo);
  const player = useRef<HTMLVideoElement>(null);
  const containerReference = useRef<HTMLDivElement>(null);
  const [, setBackupTimer] = useState<NodeJS.Timeout>();
  const [videoProgress, setVideoProgress] = useState(0);
  const [backMask, setBackMask] = useState<PeelBackMask>();
  const invoke = useOverlayHubInvoke();
  const audioContextReference = useRef<AudioContext | null>(null);
  const gainNodeReference = useRef<GainNode | null>(null);
  const sourceNodeReference = useRef<MediaElementAudioSourceNode | null>(null);

  useAlertLifecycle({
    mediaInfo: MediaInfo,
    containerRef: containerReference,
    isEnabled: positionInfo.randomCoordinates,
  });

  // Мемоизируем positionInfo для стабильности зависимостей
  const memoizedPositionInfo = useMemo<MediaPositionInfo>(
    () => ({
      isUseOriginalWidthAndHeight: positionInfo.isUseOriginalWidthAndHeight,
      isProportion: positionInfo.isProportion,
      width: positionInfo.width,
      height: positionInfo.height,
      isHorizontalCenter: positionInfo.isHorizontalCenter,
      isResizeRequires: positionInfo.isResizeRequires,
      isRotated: positionInfo.isRotated,
      isVerticallCenter: positionInfo.isVerticallCenter,
      randomCoordinates: positionInfo.randomCoordinates,
      rotation: positionInfo.rotation,
      xCoordinate: positionInfo.xCoordinate,
      yCoordinate: positionInfo.yCoordinate,
    }),
    [
      positionInfo.isUseOriginalWidthAndHeight,
      positionInfo.isProportion,
      positionInfo.width,
      positionInfo.height,
      positionInfo.isHorizontalCenter,
      positionInfo.isResizeRequires,
      positionInfo.isRotated,
      positionInfo.isVerticallCenter,
      positionInfo.randomCoordinates,
      positionInfo.rotation,
      positionInfo.xCoordinate,
      positionInfo.yCoordinate,
    ]
  );

  const initialStyles = useMemo<React.CSSProperties>(
    () =>
      memoizedPositionInfo.isProportion
        ? {
            maxWidth: memoizedPositionInfo.width + "px",
            maxHeight: memoizedPositionInfo.height + "px",
          }
        : {
            width: memoizedPositionInfo.width + "px",
            height: memoizedPositionInfo.height + "px",
            maxWidth: "none",
            maxHeight: "max-content",
          },
    [memoizedPositionInfo]
  );

  const [baseStyles, setBaseStyles] =
    useState<React.CSSProperties>(initialStyles);

  // Мемоизируем metaInfo для стабильности зависимостей
  const memoizedMetaInfo = useMemo(
    () => ({
      duration: metaInfo.duration,
      isLooped: metaInfo.isLooped,
    }),
    [metaInfo.duration, metaInfo.isLooped]
  );

  // Мемоизируем MediaInfo для стабильности зависимостей
  const memoizedMediaInfo = useMemo(
    () => ({
      id: MediaInfo.mediaInfo.id,
      filePath: fileInfo.filePath,
    }),
    [MediaInfo.mediaInfo.id, fileInfo.filePath]
  );

  // Мемоизируем positionInfo для функций getCoordinates и getRandomRotation
  const memoizedPositionInfoForFunctions = useMemo(
    () => memoizedPositionInfo,
    [memoizedPositionInfo]
  );

  // Мемоизируем id для стабильности зависимостей
  const memoizedId = useMemo(
    () => MediaInfo.mediaInfo.id,
    [MediaInfo.mediaInfo.id]
  );

  // Мемоизируем textInfo для стабильности зависимостей
  const memoizedTextInfo = useMemo(
    () => ({
      keyWordsColor: textInfo.keyWordsColor,
      textColor: textInfo.textColor,
      keySymbol: textInfo.keyWordSybmolDelimiter,
      text: textInfo.text,
    }),
    [
      textInfo.keyWordsColor,
      textInfo.textColor,
      textInfo.keyWordSybmolDelimiter,
      textInfo.text,
    ]
  );

  // Обновляем baseStyles при изменении initialStyles
  useEffect(() => {
    setBaseStyles(initialStyles);
  }, [initialStyles]);

  // Очистка ресурсов при размонтировании
  useEffect(
    () => () => {
      if (audioContextReference.current) {
        audioContextReference.current.close();
      }
    },
    []
  );

  const muteAll = useCallback(() => {
    if (isHighPrior) {
      invoke("MuteAll");
    }
  }, [isHighPrior]);

  const unmuteAll = useCallback(() => {
    if (isHighPrior) {
      invoke("UnmuteSessions");
    }
  }, [isHighPrior]);

  const isFreezeRequired = MediaInfo.mediaInfo.metaInfo.isFreezeRequired;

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
    callback();
  }, [callback, unfreeze]);

  const { isExiting, startExit } = usePeelExit(handleExitComplete);

  const beginExit = useCallback(() => {
    if (!startExit()) {
      return;
    }

    const video = player.current;

    if (video) {
      video.pause();
      video.muted = true;
      setBackMask(snapshotVisualMask(video));
    }
    unmuteAll();
  }, [startExit, unmuteAll]);

  const setupAudioContext = useCallback(() => {
    if (!player.current) return;

    try {
      // Создаем AudioContext если его еще нет
      if (!audioContextReference.current) {
        const AudioContextClass =
          globalThis.AudioContext || globalThis.webkitAudioContext;
        if (AudioContextClass) {
          audioContextReference.current = new AudioContextClass();
        } else {
          throw new Error("AudioContext is not supported in this browser");
        }
      }

      // Создаем источник из video элемента
      if (!sourceNodeReference.current) {
        sourceNodeReference.current =
          audioContextReference.current.createMediaElementSource(
            player.current
          );
      }

      // Создаем GainNode если его еще нет
      if (!gainNodeReference.current) {
        gainNodeReference.current = audioContextReference.current.createGain();
      }

      // Подключаем цепочку: источник -> GainNode -> выход
      sourceNodeReference.current.connect(gainNodeReference.current);
      gainNodeReference.current.connect(
        audioContextReference.current.destination
      );

      // Устанавливаем громкость (поддерживаем значения больше 100%)
      const volume = metaInfo.volume / 100;
      gainNodeReference.current.gain.value = volume;
    } catch (error) {
      console.warn("Failed to setup AudioContext for video:", error);
    }
  }, [metaInfo.volume]);

  const handleTimeUpdate = useCallback(
    (e: React.SyntheticEvent<HTMLVideoElement>) => {
      const video = e.currentTarget;
      const currentTime = video.currentTime;
      const duration = video.duration;
      const targetDuration = memoizedMetaInfo.duration;
      const isLooped = memoizedMetaInfo.isLooped;

      setVideoProgress(currentTime);

      // Проверка достижения конца (с запасом 0.1 сек)
      if (
        (!isLooped && duration - currentTime <= 0.1) ||
        (targetDuration && currentTime >= targetDuration - 0.1)
      ) {
        beginExit();
      }
    },
    [beginExit, memoizedMetaInfo]
  );

  const handleLoadedMetadata = useCallback(
    (event: React.SyntheticEvent<HTMLVideoElement>) => {
      const video = event.currentTarget;

      if (player.current) {
        muteAll();
        const fakeMediaInfo: MediaInfo = {
          id: "stub",
          fileInfo: {} as MediaFileInfo,
          metaInfo: {} as MediaMetaInfo,
          stylesInfo: {} as MediaStylesInfo,
          textInfo: {} as MediaTextInfo,
          positionInfo: memoizedPositionInfoForFunctions,
        };

        const size = getVideoDisplaySize(
          video.videoWidth,
          video.videoHeight,
          memoizedPositionInfoForFunctions
        );
        const coordinatesReference = size
          ? ({
              offsetWidth: size.width,
              offsetHeight: size.height,
            } as HTMLVideoElement)
          : player.current;
        const newCords = getCoordinates(
          coordinatesReference,
          fakeMediaInfo,
          true,
          id
        );
        const randomRotation = getRandomRotation(fakeMediaInfo);
        const sizeStyles: React.CSSProperties = size
          ? {
              width: `${size.width}px`,
              height: `${size.height}px`,
              maxWidth: "none",
              maxHeight: "none",
            }
          : {};

        setBaseStyles(previous => ({
          ...previous,
          ...newCords,
          ...randomRotation,
          ...sizeStyles,
        }));
      }

      // Автовоспроизведение с обработкой ошибок
      video.play().catch(() => {
        video.muted = true;
        video.play();
      });
    },
    [id, memoizedPositionInfoForFunctions, muteAll]
  );

  useEffect(() => {
    if (!memoizedMetaInfo.duration || !player.current) return;

    const timer = setTimeout(
      () => {
        if (!(videoProgress >= memoizedMetaInfo.duration - 0.5)) {
          return;
        }

        beginExit();
      },
      memoizedMetaInfo.duration * 1000 + 200
    ); // Длительность + 2 сек буфера

    setBackupTimer(timer);

    return () => {
      clearTimeout(timer);
    };
  }, [beginExit, memoizedMetaInfo, videoProgress]);

  useEffect(() => {
    const timer = setTimeout(
      beginExit,
      memoizedMetaInfo.duration * 1000 + 1000
    );

    return () => {
      clearTimeout(timer);
    };
  }, [beginExit, memoizedMetaInfo]);

  return (
    <div
      ref={containerReference}
      id={memoizedId}
      key={id}
      className={styles.media}
      style={baseStyles}
      data-testid="pyro-alert-video"
    >
      <StickerPeelSurface backMask={backMask} isExiting={isExiting}>
        <video
          ref={player}
          src={memoizedMediaInfo.filePath}
          controls={false}
          autoPlay
          loop={memoizedMetaInfo.isLooped}
          style={{
            maxWidth: baseStyles.maxWidth,
            maxHeight: baseStyles.maxHeight,
            width: baseStyles.width,
            height: baseStyles.height,
            objectFit:
              memoizedPositionInfo.isProportion ||
              memoizedPositionInfo.isUseOriginalWidthAndHeight
                ? "contain"
                : "fill",
            ...frameStyle,
          }}
          onCanPlay={e => {
            freeze();
            muteAll();

            // Настраиваем AudioContext и GainNode
            setupAudioContext();

            // Устанавливаем базовую громкость на 1.0, так как реальная громкость контролируется GainNode
            e.currentTarget.volume = 1;
          }}
          onError={e => {
            const video = e.currentTarget;

            console.error("[PyroAlerts] Видео не загрузилось", {
              mediaId: MediaInfo.mediaInfo.id,
              src: video.src,
              code: video.error?.code ?? null,
              message: video.error?.message ?? null,
            });
            reportAlertFailed(MediaInfo, "video-error");
            unmuteAll();
            unfreeze();
            callback();
          }}
          onTimeUpdate={handleTimeUpdate}
          onLoadedMetadata={handleLoadedMetadata}
        />
        <Textfit
          className={`${common.textStrokeShadow} ${styles.alertText}`}
          mode="multi"
          min={30}
          style={{
            justifyContent: "center",
            display: "flex",
            width: "100%",
            maxWidth: baseStyles.width ?? `${memoizedPositionInfo.width}px`,
          }}
        >
          <KeyWordText
            keyWordColor={memoizedTextInfo.keyWordsColor}
            textColor={memoizedTextInfo.textColor}
            classNameForKeyWordedSpan={styles.key_word}
            keySymbol={memoizedTextInfo.keySymbol ?? "#"}
            isQuouted
            keyWordedString={memoizedTextInfo.text ?? ""}
          />
        </Textfit>
      </StickerPeelSurface>
    </div>
  );
}
