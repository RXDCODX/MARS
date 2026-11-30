/* eslint-disable simple-import-sort/imports */
import InjectStyles from "@/components/InjectStyles";
import useOverlayHubStore from "@/shared/stores/overlayHubStore";
import useWaifuPrizesStore from "@/shared/stores/waifuPrizesStore";
import { ROULETTE_PLACEHOLDER_IMAGE } from "@/shared/utils/waifuRouletteImageCache";
import useTwitchStore from "@/shared/stores/twitchStore";
import Announce from "@/shared/utils/Announce/Announce";
import { useCallback, useEffect, useMemo, useState } from "react";
import { useShallow } from "zustand/react/shallow";

import common from "../OBSCommon.module.scss";
import WaifuAddAlert from "./WaifuAddAlert";
import styles from "./WaifuAlerts.module.scss";
import WaifuMarriageAlert from "./WaifuMarriageAlert";
import WaifuRoulette from "./WaifuRoulette";

export default function WaifuAlerts() {
  const currentMessage = useOverlayHubStore(
    useShallow(state => state.currentMessage)
  );
  const dequeueCurrent = useOverlayHubStore(state => state.dequeueCurrent);
  const [announced, setAnnounced] = useState(false);
  const [isRouletted, setIsRouletted] = useState(false);
  const sendMessage = useTwitchStore(state => state.sendMsgToPyrokxnezxz);

  const prizes = useWaifuPrizesStore(useShallow(state => state.prizes));
  const prizeStatus = useWaifuPrizesStore(state => state.status);
  const shufflePrizes = useWaifuPrizesStore(state => state.shuffle);

  const preparedPrizes = useMemo(
    () =>
      (prizes || []).map(p => ({
        ...p,
        id: String(p.id),
        text: p.text || "",
      })),
    [prizes]
  );

  const rouletteIndex =
    currentMessage && prizes.length > 0
      ? prizes.findIndex(prize => String(prize.id) === String(currentMessage.waifu.shikiId))
      : -1;
  const winnerImageFailed =
    currentMessage !== null &&
    rouletteIndex >= 0 &&
    prizes[rouletteIndex]?.image === ROULETTE_PLACEHOLDER_IMAGE;

  const winnerImage =
    rouletteIndex >= 0 && !winnerImageFailed
      ? preparedPrizes[rouletteIndex]?.image
      : undefined;

  const handleRemoveEvent = useCallback(() => {
    dequeueCurrent();
    setIsRouletted(false);
  }, [dequeueCurrent]);

useEffect(() => {
    void useWaifuPrizesStore.getState().loadPrizes();
  }, []);

  useEffect(() => {
    if (!currentMessage || isRouletted) {
      return;
    }

    if (
      currentMessage.waifu.isMerged ||
      currentMessage.waifu.isAdded ||
      currentMessage.isReminder
    ) {
      queueMicrotask(() => {
        setIsRouletted(true);
      });
      return;
    }

    if (prizes.length > 0 && rouletteIndex === -1) {
      const timeout = setTimeout(() => {
        setIsRouletted(true);
      }, 5000);
      return () => clearTimeout(timeout);
    }

    if (prizes.length > 0 && rouletteIndex !== -1 && winnerImageFailed) {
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
  }, [currentMessage, isRouletted, prizes, prizeStatus, rouletteIndex, winnerImageFailed]);

  useEffect(() => {
    if (
      currentMessage &&
      (currentMessage.waifu.isMerged ||
        currentMessage.waifu.isAdded ||
        currentMessage.isReminder)
    ) {
      queueMicrotask(() => {
        setIsRouletted(true);
      });
    }
  }, [currentMessage]);

  const invokeHub = useOverlayHubStore(state => state.invoke);

  // Ошибка приглушается: у хаба оверлея методов `MuteAll` и `UnmuteSessions`
  // нет вовсе, их обещание всегда отвергается, а экран OBS не показывает
  // сообщений. Без `catch` каждый клик давал `Unhandled promise rejection`.
  const muteAll = useCallback(() => {
    invokeHub("MuteAll").catch(() => undefined);
  }, [invokeHub]);

  const unmuteAll = useCallback(() => {
    invokeHub("UnmuteSessions").catch(() => undefined);
  }, [invokeHub]);

  return (
    <div className={common.textStrokeShadow} data-testid="obs-waifu-alerts">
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
        id="waifu-alerts-styles"
      />
      {!announced && (
        <Announce title={"WaifuRoll"} callback={() => setAnnounced(true)} />
      )}
      {currentMessage &&
        !isRouletted &&
        !currentMessage.waifu.isMerged &&
        rouletteIndex !== -1 &&
        prizes.length > 0 &&
        !winnerImageFailed && (
          <WaifuRoulette
            key={"roulette-" + currentMessage.waifu.shikiId}
            shuffle={shufflePrizes}
            callback={() => {
              setIsRouletted(true);
            }}
            rouletteIndex={rouletteIndex}
            prizes={preparedPrizes}
            twitchUser={
              currentMessage.waifuHusband?.twitchUser ??
              ({
                displayName: currentMessage.displayName,
                chatColor: currentMessage.color || "white",
              } as never)
            }
            color={currentMessage.color || currentMessage.waifuHusband?.twitchUser?.chatColor}
            size="fill"
          />
        )}
      {currentMessage &&
        !isRouletted &&
        !currentMessage.waifu.isMerged &&
        rouletteIndex === -1 &&
        prizes.length === 0 && (
          <div
            key={"loading-" + currentMessage.waifu.shikiId}
            className={styles["roulette-name-text"]}
            data-testid="status-loading-roulette"
          >
<span>
              {prizeStatus === "error"
                ? "Ошибка загрузки рулетки..."
                : "Загрузка рулетки..."}
            </span>
          </div>
        )}
      {currentMessage &&
        !isRouletted &&
        !currentMessage.waifu.isMerged &&
        rouletteIndex !== -1 &&
        prizes.length > 0 &&
        winnerImageFailed && (
          <div
            key={"error-" + currentMessage.waifu.shikiId}
            className={styles["roulette-name-text"]}
            data-testid="status-error-roulette"
          >
            <span>Ошибка загрузки рулетки...</span>
          </div>
        )}
      {currentMessage &&
        (isRouletted || currentMessage.waifu.isAdded) &&
        !currentMessage.waifu.isMerged &&
        !currentMessage.isReminder && (
          <WaifuAddAlert
            key={"add-" + currentMessage.waifu.shikiId}
            message={currentMessage}
            imageUrl={winnerImage}
            onRemove={handleRemoveEvent}
            onShuffle={shufflePrizes}
            onSendMessage={sendMessage}
          />
        )}
      {currentMessage &&
        ((isRouletted && currentMessage.waifu.isMerged) ||
          currentMessage.isReminder) && (
          <WaifuMarriageAlert
            key={"marriage-" + currentMessage.waifu.shikiId}
            message={currentMessage}
            onRemove={handleRemoveEvent}
            onMuteAll={muteAll}
            onUnmuteAll={unmuteAll}
            onSendMessage={sendMessage}
          />
        )}
    </div>
  );
}


