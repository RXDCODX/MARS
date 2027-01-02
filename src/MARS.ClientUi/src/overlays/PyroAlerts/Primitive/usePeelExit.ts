import { useCallback, useEffect, useRef, useState } from "react";

/** Длительность CSS-анимации отклеивания и уезда из StickerPeel.module.scss. */
export const PEEL_EXIT_MS = 1500;

export function usePeelExit(onComplete: () => void) {
  const [isExiting, setIsExiting] = useState(false);
  const startedReference = useRef(false);
  const completeReference = useRef(onComplete);

  useEffect(() => {
    completeReference.current = onComplete;
  });

  useEffect(() => {
    if (!isExiting) {
      return;
    }

    const timer = setTimeout(() => {
      completeReference.current();
    }, PEEL_EXIT_MS);

    return () => clearTimeout(timer);
  }, [isExiting]);

  const startExit = useCallback(() => {
    if (startedReference.current) {
      return false;
    }

    startedReference.current = true;
    setIsExiting(true);
    return true;
  }, []);

  return { isExiting, startExit };
}
