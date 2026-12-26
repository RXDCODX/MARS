import { useState } from "react";

import { playPredictionCue } from "./sound";
import type { PredictionCue } from "./types";

const SOUND_CUES: { cue: PredictionCue; label: string }[] = [
  { cue: "start", label: "Старт" },
  { cue: "lock", label: "Закрыто" },
  { cue: "win", label: "Победитель" },
  { cue: "cancel", label: "Отмена" },
];

const soundLabel = (cue: PredictionCue): string =>
  SOUND_CUES.find(item => item.cue === cue)?.label ?? cue;

/** Демо звуков: каждый сигнал запускается только по нажатию кнопки. */
export default function SoundDemo() {
  const [lastCue, setLastCue] = useState<PredictionCue | null>(null);

  const trigger = (cue: PredictionCue) => {
    playPredictionCue(cue);
    setLastCue(cue);
  };

  return (
    <div
      data-testid="prediction-sound-demo"
      style={{
        boxSizing: "border-box",
        padding: 24,
        color: "#fff",
        fontFamily: "system-ui, sans-serif",
      }}
    >
      <h2 style={{ margin: "0 0 8px", fontSize: 20 }}>Звуки предсказаний</h2>
      <p style={{ margin: "0 0 16px", opacity: 0.8 }}>
        Автозапуска нет: звук проигрывается только после нажатия на кнопку.
      </p>
      <div style={{ display: "flex", flexWrap: "wrap", gap: 8 }}>
        {SOUND_CUES.map(({ cue, label }) => (
          <button
            key={cue}
            type="button"
            data-testid={`prediction-sound-${cue}`}
            onClick={() => trigger(cue)}
            style={{
              padding: "8px 14px",
              border: "1px solid rgb(255 255 255 / 35%)",
              borderRadius: 8,
              background: "rgb(17 24 39 / 90%)",
              color: "#fff",
              fontSize: 14,
              cursor: "pointer",
            }}
          >
            {label}
          </button>
        ))}
      </div>
      <p
        data-testid="prediction-sound-status"
        style={{ margin: "16px 0 0", opacity: 0.9 }}
      >
        {lastCue === null
          ? "Звук ещё не запускался"
          : `Последний сигнал: ${soundLabel(lastCue)}`}
      </p>
    </div>
  );
}
