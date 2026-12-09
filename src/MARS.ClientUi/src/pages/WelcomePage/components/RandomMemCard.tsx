import { Card, Modal, Table, Typography } from "antd";
import { useState } from "react";
import { Link } from "react-router-dom";

import type { RandomMemType } from "@/shared/api/homeCards";

export interface RandomMemCardProperties {
  total: number;
  types: RandomMemType[];
  loading?: boolean;
  error?: string | null;
}

/** Сколько файлов доступно RandomMem; разбивка по типам — в модалке. */
const RandomMemCard = ({
  total,
  types,
  loading = false,
  error,
}: RandomMemCardProperties) => {
  const [open, setOpen] = useState(false);

  return (
    <Card
      className="min-w-[220px] flex-1 basis-[220px]"
      title="RandomMem"
      extra={
        <Link to="/random-meme" className="text-sm">
          Управлять
        </Link>
      }
      data-testid="card-random-mem"
    >
      <Typography.Title level={3} className="m-0">
        {loading ? "…" : total}
      </Typography.Title>
      <Typography.Text type="secondary" className="text-xs">
        {error ? error : "файлов доступно"}
      </Typography.Text>
      <div className="mt-2">
        <button
          type="button"
          className="cursor-pointer border-0 bg-transparent p-0 text-xs text-[var(--site-text-accent)]"
          onClick={() => setOpen(true)}
          disabled={loading}
        >
          Разбивка по типам
        </button>
      </div>

      <Modal
        open={open}
        title="RandomMem: файлы по типам"
        footer={null}
        onCancel={() => setOpen(false)}
        destroyOnHidden
      >
        <Table<RandomMemType>
          size="small"
          rowKey="id"
          dataSource={types}
          pagination={false}
          locale={{ emptyText: "Типы не настроены" }}
          columns={[
            { title: "Тип", dataIndex: "name", key: "name" },
            { title: "Файлов", dataIndex: "count", key: "count", width: 120 },
          ]}
        />
      </Modal>
    </Card>
  );
};

export default RandomMemCard;
