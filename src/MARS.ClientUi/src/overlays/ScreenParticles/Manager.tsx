import { useCallback, useState } from "react";

import { ChatMessage } from "@/shared/api";
import { TelegramusMakeScreenParticlesCreateParamsParticlesEnum } from "@/shared/api/";
import { readStringField } from "@/shared/api/realtime/overlayPayload";
import { useOverlayEvent } from "@/shared/api/realtime/useOverlayEvent";

import { Confettyv2 } from "./Confetty";
import EmojiParticles from "./EmojiParticles";
import Firework from "./Firework";

interface base {
  id: number;
}

interface particles extends base {
  type: TelegramusMakeScreenParticlesCreateParamsParticlesEnum;
}

interface emojis extends base {
  input: string | ChatMessage;
}

export default function Manager() {
  const [count, setCount] = useState<number>(0);
  const [messages, setMessages] = useState<particles[]>([]);
  const [emojis, setEmojis] = useState<emojis[]>([]);

  useOverlayEvent("MakeScreenParticles", payload => {
    // Сервер шлёт `ScreenParticlesEvent { Particles }` — на проводе
    // `{ particles: "Confetty" | "Fireworks" }`.
    const decoded = readStringField(payload, "particles") as
      | TelegramusMakeScreenParticlesCreateParamsParticlesEnum
      | undefined;

    if (decoded === undefined) {
      return;
    }

    const newMessage = { type: decoded, id: count };
    setCount(count + 1);
    setMessages(previous => [...previous, newMessage]);
  });

  useOverlayEvent("MakeScreenEmojisParticles", payload => {
    // Сервер шлёт `ScreenEmojisParticlesEvent { Message }` — на проводе
    // `{ message: "..." }` (текст сообщения), а не объект ChatMessage.
    const decoded = readStringField(payload, "message");

    if (decoded === undefined) {
      return;
    }

    const newMessage = { input: decoded, id: count };
    setCount(count + 1);
    setEmojis(previous => [...previous, newMessage]);
  });

  const removeMessage = useCallback((id: number) => {
    setMessages(previous => previous.filter(message => message.id !== id));
  }, []);

  const removeEmoji = useCallback((id: number) => {
    setEmojis(previous => previous.filter(message => message.id !== id));
  }, []);

  return (
    <>
      {messages.length > 0 &&
        messages.map(message => {
          switch (message.type) {
            case TelegramusMakeScreenParticlesCreateParamsParticlesEnum.Confetty: {
              return (
                <Confettyv2
                  key={message.id}
                  callback={() => removeMessage(message.id)}
                />
              );
            }
            case TelegramusMakeScreenParticlesCreateParamsParticlesEnum.Fireworks: {
              return (
                <Firework
                  key={message.id}
                  callback={() => removeMessage(message.id)}
                />
              );
            }
          }
        })}
      {emojis.length > 0 &&
        emojis.map(message => (
          <EmojiParticles
            key={message.id}
            input={message.input}
            callback={() => removeEmoji(message.id)}
          />
        ))}
    </>
  );
}
