import { Card, Typography } from "antd";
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
    <Typography.Title level={3} className="m-0">
      {loading ? "…" : queueCount}
    </Typography.Title>
    <Typography.Text type="secondary" className="text-xs">
      треков в очереди
    </Typography.Text>
    <p className="m-0 mt-2 truncate text-xs" title={currentTrack ?? undefined}>
      {error
        ? error
        : currentTrack
          ? `Сейчас: ${currentTrack}`
          : "Сейчас ничего не играет"}
    </p>
  </Card>
);

export default SoundRequestCard;
