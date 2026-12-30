import { useState } from "react";

import styles from "../ADHDLayout.module.scss";
import { getVideoPath } from "./imageAssets";

interface ExplosionVideoProperties {
  /** Растёт при каждом окончании timed-таймера; ролик стартует только на новом значении. */
  trigger: number;
}

export function ExplosionVideo({ trigger }: ExplosionVideoProperties) {
  const [dismissedTrigger, setDismissedTrigger] = useState(0);
  const isPlaying = trigger > dismissedTrigger;

  return (
    <>
      {isPlaying && (
        <video
          className={styles.explosionVideo}
          data-testid="adhd-explosion"
          src={getVideoPath("explosion")}
          autoPlay
          muted
          playsInline
          onEnded={() => setDismissedTrigger(trigger)}
          onError={() => setDismissedTrigger(trigger)}
        />
      )}
    </>
  );
}
