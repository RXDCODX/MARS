import type { InputRef } from "antd";
import { Button, Form, Input, Modal, Skeleton } from "antd";
import { memo, useCallback, useEffect, useRef, useState } from "react";
import { useShallow } from "zustand/react/shallow";

import type { YouTubeSearchResult } from "@/shared/api";

import styles from "./AddTrackModal.module.scss";
import { formatResultDuration, isDirectTrackInput } from "./addTrackSearch";
import { useAddTrackModal } from "./hooks";
import { useAddTrackModalStore } from "./stores/useAddTrackModalStore";

type ModalErrorScope = "search" | "add";

interface ModalError {
  scope: ModalErrorScope;
  message: string;
}

const ADD_FAILED_MESSAGE =
  "Не удалось добавить трек. Попробуйте ещё раз или выберите другой результат.";

function AddTrackModalComponent() {
  const { isOpen, close } = useAddTrackModalStore(
    useShallow(state => ({
      isOpen: state.isOpen,
      close: state.close,
    }))
  );
  const { search, addTrack } = useAddTrackModal();
  const inputReference = useRef<InputRef>(null);
  const [query, setQuery] = useState("");
  const [results, setResults] = useState<YouTubeSearchResult[]>();
  const [searchedQuery, setSearchedQuery] = useState("");
  const [isSearching, setIsSearching] = useState(false);
  const [isSubmitting, setIsSubmitting] = useState(false);
  const [error, setError] = useState<ModalError>();

  const isBusy = isSearching || isSubmitting;
  const isDirectInput = isDirectTrackInput(query);
  const hasResults = results !== undefined && results.length > 0;
  const isEmptyResult =
    !isSearching && !error && results !== undefined && results.length === 0;

  const resetState = useCallback(() => {
    setQuery("");
    setResults(undefined);
    setSearchedQuery("");
    setError(undefined);
  }, []);

  const finishSuccessfully = useCallback(() => {
    resetState();
    close();
  }, [close, resetState]);

  const handleAdd = useCallback(
    async (value: string) => {
      if (!value.trim()) {
        return;
      }

      setIsSubmitting(true);
      setError(undefined);

      try {
        const success = await addTrack(value);

        if (success) {
          finishSuccessfully();
        } else {
          setError({ scope: "add", message: ADD_FAILED_MESSAGE });
        }
      } finally {
        setIsSubmitting(false);
      }
    },
    [addTrack, finishSuccessfully]
  );

  const handleSearch = useCallback(async () => {
    const value = query.trim();

    if (!value || isBusy) {
      return;
    }

    if (isDirectTrackInput(value)) {
      await handleAdd(value);
      return;
    }

    setIsSearching(true);
    setError(undefined);
    setResults(undefined);
    setSearchedQuery(value);

    const outcome = await search(value);

    if (outcome.error) {
      setError({ scope: "search", message: outcome.error });
    } else {
      setResults(outcome.results);
    }

    setIsSearching(false);
  }, [handleAdd, isBusy, query, search]);

  const handleSelectResult = useCallback(
    async (result: YouTubeSearchResult) => {
      if (isBusy) {
        return;
      }

      await handleAdd(result.videoId);
    },
    [handleAdd, isBusy]
  );

  const handleClose = useCallback(() => {
    if (isSubmitting) {
      return;
    }

    resetState();
    close();
  }, [close, isSubmitting, resetState]);

  useEffect(() => {
    if (!isOpen) {
      return;
    }

    const timeout = setTimeout(() => {
      inputReference.current?.focus();
    }, 0);

    return () => clearTimeout(timeout);
  }, [isOpen]);

  const submitLabel = isSearching
    ? "Поиск..."
    : isSubmitting
      ? "Добавление..."
      : isDirectInput
        ? "Добавить"
        : "Найти";

  return (
    <Modal
      open={isOpen}
      width={640}
      onCancel={handleClose}
      afterOpenChange={open => {
        if (!open) {
          resetState();
        }
      }}
      title="Добавить трек"
      footer={[
        <Button
          key="cancel"
          className={`${styles.modalButton} ${styles.secondary}`}
          onClick={handleClose}
          disabled={isSubmitting}
          data-testid="button-add-track-cancel"
        >
          Отмена
        </Button>,
        <Button
          key="submit"
          className={`${styles.modalButton} ${styles.primary}`}
          type="primary"
          onClick={() => {
            void handleSearch();
          }}
          disabled={!query.trim() || isBusy}
          data-testid="button-add-track-submit"
        >
          {submitLabel}
        </Button>,
      ]}
      data-testid="modal-add-track"
    >
      <Form
        onSubmitCapture={event => {
          event.preventDefault();
        }}
      >
        <Form.Item
          label="Название трека, ссылка или видео-ID"
          htmlFor="add-track-query"
        >
          <Input
            id="add-track-query"
            ref={inputReference}
            placeholder="Например: Rick Astley - Never Gonna Give You Up"
            value={query}
            onChange={event => {
              setQuery(event.target.value);

              if (results !== undefined || error) {
                setResults(undefined);
                setError(undefined);
              }
            }}
            onPressEnter={event => {
              event.preventDefault();
              void handleSearch();
            }}
            autoFocus
            disabled={isSubmitting}
            aria-describedby={
              error
                ? "add-track-query-hint add-track-query-error"
                : "add-track-query-hint"
            }
            aria-invalid={error?.scope === "search"}
            data-testid="input-add-track-query"
          />
        </Form.Item>
      </Form>

      <p id="add-track-query-hint" className={styles.hint}>
        {isDirectInput
          ? "Ссылка или ID будет добавлена сразу, без поиска."
          : "Enter запускает поиск. Можно вставить прямую ссылку или видео-ID."}
      </p>

      {error && (
        <div
          className={styles.error}
          id="add-track-query-error"
          role="alert"
          data-testid={`add-track-${error.scope}-error`}
        >
          {error.message}
        </div>
      )}

      {isSearching && (
        <div
          className={styles.loading}
          role="status"
          aria-live="polite"
          data-testid="add-track-search-loading"
        >
          <span className={styles.visuallyHidden}>Идёт поиск треков</span>
          <Skeleton active title={false} paragraph={{ rows: 3 }} />
        </div>
      )}

      {isEmptyResult && (
        <div
          className={styles.empty}
          role="status"
          data-testid="add-track-search-empty"
        >
          <p className={styles.emptyTitle}>
            По запросу «{searchedQuery}» ничего не найдено.
          </p>
          <p className={styles.emptyHint}>
            Попробуйте другие слова или вставьте прямую ссылку на видео.
          </p>
        </div>
      )}

      {hasResults && (
        <ul
          className={styles.results}
          aria-label="Результаты поиска"
          aria-busy={isSubmitting}
          data-testid="add-track-search-results"
        >
          {results.map(result => (
            <li key={result.videoId}>
              <button
                type="button"
                className={styles.result}
                onClick={() => {
                  void handleSelectResult(result);
                }}
                disabled={isBusy}
                aria-label={`Добавить ${result.title} — ${result.author}, ${formatResultDuration(result.durationSeconds)}`}
                data-testid="add-track-search-result"
              >
                <span className={styles.thumbnail} aria-hidden="true">
                  {result.thumbnailUrl ? (
                    <img src={result.thumbnailUrl} alt="" loading="lazy" />
                  ) : (
                    <span className={styles.thumbnailFallback}>♪</span>
                  )}
                </span>

                <span className={styles.resultBody}>
                  <span className={styles.resultTitle}>{result.title}</span>
                  <span className={styles.resultMeta}>
                    {result.author} ·{" "}
                    {formatResultDuration(result.durationSeconds)}
                  </span>
                </span>

                <span className={styles.resultAction} aria-hidden="true">
                  {isSubmitting ? "…" : "Добавить"}
                </span>
              </button>
            </li>
          ))}
        </ul>
      )}
    </Modal>
  );
}

export const AddTrackModal = memo(AddTrackModalComponent);
