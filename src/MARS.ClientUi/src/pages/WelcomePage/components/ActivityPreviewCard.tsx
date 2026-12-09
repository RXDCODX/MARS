import { Card, Typography } from "antd";
import { Link } from "react-router-dom";

import type { BusinessActivity } from "@/shared/api/activity";

import ActivityTable from "./ActivityTable";

export interface ActivityPreviewCardProperties {
  items: BusinessActivity[];
  loading?: boolean;
  error?: string | null;
  stale?: boolean;
}

/** Мини-версия журнала активностей: десять последних строк и переход на /activity. */
const ActivityPreviewCard = ({
  items,
  loading = false,
  error,
  stale = false,
}: ActivityPreviewCardProperties) => (
  <Card
    className="min-w-[420px] flex-[2] basis-[420px]"
    title="Бизнес-активности"
    extra={
      <Link to="/activity" className="text-sm">
        Открыть полностью
      </Link>
    }
    data-testid="card-business-activity"
  >
    {error && !items.length ? (
      <Typography.Text type="danger">{error}</Typography.Text>
    ) : (
      <>
        {stale && (
          <Typography.Text type="secondary" className="mb-2 block text-xs">
            Данные из кеша, обновляются…
          </Typography.Text>
        )}
        <ActivityTable
          items={items}
          loading={loading}
          pageSize={0}
          emptyText="Активностей за последние 24 часа нет"
        />
      </>
    )}
  </Card>
);

export default ActivityPreviewCard;
