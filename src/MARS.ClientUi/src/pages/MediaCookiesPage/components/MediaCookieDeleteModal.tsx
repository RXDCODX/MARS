import { Modal } from "antd";

import { Button } from "@/components/ui";

interface MediaCookieDeleteModalProperties {
  open: boolean;
  providerTitle: string;
  deleting: boolean;
  onCancel: () => void;
  onConfirm: () => void;
}

const MediaCookieDeleteModal = ({
  open,
  providerTitle,
  deleting,
  onCancel,
  onConfirm,
}: MediaCookieDeleteModalProperties) => (
  <Modal
    open={open}
    onCancel={deleting ? undefined : onCancel}
    title={`Удалить cookies ${providerTitle}?`}
    footer={
      <div className="flex justify-end gap-2">
        <Button onClick={onCancel} disabled={deleting}>
          Отмена
        </Button>
        <Button danger loading={deleting} onClick={onConfirm}>
          Удалить cookies
        </Button>
      </div>
    }
    centered
    destroyOnHidden
    closable={!deleting}
  >
    <div className="flex flex-col gap-3 text-sm leading-relaxed">
      <p className="m-0">
        Будут удалены только cookies, сохранённые через интерфейс MARS
        (управляемые cookies) для провайдера «{providerTitle}».
      </p>
      <p className="m-0">
        Если настроен общий резервный файл окружения, сервис вернётся к нему.
        Иначе cookies провайдера останутся не настроенными. Действие нельзя
        отменить.
      </p>
    </div>
  </Modal>
);

export default MediaCookieDeleteModal;
