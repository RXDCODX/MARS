import { useEffect, useRef } from "react";
import toast from "react-hot-toast";
import { useLocation } from "react-router-dom";

import {
  isServiceApiKeyPromptSnoozed,
  onServiceApiKeyRejected,
  snoozeServiceApiKeyPrompt,
} from "@/shared/api/serviceApiKey";
import { useServiceApiKey } from "@/shared/hooks";

import ServiceApiKeyModal from "./ServiceApiKeyModal";
import {
  ServiceApiKeyPromptToast,
  ServiceApiKeyRejectedToast,
} from "./ServiceApiKeyToasts";
import { useServiceApiKeyModal } from "./serviceApiKeyModalStore";

/**
 * Сколько ждать между двумя напоминаниями об отказе ключа.
 *
 * Пачка запросов на странице иначе даст столько же тостов: каждый ответ 401
 * независим, а пользователю нужно одно сообщение.
 */
const REJECTION_TOAST_COOLDOWN_MS = 15000;

/**
 * Хост ключа доступа: модалка, напоминание на главной и реакция на отказ.
 *
 * Живёт один раз — в `Layout`, поэтому модалка доступна и с главной, и из
 * шапки. Собственного состояния ключа нет: его владелец — модуль
 * `shared/api/serviceApiKey`, а `useServiceApiKey` даёт подписку.
 */
const ServiceApiKeyHost = () => {
  const location = useLocation();
  const key = useServiceApiKey();
  const isModalOpen = useServiceApiKeyModal(state => state.isOpen);
  const openModal = useServiceApiKeyModal(state => state.open);
  const lastRejectionAt = useRef(0);

  useEffect(() => {
    if (key || isModalOpen) {
      return;
    }

    if (location.pathname !== "/" || isServiceApiKeyPromptSnoozed()) {
      return;
    }

    const toastId = toast.custom(
      instance => (
        <ServiceApiKeyPromptToast
          onOpen={() => {
            toast.dismiss(instance.id);
            openModal();
          }}
          onSnooze={() => {
            snoozeServiceApiKeyPrompt();
            toast.dismiss(instance.id);
          }}
        />
      ),
      // Напоминание требует решения: сам по себе оно не исчезает.
      { duration: Number.POSITIVE_INFINITY, position: "top-right" }
    );

    return () => toast.dismiss(toastId);
  }, [key, isModalOpen, location.pathname, openModal]);

  useEffect(
    () =>
      onServiceApiKeyRejected(() => {
        if (useServiceApiKeyModal.getState().isOpen) {
          return;
        }

        const now = Date.now();

        if (now - lastRejectionAt.current < REJECTION_TOAST_COOLDOWN_MS) {
          return;
        }

        lastRejectionAt.current = now;

        toast.custom(
          instance => (
            <ServiceApiKeyRejectedToast
              onOpen={() => {
                toast.dismiss(instance.id);
                openModal();
              }}
              onDismiss={() => toast.dismiss(instance.id)}
            />
          ),
          { duration: 8000, position: "top-right" }
        );
      }),
    [openModal]
  );

  return <ServiceApiKeyModal />;
};

export default ServiceApiKeyHost;
