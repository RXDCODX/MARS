import {
  fireEvent,
  render,
  screen,
  waitFor,
  within,
} from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";

import { Providers } from "@/tests/renderWithProviders";

import type { LinkRulesClients } from "../linkRulesUi";
import { ChatPickerModal } from "./ChatPickerModal";

function makeClients() {
  const telegramChatsList = vi.fn(async () => ({
    data: {
      data: [
        { id: "100", title: "Общий чат" },
        { id: "200", title: "Игровой чат" },
      ],
    },
  }));
  const discordChannelsList = vi.fn(async () => ({
    data: { data: [{ id: "300", title: "Discord Lounge" }] },
  }));
  const clients = {
    telegram: { telegramLinkRulesChatsList: telegramChatsList },
    discord: { discordLinkRulesChannelsList: discordChannelsList },
  } as unknown as LinkRulesClients;
  return { clients, telegramChatsList, discordChannelsList };
}

function setup(
  props: {
    platforms?: Array<"Telegram" | "Discord">;
    selected?: Array<{
      platform: "Telegram" | "Discord";
      externalId: string;
      title: string;
    }>;
    clients?: LinkRulesClients;
  } = {}
) {
  const made = makeClients();
  const onClose = vi.fn();
  const onConfirm = vi.fn();
  render(
    <Providers>
      <ChatPickerModal
        platforms={props.platforms ?? ["Telegram"]}
        selected={props.selected ?? []}
        clients={props.clients ?? made.clients}
        onClose={onClose}
        onConfirm={onConfirm}
      />
    </Providers>
  );
  return { ...made, onClose, onConfirm };
}

describe("ChatPickerModal", () => {
  beforeEach(() => {
    vi.clearAllMocks();
  });

  it("грузит только Telegram-чаты для Telegram-платформы и рендерит их", async () => {
    const { telegramChatsList, discordChannelsList } = setup();

    expect(await screen.findByText("Общий чат")).toBeTruthy();
    expect(screen.getByText("Игровой чат")).toBeTruthy();
    expect(screen.getByText(/Telegram · ID: 100/)).toBeTruthy();
    expect(telegramChatsList).toHaveBeenCalled();
    expect(discordChannelsList).not.toHaveBeenCalled();
  });

  it("грузит обе платформы, когда выбраны обе", async () => {
    const { telegramChatsList, discordChannelsList } = setup({
      platforms: ["Telegram", "Discord"],
    });

    expect(await screen.findByText("Discord Lounge")).toBeTruthy();
    expect(screen.getByText(/Discord · ID: 300/)).toBeTruthy();
    expect(telegramChatsList).toHaveBeenCalled();
    expect(discordChannelsList).toHaveBeenCalled();
  });

  it("выбор чата подсвечивается в кнопке подтверждения и передаётся в onConfirm", async () => {
    const { onConfirm } = setup();
    await screen.findByText("Общий чат");

    const dialog = screen.getByRole("dialog");
    fireEvent.click(within(dialog).getByLabelText(/Общий чат/));

    const okButton = within(dialog).getByRole("button", {
      name: /Добавить \(1\)/,
    });
    fireEvent.click(okButton);

    expect(onConfirm).toHaveBeenCalledWith([
      { platform: "Telegram", externalId: "100", title: "Общий чат" },
    ]);
  });

  it("предвыбранные чаты уже отмечены, повторный клик снимает выбор", async () => {
    const { onConfirm } = setup({
      selected: [
        { platform: "Telegram", externalId: "100", title: "Общий чат" },
      ],
    });
    await screen.findByText("Общий чат");

    const dialog = screen.getByRole("dialog");
    expect(
      within(dialog).getByRole("button", { name: /Добавить \(1\)/ })
    ).toBeTruthy();

    fireEvent.click(within(dialog).getByLabelText(/Общий чат/));
    fireEvent.click(within(dialog).getByRole("button", { name: "Добавить" }));

    expect(onConfirm).toHaveBeenCalledWith([]);
  });

  it("поиск фильтрует чаты по названию и ID", async () => {
    setup();
    await screen.findByText("Общий чат");

    fireEvent.change(screen.getByLabelText("Поиск чатов"), {
      target: { value: "игровой" },
    });

    expect(screen.queryByText("Общий чат")).toBeNull();
    expect(screen.getByText("Игровой чат")).toBeTruthy();

    fireEvent.change(screen.getByLabelText("Поиск чатов"), {
      target: { value: "100" },
    });

    expect(screen.getByText("Общий чат")).toBeTruthy();
    expect(screen.queryByText("Игровой чат")).toBeNull();
  });

  it("показывает пустое состояние, когда чаты не найдены", async () => {
    setup();
    await screen.findByText("Общий чат");

    fireEvent.change(screen.getByLabelText("Поиск чатов"), {
      target: { value: "несуществующий" },
    });

    expect(await screen.findByText("Чаты не найдены")).toBeTruthy();
  });

  it("показывает ошибку загрузки с кнопкой повтора", async () => {
    const failing = makeClients();
    failing.telegramChatsList.mockRejectedValue(new Error("сеть мертва"));
    setup({ clients: failing.clients });

    expect(
      await screen.findByText(/Не удалось загрузить чаты: сеть мертва/)
    ).toBeTruthy();
    expect(screen.getByRole("button", { name: "Повторить" })).toBeTruthy();
  });

  it("Отмена вызывает onClose", async () => {
    const { onClose } = setup();
    await screen.findByText("Общий чат");

    fireEvent.click(
      within(screen.getByRole("dialog")).getByRole("button", { name: "Отмена" })
    );

    await waitFor(() => {
      expect(onClose).toHaveBeenCalled();
    });
  });
});
