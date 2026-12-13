import { KeyOutlined } from "@ant-design/icons";
import { Button, Tooltip } from "antd";
import { useCallback } from "react";

import { useServiceApiKeyModal } from "@/components/ServiceApiKey/serviceApiKeyModalStore";
import { useServiceApiKey } from "@/shared/hooks";

/**
 * Вход в форму ключа доступа.
 *
 * На широком экране — иконка: в шапке уже несколько кнопок, и ещё одна
 * текстовая сжимала бы строку на 1025px. Состояние («задан» / «не задан»)
 * озвучивается в `aria-label` и показывается в подсказке, поэтому не сводится
 * к цвету. В мобильном меню — та же кнопка с текстом и явным состоянием.
 */
export const ServiceApiKeyButton = () => {
  const key = useServiceApiKey();
  const open = useServiceApiKeyModal(state => state.open);
  const stateLabel = key ? "задан" : "не задан";

  const handleOpen = useCallback(() => open(), [open]);

  return (
    <Tooltip title={`Ключ доступа к сервисам: ${stateLabel}`}>
      <Button
        type="text"
        size="small"
        icon={<KeyOutlined aria-hidden="true" />}
        onClick={handleOpen}
        aria-label={`Ключ доступа к сервисам: ${stateLabel}`}
        data-testid="nav-service-api-key"
      />
    </Tooltip>
  );
};

interface ServiceApiKeyMenuItemProperties {
  onBeforeOpen?: () => void;
}

/** Пункт мобильного меню: текст и состояние вместо иконки без подписи. */
export const ServiceApiKeyMenuItem = ({
  onBeforeOpen,
}: ServiceApiKeyMenuItemProperties) => {
  const key = useServiceApiKey();
  const open = useServiceApiKeyModal(state => state.open);

  const handleOpen = useCallback(() => {
    onBeforeOpen?.();
    open();
  }, [onBeforeOpen, open]);

  return (
    <Button
      type="text"
      block
      icon={<KeyOutlined aria-hidden="true" />}
      onClick={handleOpen}
      className="justify-start"
      data-testid="nav-service-api-key-mobile"
    >
      Ключ доступа — {key ? "задан" : "не задан"}
    </Button>
  );
};
