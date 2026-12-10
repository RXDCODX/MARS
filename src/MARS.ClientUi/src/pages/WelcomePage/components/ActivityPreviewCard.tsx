import { Button, Card, Modal, Typography } from "antd";
import { useState } from "react";
import { Link } from "react-router-dom";

import type { BusinessActivity } from "@/shared/api/activity";

import ActivityTable from "./ActivityTable";

export interface ActivityPreviewCardProperties {
  items: BusinessActivity[];
  loading?: boolean;
  error?: string | null;
  stale?: boolean;
}

/**
 * Мини-версия журнала: карточка показывает счётчик и последнее событие, а
 * десять строк открываются в модалке. Ссылка на полный журнал — и в карточке,
 * и вверху модалки.
 */
const ActivityPreviewCard = ({
  items,
  loading = false,
  error,
  stale = false,
}: ActivityPreviewCardProperties) => {
  const [open, setOpen] = useState(false);
  const latest = items[0];

  return (
    <Card
      className="min-w-[240px] flex-1 basis-[240px]"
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
          <p className="m-0 text-[28px] leading-none font-semibold tracking-tight text-[var(--site-text-primary)]">
            {loading ? "…" : items.length}
          </p>
          <p className="m-0 mt-1 text-[12px] text-[var(--site-text-secondary)]">
            событий за 24 часа
          </p>
          <p className="m-0 mt-2 truncate text-[12px]" title={latest?.message}>
            {latest
              ? `${latest.service}: ${latest.message}`
              : "Событий пока нет"}
          </p>
          {stale && (
            <p className="m-0 mt-1 text-[12px] text-[var(--site-text-secondary)]">
              Данные из кеша, обновляются…
            </p>
          )}
          <Button
            size="small"
            className="mt-2"
            onClick={() => setOpen(true)}
            disabled={loading}
          >
            Последние 10
          </Button>
        </>
      )}

      <Modal
        open={open}
        title="Бизнес-активности"
        footer={null}
        width={1200}
        onCancel={() => setOpen(false)}
        destroyOnHidden
      >
        <div className="mb-2">
          <Link to="/activity" className="text-sm">
            Открыть полностью
          </Link>
        </div>
        <ActivityTable
          items={items}
          loading={loading}
          pageSize={0}
          emptyText="Активностей за последние 24 часа нет"
        />
      </Modal>
    </Card>
  );
};

export default ActivityPreviewCard;
