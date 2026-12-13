import { create } from "zustand";

/**
 * Открытие модалки ключа доступа.
 *
 * Кнопка в шапке и напоминание на главной — разные компоненты, а форма одна.
 * Состояние вынесено сюда, чтобы они не передавали друг другу колбэки через
 * дерево и не держали по собственной копии модалки.
 */
interface ServiceApiKeyModalState {
  isOpen: boolean;
  open: () => void;
  close: () => void;
}

export const useServiceApiKeyModal = create<ServiceApiKeyModalState>(set => ({
  isOpen: false,
  open: () => set({ isOpen: true }),
  close: () => set({ isOpen: false }),
}));
