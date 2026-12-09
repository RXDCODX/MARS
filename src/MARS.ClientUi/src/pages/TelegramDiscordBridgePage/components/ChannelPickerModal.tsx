import { Button, Input, Modal } from "antd";
import { Check, Hash } from "lucide-react";
import { memo } from "react";

import { StateBlock } from "@/components/ui";

export interface ChannelPickerItem {
  id: string;
  title: string;
  subtitle?: string;
  meta: string;
}

interface ChannelPickerCardProps {
  item: ChannelPickerItem;
  selected: boolean;
  testId: string;
  onSelect: (id: string) => void;
}

const ChannelPickerCard = memo(
  ({ item, selected, testId, onSelect }: ChannelPickerCardProps) => (
    <button
      type="button"
      data-testid={testId}
      aria-pressed={selected}
      onClick={() => onSelect(item.id)}
      className={`flex w-full flex-col rounded-lg border px-3 py-2.5 text-left transition-colors focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[var(--site-focus-border)] ${
        selected
          ? "border-[var(--site-border-accent)] bg-[var(--site-hover-bg)]"
          : "border-[var(--site-border-primary)] hover:border-[var(--site-border-accent)]"
      }`}
    >
      <span className="flex items-center justify-between gap-2">
        <span className="truncate text-sm font-semibold text-[var(--site-text-primary)]">
          {item.title}
        </span>
        {selected && <Check size={16} aria-hidden="true" />}
      </span>
      {item.subtitle && (
        <span className="mt-0.5 flex items-center gap-1 truncate text-sm font-medium text-[var(--site-text-secondary)]">
          <Hash size={14} aria-hidden="true" />
          {item.subtitle}
        </span>
      )}
      <span className="mt-1 truncate text-xs text-[var(--site-text-tertiary)]">
        {item.meta}
      </span>
    </button>
  )
);

ChannelPickerCard.displayName = "ChannelPickerCard";

interface ChannelPickerModalProps {
  open: boolean;
  title: string;
  testIdPrefix: string;
  searchPlaceholder: string;
  searchValue: string;
  onSearchChange: (value: string) => void;
  items: ChannelPickerItem[];
  selectedId: string;
  loading: boolean;
  error?: string;
  onRetry: () => void;
  onSelect: (id: string) => void;
  onClose: () => void;
}

const ChannelPickerModal = memo(
  ({
    open,
    title,
    testIdPrefix,
    searchPlaceholder,
    searchValue,
    onSearchChange,
    items,
    selectedId,
    loading,
    error,
    onRetry,
    onSelect,
    onClose,
  }: ChannelPickerModalProps) => (
    <Modal
      open={open}
      onCancel={onClose}
      title={title}
      footer={null}
      centered
      width={testIdPrefix === "discord" ? 560 : 520}
      data-testid={`modal-${testIdPrefix}-picker`}
    >
      <Input
        aria-label={searchPlaceholder}
        placeholder={searchPlaceholder}
        value={searchValue}
        onChange={event => onSearchChange(event.target.value)}
        className="mb-3"
        allowClear
        data-testid={`input-${testIdPrefix}-search`}
      />

      {loading ? (
        <StateBlock.Loading description="Загрузка каналов..." />
      ) : error ? (
        <StateBlock.Error
          title="Не удалось загрузить каналы"
          subTitle={error}
          extra={<Button onClick={onRetry}>Повторить</Button>}
        />
      ) : items.length === 0 ? (
        <div data-testid={`empty-${testIdPrefix}-channels`}>
          <StateBlock.Empty description="Каналы не найдены" />
        </div>
      ) : (
        <div
          className="grid max-h-[400px] grid-cols-[repeat(auto-fill,minmax(200px,1fr))] gap-2 overflow-y-auto p-0.5"
          data-testid={`${testIdPrefix}-channel-grid`}
        >
          {items.map(item => (
            <ChannelPickerCard
              key={item.id}
              item={item}
              selected={selectedId === item.id}
              testId={`${testIdPrefix}-channel-card-${item.id}`}
              onSelect={onSelect}
            />
          ))}
        </div>
      )}
    </Modal>
  )
);

ChannelPickerModal.displayName = "ChannelPickerModal";

export default ChannelPickerModal;
