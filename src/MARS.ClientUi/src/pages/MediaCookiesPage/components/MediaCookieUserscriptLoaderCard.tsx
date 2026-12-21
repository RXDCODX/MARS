import { Check, Copy, Download, FileCode } from "lucide-react";
import {
  type SyntheticEvent,
  useCallback,
  useEffect,
  useId,
  useRef,
  useState,
} from "react";

import { Alert, Button, Card, StateBlock } from "@/components/ui";
import type { YouTubeCookiesApi } from "@/shared/api/manual/youtubeCookies";
import { messageOf } from "@/shared/types/OperationResult";

import { copyTextToClipboard, downloadTextFile } from "../userscriptUi";

interface MediaCookieUserscriptLoaderCardProperties {
  api: YouTubeCookiesApi;
}

type LoaderStatus =
  | { kind: "copied" | "downloaded" | "copy-failed"; message: string }
  | { kind: "error"; message: string };

type PreviewState =
  | { status: "idle" }
  | { status: "loading" }
  | { status: "loaded"; text: string }
  | { status: "error"; error: Error };

const LOADER_FILE_NAME = "mars-cookies-userscript.user.js";

/**
 * Блок установки userscript-загрузчика: инструкции, ссылка установки,
 * скачивание/копирование и предпросмотр исходного текста загрузчика.
 */
const MediaCookieUserscriptLoaderCard = ({
  api,
}: MediaCookieUserscriptLoaderCardProperties) => {
  const headingId = useId();
  const [loaderStatus, setLoaderStatus] = useState<LoaderStatus>();
  const [busy, setBusy] = useState<"download" | "copy">();
  const [preview, setPreview] = useState<PreviewState>({ status: "idle" });
  const mountedReference = useRef(true);

  // Загрузка предпросмотра не должна обновлять состояние после размонтирования.
  useEffect(() => {
    mountedReference.current = true;

    return () => {
      mountedReference.current = false;
    };
  }, []);

  const loadPreview = useCallback(async () => {
    setPreview({ status: "loading" });

    try {
      const text = await api.getUserscriptLoader();

      if (mountedReference.current) {
        setPreview({ status: "loaded", text });
      }
    } catch (error) {
      if (mountedReference.current) {
        setPreview({
          status: "error",
          error: error instanceof Error ? error : new Error(String(error)),
        });
      }
    }
  }, [api]);

  const handleToggle = (event: SyntheticEvent<HTMLDetailsElement>) => {
    if (event.currentTarget.open && preview.status === "idle") {
      void loadPreview();
    }
  };

  const handleDownload = async () => {
    if (busy) {
      return;
    }

    setBusy("download");
    setLoaderStatus(undefined);

    try {
      const text = await api.getUserscriptLoader();

      downloadTextFile(LOADER_FILE_NAME, text);
      setLoaderStatus({
        kind: "downloaded",
        message: `Файл ${LOADER_FILE_NAME} скачан.`,
      });
    } catch (error) {
      setLoaderStatus({
        kind: "error",
        message: messageOf(error, "Не удалось скачать загрузчик userscript."),
      });
    } finally {
      setBusy(undefined);
    }
  };

  const handleCopy = async () => {
    if (busy) {
      return;
    }

    setBusy("copy");
    setLoaderStatus(undefined);

    try {
      const text = await api.getUserscriptLoader();
      const copied = await copyTextToClipboard(text);

      setLoaderStatus(
        copied
          ? {
              kind: "copied",
              message: "Загрузчик скопирован в буфер обмена.",
            }
          : {
              kind: "copy-failed",
              message:
                "Не удалось скопировать автоматически — раскройте исходный код загрузчика и выделите его вручную.",
            }
      );
    } catch (error) {
      setLoaderStatus({
        kind: "error",
        message: messageOf(error, "Не удалось получить загрузчик userscript."),
      });
    } finally {
      setBusy(undefined);
    }
  };

  return (
    <Card data-testid="media-cookie-userscript-loader">
      <section aria-labelledby={headingId} className="flex flex-col gap-4">
        <header>
          <h2 id={headingId} className="m-0 text-[17px] font-semibold">
            Userscript сбора cookies
          </h2>
          <p className="mt-1 mb-0 max-w-[860px] text-sm leading-relaxed text-[var(--site-text-secondary)]">
            Userscript работает в Tampermonkey на страницах YouTube и
            Яндекс.Музыки и собирает cookies через GM_cookie. Загрузчик при
            каждом открытии страницы провайдера запрашивает редактируемое тело
            скрипта из MARS, поэтому изменения из редактора применяются при
            следующей загрузке страницы провайдера. Сервисный ключ
            (ServiceApiKey) в userscript не передаётся.
          </p>
        </header>

        <ol className="m-0 flex list-decimal flex-col gap-1.5 pl-5 text-sm leading-relaxed text-[var(--site-text-primary)]">
          <li>
            Установите Tampermonkey и разрешите пользовательские скрипты: в
            Chrome откройте настройки расширения и включите «Allow User
            Scripts».
          </li>
          <li>Войдите в нужный аккаунт на YouTube или Яндекс.Музыке.</li>
          <li>
            Установите загрузчик кнопкой «Установить userscript» или скачайте
            файл и добавьте его в Tampermonkey.
          </li>
          <li>
            Открывайте страницу провайдера после сохранения правок в редакторе
            ниже — загрузчик сам получит актуальное тело скрипта.
          </li>
        </ol>

        <div className="flex flex-wrap items-center gap-2">
          <a
            href="/api/YouTube/cookies/userscript.user.js"
            className="inline-flex min-h-8 cursor-pointer items-center gap-1.5 rounded-md border border-[var(--site-border-secondary)] bg-[var(--site-bg-card)] px-3 py-1.5 text-sm font-medium text-[var(--site-text-primary)] no-underline transition-colors hover:bg-[var(--site-hover-bg)] focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[var(--site-focus-ring)]"
          >
            <FileCode size={14} aria-hidden="true" />
            Установить userscript
          </a>
          <Button
            size="sm"
            type="default"
            loading={busy === "download"}
            disabled={busy !== undefined}
            onClick={() => void handleDownload()}
            icon={
              busy === "download" ? undefined : (
                <Download size={14} aria-hidden="true" />
              )
            }
          >
            Скачать загрузчик
          </Button>
          <Button
            size="sm"
            type="default"
            loading={busy === "copy"}
            disabled={busy !== undefined}
            onClick={() => void handleCopy()}
            icon={
              busy === "copy" ? undefined : (
                <Copy size={14} aria-hidden="true" />
              )
            }
          >
            Скопировать загрузчик
          </Button>
        </div>

        {loaderStatus && loaderStatus.kind !== "error" && (
          <p
            role="status"
            aria-live="polite"
            data-testid="media-cookie-userscript-loader-status"
            className="m-0 min-h-5 text-xs text-[var(--site-text-secondary)]"
          >
            {loaderStatus.kind === "copied" && (
              <Check
                size={13}
                aria-hidden="true"
                className="mr-1 inline-block align-[-2px] text-[var(--site-text-success)]"
              />
            )}
            {loaderStatus.message}
          </p>
        )}
        {loaderStatus?.kind === "error" && (
          <div aria-live="assertive" aria-atomic="true">
            <Alert
              variant="danger"
              showIcon
              role="alert"
              title="Не удалось получить загрузчик"
              description={loaderStatus.message}
            />
          </div>
        )}

        <details
          onToggle={handleToggle}
          data-testid="media-cookie-userscript-loader-preview"
          className="rounded-lg border border-[var(--site-border-primary)] bg-[var(--site-bg-card)]"
        >
          <summary className="cursor-pointer select-none px-3 py-2 text-sm font-medium text-[var(--site-text-primary)] focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[var(--site-focus-ring)]">
            Исходный код загрузчика (только чтение)
          </summary>
          <div className="border-t border-[var(--site-border-primary)] p-3">
            {preview.status === "idle" && (
              <p className="m-0 text-xs text-[var(--site-text-secondary)]">
                Раскройте блок, чтобы загрузить текст загрузчика.
              </p>
            )}
            {preview.status === "loading" && (
              <StateBlock.Loading description="Загрузка исходного кода загрузчика..." />
            )}
            {preview.status === "error" && (
              <StateBlock.Error
                title="Не удалось загрузить исходный код загрузчика"
                subTitle={messageOf(
                  preview.error,
                  "Не удалось выполнить запрос к сервису cookies."
                )}
                extra={
                  <Button size="sm" onClick={() => void loadPreview()}>
                    Повторить
                  </Button>
                }
              />
            )}
            {preview.status === "loaded" && (
              <pre
                tabIndex={0}
                aria-label="Исходный код загрузчика userscript"
                className="m-0 max-h-[340px] overflow-auto rounded-md border border-[var(--site-border-primary)] bg-[var(--site-bg-secondary)] p-3 font-mono text-xs leading-relaxed whitespace-pre text-[var(--site-text-primary)] focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[var(--site-focus-ring)]"
              >
                <code>{preview.text}</code>
              </pre>
            )}
          </div>
        </details>
      </section>
    </Card>
  );
};

export default MediaCookieUserscriptLoaderCard;
