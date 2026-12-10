import { Alert, Button, Flex, Spin } from "antd";
import {
  ArrowLeft,
  Download,
  Edit,
  Eye,
  EyeOff,
  Image,
  RefreshCw,
  Trash2,
} from "lucide-react";
import { memo, useCallback, useEffect, useMemo, useState } from "react";

import { RandomMeme } from "@/shared/api";

import styles from "../RandomMemePage.module.scss";
import {
  RandomMemeOrderDetailsProps as RandomMemeOrderDetailsProperties,
  RandomMemeTypeDetailsProps as RandomMemeTypeDetailsProperties,
} from "../RandomMemePage.types";

const RandomMemeTypeDetails: React.FC<RandomMemeTypeDetailsProperties> = ({
  memeType,
  isLoading,
  onBack,
  onEdit,
  onDelete,
  onRefresh,
}) => (
  <div>
    <header className={styles.pageHeader}>
      <div className={styles.headerMain}>
        <Button
          size="small"
          onClick={onBack}
          icon={<ArrowLeft size={14} />}
          aria-label="Назад к списку"
        />
        <div>
          <h1 className={styles.pageTitle}>Тип мема</h1>
          <p className={styles.headerNote}>{memeType.name}</p>
        </div>
      </div>

      <Flex gap={8} wrap="wrap">
        <Button
          size="small"
          onClick={onRefresh}
          disabled={isLoading}
          icon={<RefreshCw size={14} />}
        >
          Обновить
        </Button>
        <Button size="small" onClick={onEdit} icon={<Edit size={14} />}>
          Изменить
        </Button>
        <Button
          danger
          size="small"
          onClick={onDelete}
          icon={<Trash2 size={14} />}
        >
          Удалить
        </Button>
      </Flex>
    </header>

    <section className={styles.panel}>
      <h2 className={styles.panelTitle}>Информация</h2>
      <dl className={styles.infoList}>
        <div className={styles.infoRow}>
          <dt>ID</dt>
          <dd>{memeType.id}</dd>
        </div>
        <div className={styles.infoRow}>
          <dt>Название</dt>
          <dd>{memeType.name}</dd>
        </div>
        <div className={styles.infoRow}>
          <dt>Папка</dt>
          <dd>
            <code className={styles.code}>{memeType.folderPath}</code>
          </dd>
        </div>
      </dl>
    </section>
  </div>
);

const RandomMemeOrderDetails: React.FC<RandomMemeOrderDetailsProperties> = ({
  memeOrder,
  isLoading,
  onBack,
  onEdit,
  onDelete,
  onRefresh,
}) => {
  const api = useMemo(() => new RandomMeme(), []);

  const [memeImageUrl, setMemeImageUrl] = useState<string | null>(null);
  const [isImageLoading, setIsImageLoading] = useState(false);
  const [imageError, setImageError] = useState<string | null>(null);
  const [showImage, setShowImage] = useState(true);

  const loadMemeMedia = useCallback(async () => {
    if (!memeOrder?.id) return;

    try {
      setIsImageLoading(true);
      setImageError(null);

      await api.randomMemeFileDetail(memeOrder.id);

      const mediaUrl = `/api/RandomMeme/file/${memeOrder.id}`;
      setMemeImageUrl(mediaUrl);
    } catch (error) {
      console.error("Ошибка загрузки медиа файла мема:", error);
      const errorMessage =
        error instanceof Error ? error.message : "Неизвестная ошибка";
      setImageError(errorMessage);
    } finally {
      setIsImageLoading(false);
    }
  }, [api, memeOrder?.id]);

  const getMediaType = useCallback((filePath: string) => {
    const extension = filePath.split(".").pop()?.toLowerCase();

    const imageExtensions = ["jpg", "jpeg", "png", "gif", "bmp", "webp", "svg"];
    const videoExtensions = ["mp4", "avi", "mov", "wmv", "flv", "webm", "mkv"];
    const audioExtensions = ["mp3", "wav", "ogg", "aac", "flac", "m4a"];

    if (imageExtensions.includes(extension || "")) {
      return "image";
    }
    if (videoExtensions.includes(extension || "")) {
      return "video";
    }
    if (audioExtensions.includes(extension || "")) {
      return "audio";
    }

    return "unknown";
  }, []);

  useEffect(() => {
    if (memeOrder?.id) {
      loadMemeMedia();
    } else {
      setMemeImageUrl(null);
      setImageError(null);
    }
  }, [memeOrder?.id, loadMemeMedia]);

  if (isLoading) {
    return (
      <div className={styles.loadingBox}>
        <Spin size="large" />
        <p className={styles.loadingText}>Загрузка деталей...</p>
      </div>
    );
  }

  if (!memeOrder) {
    return (
      <Alert
        type="warning"
        showIcon
        message="Элемент не найден"
        description={
          <div>
            <p>Запрашиваемый элемент не существует или был удален.</p>
            <Button
              onClick={onBack}
              icon={<ArrowLeft size={14} />}
              size="small"
            >
              Вернуться к списку
            </Button>
          </div>
        }
      />
    );
  }

  return (
    <div>
      <header className={styles.pageHeader}>
        <div className={styles.headerMain}>
          <Button
            size="small"
            onClick={onBack}
            icon={<ArrowLeft size={14} />}
            aria-label="Назад к списку"
          />
          <div>
            <h1 className={styles.pageTitle}>Заказ мема</h1>
            <p className={styles.headerNote}>#{memeOrder.order}</p>
          </div>
        </div>

        <Flex gap={8} wrap="wrap">
          <Button
            size="small"
            onClick={onRefresh}
            disabled={isLoading}
            icon={<RefreshCw size={14} />}
          >
            Обновить
          </Button>
          <Button size="small" onClick={onEdit} icon={<Edit size={14} />}>
            Изменить
          </Button>
          <Button
            danger
            size="small"
            onClick={onDelete}
            icon={<Trash2 size={14} />}
          >
            Удалить
          </Button>
        </Flex>
      </header>

      <section className={styles.panel}>
        <div className={styles.panelHeader}>
          <h2 className={styles.panelTitle}>Медиа</h2>
          <Flex gap={8}>
            <Button
              size="small"
              onClick={() => setShowImage(!showImage)}
              icon={showImage ? <EyeOff size={14} /> : <Eye size={14} />}
            >
              {showImage ? "Скрыть" : "Показать"}
            </Button>
            <Button
              size="small"
              onClick={loadMemeMedia}
              disabled={isImageLoading}
              icon={
                <RefreshCw
                  size={14}
                  className={isImageLoading ? styles.spin : ""}
                />
              }
            >
              Обновить
            </Button>
          </Flex>
        </div>

        {isImageLoading ? (
          <div className={styles.mediaLoading}>
            <Spin />
            <p className={styles.loadingText}>Загружаем медиа файл...</p>
          </div>
        ) : imageError ? (
          <Alert
            type="error"
            showIcon
            message="Ошибка загрузки медиа файла"
            description={
              <div>
                <p>{imageError}</p>
                <Button size="small" onClick={loadMemeMedia}>
                  Попробовать снова
                </Button>
              </div>
            }
          />
        ) : memeImageUrl && showImage ? (
          <div className={styles.mediaBody}>
            {(() => {
              const mediaType = getMediaType(memeOrder.filePath);

              switch (mediaType) {
                case "image": {
                  return (
                    <img
                      src={memeImageUrl}
                      alt={`Мем #${memeOrder.order}`}
                      className={styles.memeImage}
                      onError={() => {
                        setImageError("Не удалось загрузить изображение");
                      }}
                    />
                  );
                }

                case "video": {
                  return (
                    <video
                      src={memeImageUrl}
                      controls
                      className={styles.memeImage}
                      onError={() => {
                        setImageError("Не удалось загрузить видео");
                      }}
                    >
                      Ваш браузер не поддерживает видео элемент.
                    </video>
                  );
                }

                case "audio": {
                  return (
                    <Flex vertical align="center" gap={12}>
                      <Image size={40} className={styles.mediaIcon} />
                      <audio
                        src={memeImageUrl}
                        controls
                        className={styles.memeAudio}
                        onError={() => {
                          setImageError("Не удалось загрузить аудио");
                        }}
                      >
                        Ваш браузер не поддерживает аудио элемент.
                      </audio>
                    </Flex>
                  );
                }

                default: {
                  return (
                    <Flex vertical align="center" gap={12}>
                      <Image size={40} className={styles.mediaIcon} />
                      <p className={styles.emptyText}>
                        Неподдерживаемый тип файла:{" "}
                        {memeOrder.filePath.split(".").pop()}
                      </p>
                      <Button
                        size="small"
                        onClick={() => window.open(memeImageUrl, "_blank")}
                        icon={<Eye size={14} />}
                      >
                        Открыть файл
                      </Button>
                    </Flex>
                  );
                }
              }
            })()}

            <div className={styles.memeActions}>
              <Button
                size="small"
                onClick={() => window.open(memeImageUrl, "_blank")}
                icon={<Eye size={14} />}
              >
                Открыть в новой вкладке
              </Button>
              <Button
                size="small"
                onClick={() => {
                  const link = document.createElement("a");
                  link.href = memeImageUrl;
                  const extension =
                    memeOrder.filePath.split(".").pop() || "file";
                  link.download = `meme_${memeOrder.order}.${extension}`;
                  document.body.append(link);
                  link.click();
                  link.remove();
                }}
                icon={<Download size={14} />}
              >
                Скачать
              </Button>
            </div>
          </div>
        ) : (
          <div className={styles.memePlaceholder}>
            <Image size={40} className={styles.mediaIcon} />
            <p className={styles.emptyText}>Медиа файл скрыт</p>
            <Button
              size="small"
              onClick={() => setShowImage(true)}
              icon={<Eye size={14} />}
            >
              Показать медиа файл
            </Button>
          </div>
        )}
      </section>

      <section className={styles.panel}>
        <h2 className={styles.panelTitle}>Информация</h2>
        <dl className={styles.infoList}>
          <div className={styles.infoRow}>
            <dt>ID</dt>
            <dd>{memeOrder.id.slice(0, 8)}...</dd>
          </div>
          <div className={styles.infoRow}>
            <dt>Порядок</dt>
            <dd>#{memeOrder.order}</dd>
          </div>
          <div className={styles.infoRow}>
            <dt>Файл</dt>
            <dd>
              <code className={styles.code}>{memeOrder.filePath}</code>
            </dd>
          </div>
          <div className={styles.infoRow}>
            <dt>Расширение</dt>
            <dd>
              {memeOrder.filePath.split(".").pop()?.toUpperCase() || "N/A"}
            </dd>
          </div>
          <div className={styles.infoRow}>
            <dt>Размер файла</dt>
            <dd className={styles.mutedValue}>Недоступно через API</dd>
          </div>
          {memeOrder.type && (
            <>
              <div className={styles.infoRow}>
                <dt>Тип</dt>
                <dd>
                  {memeOrder.type.name} · #{memeOrder.type.id}
                </dd>
              </div>
              <div className={styles.infoRow}>
                <dt>Папка типа</dt>
                <dd>
                  <code className={styles.code}>
                    {memeOrder.type.folderPath}
                  </code>
                </dd>
              </div>
            </>
          )}
        </dl>
      </section>
    </div>
  );
};

const RandomMemeDetails: React.FC<
  RandomMemeTypeDetailsProperties | RandomMemeOrderDetailsProperties
> = properties =>
  "memeType" in properties ? (
    <RandomMemeTypeDetails {...properties} />
  ) : (
    <RandomMemeOrderDetails {...properties} />
  );

export default memo(RandomMemeDetails);
export { RandomMemeTypeDetails, RandomMemeOrderDetails };
