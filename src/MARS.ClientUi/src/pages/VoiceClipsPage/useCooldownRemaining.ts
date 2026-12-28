/* eslint-disable unicorn/filename-case -- каталог страницы назван по компоненту, как остальные страницы */

import { useEffect, useState } from "react";

function remainingSecondsUntil(deadlineMs: number | undefined): number {
  if (deadlineMs === undefined) return 0;

  return Math.max(0, Math.ceil((deadlineMs - Date.now()) / 1000));
}

/**
 * Секундный обратный отсчёт до дедлайна серверного кулдауна.
 * Таймер останавливается на нуле и обязательно очищается при размонтировании.
 */
export function useCooldownRemaining(deadlineMs: number | undefined): number {
  const [remaining, setRemaining] = useState(() =>
    remainingSecondsUntil(deadlineMs)
  );

  useEffect(() => {
    // Синхронизация с внешними часами при смене дедлайна.
    // eslint-disable-next-line react-hooks/set-state-in-effect
    setRemaining(remainingSecondsUntil(deadlineMs));
    if (deadlineMs === undefined || Date.now() >= deadlineMs) return;

    const timer = setInterval(() => {
      const next = remainingSecondsUntil(deadlineMs);
      setRemaining(next);
      if (next <= 0) clearInterval(timer);
    }, 1000);

    return () => clearInterval(timer);
  }, [deadlineMs]);

  return remaining;
}
