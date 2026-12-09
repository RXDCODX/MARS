import { Card, Typography } from "antd";
import { Link } from "react-router-dom";

export interface WaifuCountCardProperties {
  count: number;
  loading?: boolean;
  error?: string | null;
}

/** Сколько вайфу доступно в базе; переход в управление вайфу-роллом. */
const WaifuCountCard = ({
  count,
  loading = false,
  error,
}: WaifuCountCardProperties) => (
  <Card
    className="min-w-[200px] flex-1 basis-[200px]"
    title="Девочки WaifuAlerts"
    extra={
      <Link to="/waifu-roll" className="text-sm">
        Управлять
      </Link>
    }
    data-testid="card-waifu-count"
  >
    <Typography.Title level={3} className="m-0">
      {loading ? "…" : count}
    </Typography.Title>
    <Typography.Text type="secondary" className="text-xs">
      {error ? error : "вайфу в каталоге"}
    </Typography.Text>
  </Card>
);

export default WaifuCountCard;
