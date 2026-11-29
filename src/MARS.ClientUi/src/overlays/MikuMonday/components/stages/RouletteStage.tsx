import { useState } from "react";

import animate from "@/shared/styles/animate.module.scss";
import { useToastModal } from "@/shared/utils/ToastModal";

import { useRouletteAnimation } from "../../hooks/useRouletteAnimation";
import styles from "../../MikuMonday.module.scss";
import type { RouletteGroup } from "../../types";
import type { TwitchUser } from "@/shared/api";
import CustomRouletteGroupList from "../CustomRouletteGroupList/CustomRouletteGroupList";
import RoulettePointer from "../RoulettePointer";

interface RouletteStageProperties {
  rouletteGroups: RouletteGroup[];
  shouldSkipAvailableTracksUpdate: boolean;
  decrementAvailableTrack: () => Promise<void>;
  onComplete: () => void;
  twitchUser?: TwitchUser;
}

const FADE_OUT_DURATION = 1500;

export default function RouletteStage({
  rouletteGroups,
  shouldSkipAvailableTracksUpdate,
  decrementAvailableTrack,
  onComplete,
  twitchUser,
}: RouletteStageProperties) {
  const { showToast } = useToastModal();
  const [isFadingOut, setIsFadingOut] = useState(false);

  const handleComplete = () => {
    setIsFadingOut(true);
    setTimeout(onComplete, FADE_OUT_DURATION);
  };

  const {
    containerRef,
    groupsRef,
    baseStyle,
    rouletteStart,
    visible,
    pointerHeight,
    rouletteOpacities,
    handleContainerAnimationEnd,
    handleSingleRouletteComplete,
    handleOthersFaded,
    handleWinnerFaded,
  } = useRouletteAnimation({
    rouletteGroups,
    shouldSkipAvailableTracksUpdate,
    decrementAvailableTrack,
    showToast,
    onComplete: handleComplete,
  });

  return (
    <div
      ref={containerRef}
      className={`${styles.layout} ${styles["stage"]} ${styles["roulette-stage"]} ${animate.animated} ${
        isFadingOut ? animate.fadeOut : animate.fadeIn
      }`}
      onAnimationEnd={handleContainerAnimationEnd}
      style={{ ...baseStyle, animationDuration: isFadingOut ? "1.5s" : "2.2s" }}
    >
      <CustomRouletteGroupList
        ref={groupsRef}
        groups={rouletteGroups}
        rouletteStart={rouletteStart}
        rouletteOpacities={rouletteOpacities}
        onPrizeDefined={handleSingleRouletteComplete}
        onOthersFaded={handleOthersFaded}
        onWinnerFaded={handleWinnerFaded}
        pointer={
          <RoulettePointer visible={visible} pointerHeight={pointerHeight} />
        }
      />
      {twitchUser && (
        <div
          style={{
            display: "flex",
            alignItems: "center",
            justifyContent: "center",
            gap: "10px",
            marginTop: "10px",
            color: twitchUser.chatColor || "#fff",
          }}
        >
          <span>{twitchUser.displayName}</span>
        </div>
      )}
    </div>
  );
}
