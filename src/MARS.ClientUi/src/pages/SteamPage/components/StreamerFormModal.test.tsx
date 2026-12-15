import { fireEvent, render, screen, waitFor } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";

import type {
  SteamStreamerDto,
  SteamStreamerRequest,
} from "@/shared/api/steam";

import { Providers } from "@/tests/renderWithProviders";

import StreamerFormModal from "./StreamerFormModal";

type SubmitHandler = (request: SteamStreamerRequest) => Promise<void>;

const streamer: SteamStreamerDto = {
  id: 7,
  twitchLogin: "pyro",
  twitchId: "twitch-42",
  discordGuildId: "123456789012345678",
  discordChannelId: "223456789012345678",
  isEnabled: false,
  createdAtUtc: "2026-01-01T00:00:00Z",
  updatedAtUtc: "2026-01-01T00:00:00Z",
  targets: [],
};

const renderModal = (
  onSubmit: SubmitHandler,
  props: { streamer?: SteamStreamerDto; onClose?: () => void } = {}
) =>
  render(
    <Providers>
      <StreamerFormModal
        streamer={props.streamer}
        onClose={props.onClose ?? (() => undefined)}
        onSubmit={onSubmit}
      />
    </Providers>
  );

const clickSave = () =>
  fireEvent.click(screen.getByRole("button", { name: "Сохранить" }));

const loginInput = () =>
  screen.getByLabelText<HTMLInputElement>("Логин Twitch");

const discordInputs = () =>
  screen.getAllByPlaceholderText("Например: 123456789012345678");

describe("StreamerFormModal", () => {
  it("создание: сабмит с триммом логина и Discord id", async () => {
    const onSubmit = vi.fn(async () => undefined);
    renderModal(onSubmit);

    expect(screen.getByText("Новый стример")).toBeTruthy();
    fireEvent.change(loginInput(), { target: { value: "new_login1" } });
    const [guild, channel] = discordInputs();
    fireEvent.change(guild!, {
      target: { value: " 123456789012345678 " },
    });
    fireEvent.change(channel!, { target: { value: "223456789012345678" } });
    clickSave();

    await waitFor(() => {
      expect(onSubmit).toHaveBeenCalledWith({
        twitchLogin: "new_login1",
        twitchId: null,
        discordGuildId: "123456789012345678",
        discordChannelId: "223456789012345678",
        isEnabled: true,
      });
    });
  });

  it("создание: пустые Discord id уходят как null, выключенный свитч — false", async () => {
    const onSubmit = vi.fn(async () => undefined);
    renderModal(onSubmit);

    fireEvent.change(loginInput(), { target: { value: "streamer1" } });
    fireEvent.click(screen.getByRole("switch", { name: /Стример включён/ }));
    clickSave();

    await waitFor(() => {
      expect(onSubmit).toHaveBeenCalledWith(
        expect.objectContaining({
          discordGuildId: null,
          discordChannelId: null,
          isEnabled: false,
        })
      );
    });
  });

  it("валидация: пустой логин", async () => {
    const onSubmit = vi.fn(async () => undefined);
    renderModal(onSubmit);

    clickSave();

    expect(
      await screen.findByText("Введите логин стримера в Twitch")
    ).toBeTruthy();
    expect(onSubmit).not.toHaveBeenCalled();
  });

  it("валидация: логин не по паттерну", async () => {
    const onSubmit = vi.fn(async () => undefined);
    renderModal(onSubmit);

    fireEvent.change(loginInput(), { target: { value: "ab!" } });
    clickSave();

    expect(
      await screen.findByText(
        "Логин Twitch: 3–25 символов, латиница, цифры и подчёркивание"
      )
    ).toBeTruthy();
    expect(onSubmit).not.toHaveBeenCalled();
  });

  it("валидация: нецифровые Discord id сервера и канала", async () => {
    const onSubmit = vi.fn(async () => undefined);
    renderModal(onSubmit);

    fireEvent.change(loginInput(), { target: { value: "streamer1" } });
    const [guild, channel] = discordInputs();
    fireEvent.change(guild!, { target: { value: "abc" } });
    fireEvent.change(channel!, { target: { value: "12x" } });
    clickSave();

    expect(
      await screen.findByText("ID сервера Discord — только цифры")
    ).toBeTruthy();
    expect(
      await screen.findByText("ID канала Discord — только цифры")
    ).toBeTruthy();
    expect(onSubmit).not.toHaveBeenCalled();
  });

  it("редактирование: предзаполнение и сохранение twitchId", async () => {
    const onSubmit = vi.fn(async () => undefined);
    renderModal(onSubmit, { streamer });

    expect(screen.getByText("Изменить стримера")).toBeTruthy();
    expect(loginInput()).toHaveValue("pyro");
    const [guild, channel] = discordInputs();
    expect(guild).toHaveValue("123456789012345678");
    expect(channel).toHaveValue("223456789012345678");

    clickSave();

    await waitFor(() => {
      expect(onSubmit).toHaveBeenCalledWith({
        twitchLogin: "pyro",
        twitchId: "twitch-42",
        discordGuildId: "123456789012345678",
        discordChannelId: "223456789012345678",
        isEnabled: false,
      });
    });
  });

  it("ошибка onSubmit показывается alert-ом «Стример не сохранён»", async () => {
    const onSubmit = vi.fn(async () => {
      throw new Error("Сервер отказал");
    });
    renderModal(onSubmit);

    fireEvent.change(loginInput(), { target: { value: "streamer1" } });
    clickSave();

    await waitFor(() => {
      expect(document.body.textContent).toContain("Стример не сохранён");
      expect(document.body.textContent).toContain("Сервер отказал");
    });
  });

  it("«Отмена» вызывает onClose", async () => {
    const onClose = vi.fn();
    renderModal(
      vi.fn(async () => undefined),
      { onClose }
    );

    fireEvent.click(screen.getByRole("button", { name: "Отмена" }));

    expect(onClose).toHaveBeenCalled();
  });
});
