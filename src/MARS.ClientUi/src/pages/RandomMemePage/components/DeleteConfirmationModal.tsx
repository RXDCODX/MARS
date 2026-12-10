import { Button, Modal, Spin } from "antd";
import { AlertTriangle, Trash2 } from "lucide-react";
import React from "react";

import { DeleteConfirmationModalProps as DeleteConfirmationModalProperties } from "../RandomMemePage.types";

const DeleteConfirmationModal: React.FC<DeleteConfirmationModalProperties> = ({
  isOpen,
  itemType,
  itemName,
  isDeleting,
  onConfirm,
  onCancel,
}) => {
  const handleConfirm = async () => {
    try {
      await onConfirm();
    } catch (error) {
      console.error("Ошибка при удалении:", error);
    }
  };

  const getItemTypeText = () =>
    itemType === "type" ? "тип мема" : "заказ мема";

  const getItemTypeTextAccusative = () =>
    itemType === "type" ? "тип мема" : "заказ мема";

  return (
    <Modal
      open={isOpen}
      onCancel={onCancel}
      centered
      title="Подтверждение удаления"
      footer={
        <div style={{ display: "flex", gap: 8, justifyContent: "flex-end" }}>
          <Button onClick={onCancel} disabled={isDeleting}>
            Отмена
          </Button>
          <Button
            danger
            onClick={handleConfirm}
            disabled={isDeleting}
            icon={isDeleting ? undefined : <Trash2 size={16} />}
          >
            {isDeleting ? (
              <>
                <Spin size="small" />
                Удаление...
              </>
            ) : (
              `Удалить ${getItemTypeTextAccusative()}`
            )}
          </Button>
        </div>
      }
    >
      <p style={{ marginTop: 0 }}>
        Удалить {getItemTypeText()} <strong>«{itemName}»</strong>? Действие
        нельзя отменить.
      </p>

      {itemType === "type" && (
        <p
          style={{
            display: "flex",
            gap: 8,
            margin: 0,
            color: "var(--site-text-warning)",
            fontSize: "0.875rem",
          }}
        >
          <AlertTriangle size={16} aria-hidden="true" />
          Вместе с типом будут удалены все связанные с ним заказы.
        </p>
      )}
    </Modal>
  );
};

export default DeleteConfirmationModal;
