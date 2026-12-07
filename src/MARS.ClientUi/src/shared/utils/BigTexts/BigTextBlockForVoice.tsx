import { useCallback, useState } from "react";
import { Textfit } from "react-textfit";

import bellSource from "@/assets/alerts/bell.wav";
import muteImage from "@/assets/alerts/mute.png";
import { resolveLocalMediaUrl } from "@/overlays/PyroAlerts/resolveMediaUrl";
import { MediaDto } from "@/shared/api";

import styles from "./aa.module.scss";

interface Properties {
  mediaInfo: MediaDto;
  callback: () => void;
}

export function BigTextBlockForVoice({ mediaInfo, callback }: Properties) {
  const { metaInfo, fileInfo, textInfo } = mediaInfo.mediaInfo;
  const voiceSource = resolveLocalMediaUrl(
    import.meta.env.BASE_URL,
    fileInfo.filePath
  );

  const [isBellPlayed, setIsBellPlayed] = useState(false);

  const error = useCallback(() => {
    throw new Error("Failed to play audio");
    callback();
  }, [callback]);

  return (
    <>
      {!isBellPlayed && (
        <audio
          src={bellSource}
          onEnded={() => setIsBellPlayed(true)}
          onError={() => error()}
          onErrorCapture={() => error()}
        />
      )}
      {isBellPlayed && (
        <audio
          src={voiceSource}
          onEnded={() => callback()}
          onError={() => error()}
          onErrorCapture={() => error()}
        />
      )}
      {
        <div className={styles.container}>
          <div className={styles.block}>
            <Textfit
              forceSingleModeWidth
              style={{
                width: "100%",
                height: "100%",
                marginLeft: "auto",
                marginRight: "auto",
                textAlign: "center",
                alignContent: "center",
                alignItems: "center",
                display: "flex",
                justifyContent: "center",
              }}
              max={2000}
            >
              Стример, заткнись
            </Textfit>
          </div>
          <div className={styles.block_image}>
            <img src={muteImage} />
          </div>
          <div className={styles.block}>
            <Textfit
              forceSingleModeWidth
              style={{
                width: "100%",
                height: "100%",
                marginLeft: "auto",
                marginRight: "auto",
                textAlign: "center",
                alignContent: "center",
                alignItems: "center",
                display: "flex",
                justifyContent: "center",
              }}
            >
              Сейчас говорит <img className="emote" src={textInfo.text} />
              {metaInfo.displayName}
            </Textfit>
          </div>
        </div>
      }
    </>
  );
}
