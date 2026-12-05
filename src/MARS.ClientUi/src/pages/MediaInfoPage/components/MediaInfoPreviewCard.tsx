import { Tag } from "antd";
import { memo } from "react";

import { ApiMediaInfo, MediaType } from "@/shared/api";

import {
  formatMediaDuration,
  formatMediaRewardId,
} from "../mediaInfoPageHelpers";

export interface MediaInfoPreviewCardProps {
  item: ApiMediaInfo;
  previewUrl?: string | null;
}

export const MediaInfoPreviewCard: React.FC<MediaInfoPreviewCardProps> = ({
  item,
  previewUrl,
}) => {
  const fileUrl = previewUrl ?? `/api/MediaInfoApi/${item.id}/file`;

  const previewKind =
    item.fileInfo.type === MediaType.Image ||
    item.fileInfo.type === MediaType.Gif
      ? "image"
      : item.fileInfo.type === MediaType.Audio
        ? "audio"
        : item.fileInfo.type === MediaType.Video
          ? "video"
          : "unsupported";

  return (
    <section
      className="preview-card card-shell"
      aria-label="Предпросмотр медиа"
    >
      <div className="preview-card-header">
        <div>
          <p className="eyebrow">Сам алерт</p>
          <h2>{item.metaInfo.displayName || "Без названия"}</h2>
          <p className="preview-subtitle">
            {item.fileInfo.filePath || "Путь к файлу не указан"}
          </p>
        </div>

        <div className="preview-badges">
          <Tag
            color={
              item.metaInfo.priority === "High"
                ? "red"
                : item.metaInfo.priority === "Low"
                  ? "default"
                  : "blue"
            }
          >
            {item.metaInfo.priority}
          </Tag>
          <Tag color="cyan">{item.fileInfo.type}</Tag>
          {item.metaInfo.isFreezeRequired && <Tag color="orange">Freeze</Tag>}
        </div>
      </div>

      <div className="preview-stage">
        {previewKind === "image" && (
          <img
            className="preview-media"
            src={fileUrl}
            alt={item.metaInfo.displayName}
          />
        )}

        {previewKind === "audio" && (
          <audio
            className="preview-media preview-audio"
            controls
            src={fileUrl}
          />
        )}

        {previewKind === "video" && (
          <video
            className="preview-media preview-video"
            controls
            src={fileUrl}
          />
        )}

        {previewKind === "unsupported" && (
          <div className="preview-empty">
            <h3>Неподдерживаемый формат</h3>
            <p>{item.fileInfo.type}</p>
          </div>
        )}
      </div>

      <div className="preview-meta-grid">
        <div className="meta-chip">
          <span>Файл</span>
          <strong>{item.fileInfo.fileName || "Не указан"}</strong>
        </div>
        <div className="meta-chip">
          <span>Длительность</span>
          <strong>{formatMediaDuration(item.metaInfo.duration)}</strong>
        </div>
        <div className="meta-chip">
          <span>Reward</span>
          <strong>{formatMediaRewardId(item.metaInfo.twitchGuid)}</strong>
        </div>
        <div className="meta-chip">
          <span>Баллы</span>
          <strong>{item.metaInfo.twitchPointsCost}</strong>
        </div>
      </div>

      <div className="preview-description">
        <p>{item.textInfo.text || "Описание алерта не заполнено"}</p>
      </div>
    </section>
  );
};

export default memo(MediaInfoPreviewCard);
