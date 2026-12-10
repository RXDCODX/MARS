import { Card } from "antd";
import { Link } from "react-router-dom";

export interface SoundRequestCardProperties {
  queueCount: number;
  currentTrack?: string | null;
  loading?: boolean;
  error?: string | null;
}

/** Очередь SoundRequest и текущий трек; переход на страницу заказов. */
const SoundRequestCard = ({
  queueCount,
  currentTrack,
  loading = false,
  error,
}: SoundRequestCardProperties) => (
  <Card
    className="min-w-[220px] flex-1 basis-[220px]"
    title="SoundRequest"
    extra={
      <Link to="/sr/tracklist" className="text-sm">
        К заказам
      </Link>
    }
    data-testid="card-sound-request"
  >
    <p className="m-0 text-[28px] leading-none font-semibold tracking-tight text-[var(--site-text-primary)]">
      {loading ? "…" : queueCount}
    </p>
    <p className="m-0 mt-1 text-[12px] text-[var(--site-text-secondary)]">
      треков в очереди
    </p>
    <p
      className="m-0 mt-2 truncate text-[12px] text-[var(--site-text-secondary)]"
      title={currentTrack ?? undefined}
    >
      {error
        ? error
        : currentTrack
          ? `Сейчас: ${currentTrack}`
          : "Сейчас ничего не играет"}
    </p>
  </Card>
);

export default SoundRequestCard;
