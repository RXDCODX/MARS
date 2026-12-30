import "./MediaInfoPage.scss";

import { Alert, Button, Flex } from "antd";
import { useCallback, useEffect, useMemo, useState } from "react";
import { Link, useNavigate, useParams } from "react-router-dom";

import { StateBlock } from "@/components/ui";
import { ApiMediaInfo, MediaInfoApi } from "@/shared/api";
import { MediaAlertsApi } from "@/shared/api/manual/mediaAlerts";
import { useAsyncResource } from "@/shared/hooks";
import { messageOf } from "@/shared/types/OperationResult";

import { MediaInfoPreviewCard } from "./components";
import { MediaInfoFormSections } from "./MediaInfoFormSections";
import {
  applySelectedFileToMediaInfo,
  readCreateResult,
  resolveMediaDisplayName,
  updateMediaInfoValue,
} from "./mediaInfoPageHelpers";

export const MediaInfoEditPage: React.FC = () => {
  const navigate = useNavigate();
  const { id } = useParams<{ id: string }>();
  const [alert, setAlert] = useState<ApiMediaInfo | null>(null);
  const [selectedFile, setSelectedFile] = useState<File | null>(null);
  const [previewUrl, setPreviewUrl] = useState<string | null>(null);
  const [saving, setSaving] = useState(false);
  const [launchingAlert, setLaunchingAlert] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [success, setSuccess] = useState<string | null>(null);

  const mediaInfoApi = useMemo(() => new MediaInfoApi(), []);
  const mediaAlertsApi = useMemo(() => new MediaAlertsApi(), []);

  const {
    data: loadedAlert,
    loading,
    error: loadError,
  } = useAsyncResource<ApiMediaInfo | null>(async () => {
    if (!id) {
      throw new Error("Не указан идентификатор медиа");
    }

    const response = await mediaInfoApi.mediaInfoApiDetail(id);
    if (response.data.success && response.data.data) {
      return response.data.data;
    }

    throw new Error(response.data.message ?? "Медиа не найдено");
  }, [id, mediaInfoApi]);

  useEffect(() => {
    if (loadedAlert === undefined) {
      return;
    }

    setAlert(
      loadedAlert
        ? {
            ...loadedAlert,
            metaInfo: {
              ...loadedAlert.metaInfo,
              isVoiceActivationEnabled:
                loadedAlert.metaInfo.isVoiceActivationEnabled ?? true,
            },
          }
        : null
    );
    setSelectedFile(null);
    setPreviewUrl(previous => {
      if (previous) {
        URL.revokeObjectURL(previous);
      }

      return null;
    });
  }, [loadedAlert]);

  const loadErrorText = loadError?.message ?? null;

  useEffect(
    () => () => {
      if (previewUrl) {
        URL.revokeObjectURL(previewUrl);
      }
    },
    [previewUrl]
  );

  const handleChange = useCallback((path: string, value: unknown) => {
    setAlert(previous => {
      if (!previous) {
        return previous;
      }

      return updateMediaInfoValue(previous, path, value);
    });
  }, []);

  const handleFileSelected = useCallback((file: File | null) => {
    setSelectedFile(file);

    setAlert(previous => {
      if (!previous) {
        return previous;
      }

      if (!file) {
        setPreviewUrl(previousPreview => {
          if (previousPreview) {
            URL.revokeObjectURL(previousPreview);
          }

          return null;
        });

        return previous;
      }

      setPreviewUrl(previousPreview => {
        if (previousPreview) {
          URL.revokeObjectURL(previousPreview);
        }

        return URL.createObjectURL(file);
      });

      return applySelectedFileToMediaInfo(previous, file);
    });
  }, []);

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

      if (!alert || !id) {
        return;
      }

      if (selectedFile && !alert.fileInfo.filePath.trim()) {
        setError("Укажи путь к файлу перед сохранением");
        return;
      }

      setSaving(true);

      try {
        // Как и на странице создания — через сгенерированный клиент: прямой
        // `fetch` мимоходил конверт `{ success, result, errorMessage }` и читал
        // `result.data`, которого на проводе нет. Изменения сохранялись, а
        // страница показывала «Не удалось сохранить изменения».
        const response = await mediaInfoApi.mediaInfoApiUpdate(id, {
          AlertJson: JSON.stringify(alert),
          File: selectedFile as File,
        });

        const result = readCreateResult(response.data);

        if (result.ok) {
          const saved = (response.data as { result?: ApiMediaInfo }).result;

          if (saved !== undefined) {
            setAlert(saved);
          }

          setSelectedFile(null);
          setSuccess("Изменения сохранены");
          setError(null);
        } else {
          setError(result.message);
        }
      } catch (saveError) {
        setError(
          saveError instanceof Error
            ? saveError.message
            : "Не удалось сохранить изменения"
        );
      } finally {
        setSaving(false);
      }
    },
    [alert, id, mediaInfoApi, selectedFile]
  );

  const handleLaunchAlert = useCallback(async () => {
    if (!alert || launchingAlert) {
      return;
    }

    if (selectedFile) {
      setSuccess(null);
      setError(
        "Сначала сохраните изменения: новый файл ещё не загружен на сервер"
      );
      return;
    }

    if (!(alert.fileInfo.filePath?.trim() ?? "")) {
      setSuccess(null);
      setError("У медиа не указан путь к файлу");
      return;
    }

    setLaunchingAlert(true);
    try {
      await mediaAlertsApi.sendMediaAlert(alert);
      setError(null);
      setSuccess("Алерт отправлен в /pyroalerts");
    } catch (sendError) {
      setSuccess(null);
      setError(messageOf(sendError, "Не удалось отправить алерт"));
    } finally {
      setLaunchingAlert(false);
    }
  }, [alert, launchingAlert, mediaAlertsApi, selectedFile]);

  const helpText =
    "Если выбран новый файл, он хранится в памяти клиента до сохранения. Укажи целевой путь внутри Alerts/uploaded_mems/ перед нажатием Сохранить.";

  const handleDelete = useCallback(async () => {
    if (!alert || !id) {
      return;
    }

    const confirmDelete = globalThis.confirm(
      `Удалить медиа «${resolveMediaDisplayName(alert)}»?`
    );

    if (!confirmDelete) {
      return;
    }

    setSaving(true);

    try {
      const response = await mediaInfoApi.mediaInfoApiDelete(id);
      if (response.data.success) {
        navigate("/media-info");
      } else {
        setError(response.data.message ?? "Не удалось удалить медиа");
      }
    } catch (deleteError) {
      setError(
        deleteError instanceof Error
          ? deleteError.message
          : "Не удалось удалить медиа"
      );
    } finally {
      setSaving(false);
    }
  }, [alert, id, mediaInfoApi, navigate]);

  const handleCancel = useCallback(() => {
    navigate("/media-info");
  }, [navigate]);

  if (loading) {
    return (
      <div
        className="media-info-page media-info-edit-page"
        data-testid="media-info-edit-page"
      >
        <StateBlock.Loading
          size="large"
          data-testid="loading-spinner"
          message="Загружаем карточку алерта..."
        />
      </div>
    );
  }

  if (!alert) {
    return (
      <div
        className="media-info-page media-info-edit-page"
        data-testid="media-info-edit-page"
      >
        <StateBlock.Empty description="Алерт не найден">
          <h2>Алерт не найден</h2>
          <p>Запрашиваемая запись отсутствует или была удалена.</p>
          <Link to="/media-info">
            <Button type="primary" data-testid="button-back-to-list-not-found">
              Вернуться к списку
            </Button>
          </Link>
        </StateBlock.Empty>
      </div>
    );
  }

  return (
    <div
      className="media-info-page media-info-edit-page"
      data-testid="media-info-edit-page"
    >
      <header className="media-info-header">
        <div className="header-copy">
          <h1>Карточка медиа-алерта</h1>
          <p className="header-description">
            Предпросмотр, reward-привязка и параметры поведения.
          </p>
        </div>

        <div className="header-actions">
          <Button onClick={handleCancel} data-testid="button-back">
            Назад
          </Button>
          <Button
            onClick={() => void handleLaunchAlert()}
            loading={launchingAlert}
            disabled={launchingAlert}
            data-testid="button-launch-alert"
          >
            Запустить алерт
          </Button>
          <Button
            danger
            onClick={handleDelete}
            loading={saving}
            data-testid="button-delete"
          >
            Удалить
          </Button>
        </div>
      </header>

      {(error || loadErrorText) && (
        <Alert
          type="error"
          message={`Ошибка: ${error || loadErrorText}`}
          closable
          onClose={() => setError(null)}
          style={{ marginBottom: 16 }}
          data-testid="error-alert"
        />
      )}

      {success && (
        <Alert
          type="success"
          message={success}
          closable
          onClose={() => setSuccess(null)}
          style={{ marginBottom: 16 }}
          data-testid="success-alert"
        />
      )}

      <div className="editor-layout">
        <MediaInfoPreviewCard item={alert} previewUrl={previewUrl} />

        <section className="card-shell editor-shell">
          <form className="editor-form" onSubmit={handleSubmit}>
            <div className="editor-form-header">
              <div>
                <h2>Редактирование полей</h2>
                <p>
                  Все изменения сохраняются одной операцией и сразу отражаются в
                  карточке.
                </p>
              </div>

              <Flex gap={12} wrap="wrap" className="editor-form-actions">
                <Button
                  onClick={handleGenerateRewardId}
                  data-testid="button-new-reward"
                >
                  Новый reward id
                </Button>
                <Button
                  type="primary"
                  htmlType="submit"
                  loading={saving}
                  data-testid="button-save"
                >
                  {saving ? "Сохраняем..." : "Сохранить"}
                </Button>
              </Flex>
            </div>

            <MediaInfoFormSections
              formData={alert}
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
                loading={saving}
                data-testid="button-save-footer"
              >
                {saving ? "Сохраняем..." : "Сохранить изменения"}
              </Button>
              <Button onClick={handleCancel} data-testid="button-cancel-edit">
                К списку
              </Button>
            </Flex>
          </form>
        </section>
      </div>
    </div>
  );
};
