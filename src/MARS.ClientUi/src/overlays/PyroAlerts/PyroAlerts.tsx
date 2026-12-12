import { useCallback, useEffect, useState } from "react";
import { v4 as uuidv4 } from "uuid";

import { MediaAlertPriority, MediaDto } from "@/shared/api";
import {
  readMediaBranch,
  readMediaListBranch,
  readStringField,
} from "@/shared/api/realtime/overlayPayload";
import { useOverlayEvent } from "@/shared/api/realtime/useOverlayEvent";
import { useInjectStyles } from "@/shared/hooks";
import Announce from "@/shared/utils/Announce/Announce";

import {
  type AckableMedia,
  claimIncoming,
  replayAlertResult,
  reportAlertFailed,
} from "./ack/alertAck";
import Alert from "./Alert";
import HighPriorityAlert from "./HighPriorityAlert";
import { resolveLocalMediaUrl } from "./resolveMediaUrl";

export default function PyroAlerts() {
  const [messages, setMessages] = useState<MediaDto[]>([]);
  const [highPriorityQueue, setHighPriorityQueue] = useState<MediaDto[]>([]);
  const [currentHighPriority, setCurrentHighPriority] =
    useState<MediaDto | null>(null);
  const [announced, setAnnounced] = useState(false);

  // Признак того, что подписки на события уже зарегистрированы. Шина оверлея
  // не хранит последнее событие: алерт, пришедший до `useOverlayEvent`,
  // теряется молча. Эффекты выполняются в порядке объявления, поэтому этот
  // (объявленный после подписок) выставляется уже после их регистрации.
  const [overlaySubscribed, setOverlaySubscribed] = useState(false);

  const handleAlert = useCallback(
    (message: MediaDto, correlationId?: string) => {
      const claim = claimIncoming(correlationId);

      if (claim.kind === "ignore") {
        return;
      }

      if (claim.kind === "replay") {
        replayAlertResult(correlationId!, claim.stage, claim.error);
        return;
      }

      message.mediaInfo.id = uuidv4();
      const parsedMessage: AckableMedia = {
        ...message,
        correlationId,
        mediaInfo: {
          ...message.mediaInfo,
          fileInfo: {
            ...message.mediaInfo.fileInfo,
            filePath: message.mediaInfo.fileInfo.isLocalFile
              ? resolveLocalMediaUrl(
                  import.meta.env.BASE_URL,
                  message.mediaInfo.fileInfo.filePath
                )
              : message.mediaInfo.fileInfo.filePath,
          },
        },
      };

      switch (message.mediaInfo.metaInfo.priority) {
        case MediaAlertPriority.High: {
          setHighPriorityQueue(previous => [...previous, parsedMessage]); // Добавляем в очередь высокоприоритетных
          setMessages([]);
          break;
        }
        case MediaAlertPriority.Low:
        case MediaAlertPriority.Normal: {
          setMessages(previous => [...previous, parsedMessage]);
          break;
        }
      }
    },
    []
  );

  const remove = useCallback((message: MediaDto) => {
    setMessages(previous =>
      previous.filter(m => m.mediaInfo.id !== message.mediaInfo.id)
    );
  }, []);

  const removeHighPrior = useCallback(
    (message: MediaDto) => {
      setHighPriorityQueue(previous => {
        previous = previous.filter(
          m => m.mediaInfo.id !== message.mediaInfo.id
        );
        const newPriority = previous.some(Boolean) ? previous[0] : null;
        setCurrentHighPriority(newPriority);
        return previous;
      });
    },
    [setHighPriorityQueue]
  );

  // Эффект для обработки очереди высокоприоритетных алертов
  useEffect(() => {
    if (highPriorityQueue.length === 0 || currentHighPriority) {
      return;
    }

    // eslint-disable-next-line react-hooks/set-state-in-effect
    setCurrentHighPriority(highPriorityQueue[0]);
  }, [highPriorityQueue, currentHighPriority]);

  // Страховка на случай, если примитив не вызвал callback (например, медиа не
  // загрузилось). Примитивы снимают алерт сами по завершении, поэтому окно
  // считается по Duration, а не фиксированные 2 секунды: голосовое и видео
  // иначе обрывались бы, не доиграв, и не возвращали звук OBS.
  useEffect(() => {
    if (!currentHighPriority) {
      return;
    }

    const lifetimeMs =
      Math.max(2, currentHighPriority.mediaInfo.metaInfo.duration) * 1000 +
      5000;
    const timer = setTimeout(() => {
      reportAlertFailed(currentHighPriority, "safety-timeout");
      removeHighPrior(currentHighPriority);
    }, lifetimeMs);

    return () => clearTimeout(timer);
  }, [currentHighPriority, removeHighPrior]);

  useInjectStyles(`
    body {
    overflow: hidden;
  }
    `);

  // Подписки на события хаба оверлея.
  //
  // Раньше имена писались в нижнем регистре — «alert», «alerts» — и расходились
  // с сервером, а работали только потому, что резолвер SignalR
  // регистронезависим.
  //
  // Ветка AlertEvent — это { media: MediaPayload }, то есть объект с полем media,
  // а не сам MediaPayload. Форма MediaPayload повторяет поля MediaDto, поэтому
  // разбор сводится к разворачиванию обёртки.
  useOverlayEvent("Alert", payload => {
    const media = readMediaBranch(payload);

    if (media !== null) {
      handleAlert(
        media as unknown as MediaDto,
        readStringField(payload, "correlationId")
      );
    }
  });

  useOverlayEvent("Alerts", payload => {
    // AlertsEvent несёт список media, а не один объект.
    const list = readMediaListBranch(payload);

    if (Array.isArray(list)) {
      for (const media of list) {
        handleAlert(media as MediaDto);
      }
    }
  });

  // См. `overlaySubscribed`: эффект идёт после двух подписок выше, поэтому
  // при появлении маркера обработчики уже зарегистрированы на шине.
  useEffect(() => {
    // eslint-disable-next-line react-hooks/set-state-in-effect
    setOverlaySubscribed(true);
  }, []);

  return (
    <>
      {overlaySubscribed && (
        // Маркер готовности для сквозных тестов: гарантирует, что подписки на
        // шину уже зарегистрированы и событие, опубликованное сразу после
        // загрузки страницы, не потеряется.
        <span data-testid="pyro-alerts-ready" hidden />
      )}

      {!announced && (
        <Announce title={"PyroAlerts"} callback={() => setAnnounced(true)} />
      )}

      {/* Рендерим текущий высокоприоритетный алерт */}
      {currentHighPriority && (
        <HighPriorityAlert
          key={currentHighPriority.mediaInfo.id}
          message={currentHighPriority}
          type={currentHighPriority.mediaInfo.fileInfo.type}
          callback={() => removeHighPrior(currentHighPriority)}
        />
      )}

      {/* Рендерим обычные алерты, если нет высокоприоритетных */}
      {!currentHighPriority &&
        messages.map(messageProperties => (
          <Alert
            key={messageProperties.mediaInfo.id}
            message={messageProperties}
            remove={remove}
          />
        ))}
    </>
  );
}
