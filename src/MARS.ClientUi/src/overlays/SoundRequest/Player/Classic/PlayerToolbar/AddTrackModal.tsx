import type { InputRef } from "antd";
import { Button, Form, Input, Modal, Skeleton, Spin } from "antd";
import { Music2, Plus, Search, X } from "lucide-react";
import { memo, useCallback, useEffect, useRef, useState } from "react";
import { useShallow } from "zustand/react/shallow";

import type { YouTubeSearchResultDto as YouTubeSearchResult } from "@/shared/api";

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
const SEARCH_DEBOUNCE_MS = 700;

function AddTrackModalComponent() {
  const { isOpen, close } = useAddTrackModalStore(
    useShallow(state => ({
      isOpen: state.isOpen,
      close: state.close,
    }))
  );
  const { search, addTrack } = useAddTrackModal();
  const inputReference = useRef<InputRef>(null);
  const requestSequenceReference = useRef(0);
  const searchAbortReference = useRef<AbortController | undefined>(undefined);
  const lastSearchedQueryReference = useRef("");
  const [query, setQuery] = useState("");
  const [results, setResults] = useState<YouTubeSearchResult[]>();
  const [searchedQuery, setSearchedQuery] = useState("");
  const [isSearching, setIsSearching] = useState(false);
  const [isSubmitting, setIsSubmitting] = useState(false);
  const [error, setError] = useState<ModalError>();

  const isDirectInput = isDirectTrackInput(query);
  const trimmedQuery = query.trim();
  const hasResults = results !== undefined && results.length > 0;
  const isEmptyResult =
    !isSearching &&
    !error &&
    results !== undefined &&
    results.length === 0 &&
    searchedQuery === trimmedQuery;

  const abortPendingSearch = useCallback(() => {
    searchAbortReference.current?.abort();
    searchAbortReference.current = undefined;
  }, []);

  const resetState = useCallback(() => {
    abortPendingSearch();
    requestSequenceReference.current += 1;
    lastSearchedQueryReference.current = "";
    setQuery("");
    setResults(undefined);
    setSearchedQuery("");
    setIsSearching(false);
    setError(undefined);
  }, [abortPendingSearch]);

  const finishSuccessfully = useCallback(() => {
    resetState();
    close();
  }, [close, resetState]);

  const handleAdd = useCallback(
    async (value: string) => {
      const trimmed = value.trim();

      if (!trimmed) {
        return;
      }

      abortPendingSearch();
      requestSequenceReference.current += 1;
      setIsSearching(false);
      setIsSubmitting(true);
      setError(undefined);

      try {
        const success = await addTrack(trimmed);

        if (success) {
          finishSuccessfully();
        } else {
          setError({ scope: "add", message: ADD_FAILED_MESSAGE });
        }
      } finally {
        setIsSubmitting(false);
      }
    },
    [abortPendingSearch, addTrack, finishSuccessfully]
  );

  const runSearch = useCallback(
    async (value: string, force = false) => {
      const trimmed = value.trim();

      if (!trimmed) {
        return;
      }

      if (!force && lastSearchedQueryReference.current === trimmed) {
        return;
      }

      abortPendingSearch();
      const controller = new AbortController();
      searchAbortReference.current = controller;

      lastSearchedQueryReference.current = trimmed;
      const requestId = ++requestSequenceReference.current;

      setIsSearching(true);
      setError(undefined);

      const outcome = (await search(trimmed, {
        signal: controller.signal,
      })) ?? { results: [] };

      if (
        requestId !== requestSequenceReference.current ||
        controller.signal.aborted
      ) {
        return;
      }

      if (searchAbortReference.current === controller) {
        searchAbortReference.current = undefined;
      }

      if (outcome.aborted) {
        setIsSearching(false);
        return;
      }

      if (outcome.error) {
        setError({ scope: "search", message: outcome.error });
      } else {
        setResults(outcome.results);
        setSearchedQuery(trimmed);
      }

      setIsSearching(false);
    },
    [abortPendingSearch, search]
  );

  const handleSearch = useCallback(async () => {
    const value = query.trim();

    if (!value || isSubmitting) {
      return;
    }

    if (isDirectTrackInput(value)) {
      await handleAdd(value);
      return;
    }

    await runSearch(value, true);
  }, [handleAdd, isSubmitting, query, runSearch]);

  const handleSelectResult = useCallback(
    async (result: YouTubeSearchResult) => {
      if (isSubmitting) {
        return;
      }

      await handleAdd(result.videoId);
    },
    [handleAdd, isSubmitting]
  );

  const handleClose = useCallback(() => {
    if (isSubmitting) {
      return;
    }

    resetState();
    close();
  }, [close, isSubmitting, resetState]);

  const handleQueryChange = useCallback(
    (value: string) => {
      setQuery(value);
      abortPendingSearch();
      requestSequenceReference.current += 1;
      lastSearchedQueryReference.current = "";
      setIsSearching(false);
      setError(undefined);

      if (!value.trim()) {
        setResults(undefined);
        setSearchedQuery("");
      }
    },
    [abortPendingSearch]
  );

  useEffect(() => {
    if (!isOpen) {
      return;
    }

    const timeout = window.setTimeout(() => {
      inputReference.current?.focus();
    }, 0);

    return () => window.clearTimeout(timeout);
  }, [isOpen]);

  useEffect(() => () => searchAbortReference.current?.abort(), []);

  useEffect(() => {
    if (!isOpen || isSubmitting) {
      return;
    }

    const value = query.trim();

    if (
      value.length < 2 ||
      isDirectTrackInput(value) ||
      lastSearchedQueryReference.current === value
    ) {
      return;
    }

    const timeout = window.setTimeout(() => {
      void runSearch(value);
    }, SEARCH_DEBOUNCE_MS);

    return () => window.clearTimeout(timeout);
  }, [isOpen, isSubmitting, query, runSearch]);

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
      width={680}
      centered
      onCancel={handleClose}
      afterOpenChange={open => {
        if (!open) {
          resetState();
        }
      }}
      aria-label="Заказать трек"
      closeIcon={
        <span className={styles.closeIcon} aria-hidden="true">
          <X size={18} />
        </span>
      }
      styles={{
        mask: {
          background: "rgba(2, 6, 12, 0.72)",
          backdropFilter: "blur(4px)",
        },
        container: {
          background:
            "radial-gradient(circle at 12% 0%, rgba(255, 70, 70, 0.1), transparent 36%), #0b1118",
          border: "1px solid rgba(255, 255, 255, 0.12)",
          borderRadius: "18px",
          boxShadow: "0 28px 72px rgba(0, 0, 0, 0.58)",
          padding: "20px",
        },
      }}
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
          icon={isDirectInput ? <Plus size={16} /> : <Search size={16} />}
          onClick={() => {
            void handleSearch();
          }}
          disabled={!trimmedQuery || isSubmitting}
          data-testid="button-add-track-submit"
        >
          {submitLabel}
        </Button>,
      ]}
      data-testid="modal-add-track"
    >
      <header className={styles.header}>
        <span className={styles.headerIcon} aria-hidden="true">
          <Music2 size={24} />
        </span>
        <div className={styles.headerText}>
          <span className={styles.eyebrow}>YouTube · SoundRequest</span>
          <h2 className={styles.title}>Заказать трек</h2>
          <p className={styles.subtitle}>
            Вставьте ссылку на видео или введите название — подходящие ролики
            появятся в списке.
          </p>
        </div>
      </header>

      <Form
        className={styles.form}
        onSubmitCapture={event => {
          event.preventDefault();
        }}
      >
        <Form.Item label="Ссылка или название" htmlFor="add-track-query">
          <Input
            id="add-track-query"
            ref={inputReference}
            size="large"
            prefix={<Search size={17} aria-hidden="true" />}
            placeholder="Например: Rick Astley — Never Gonna Give You Up"
            value={query}
            onChange={event => handleQueryChange(event.target.value)}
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
          ? "Ссылка или видео-ID добавятся сразу, без поиска."
          : "Поиск запускается автоматически после ввода двух символов. Enter ищет сразу."}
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
          className={hasResults ? styles.searchingInline : styles.loading}
          role="status"
          aria-live="polite"
          data-testid="add-track-search-loading"
        >
          <span className={styles.searchingStatus}>
            <Spin size="small" />
            <span>Поиск…</span>
          </span>
          {!hasResults && (
            <Skeleton active title={false} paragraph={{ rows: 3 }} />
          )}
        </div>
      )}

      {isEmptyResult && (
        <div
          className={styles.empty}
          role="status"
          data-testid="add-track-search-empty"
        >
          <span className={styles.emptyIcon} aria-hidden="true">
            <Music2 size={22} />
          </span>
          <p className={styles.emptyTitle}>
            По запросу «{searchedQuery}» ничего не найдено.
          </p>
          <p className={styles.emptyHint}>
            Попробуйте другие слова или вставьте прямую ссылку на видео.
          </p>
        </div>
      )}

      {hasResults && (
        <div className={styles.resultsWrap}>
          <p className={styles.resultsLabel}>
            Найдено: {results.length}. Выберите нужный трек.
          </p>
          <ul
            className={styles.results}
            aria-label="Результаты поиска"
            aria-busy={isSearching || isSubmitting}
            data-testid="add-track-search-results"
          >
            {results.map(result => (
              <li key={result.videoId} className={styles.resultItem}>
                <button
                  type="button"
                  className={styles.result}
                  onClick={() => {
                    void handleSelectResult(result);
                  }}
                  disabled={isSubmitting}
                  aria-label={`Добавить ${result.title} — ${result.author}, ${formatResultDuration(result.durationSeconds)}`}
                  data-testid="add-track-search-result"
                >
                  <span className={styles.thumbnail} aria-hidden="true">
                    {result.thumbnailUrl ? (
                      <img src={result.thumbnailUrl} alt="" loading="lazy" />
                    ) : (
                      <Music2 size={18} />
                    )}
                  </span>

                  <span className={styles.resultBody}>
                    <span className={styles.resultTitle}>{result.title}</span>
                    <span className={styles.resultMeta}>{result.author}</span>
                  </span>

                  <span className={styles.resultDuration}>
                    {formatResultDuration(result.durationSeconds)}
                  </span>

                  <span className={styles.resultAction} aria-hidden="true">
                    {isSubmitting ? "…" : "Добавить"}
                  </span>
                </button>
              </li>
            ))}
          </ul>
        </div>
      )}
    </Modal>
  );
}

export const AddTrackModal = memo(AddTrackModalComponent);
