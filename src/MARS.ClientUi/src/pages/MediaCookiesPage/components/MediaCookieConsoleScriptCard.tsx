import { Check, Copy } from "lucide-react";
import { useId, useState } from "react";

import { Alert, Button, Card } from "@/components/ui";
import type { MediaCookieProvider } from "@/shared/api/manual/youtubeCookies";

import { MEDIA_COOKIE_CONSOLE_SCRIPTS } from "../mediaCookieConsoleScripts";
import { PROVIDER_DEFINITIONS } from "../mediaCookiesUi";

async function copyTextToClipboard(value: string): Promise<boolean> {
  if (typeof navigator !== "undefined" && navigator.clipboard?.writeText) {
    try {
      await navigator.clipboard.writeText(value);
      return true;
    } catch {
      // Переходим к запасному способу ниже.
    }
  }

  try {
    const textarea = document.createElement("textarea");
    textarea.value = value;
    textarea.setAttribute("readonly", "");
    textarea.style.position = "fixed";
    textarea.style.opacity = "0";
    document.body.appendChild(textarea);
    textarea.select();
    const copied = document.execCommand("copy");
    textarea.remove();
    return copied;
  } catch {
    return false;
  }
}

/**
 * Готовые скрипты для консоли браузера: собирают доступные cookies провайдера
 * в Netscape-формат и помогают сохранить их в файл перед загрузкой на странице.
 */
const MediaCookieConsoleScriptCard = () => {
  const headingId = useId();
  const [selectedProvider, setSelectedProvider] =
    useState<MediaCookieProvider>("youtube");
  const [copyResult, setCopyResult] = useState<"copied" | "failed">();
  const definition = PROVIDER_DEFINITIONS.find(
    item => item.provider === selectedProvider
  );
  const title = definition?.title ?? selectedProvider;
  const preset = MEDIA_COOKIE_CONSOLE_SCRIPTS[selectedProvider];

  const handleSelectProvider = (provider: MediaCookieProvider) => {
    setSelectedProvider(provider);
    setCopyResult(undefined);
  };

  const handleCopy = async () => {
    const copied = await copyTextToClipboard(preset.code);

    setCopyResult(copied ? "copied" : "failed");
  };

  return (
    <Card data-testid="media-cookie-console-script">
      <section aria-labelledby={headingId} className="flex flex-col gap-4">
        <header>
          <h2 id={headingId} className="m-0 text-[17px] font-semibold">
            Скрипт для консоли браузера
          </h2>
          <p className="mt-1 mb-0 text-sm leading-relaxed text-[var(--site-text-secondary)]">
            Помогает собрать cookies в формате Netscape cookies.txt. Скрипт
            выполняется только в вашем браузере, не отправляет данные наружу и
            не показывает значения cookies на экране.
          </p>
        </header>

        <div
          role="group"
          aria-label="Провайдер для скрипта"
          className="flex flex-wrap gap-2"
        >
          {PROVIDER_DEFINITIONS.map(item => {
            const isSelected = selectedProvider === item.provider;

            return (
              <Button
                key={item.provider}
                size="sm"
                type={isSelected ? "primary" : "default"}
                aria-pressed={isSelected}
                onClick={() => handleSelectProvider(item.provider)}
              >
                {item.title}
              </Button>
            );
          })}
        </div>

        <ol className="m-0 flex list-decimal flex-col gap-1.5 pl-5 text-sm leading-relaxed text-[var(--site-text-primary)]">
          <li>
            Откройте <strong className="font-medium">{preset.siteUrl}</strong> и
            войдите в нужный аккаунт.
          </li>
          <li>Откройте DevTools → Console, вставьте скрипт и нажмите Enter.</li>
          <li>
            Скрипт скачает файл <code>{preset.fileName}</code> и попробует
            скопировать его текст в буфер обмена. Загрузите этот файл в карточке
            «{title}» выше.
          </li>
        </ol>

        <Alert
          variant="info"
          showIcon
          title="Скрипт видит только document.cookie"
          description="Cookies с флагом HttpOnly из консоли страницы недоступны. Если загрузка не проходит живую проверку или нужная сессия хранится в HttpOnly, экспортируйте cookies расширением браузера в формате Netscape cookies.txt."
        />

        <div className="flex flex-col gap-2">
          <div className="flex flex-wrap items-center justify-between gap-2">
            <span className="text-sm font-medium">Скрипт для {title}</span>
            <Button
              size="sm"
              onClick={() => void handleCopy()}
              aria-label={`Скопировать скрипт для ${title}`}
              icon={
                copyResult === "copied" ? (
                  <Check size={14} aria-hidden="true" />
                ) : (
                  <Copy size={14} aria-hidden="true" />
                )
              }
            >
              Скопировать скрипт
            </Button>
          </div>
          <pre
            tabIndex={0}
            aria-label={`Скрипт для консоли ${title}`}
            className="m-0 max-h-[340px] overflow-auto rounded-lg border border-[var(--site-border-primary)] bg-[var(--site-bg-secondary)] p-3 font-mono text-xs leading-relaxed whitespace-pre text-[var(--site-text-primary)] focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[var(--site-focus-ring,var(--site-border-accent))]"
          >
            <code>{preset.code}</code>
          </pre>
          <p
            role="status"
            aria-live="polite"
            data-testid="media-cookie-script-copy-status"
            className="m-0 min-h-5 text-xs text-[var(--site-text-secondary)]"
          >
            {copyResult === "copied"
              ? "Скрипт скопирован в буфер обмена."
              : copyResult === "failed"
                ? "Не удалось скопировать автоматически — выделите текст скрипта вручную."
                : ""}
          </p>
        </div>
      </section>
    </Card>
  );
};

export default MediaCookieConsoleScriptCard;
