import { useCallback, useEffect, useRef, useState } from "react";

export interface DemoFeedback {
  kind: "success" | "error" | "info";
  message: string;
}

const RANDOM_MESSAGES = [
  "Привет всем! Как дела?",
  "Не забудьте подписаться на канал!",
  "Спасибо за поддержку!",
  "Сегодня отличный день для стрима!",
  "Донатеры - вы лучшие!",
  "Нажмите на колокольчик!",
  "Лайк за старания!",
  "Комментарий для алгоритма!",
] as const;

const EMOTE_MESSAGES = [
  "Kappa это круто!",
  "PogChamp момент!",
  "FeelsGoodMan",
  "monkaS",
  "LUL",
  "PepeHands",
] as const;

const dispatchBillboardMessage = (message: string) => {
  globalThis.dispatchEvent(new CustomEvent("AutoMessage", { detail: message }));
};

/**
 * Логика демо-страницы билборда: отправка сообщений через то же событие
 * `AutoMessage`, на которое подписан оверлей. Таймеры серий очищаются при
 * размонтировании страницы, чтобы сообщения не «догоняли» уже закрытую вкладку.
 */
export const useBillboardDemo = () => {
  const [testMessage, setTestMessage] = useState("");
  const [feedback, setFeedback] = useState<DemoFeedback | null>(null);
  const timersReference = useRef<ReturnType<typeof setTimeout>[]>([]);

  useEffect(
    () => () => {
      for (const timer of timersReference.current) {
        clearTimeout(timer);
      }
      timersReference.current = [];
    },
    []
  );

  const sendTestMessage = useCallback(() => {
    const message = testMessage.trim();
    if (!message) {
      setFeedback({
        kind: "error",
        message: "Введите тестовое сообщение, прежде чем отправлять",
      });
      return;
    }

    dispatchBillboardMessage(message);
    setTestMessage("");
    setFeedback({
      kind: "success",
      message: "Сообщение отправлено на билборд",
    });
  }, [testMessage]);

  const sendSeries = useCallback((messages: readonly string[]) => {
    for (const [index, message] of messages.entries()) {
      const timer = setTimeout(() => {
        dispatchBillboardMessage(message);
      }, index * 2000);
      timersReference.current.push(timer);
    }

    setFeedback({
      kind: "success",
      message: `Запущена серия из ${messages.length} сообщений`,
    });
  }, []);

  const sendRandomMessages = useCallback(
    () => sendSeries(RANDOM_MESSAGES),
    [sendSeries]
  );

  const sendEmoteMessages = useCallback(
    () => sendSeries(EMOTE_MESSAGES),
    [sendSeries]
  );

  return {
    testMessage,
    setTestMessage,
    feedback,
    sendTestMessage,
    sendRandomMessages,
    sendEmoteMessages,
  };
};
