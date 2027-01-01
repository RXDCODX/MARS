import "./MediaInfoPage.scss";

import { Button, message, Modal, notification } from "antd";
import { useCallback, useEffect, useMemo, useRef, useState } from "react";
import { Link, useNavigate, useParams } from "react-router-dom";

import { StateBlock } from "@/components/ui";
import { ApiMediaInfo, MediaAlerts, MediaInfoApi } from "@/shared/api";
import { useAsyncResource } from "@/shared/hooks";
import { messageOf } from "@/shared/types/OperationResult";

import { MediaInfoPreviewCard } from "./components";
import { MediaInfoFormSections } from "./MediaInfoFormSections";
import {
  applySelectedFileToMediaInfo,
  type MediaInfoFieldErrors,
  type MediaInfoFieldPath,
  mediaInfoRequiredFields,
  normalizeMediaInfo,
  readCreateResult,
  resolveMediaDisplayName,
  updateMediaInfoValue,
  validateMediaInfo,
} from "./mediaInfoPageHelpers";
import { mediaInfoSectionLinks } from "./mediaInfoSections";

const helpText =
  "Если выбран новый файл, он хранится в памяти клиента до сохранения. Укажи целевой путь внутри Alerts/uploaded_mems/ перед нажатием Сохранить.";

const showSuccessToast = (text: string) => {
  void message.success(<span role="status">{text}</span>);
};

const showErrorToast = (text: string) => {
  notification.error({
    message: `Ошибка: ${text}`,
    duration: 0,
    closable: true,
  });
};

const focusElementById = (id: string) => {
  document.querySelector<HTMLElement>(`#${id}`)?.focus();
};

const focusFirstInvalidField = (errors: MediaInfoFieldErrors) => {
  const first = mediaInfoRequiredFields.find(field => errors[field.path]);
  if (first) {
    focusElementById(first.testId);
  }
};

export const MediaInfoEditPage: React.FC = () => {
  const navigate = useNavigate();
  const { id } = useParams<{ id: string }>();
  const [alert, setAlert] = useState<ApiMediaInfo | null>(null);
  const [savedAlert, setSavedAlert] = useState<ApiMediaInfo | null>(null);
  const [selectedFile, setSelectedFile] = useState<File | null>(null);
  const [previewUrl, setPreviewUrl] = useState<string | null>(null);
  const [saving, setSaving] = useState(false);
  const [launchingAlert, setLaunchingAlert] = useState(false);
  const [fieldErrors, setFieldErrors] = useState<MediaInfoFieldErrors>({});
  const [leaveOpen, setLeaveOpen] = useState(false);
  const [deleteOpen, setDeleteOpen] = useState(false);
  const [launchOpen, setLaunchOpen] = useState(false);
  const pendingFocusRef = useRef<string | null>(null);

  const mediaInfoApi = useMemo(() => new MediaInfoApi(), []);
  const mediaAlertsApi = useMemo(() => new MediaAlerts(), []);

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

    const normalized = loadedAlert ? normalizeMediaInfo(loadedAlert) : null;
    setAlert(normalized);
    setSavedAlert(normalized);
    setSelectedFile(null);
    setFieldErrors({});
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

  const dirty = useMemo(() => {
    if (!alert) {
      return false;
    }

    if (selectedFile) {
      return true;
    }

    return (
      savedAlert === null ||
      JSON.stringify(alert) !== JSON.stringify(savedAlert)
    );
  }, [alert, savedAlert, selectedFile]);

  useEffect(() => {
    if (!dirty) {
      return;
    }

    const handleBeforeUnload = (event: BeforeUnloadEvent) => {
      event.preventDefault();
      event.returnValue = "";
    };

    window.addEventListener("beforeunload", handleBeforeUnload);
    return () => window.removeEventListener("beforeunload", handleBeforeUnload);
  }, [dirty]);

  const clearFieldErrors = useCallback((paths: MediaInfoFieldPath[]) => {
    setFieldErrors(previous => {
      if (paths.every(path => previous[path] === undefined)) {
        return previous;
      }

      const next = { ...previous };
      for (const path of paths) {
        delete next[path];
      }

      return next;
    });
  }, []);

  const handleChange = useCallback(
    (path: string, value: unknown) => {
      setAlert(previous => {
        if (!previous) {
          return previous;
        }

        return updateMediaInfoValue(previous, path, value);
      });
      clearFieldErrors([path as MediaInfoFieldPath]);
    },
    [clearFieldErrors]
  );

  const handleFileSelected = useCallback(
    (file: File | null) => {
      setSelectedFile(file);
      clearFieldErrors([
        "fileInfo.fileName",
        "fileInfo.extension",
        "metaInfo.displayName",
      ]);
      setPreviewUrl(previousPreview => {
        if (previousPreview) {
          URL.revokeObjectURL(previousPreview);
        }

        return file ? URL.createObjectURL(file) : null;
      });

      if (file) {
        setAlert(previous =>
          previous ? applySelectedFileToMediaInfo(previous, file) : previous
        );
      }
    },
    [clearFieldErrors]
  );

  const handleGenerateRewardId = useCallback(() => {
    handleChange("metaInfo.twitchGuid", crypto.randomUUID());
  }, [handleChange]);

  const handleClearRewardId = useCallback(() => {
    handleChange("metaInfo.twitchGuid", undefined);
    handleChange("metaInfo.twitchPointsCost", 0);
  }, [handleChange]);

  const saveAlert = useCallback(async (): Promise<ApiMediaInfo | null> => {
    if (!alert || !id) {
      return null;
    }

    const errors = validateMediaInfo(alert);
    if (Object.keys(errors).length > 0) {
      setFieldErrors(errors);
      focusFirstInvalidField(errors);
      return null;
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

      if (!result.ok) {
        showErrorToast(result.message);
        return null;
      }

      const current = response.data as { result?: ApiMediaInfo };
      const saved = normalizeMediaInfo(current.result ?? alert);

      setAlert(saved);
      setSavedAlert(saved);
      setFieldErrors({});
      setSelectedFile(null);
      setPreviewUrl(previous => {
        if (previous) {
          URL.revokeObjectURL(previous);
        }

        return null;
      });
      showSuccessToast("Изменения сохранены");
      return saved;
    } catch (saveError) {
      showErrorToast(
        saveError instanceof Error
          ? saveError.message
          : "Не удалось сохранить изменения"
      );
      return null;
    } finally {
      setSaving(false);
    }
  }, [alert, id, mediaInfoApi, selectedFile]);

  const handleSubmit = useCallback(
    (event: React.FormEvent<HTMLFormElement>) => {
      event.preventDefault();
      void saveAlert();
    },
    [saveAlert]
  );

  const launchAlert = useCallback(
    async (item: ApiMediaInfo) => {
      if (!item.fileInfo.filePath?.trim()) {
        setFieldErrors(previous => ({
          ...previous,
          "fileInfo.filePath": "Укажи путь к файлу, чтобы запустить алерт",
        }));
        focusElementById("input-file-path");
        return;
      }

      setLaunchingAlert(true);
      try {
        await mediaAlertsApi.alertsMediaAlertsCreate(item);
        showSuccessToast("Алерт отправлен в /pyroalerts");
      } catch (sendError) {
        showErrorToast(messageOf(sendError, "Не удалось отправить алерт"));
      } finally {
        setLaunchingAlert(false);
      }
    },
    [mediaAlertsApi]
  );

  const handleLaunchClick = useCallback(() => {
    if (!alert || launchingAlert) {
      return;
    }

    if (dirty) {
      setLaunchOpen(true);
      return;
    }

    void launchAlert(alert);
  }, [alert, dirty, launchAlert, launchingAlert]);

  const handleSaveAndLaunch = useCallback(async () => {
    if (!alert) {
      return;
    }

    setLaunchOpen(false);
    const errors = validateMediaInfo(alert);
    if (Object.keys(errors).length > 0) {
      setFieldErrors(errors);
      pendingFocusRef.current =
        mediaInfoRequiredFields.find(field => errors[field.path])?.testId ??
        null;
      return;
    }

    const saved = await saveAlert();
    if (saved) {
      await launchAlert(saved);
    }
  }, [alert, launchAlert, saveAlert]);

  const handleBack = useCallback(() => {
    if (dirty) {
      setLeaveOpen(true);
      return;
    }

    navigate("/media-info");
  }, [dirty, navigate]);

  const handleLeaveConfirm = useCallback(() => {
    setLeaveOpen(false);
    navigate("/media-info");
  }, [navigate]);

  const handleDeleteConfirm = useCallback(async () => {
    if (!alert || !id || saving) {
      return;
    }

    setSaving(true);

    try {
      const response = await mediaInfoApi.mediaInfoApiDelete(id);
      if (response.data.success) {
        setDeleteOpen(false);
        navigate("/media-info");
        return;
      }

      setDeleteOpen(false);
      showErrorToast(response.data.message ?? "Не удалось удалить медиа");
    } catch (deleteError) {
      setDeleteOpen(false);
      showErrorToast(
        deleteError instanceof Error
          ? deleteError.message
          : "Не удалось удалить медиа"
      );
    } finally {
      setSaving(false);
    }
  }, [alert, id, mediaInfoApi, navigate, saving]);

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
          <p>
            {loadErrorText ??
              "Запрашиваемая запись отсутствует или была удалена."}
          </p>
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
      <a className="skip-link" href="#media-info-section-basic">
        Перейти к форме
      </a>

      <header className="media-info-header">
        <div className="header-copy">
          <h1>Карточка медиа-алерта</h1>
          <p className="header-description">
            Предпросмотр, reward-привязка и параметры поведения.
          </p>
        </div>

        {dirty && (
          <span
            className="dirty-indicator"
            role="status"
            data-testid="dirty-indicator"
          >
            Есть несохранённые изменения
          </span>
        )}
      </header>

      <form
        id="media-info-form"
        className="editor-form"
        onSubmit={handleSubmit}
        noValidate
      >
        <div className="editor-layout editor-layout-edit">
          <aside className="editor-sidebar">
            <MediaInfoPreviewCard item={alert} previewUrl={previewUrl} />

            <nav className="section-nav" aria-label="Разделы формы">
              <ol className="section-nav-list">
                {mediaInfoSectionLinks.map(link => (
                  <li key={link.id}>
                    <a href={`#${link.id}`}>{link.label}</a>
                  </li>
                ))}
              </ol>
            </nav>
          </aside>

          <section className="card-shell editor-shell">
            <div className="editor-form-header">
              <div>
                <h2>Редактирование полей</h2>
                <p>
                  Все изменения сохраняются одной операцией и сразу отражаются в
                  карточке.
                </p>
              </div>
            </div>

            <MediaInfoFormSections
              formData={alert}
              onChange={handleChange}
              onGenerateRewardId={handleGenerateRewardId}
              onClearRewardId={handleClearRewardId}
              onFileSelected={handleFileSelected}
              helpText={helpText}
              fieldErrors={fieldErrors}
            />
          </section>
        </div>

        <div
          className="edit-action-bar"
          role="region"
          aria-label="Действия с медиа"
        >
          <div className="edit-action-bar-group">
            <Button onClick={handleBack} data-testid="button-back">
              К списку
            </Button>
            <Button
              danger
              onClick={() => setDeleteOpen(true)}
              disabled={saving}
              data-testid="button-delete"
            >
              Удалить
            </Button>
          </div>

          <div className="edit-action-bar-group">
            <Button
              onClick={handleLaunchClick}
              loading={launchingAlert}
              disabled={launchingAlert || saving}
              data-testid="button-launch-alert"
            >
              Запустить алерт
            </Button>
            <Button
              type="primary"
              htmlType="submit"
              loading={saving}
              data-testid="button-save"
            >
              {saving ? "Сохраняем..." : "Сохранить"}
            </Button>
          </div>
        </div>
      </form>

      <Modal
        className="media-info-dialog"
        open={deleteOpen}
        title="Удалить медиа?"
        onCancel={() => {
          if (!saving) {
            setDeleteOpen(false);
          }
        }}
        footer={
          <>
            <Button onClick={() => setDeleteOpen(false)} disabled={saving}>
              Отмена
            </Button>
            <Button
              danger
              loading={saving}
              onClick={() => void handleDeleteConfirm()}
            >
              Удалить
            </Button>
          </>
        }
      >
        <p>
          Медиа «{resolveMediaDisplayName(alert)}» будет удалено без возможности
          восстановления.
        </p>
      </Modal>

      <Modal
        className="media-info-dialog"
        open={leaveOpen}
        title="Есть несохранённые изменения"
        onCancel={() => setLeaveOpen(false)}
        footer={
          <>
            <Button onClick={() => setLeaveOpen(false)}>Остаться</Button>
            <Button danger onClick={handleLeaveConfirm}>
              Выйти без сохранения
            </Button>
          </>
        }
      >
        <p>Изменения не сохранены. Если выйти со страницы, они пропадут.</p>
      </Modal>

      <Modal
        className="media-info-dialog"
        open={launchOpen}
        title="Есть несохранённые изменения"
        afterClose={() => {
          if (pendingFocusRef.current) {
            focusElementById(pendingFocusRef.current);
            pendingFocusRef.current = null;
          }
        }}
        onCancel={() => setLaunchOpen(false)}
        footer={
          <>
            <Button onClick={() => setLaunchOpen(false)}>Отмена</Button>
            <Button
              type="primary"
              loading={saving}
              onClick={() => void handleSaveAndLaunch()}
            >
              Сохранить и запустить
            </Button>
          </>
        }
      >
        <p>
          Чтобы запустить алерт с актуальными данными, сначала сохраните
          изменения. После сохранения алерт отправится автоматически.
        </p>
      </Modal>
    </div>
  );
};
