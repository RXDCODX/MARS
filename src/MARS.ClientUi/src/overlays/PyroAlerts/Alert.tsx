import { useCallback, useEffect } from "react";

import { MediaDto, MediaType } from "@/shared/api";

import { reportAlertPlayed, reportAlertStarted } from "./ack/alertAck";
import { Audio, Image, Video, Voice } from "./Primitive";
import TelegramSticker from "./Primitive/TelegramSticker";

interface Properties {
  message?: MediaDto;
  remove: (message: MediaDto) => void;
}

export default function Alert(messageProperties: Properties) {
  const message = messageProperties.message;

  if (!message) {
    throw new Error("Message is required");
  }

  const { fileInfo } = message.mediaInfo;

  useEffect(() => {
    reportAlertStarted(message);
  }, [message]);

  const callback = useCallback(() => {
    reportAlertPlayed(message);
    messageProperties.remove(message);
  }, [message, messageProperties]);

  switch (fileInfo.type) {
    case MediaType.Image:
    case MediaType.Gif: {
      return (
        <Image
          key={message.mediaInfo.id}
          mediaInfo={message}
          callBack={callback}
        />
      );
    }
    case MediaType.Video: {
      return (
        <Video
          key={message.mediaInfo.id}
          MediaInfo={message}
          callback={callback}
        />
      );
    }
    case MediaType.Audio: {
      return (
        <Audio
          key={message.mediaInfo.id}
          mediaInfo={message}
          callback={callback}
        />
      );
    }
    case MediaType.Voice: {
      return (
        <Voice
          key={message.mediaInfo.id}
          mediaInfo={message}
          callback={callback}
        />
      );
    }
    case MediaType.TelegramSticker: {
      return (
        <TelegramSticker
          key={message.mediaInfo.id}
          mediaInfo={message}
          callBack={callback}
        />
      );
    }
    default: {
      return null;
    }
  }
}
