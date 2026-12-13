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
import { useServiceApiKeyModal } from "./serviceApiKeyModalStore";
import {
  ServiceApiKeyPromptToast,
  ServiceApiKeyRejectedToast,
} from "./ServiceApiKeyToasts";

/**
 * Сколько ждать между двумя напоминаниями об отказе ключа.
 *
 * Пачка запросов на странице иначе даст столько же тостов: каждый ответ 401
 * независим, а пользователю нужно одно сообщение.
 */
const REJECTION_TOAST_COOLDOWN_MS = 15_000;

/**
 * Постоянные идентификаторы тостов.
 *
 * `StrictMode` в разработке монтирует эффект дважды. Без идентификатора второй
 * вызов создаёт второй тост, а первый исчезает только после анимации — на экране
 * на мгновение оказываются два одинаковых напоминания. С одним и тем же `id`
 * второй вызов заменяет первый.
 */
const PROMPT_TOAST_ID = "service-api-key-prompt";
const REJECTION_TOAST_ID = "service-api-key-rejected";

/**
 * Где показывать тост.
 *
 * На телефоне тост шириной почти во весь экран в верхнем углу закрывает шапку
 * и кнопку меню: `Toaster` лежит выше `header` по z-index, и клик уходит в тост.
 * Поэтому напоминание показывается снизу — по центру на узких экранах и в
 * правом нижнем углу на десктопе, — а шапка остаётся доступной.
 */
function serviceApiKeyToastPosition(): "bottom-right" | "bottom-center" {
  const isNarrow =
    typeof globalThis.matchMedia === "function" &&
    globalThis.matchMedia("(max-width: 768px)").matches;

  return isNarrow ? "bottom-center" : "bottom-right";
}

/**
 * Хост ключа доступа: модалка, напоминание на главной и реакция на отказ.
 *
 * Живёт один раз — в `Layout`, поэтому модалка доступна и с главной, и из
 * шапки. Собственного состояния ключа нет: его владелец — модуль
 * `shared/api/serviceApiKey`, а `useServiceApiKey` даёт подписку.
 */
export default function ServiceApiKeyHost() {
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
            toast.remove(instance.id);
            openModal();
          }}
          onSnooze={() => {
            snoozeServiceApiKeyPrompt();
            toast.remove(instance.id);
          }}
        />
      ),
      // Напоминание требует решения: сам по себе оно не исчезает.
      {
        id: PROMPT_TOAST_ID,
        duration: Infinity,
        position: serviceApiKeyToastPosition(),
      }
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
                toast.remove(instance.id);
                openModal();
              }}
              onDismiss={() => toast.remove(instance.id)}
            />
          ),
          {
            duration: 8000,
            id: REJECTION_TOAST_ID,
            position: serviceApiKeyToastPosition(),
          }
        );
      }),
    [openModal]
  );

  return <ServiceApiKeyModal />;
}
