import cancelSoundUrl from "./assets/sounds/cancel.ogg";
import lockSoundUrl from "./assets/sounds/lock.ogg";
import startSoundUrl from "./assets/sounds/start.ogg";
import winSoundUrl from "./assets/sounds/win.ogg";
import type { PredictionCue } from "./types";

const CUE_URLS: Record<PredictionCue, string> = {
  start: startSoundUrl,
  lock: lockSoundUrl,
  win: winSoundUrl,
  cancel: cancelSoundUrl,
};

const CUE_ORDER: readonly PredictionCue[] = ["start", "lock", "win", "cancel"];

const audioByCue = new Map<PredictionCue, HTMLAudioElement>();
const preloadedCues = new Set<PredictionCue>();
let currentAudio: HTMLAudioElement | null = null;

function getAudio(cue: PredictionCue): HTMLAudioElement | null {
  if (typeof Audio === "undefined") {
    return null;
  }

  const existing = audioByCue.get(cue);

  if (existing !== undefined) {
    return existing;
  }

  const audio = new Audio(CUE_URLS[cue]);
  audioByCue.set(cue, audio);

  return audio;
}

export function preloadPredictionCues(): void {
  for (const cue of CUE_ORDER) {
    if (preloadedCues.has(cue)) {
      continue;
    }

    const audio = getAudio(cue);

    if (audio === null) {
      continue;
    }

    try {
      audio.preload = "auto";
      audio.load?.();
      preloadedCues.add(cue);
    } catch {
      // Preload is best-effort; play() still creates/uses the element later.
    }
  }
}

export function stopPredictionSound(): void {
  if (currentAudio === null) {
    return;
  }

  const audio = currentAudio;
  currentAudio = null;

  try {
    audio.pause();
    audio.currentTime = 0;
  } catch {
    // Ignore a detached or partially mocked audio element.
  }
}

export function playPredictionCue(cue: PredictionCue): void {
  stopPredictionSound();

  const audio = getAudio(cue);

  if (audio === null) {
    return;
  }

  currentAudio = audio;

  try {
    audio.currentTime = 0;
    const playback = audio.play();

    if (playback !== undefined && typeof playback.catch === "function") {
      playback.catch(() => {
        if (currentAudio === audio) {
          currentAudio = null;
        }
      });
    }
  } catch {
    if (currentAudio === audio) {
      currentAudio = null;
    }
  }
}
