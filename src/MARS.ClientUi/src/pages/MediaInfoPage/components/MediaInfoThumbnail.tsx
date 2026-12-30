/* eslint-disable unicorn/filename-case -- каталог страницы назван по компоненту, как остальные страницы */
import {
  FileImageOutlined,
  FileOutlined,
  SoundOutlined,
  VideoCameraOutlined,
} from "@ant-design/icons";
import { memo, useEffect, useRef, useState } from "react";

import { ApiMediaInfo, MediaType } from "@/shared/api";

import { resolveMediaDisplayName } from "../mediaInfoPageHelpers";

export interface MediaInfoThumbnailProperties {
  item: ApiMediaInfo;
}

type ThumbnailKind = "image" | "video" | "audio" | "other";

function getThumbnailKind(type: MediaType): ThumbnailKind {
  if (type === MediaType.Image || type === MediaType.Gif) {
    return "image";
  }

  if (type === MediaType.Video) {
    return "video";
  }

  if (type === MediaType.Audio || type === MediaType.Voice) {
    return "audio";
  }

  return "other";
}

function getThumbnailUrl(item: ApiMediaInfo): string {
  const filePath = item.fileInfo.filePath?.trim() ?? "";

  if (item.fileInfo.isLocalFile === false && /^https?:\/\//i.test(filePath)) {
    return filePath;
  }

  return `/api/MediaInfoApi/${item.id}/file`;
}

function FallbackIcon({ kind }: { kind: ThumbnailKind }) {
  if (kind === "image") {
    return <FileImageOutlined />;
  }

  if (kind === "video") {
    return <VideoCameraOutlined />;
  }

  if (kind === "audio") {
    return <SoundOutlined />;
  }

  return <FileOutlined />;
}

const MediaInfoThumbnailContent: React.FC<MediaInfoThumbnailProperties> = ({
  item,
}) => {
  const kind = getThumbnailKind(item.fileInfo.type);
  const [failed, setFailed] = useState(false);
  const [isVisible, setIsVisible] = useState(
    () => typeof IntersectionObserver === "undefined"
  );
  const containerReference = useRef<HTMLDivElement>(null);

  useEffect(() => {
    if (kind !== "video" || isVisible || failed) {
      return;
    }

    const node = containerReference.current;
    if (!node) {
      return;
    }

    const observer = new IntersectionObserver(
      entries => {
        if (entries.every(entry => !entry.isIntersecting)) {
          return;
        }

        observer.unobserve(node);
        observer.disconnect();
        setIsVisible(true);
      },
      { rootMargin: "180px" }
    );
    observer.observe(node);

    return () => observer.disconnect();
  }, [failed, isVisible, kind]);

  const url = getThumbnailUrl(item);
  const fallback = failed || kind === "audio" || kind === "other";

  return (
    <div
      className="media-thumbnail"
      data-testid={`media-thumbnail-${item.id}`}
      ref={containerReference}
    >
      {fallback ? (
        <span
          className="media-thumbnail-icon"
          data-testid={`media-thumbnail-icon-${item.id}`}
          aria-hidden="true"
        >
          <FallbackIcon kind={kind} />
        </span>
      ) : kind === "image" ? (
        <img
          className="media-thumbnail-media"
          src={url}
          alt={resolveMediaDisplayName(item)}
          loading="lazy"
          onError={() => setFailed(true)}
          data-testid={`media-thumbnail-image-${item.id}`}
        />
      ) : isVisible ? (
        <video
          className="media-thumbnail-media"
          src={`${url}#t=0.1`}
          muted
          playsInline
          preload="metadata"
          onError={() => setFailed(true)}
          data-testid={`media-thumbnail-video-${item.id}`}
        />
      ) : undefined}
    </div>
  );
};

export const MediaInfoThumbnail: React.FC<MediaInfoThumbnailProperties> = ({
  item,
}) => (
  <MediaInfoThumbnailContent
    key={`${item.id}:${item.fileInfo.filePath ?? ""}:${item.fileInfo.type}`}
    item={item}
  />
);

export default memo(MediaInfoThumbnail);
