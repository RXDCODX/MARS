import { Card, Modal, Table } from "antd";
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
      <p className="m-0 text-[28px] leading-none font-semibold tracking-tight text-[var(--site-text-primary)]">
        {loading ? "…" : total}
      </p>
      <p className="m-0 mt-1 text-[12px] text-[var(--site-text-secondary)]">
        {error ? error : "файлов доступно"}
      </p>
      <div className="mt-2">
        <button
          type="button"
          className="cursor-pointer rounded border-0 bg-transparent p-0 text-[12px] text-[var(--site-text-accent)] focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[var(--site-focus-ring,var(--site-border-accent))]"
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
