import { Button } from "antd";
import { useCallback, useEffect, useMemo, useRef } from "react";
import { useSearchParams } from "react-router-dom";

import { StateBlock } from "@/components/ui";
import { TelegramClipboardCopy } from "@/shared/api/http-clients/TelegramClipboardCopy";
import { useAsyncResource } from "@/shared/hooks";
import { useToastModal } from "@/shared/utils/ToastModal";

import { readClipboardUrls } from "./clipboardCopyResponse";
import styles from "./TelegramClipboardCopyPage.module.scss";

interface ClipboardImageItem {
  sourceUrl: string;
  previewUrl: string;
  blob: Blob;
}

const TelegramClipboardCopyPage: React.FC = () => {
  const [searchParameters] = useSearchParams();
  const telegramClipboardCopy = useMemo(() => new TelegramClipboardCopy(), []);
  const { showToast } = useToastModal();

  const requestId = useMemo(
    () => searchParameters.get("id") ?? "",
    [searchParameters]
  );

  const previousItemsReference = useRef<ClipboardImageItem[]>([]);

  const {
    data: loaded,
    loading: isLoading,
    error: loadError,
    retry: reload,
  } = useAsyncResource<{ items: ClipboardImageItem[]; status: string }>(
    async signal => {
      let status = "ID не указан в параметре запроса";

      if (!requestId) {
        return { items: [], status };
      }

      const response = await telegramClipboardCopy.telegramClipboardCopyDetail(
        encodeURIComponent(requestId)
      );

      if (signal.aborted) {
        return { items: [], status };
      }

      const read = readClipboardUrls(response.data);

      if (read.ok) {
        const blobs = await Promise.all(
          read.urls.map(async sourceUrl => {
            const fileResponse = await fetch(sourceUrl, { cache: "no-store" });
            if (!fileResponse.ok) {
              throw new Error(`Не удалось загрузить файл: ${sourceUrl}`);
            }

            const blob = await fileResponse.blob();
            const previewUrl = URL.createObjectURL(blob);
            return { sourceUrl, previewUrl, blob } as ClipboardImageItem;
          })
        );

        if (signal.aborted) {
          blobs.forEach(item => URL.revokeObjectURL(item.previewUrl));
          return { items: [], status };
        }

        status = `Получено файлов: ${blobs.length}`;
        return { items: blobs, status };
      }

      status = read.message;
      return { items: [], status };
    },
    [requestId, telegramClipboardCopy]
  );

  const items = loaded?.items ?? [];

  useEffect(() => {
    const nextItems = loaded?.items ?? [];
    const previousItems = previousItemsReference.current;
    previousItemsReference.current = nextItems;

    if (previousItems === nextItems) {
      return;
    }

    for (const item of previousItems) {
      URL.revokeObjectURL(item.previewUrl);
    }
  }, [loaded]);

  const statusText = loadError
    ? loadError.message
    : (loaded?.status ?? "Загружаю список изображений...");

  const copyAllImages = useCallback(async () => {
    if (items.length === 0) {
      showToast({ success: false, message: "Нет изображений для копирования" });
      return;
    }

    try {
      if (!navigator.clipboard || typeof ClipboardItem === "undefined") {
        showToast({
          success: false,
          message: "Браузер не поддерживает запись изображений в буфер",
        });
        return;
      }

      let successCount = 0;
      for (const item of items) {
        try {
          const clipboardItem = new ClipboardItem({
            [item.blob.type || "image/png"]: item.blob,
          });
          await navigator.clipboard.write([clipboardItem]);
          successCount++;
        } catch (itemError) {
          console.warn(
            `Не удалось скопировать изображение ${item.sourceUrl}:`,
            itemError
          );
        }
      }

      if (successCount > 0) {
        await fetch(
          `/api/TelegramClipboardCopy/complete/${encodeURIComponent(requestId)}`,
          {
            method: "POST",
          }
        );

        showToast({
          success: true,
          message: `Скопировано изображений: ${successCount} из ${items.length}`,
        });
      } else {
        showToast({
          success: false,
          message: "Не удалось скопировать ни одного изображения",
        });
      }
    } catch (error) {
      showToast({
        success: false,
        message:
          error instanceof Error
            ? `Не удалось скопировать изображения: ${error.message}`
            : "Не удалось скопировать изображения",
      });
    }
  }, [items, requestId, showToast]);

  const copyLinks = useCallback(async () => {
    if (items.length === 0) {
      showToast({ success: false, message: "Нет ссылок для копирования" });
      return;
    }

    try {
      const absoluteUrls = items.map(
        item => new URL(item.sourceUrl, location.href).href
      );
      await navigator.clipboard.writeText(absoluteUrls.join("\n"));

      showToast({ success: true, message: "Ссылки скопированы в буфер" });
    } catch (error) {
      showToast({
        success: false,
        message:
          error instanceof Error
            ? `Не удалось скопировать ссылки: ${error.message}`
            : "Не удалось скопировать ссылки",
      });
    }
  }, [items, showToast]);

  useEffect(
    () => () => {
      previousItemsReference.current.forEach(item =>
        URL.revokeObjectURL(item.previewUrl)
      );
      previousItemsReference.current = [];
    },
    []
  );

  return (
    <div className={styles.page}>
      <div className={styles.container}>
        <section className={styles.panel}>
          <header className={styles.header}>
            <h1>Telegram Copy</h1>
            <p className={styles.subtitle}>
              Скопируйте изображения или ссылки одним действием
            </p>
          </header>

          <div className={styles.actions}>
            <Button
              type="primary"
              onClick={copyAllImages}
              disabled={isLoading || items.length === 0}
            >
              Скопировать все
            </Button>
            <Button
              onClick={copyLinks}
              disabled={isLoading || items.length === 0}
            >
              Скопировать ссылки
            </Button>
            <Button onClick={() => void reload()} disabled={isLoading}>
              Обновить
            </Button>
          </div>

          {isLoading ? (
            <StateBlock.Loading />
          ) : loadError ? (
            <StateBlock.Error
              title="Не удалось загрузить файлы"
              subTitle={loadError.message}
            />
          ) : items.length === 0 ? (
            <StateBlock.Empty description="Изображения не найдены." />
          ) : (
            <>
              <div className={styles.status}>{statusText}</div>
              <div className={styles.grid}>
                {items.map(item => (
                  <figure key={item.sourceUrl} className={styles.card}>
                    <img
                      src={item.previewUrl}
                      alt={item.sourceUrl}
                      className={styles.image}
                      loading="lazy"
                    />
                    <figcaption
                      className={styles.caption}
                      title={item.sourceUrl}
                    >
                      {item.sourceUrl}
                    </figcaption>
                  </figure>
                ))}
              </div>
            </>
          )}
        </section>
      </div>
    </div>
  );
};

export default TelegramClipboardCopyPage;
