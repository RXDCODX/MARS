import { Fragment, memo, useEffect } from "react";

import { parseEmoteSegments } from "@/shared/emotes/emoteText";
import useEmotesStore from "@/shared/stores/emotesStore";

export interface EmoteTextProps {
  text?: string | null;
  className?: string;
  emoteClassName?: string;
}

const EmoteTextComponent = ({
  text,
  className,
  emoteClassName = "emote",
}: EmoteTextProps) => {
  const emotes = useEmotesStore(state => state.emotes);
  const ensureLoaded = useEmotesStore(state => state.ensureLoaded);

  useEffect(() => {
    void ensureLoaded();
  }, [ensureLoaded]);

  if (!text) {
    return null;
  }

  if (emotes.size === 0) {
    return <>{text}</>;
  }

  const content = parseEmoteSegments(text, emotes).map((segment, index) =>
    segment.type === "emote" ? (
      <img
        key={`${index}-${segment.emote.provider}-${segment.emote.emoteId}`}
        className={emoteClassName}
        src={segment.emote.imageUrl}
        alt={segment.emote.name}
        title={segment.emote.name}
        loading="lazy"
        decoding="async"
        draggable={false}
      />
    ) : (
      <Fragment key={index}>{segment.content}</Fragment>
    )
  );

  return className ? (
    <span className={className}>{content}</span>
  ) : (
    <>{content}</>
  );
};

export const EmoteText = memo(EmoteTextComponent);

export default EmoteText;
