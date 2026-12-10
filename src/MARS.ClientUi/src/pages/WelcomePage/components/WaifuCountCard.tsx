import { Card } from "antd";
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
    <p className="m-0 text-[28px] leading-none font-semibold tracking-tight text-[var(--site-text-primary)]">
      {loading ? "…" : count}
    </p>
    <p className="m-0 mt-1 text-[12px] text-[var(--site-text-secondary)]">
      {error ? error : "вайфу в каталоге"}
    </p>
  </Card>
);

export default WaifuCountCard;
