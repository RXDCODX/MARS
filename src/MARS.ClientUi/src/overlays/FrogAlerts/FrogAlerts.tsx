/* eslint-disable simple-import-sort/imports */
import { useCallback, useEffect, useRef, useState } from "react";
import { Textfit } from "react-textfit";
import { useShallow } from "zustand/react/shallow";
import useOverlayHubStore from "@/shared/stores/overlayHubStore";
import useFrogPrizesStore from "@/shared/stores/frogPrizesStore";
import animate from "@/shared/styles/animate.module.scss";
import useTwitchStore from "@/shared/stores/twitchStore";
import Announce from "@/shared/utils/Announce/Announce";
import InjectStyles from "@/components/InjectStyles";

import common from "../OBSCommon.module.scss";
import { getFrogText } from "./helper";
import styles from "../WaifuAlerts/WaifuAlerts.module.scss";
import WaifuRoulette from "../WaifuAlerts/WaifuRoulette";

export default function FrogAlerts() {
  const currentFrogMessage = useOverlayHubStore(
    useShallow(state => state.currentFrogMessage)
  );
  const dequeueFrogCurrent = useOverlayHubStore(
    state => state.dequeueFrogCurrent
  );
  const [announced, setAnnounced] = useState(false);
  const divHard = useRef<HTMLDivElement>(null);
  const [isRouletted, setIsRouletted] = useState(false);
  const sendMessage = useTwitchStore(state => state.sendMsgToPyrokxnezxz);
  const imageLoadTimeoutReference = useRef<NodeJS.Timeout | null>(null);

  const prizes = useFrogPrizesStore(useShallow(state => state.prizes));
  const prizeStatus = useFrogPrizesStore(state => state.status);
  const shufflePrizes = useFrogPrizesStore(state => state.shuffle);

  const rouletteIndex =
    currentFrogMessage && prizes.length > 0
      ? prizes.findIndex(prize => String(prize.id) === String(currentFrogMessage.frog.pid))
      : -1;

  const handleRemoveEvent = useCallback(() => {
    dequeueFrogCurrent();
  }, [dequeueFrogCurrent]);

  useEffect(() => {
    void useFrogPrizesStore.getState().loadPrizes();
  }, []);

  useEffect(() => {
    if (!currentFrogMessage || isRouletted) {
      return;
    }

    if (prizes.length > 0 && rouletteIndex === -1) {
      const timeout = setTimeout(() => {
        setIsRouletted(true);
      }, 5000);
      return () => clearTimeout(timeout);
    }

    if (prizes.length === 0) {
      if (prizeStatus === "loading" || prizeStatus === "idle") {
        return;
      }

      const timeout = setTimeout(() => {
        setIsRouletted(true);
      }, 5000);
      return () => clearTimeout(timeout);
    }
  }, [currentFrogMessage, isRouletted, prizes, prizeStatus, rouletteIndex]);

  useEffect(() => {
    if (!(currentFrogMessage && isRouletted)) {
      return;
    }

    imageLoadTimeoutReference.current = setTimeout(() => {
      handleRemoveEvent();
      setIsRouletted(false);
    }, 10_000);

    return () => {
      if (!imageLoadTimeoutReference.current) {
        return;
      }

      clearTimeout(imageLoadTimeoutReference.current);
      imageLoadTimeoutReference.current = null;
    };
  }, [currentFrogMessage, isRouletted, handleRemoveEvent]);

  return (
    <div className={common.textStrokeShadow}>
      <InjectStyles
        styles={`
          html, body {
            height: 100%;
            margin: 0;
          }
          
          div#root {
            min-height: 100%;
            flex-direction: column;
          }
        `}
        id="frog-alerts-styles"
      />
      {!announced && (
        <Announce title={"FrogRoll"} callback={() => setAnnounced(true)} />
      )}
      {currentFrogMessage &&
        !isRouletted &&
        rouletteIndex !== -1 &&
        prizes.length > 0 && (
          <WaifuRoulette
            key={currentFrogMessage.frog.pid}
            shuffle={shufflePrizes}
            callback={() => {
              setIsRouletted(true);
            }}
            rouletteIndex={rouletteIndex}
            prizes={(prizes || []).map(p => ({
              ...p,
              id: String(p.id),
              text: p.text || "",
            }))}
            twitchUser={currentFrogMessage.twitchUser}
            size="fill"
          />
        )}
      {currentFrogMessage &&
        !isRouletted &&
        rouletteIndex === -1 &&
        prizes.length === 0 && (
          <div className={styles["roulette-name-text"]}>
            <span>
              {prizeStatus === "error"
                ? "Ошибка загрузки рулетки Frog..."
                : "Загрузка рулетки Frog..."}
            </span>
          </div>
        )}
      {currentFrogMessage && isRouletted && (
        <div
          id={String(currentFrogMessage.frog.pid)}
          key={currentFrogMessage.frog.pid}
          ref={divHard}
          className={
            styles.baza + " " + animate.bounceIn + " " + animate.animated
          }
        >
          <div className={styles["alert-box"]}>
            <img
              src={currentFrogMessage.frog.thumbnailUrl}
              style={{ height: "620px", width: "480px" }}
              onLoad={() => {
                if (imageLoadTimeoutReference.current) {
                  clearTimeout(imageLoadTimeoutReference.current);
                  imageLoadTimeoutReference.current = null;
                }

                setTimeout(() => {
                  divHard.current!.addEventListener("animationend", () => {
                    handleRemoveEvent();
                    setIsRouletted(false);
                    shufflePrizes();
                  });

                  divHard.current!.className =
                    styles.baza +
                    " " +
                    animate.bounceOut +
                    " " +
                    animate.animated;
                }, 7000);

                sendMessage(
                  `@${currentFrogMessage.twitchUser.displayName}, ${getFrogText(currentFrogMessage)}!`
                );
              }}
              onError={() => {
                if (imageLoadTimeoutReference.current) {
                  clearTimeout(imageLoadTimeoutReference.current);
                  imageLoadTimeoutReference.current = null;
                }

                handleRemoveEvent();
                setIsRouletted(false);
              }}
            />
          </div>
          <div className={styles["alert-box"]}>
            <div
              data-testid="frog-alert-user-row"
              style={{
                display: "flex",
                alignItems: "center",
                gap: "15px",
              }}
            >
              {currentFrogMessage.twitchUser.profileImageUrl && (
                <img
                  src={currentFrogMessage.twitchUser.profileImageUrl}
                  alt={currentFrogMessage.twitchUser.displayName}
                  data-testid="frog-alert-avatar"
                  style={{
                    width: "80px",
                    height: "80px",
                    borderRadius: "50%",
                    border: `4px solid ${currentFrogMessage.twitchUser.chatColor || "white"}`,
                    boxShadow: `0 0 20px ${currentFrogMessage.twitchUser.chatColor || "white"}`,
                  }}
                />
              )}
              <span
                className="text-shadow block-text"
                style={{
                  color: currentFrogMessage.twitchUser.chatColor || "white",
                }}
              >
                <Textfit min={1} max={1500} forceSingleModeWidth>
                  {currentFrogMessage.twitchUser.displayName.toUpperCase()}
                </Textfit>
              </span>
            </div>
            <span
              className="text-shadow block-text"
              style={{
                color: "cornflowerblue",
              }}
            >
              <Textfit min={1} max={1500} forceSingleModeWidth>
                {getFrogText(currentFrogMessage)}
              </Textfit>
            </span>
          </div>
        </div>
      )}
    </div>
  );
}


