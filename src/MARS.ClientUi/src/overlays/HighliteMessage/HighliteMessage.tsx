import { useState } from "react";

import Announce from "@/shared/utils/Announce/Announce";

import Message from "./Message";

/**
 * Оверлей подсвеченного сообщения.
 *
 * Обёртка повторяет остальные оверлеи: заставка `Announce` до подключения и
 * сам экран. Событие `Highlite` приходит от MARS.Alerts, когда Twitch помечает
 * сообщение подсвеченным.
 */
export default function HighliteMessage() {
  const [announced, setAnnounced] = useState(false);

  return (
    <>
      {!announced && (
        <Announce
          title="HighliteMessage"
          callback={() => setAnnounced(true)}
        />
      )}
      <div data-testid="obs-highlite-message">
        <Message />
      </div>
    </>
  );
}
