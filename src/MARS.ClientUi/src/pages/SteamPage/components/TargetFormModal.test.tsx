import { fireEvent, render, screen, waitFor } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";

import type { SteamStreamerDto, SteamTargetRequest } from "@/shared/api/steam";

import { Providers } from "@/tests/renderWithProviders";

import TargetFormModal from "./TargetFormModal";

type SubmitHandler = (
  streamerId: number,
  request: SteamTargetRequest
) => Promise<void>;

const streamer: SteamStreamerDto = {
  id: 1,
  twitchLogin: "pyro",
  twitchId: null,
  discordGuildId: "123456789012345678",
  discordChannelId: "223456789012345678",
  isEnabled: true,
  createdAtUtc: "2026-01-01T00:00:00Z",
  updatedAtUtc: "2026-01-01T00:00:00Z",
  targets: [],
};

const renderModal = (onSubmit: SubmitHandler) =>
  render(
    <Providers>
      <TargetFormModal
        streamers={[streamer]}
        initialStreamerId={streamer.id}
        onClose={() => undefined}
        onResolve={async input => input}
        onSubmit={onSubmit}
      />
    </Providers>
  );

const clickSave = () =>
  fireEvent.click(screen.getByRole("button", { name: "Сохранить" }));

describe("TargetFormModal: Discord user ID", () => {
  it("блокирует сохранение на невалидном id", async () => {
    const onSubmit = vi.fn(async () => undefined);
    renderModal(onSubmit);

    fireEvent.change(screen.getByLabelText(/SteamID64 или ссылка/), {
      target: { value: "76561198000000001" },
    });
    fireEvent.change(screen.getByLabelText(/Appid игр/), {
      target: { value: "730" },
    });
    fireEvent.change(screen.getByLabelText(/Discord user ID/), {
      target: { value: "1234" },
    });

    clickSave();

    expect(
      await screen.findByText("Discord user ID — 17–20 цифр (снежинка)")
    ).toBeInTheDocument();
    expect(onSubmit).not.toHaveBeenCalled();
  });

  it("сохраняет пустое поле как null и валидный id как есть", async () => {
    const onSubmit = vi.fn(async () => undefined);
    renderModal(onSubmit);

    fireEvent.change(screen.getByLabelText(/SteamID64 или ссылка/), {
      target: { value: "76561198000000001" },
    });
    fireEvent.change(screen.getByLabelText(/Appid игр/), {
      target: { value: "730" },
    });

    clickSave();

    await waitFor(() => {
      expect(onSubmit).toHaveBeenCalledTimes(1);
    });
    expect(onSubmit).toHaveBeenLastCalledWith(
      1,
      expect.objectContaining({ discordUserId: null })
    );

    fireEvent.change(screen.getByLabelText(/Discord user ID/), {
      target: { value: "123456789012345678" },
    });
    clickSave();

    await waitFor(() => {
      expect(onSubmit).toHaveBeenCalledTimes(2);
    });
    expect(onSubmit).toHaveBeenLastCalledWith(
      1,
      expect.objectContaining({ discordUserId: "123456789012345678" })
    );
  });
});
