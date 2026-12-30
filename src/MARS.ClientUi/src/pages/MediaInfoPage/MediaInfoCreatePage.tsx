import "./MediaInfoPage.scss";

import { Alert, Button, Flex, Tag } from "antd";
import { useCallback, useEffect, useMemo, useState } from "react";
import { Link, useNavigate } from "react-router-dom";

import { ApiMediaInfo, MediaType } from "@/shared/api";
import { MediaInfoApi } from "@/shared/api/http-clients/MediaInfoApi";

import { MediaInfoFormSections } from "./MediaInfoFormSections";
import {
  applySelectedFileToMediaInfo,
  createDefaultMediaInfo,
  readCreateResult,
  resolveMediaDisplayName,
  updateMediaInfoValue,
} from "./mediaInfoPageHelpers";

export const MediaInfoCreatePage: React.FC = () => {
  const navigate = useNavigate();
  const mediaInfoApi = useMemo(() => new MediaInfoApi(), []);
  const [formData, setFormData] = useState<ApiMediaInfo>(() =>
    createDefaultMediaInfo()
  );
  const [selectedFile, setSelectedFile] = useState<File | null>(null);
  const [previewUrl, setPreviewUrl] = useState<string | null>(null);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const handleChange = useCallback((path: string, value: unknown) => {
    setFormData(previous => updateMediaInfoValue(previous, path, value));
  }, []);

  const handleFileSelected = useCallback((file: File | null) => {
    setSelectedFile(file);
    setPreviewUrl(previous => {
      if (previous) {
        URL.revokeObjectURL(previous);
      }

      return file ? URL.createObjectURL(file) : null;
    });

    if (!file) {
      return;
    }

    setFormData(previous => applySelectedFileToMediaInfo(previous, file));
  }, []);

  useEffect(
    () => () => {
      if (previewUrl) {
        URL.revokeObjectURL(previewUrl);
      }
    },
    [previewUrl]
  );

  const handleGenerateRewardId = useCallback(() => {
    handleChange("metaInfo.twitchGuid", crypto.randomUUID());
  }, [handleChange]);

  const handleClearRewardId = useCallback(() => {
    handleChange("metaInfo.twitchGuid", undefined);
    handleChange("metaInfo.twitchPointsCost", 0);
  }, [handleChange]);

  const handleSubmit = useCallback(
    async (event: React.FormEvent<HTMLFormElement>) => {
      event.preventDefault();

      if (selectedFile && !formData.fileInfo.filePath.trim()) {
        setError("Укажи путь к файлу перед сохранением");
        return;
      }

      setLoading(true);

      try {
        // Запись идёт через сгенерированный клиент, а не через `fetch`.
        // Конверт `{ success, result, errorMessage }` разворачивает транспорт
        // один раз для всех вызовов; прямой `fetch` его мимоходил, и страница
        // читала `result.data`, которого на проводе нет. Запись проходила, а
        // пользователь видел «Не удалось создать медиа».
        const response = await mediaInfoApi.mediaInfoApiCreate({
          AlertJson: JSON.stringify(formData),
          File: selectedFile as File,
        });

        const result = readCreateResult(response.data);

        if (result.ok) {
          setError(null);
          navigate(`/media-info/edit/${result.id}`);
        } else {
          setError(result.message);
        }
      } catch (createError) {
        setError(
          createError instanceof Error
            ? createError.message
            : "Не удалось создать медиа"
        );
      } finally {
        setLoading(false);
      }
    },
    [formData, mediaInfoApi, navigate, selectedFile]
  );

  const helpText =
    "Выбранный файл хранится в памяти клиента до сохранения. Укажи целевой путь внутри Alerts/uploaded_mems/ перед нажатием Создать.";

  return (
    <div
      className="media-info-page media-info-create-page"
      data-testid="media-info-create-page"
    >
      <header className="media-info-header">
        <div className="header-copy">
          <h1>Создание MediaInfo</h1>
          <p className="header-description">
            Заполните карточку алерта. После сохранения откроется
            редактирование.
          </p>
        </div>

        <div className="header-actions">
          <Link to="/media-info">
            <Button data-testid="button-back-to-list">К списку</Button>
          </Link>
        </div>
      </header>

      {error && (
        <Alert
          type="error"
          message={`Ошибка: ${error}`}
          closable
          onClose={() => setError(null)}
          style={{ marginBottom: 16 }}
          data-testid="error-alert"
        />
      )}

      <div className="editor-layout">
        <section className="preview-card card-shell">
          <div className="preview-card-header">
            <div>
              <h2>{resolveMediaDisplayName(formData)}</h2>
              <p className="preview-subtitle">
                {formData.fileInfo.filePath || "Путь к файлу не указан"}
              </p>
            </div>

            <div className="preview-badges">
              <Tag
                color={
                  formData.metaInfo.priority === "High" ? "red" : undefined
                }
              >
                {formData.metaInfo.priority}
              </Tag>
              <Tag>{formData.fileInfo.type}</Tag>
              {formData.metaInfo.isFreezeRequired && <Tag>Freeze</Tag>}
            </div>
          </div>

          <div className="preview-stage">
            {(() => {
              const filePath = previewUrl || formData.fileInfo.filePath;
              const type = formData.fileInfo.type;
              if (type === MediaType.Image || type === MediaType.Gif) {
                return filePath ? (
                  <img
                    className="preview-media"
                    src={filePath}
                    alt={resolveMediaDisplayName(formData)}
                  />
                ) : (
                  <div className="preview-empty">
                    <h3>Нет изображения для предпросмотра</h3>
                  </div>
                );
              }

              if (type === MediaType.Audio) {
                return filePath ? (
                  <audio
                    className="preview-media preview-audio"
                    controls
                    src={filePath}
                  />
                ) : (
                  <div className="preview-empty">
                    <h3>Нет аудио для предпросмотра</h3>
                  </div>
                );
              }

              if (type === MediaType.Video) {
                return filePath ? (
                  <video
                    className="preview-media preview-video"
                    controls
                    src={filePath}
                  />
                ) : (
                  <div className="preview-empty">
                    <h3>Нет видео для предпросмотра</h3>
                  </div>
                );
              }

              return (
                <div className="preview-empty">
                  <h3>Неподдерживаемый формат</h3>
                  <p>{formData.fileInfo.type}</p>
                </div>
              );
            })()}
          </div>

          <div className="preview-meta-grid">
            <div className="meta-chip">
              <span>Файл</span>
              <strong>{formData.fileInfo.fileName || "Не указан"}</strong>
            </div>
            <div className="meta-chip">
              <span>Длительность</span>
              <strong>{formData.metaInfo.duration}s</strong>
            </div>
            <div className="meta-chip">
              <span>Reward</span>
              <strong>{formData.metaInfo.twitchGuid ?? "Не привязана"}</strong>
            </div>
            <div className="meta-chip">
              <span>Баллы</span>
              <strong>{formData.metaInfo.twitchPointsCost}</strong>
            </div>
          </div>

          <div className="preview-description">
            <p>{formData.textInfo.text || "Описание алерта не заполнено"}</p>
          </div>
        </section>

        <section className="card-shell editor-shell">
          <form className="editor-form" onSubmit={handleSubmit}>
            <div className="editor-form-header">
              <div>
                <h2>Карточка алерта</h2>
                <p>
                  Заполняй данные последовательно. Reward ID можно создать прямо
                  здесь.
                </p>
              </div>

              <Flex gap={12} wrap="wrap" className="editor-form-actions">
                <Button
                  type="primary"
                  htmlType="submit"
                  loading={loading}
                  data-testid="button-submit-create"
                >
                  Создать запись
                </Button>
              </Flex>
            </div>

            <MediaInfoFormSections
              formData={formData}
              onChange={handleChange}
              onGenerateRewardId={handleGenerateRewardId}
              onClearRewardId={handleClearRewardId}
              onFileSelected={handleFileSelected}
              helpText={helpText}
              previewUrl={previewUrl}
            />

            <Flex
              gap={12}
              wrap="wrap"
              justify="flex-end"
              className="editor-footer-actions"
            >
              <Button
                type="primary"
                htmlType="submit"
                loading={loading}
                data-testid="button-submit-create-footer"
              >
                {loading ? "Создаём..." : "Создать"}
              </Button>
              <Link to="/media-info">
                <Button data-testid="button-cancel-create">Отмена</Button>
              </Link>
            </Flex>
          </form>
        </section>
      </div>
    </div>
  );
};
