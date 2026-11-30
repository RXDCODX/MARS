import { useEffect, useRef, useState } from "react";
import { Textfit } from "react-textfit";

import { WaifuAlertProps } from "@/overlays/WaifuAlerts/helper";
import { getApiBaseUrl } from "@/shared/api/api-config";
import animate from "@/shared/styles/animate.module.scss";

import { getText, getTitle } from "./helper";
import styles from "./WaifuAlerts.module.scss";

interface Properties {
  message: WaifuAlertProps;
  imageUrl?: string;
  onRemove: () => void;
  onShuffle: () => void;
  onSendMessage: (text: string) => void;
}

export default function WaifuAddAlert({
  message,
  imageUrl,
  onRemove,
  onShuffle,
  onSendMessage,
}: Properties) {
  // React refs require `null` as the initial value; `undefined` is not accepted.
  // eslint-disable-next-line unicorn/no-null
  const containerReference = useRef<HTMLDivElement | null>(null);
  const timeoutReference = useRef<NodeJS.Timeout | undefined>(undefined);
  const completedReference = useRef(false);
  const sentReference = useRef(false);
  const exitHandlerReference = useRef<((event: Event) => void) | undefined>(
    undefined
  );
  const [imageFailed, setImageFailed] = useState(false);

  const imageSource = imageUrl ?? message.waifu.imageUrl;

  useEffect(() => {
    completedReference.current = false;
    sentReference.current = false;
  }, [message.waifu.shikiId]);

  useEffect(() => {
    if (!sentReference.current) {
      sentReference.current = true;

      if (!message.waifu.isAdded) {
        onSendMessage(
          `@${message.displayName}, ${getText(message)} ${getTitle(message)}!`
        );
      }
    }

    const displayTimeout = setTimeout(() => {
      const container = containerReference.current;

      if (!container || completedReference.current) {
        return;
      }

      const handleExit = () => {
        if (completedReference.current) {
          return;
        }

        completedReference.current = true;

        if (exitHandlerReference.current) {
          container.removeEventListener(
            "animationend",
            exitHandlerReference.current
          );
          exitHandlerReference.current = undefined;
        }

        onRemove();
        onShuffle();
      };

      exitHandlerReference.current = handleExit;
      container.addEventListener("animationend", handleExit, { once: true });
      container.className =
        styles.baza + " " + animate.bounceOut + " " + animate.animated;

      const fallbackTimeout = setTimeout(handleExit, 1000);
      timeoutReference.current = fallbackTimeout;
    }, 7000);

    timeoutReference.current = displayTimeout;

    const cleanupContainer = containerReference.current;

    return () => {
      clearTimeout(displayTimeout);

      if (
        timeoutReference.current &&
        timeoutReference.current !== displayTimeout
      ) {
        clearTimeout(timeoutReference.current);
      }

      timeoutReference.current = undefined;

      if (cleanupContainer && exitHandlerReference.current) {
        cleanupContainer.removeEventListener(
          "animationend",
          exitHandlerReference.current
        );
        exitHandlerReference.current = undefined;
      }
    };
  }, [message, onRemove, onShuffle, onSendMessage]);

  return (
    <div
      id={message.waifu.shikiId}
      ref={containerReference}
      className={styles.baza + " " + animate.bounceIn + " " + animate.animated}
    >
      <div className={styles["alert-box"]} data-testid="waifu-alert-box">
        {imageFailed ? (
          <div
            style={{
              height: "630px",
              width: "480px",
              display: "flex",
              alignItems: "center",
              justifyContent: "center",
              color: "white",
            }}
          >
            <span>Изображение недоступно</span>
          </div>
        ) : (
          <img
            src={imageSource}
            style={{ height: "630px", width: "480px" }}
            onLoad={() => {
              setImageFailed(false);
            }}
            onError={() => {
              setImageFailed(true);
            }}
          />
        )}
      </div>
      {message.waifu.audioId && (
        <audio
          key={`waifu-audio-${message.waifu.shikiId}`}
          autoPlay
          controls={false}
          src={`${getApiBaseUrl()}/api/WaifuRoll/audios/${message.waifu.audioId}/stream`}
        />
      )}
      <div className={styles["alert-box"]} data-testid="waifu-alert-text">
        <div
          data-testid="waifu-alert-user-row"
          style={{
            display: "flex",
            alignItems: "center",
            gap: "15px",
          }}
        >
          {message.waifuHusband?.twitchUser?.profileImageUrl && (
            <img
              src={message.waifuHusband.twitchUser.profileImageUrl}
              alt={message.displayName}
              data-testid="waifu-alert-avatar"
              style={{
                width: "80px",
                height: "80px",
                borderRadius: "50%",
                border: `4px solid ${message.waifuHusband.twitchUser.chatColor || "white"}`,
                boxShadow: `0 0 20px ${message.waifuHusband.twitchUser.chatColor || "white"}`,
              }}
            />
          )}
          <span
            className="text-shadow block-text"
            style={{
              color:
                message.color ||
                message.waifuHusband?.twitchUser?.chatColor ||
                "white",
            }}
          >
            <Textfit min={1} max={1500} forceSingleModeWidth>
              {message.displayName.toUpperCase()}
            </Textfit>
          </span>
        </div>
        <span
          className="text-shadow block-text"
          style={{ color: "cornflowerblue" }}
        >
          <Textfit min={1} max={1500} forceSingleModeWidth>
            {getText(message)}
          </Textfit>
        </span>
        <span className="text-shadow block-text" style={{ color: "red" }}>
          <Textfit min={1} max={1500} forceSingleModeWidth>
            {getTitle(message)}
          </Textfit>
        </span>
      </div>
    </div>
  );
}
