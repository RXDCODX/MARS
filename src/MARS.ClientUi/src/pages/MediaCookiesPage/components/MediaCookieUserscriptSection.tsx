import { Modal } from "antd";
import { useCallback, useEffect, useMemo, useRef, useState } from "react";

import { Button } from "@/components/ui";
import type {
  CookieUserscriptDocumentDto,
  CookieUserscriptRevisionDto,
  YouTubeCookiesApi,
} from "@/shared/api/manual/youtubeCookies";
import { messageOf } from "@/shared/types/OperationResult";

import type { OperationFeedback } from "../mediaCookiesUi";
import { validateUserscriptDraft } from "../userscriptUi";
import MediaCookieUserscriptEditor from "./MediaCookieUserscriptEditor";
import MediaCookieUserscriptHistory from "./MediaCookieUserscriptHistory";
import MediaCookieUserscriptLoaderCard from "./MediaCookieUserscriptLoaderCard";

interface MediaCookieUserscriptSectionProperties {
  api: YouTubeCookiesApi;
}

const MediaCookieUserscriptSection = ({
  api,
}: MediaCookieUserscriptSectionProperties) => {
  const [activeDocument, setActiveDocument] =
    useState<CookieUserscriptDocumentDto>();
  const [draft, setDraft] = useState("");
  const [loading, setLoading] = useState(true);
  const [loadError, setLoadError] = useState<Error>();
  const [reloadKey, setReloadKey] = useState(0);
  const [saving, setSaving] = useState(false);
  const [resetting, setResetting] = useState(false);
  const [feedback, setFeedback] = useState<OperationFeedback>();
  const [historyRefreshKey, setHistoryRefreshKey] = useState(0);
  const [resetConfirmOpen, setResetConfirmOpen] = useState(false);
  const [discardTarget, setDiscardTarget] =
    useState<CookieUserscriptDocumentDto>();

  useEffect(() => {
    const controller = new AbortController();
    let isActive = true;

    setLoading(true);
    setLoadError(undefined);

    const load = async () => {
      try {
        const envelope = await api.getUserscript({
          signal: controller.signal,
        });

        if (!isActive) {
          return;
        }

        if (
          !envelope.success ||
          !envelope.result ||
          typeof envelope.result.content !== "string"
        ) {
          throw new Error(
            envelope.errorMessage?.trim() || "Сервис не вернул тело userscript."
          );
        }

        setActiveDocument(envelope.result);
        setDraft(envelope.result.content);
      } catch (error) {
        if (!isActive || controller.signal.aborted) {
          return;
        }

        setLoadError(error instanceof Error ? error : new Error(String(error)));
      } finally {
        if (isActive && !controller.signal.aborted) {
          setLoading(false);
        }
      }
    };

    void load();

    return () => {
      isActive = false;
      controller.abort();
    };
  }, [api, reloadKey]);

  const validation = useMemo(() => validateUserscriptDraft(draft), [draft]);
  const isDirty =
    activeDocument !== undefined && draft !== activeDocument.content;
  const draftReference = useRef(draft);
  const isDirtyReference = useRef(isDirty);

  draftReference.current = draft;
  isDirtyReference.current = isDirty;

  const handleSave = useCallback(async () => {
    if (
      !activeDocument ||
      !isDirty ||
      !validation.valid ||
      saving ||
      resetting
    ) {
      return;
    }

    const submittedDraft = draft;

    setSaving(true);
    setFeedback(undefined);

    try {
      const envelope = await api.saveUserscript(submittedDraft);

      if (!envelope.success || !envelope.result) {
        setFeedback({
          kind: "error",
          title: "Не удалось сохранить userscript",
          message:
            envelope.errorMessage?.trim() ||
            "Сервис не вернул сохранённую ревизию.",
        });
        return;
      }

      const saved = envelope.result;

      setActiveDocument(saved);
      setDraft(current =>
        current === submittedDraft ? saved.content : current
      );
      setHistoryRefreshKey(value => value + 1);
      setFeedback({
        kind: "success",
        title: "Userscript сохранён",
        message: `Создана ревизия ${saved.revision}. Изменения применятся при следующей загрузке страницы провайдера.`,
      });
    } catch (error) {
      setFeedback({
        kind: "error",
        title: "Не удалось сохранить userscript",
        message: messageOf(
          error,
          "Не удалось выполнить запрос к сервису cookies."
        ),
      });
    } finally {
      setSaving(false);
    }
  }, [
    activeDocument,
    api,
    draft,
    isDirty,
    resetting,
    saving,
    validation.valid,
  ]);

  const handleCancel = useCallback(() => {
    if (!activeDocument || saving || resetting) {
      return;
    }

    setDraft(activeDocument.content);
    setFeedback(undefined);
  }, [activeDocument, resetting, saving]);

  const handleConfirmReset = useCallback(async () => {
    if (resetting || saving) {
      return;
    }

    const submittedDraft = draftReference.current;

    setResetting(true);
    setFeedback(undefined);

    try {
      const envelope = await api.resetUserscript();

      if (!envelope.success || !envelope.result) {
        setFeedback({
          kind: "error",
          title: "Не удалось сбросить userscript",
          message:
            envelope.errorMessage?.trim() ||
            "Сервис не вернул встроенную ревизию.",
        });
        return;
      }

      const resetDocument = envelope.result;

      setActiveDocument(resetDocument);
      setDraft(current =>
        current === submittedDraft ? resetDocument.content : current
      );
      setHistoryRefreshKey(value => value + 1);
      setFeedback({
        kind: "success",
        title: "Userscript сброшен к встроенному",
        message: `Создана ревизия ${resetDocument.revision}.`,
      });
    } catch (error) {
      setFeedback({
        kind: "error",
        title: "Не удалось сбросить userscript",
        message: messageOf(
          error,
          "Не удалось выполнить запрос к сервису cookies."
        ),
      });
    } finally {
      setResetting(false);
      setResetConfirmOpen(false);
    }
  }, [api, resetting, saving]);

  const applyRevisionDraft = useCallback(
    (revisionDocument: CookieUserscriptDocumentDto) => {
      setDraft(revisionDocument.content);
      setFeedback({
        kind: "info",
        title: "Ревизия загружена в редактор",
        message: `Содержимое ревизии ${revisionDocument.revision} перенесено в черновик. Оно ещё не сохранено как активная версия.`,
      });
    },
    []
  );

  const handleLoadRevision = useCallback(
    (revisionDocument: CookieUserscriptDocumentDto) => {
      if (
        isDirtyReference.current &&
        revisionDocument.content !== draftReference.current
      ) {
        setDiscardTarget(revisionDocument);
        return;
      }

      applyRevisionDraft(revisionDocument);
    },
    [applyRevisionDraft]
  );

  const handleRestored = useCallback(
    (restored: CookieUserscriptDocumentDto) => {
      setActiveDocument(restored);
      setDraft(restored.content);
      setFeedback(undefined);
    },
    []
  );

  const handleRevisionUpdated = useCallback(
    (revision: CookieUserscriptRevisionDto) => {
      setActiveDocument(current =>
        current && current.revision === revision.revision
          ? { ...current, isPinned: revision.isPinned }
          : current
      );
    },
    []
  );

  return (
    <div
      className="flex flex-col gap-4"
      data-testid="media-cookie-userscript-section"
    >
      <MediaCookieUserscriptLoaderCard api={api} />
      <MediaCookieUserscriptEditor
        activeDocument={activeDocument}
        loading={loading}
        error={loadError}
        onRetry={() => setReloadKey(value => value + 1)}
        draft={draft}
        onDraftChange={setDraft}
        validation={validation}
        isDirty={isDirty}
        saving={saving}
        resetting={resetting}
        feedback={feedback}
        onSave={() => void handleSave()}
        onCancel={handleCancel}
        onReset={() => setResetConfirmOpen(true)}
      />
      <MediaCookieUserscriptHistory
        api={api}
        refreshKey={historyRefreshKey}
        onLoadRevision={handleLoadRevision}
        onRestored={handleRestored}
        onRevisionUpdated={handleRevisionUpdated}
      />

      <Modal
        open={discardTarget !== undefined}
        onCancel={() => setDiscardTarget(undefined)}
        title="Отменить несохранённые изменения?"
        centered
        destroyOnHidden
        footer={
          <div className="flex justify-end gap-2">
            <Button onClick={() => setDiscardTarget(undefined)}>Отмена</Button>
            <Button
              type="primary"
              onClick={() => {
                if (discardTarget) {
                  applyRevisionDraft(discardTarget);
                }
                setDiscardTarget(undefined);
              }}
            >
              Загрузить ревизию
            </Button>
          </div>
        }
      >
        <p className="m-0 text-sm leading-relaxed">
          В редакторе есть несохранённые изменения. Загрузка ревизии{" "}
          {discardTarget?.revision} заменит черновик; активная сохранённая
          версия не изменится.
        </p>
      </Modal>

      <Modal
        open={resetConfirmOpen}
        onCancel={resetting ? undefined : () => setResetConfirmOpen(false)}
        title="Сбросить userscript к встроенному?"
        centered
        destroyOnHidden
        closable={!resetting}
        footer={
          <div className="flex justify-end gap-2">
            <Button
              disabled={resetting}
              onClick={() => setResetConfirmOpen(false)}
            >
              Отмена
            </Button>
            <Button
              variant="danger"
              loading={resetting}
              onClick={() => void handleConfirmReset()}
            >
              Сбросить
            </Button>
          </div>
        }
      >
        <p className="m-0 text-sm leading-relaxed">
          Активное тело userscript будет заменено встроенной версией, а сервис
          создаст новую ревизию. Несохранённые изменения в редакторе будут
          потеряны.
        </p>
      </Modal>
    </div>
  );
};

export default MediaCookieUserscriptSection;
