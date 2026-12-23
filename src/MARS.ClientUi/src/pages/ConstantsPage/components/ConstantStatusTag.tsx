import { Tag } from "antd";

import type { ConstantRow } from "../ConstantsPage.types";

const ConstantStatusTag: React.FC<{ row: ConstantRow }> = ({ row }) => {
  if (row.orphan) {
    return <Tag color="error">сирота</Tag>;
  }

  if (row.isOverridden) {
    return <Tag color="warning">переопределено</Tag>;
  }

  return <Tag>по умолчанию</Tag>;
};

export default ConstantStatusTag;
