import { fireEvent, render, screen, waitFor } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";

const mocks = vi.hoisted(() => ({
  detail: vi.fn(),
}));

vi.mock("@/shared/api/http-clients/TwitchUsers", () => ({
  TwitchUsers: class {
    twitchUsersDetail = mocks.detail;
  },
}));

import { clearTwitchUserProfileCache } from "../hooks/useTwitchUserProfile";
import { RequesterInline } from "./RequesterInline";

describe("RequesterInline", () => {
  beforeEach(() => {
    clearTwitchUserProfileCache();
    mocks.detail.mockReset();
  });

  it("показывает аватар, цвет ника и время ожидания", async () => {
    mocks.detail.mockResolvedValue({
      data: {
        success: true,
        data: {
          twitchId: "7",
          profileImageUrl: "https://example.test/avatar.png",
          chatColor: "#22c55e",
        },
      },
    });

    render(
      <RequesterInline displayName="Viewer" twitchId="7" waitLabel="~2 мин" />
    );

    await waitFor(() =>
      expect(
        document.querySelector('img[src="https://example.test/avatar.png"]')
      ).not.toBeNull()
    );
    const image = document.querySelector(
      'img[src="https://example.test/avatar.png"]'
    ) as HTMLImageElement;
    expect(screen.getByText("Viewer").parentElement).toHaveStyle({
      color: "#22c55e",
    });
    expect(screen.getByText("~2 мин")).toBeInTheDocument();

    fireEvent.error(image);
    await waitFor(() =>
      expect(
        document.querySelector('img[src="https://example.test/avatar.png"]')
      ).toBeNull()
    );
    expect(screen.getByText("Viewer")).toBeInTheDocument();
  });

  it("без профиля показывает ник без аватара", () => {
    mocks.detail.mockResolvedValue({ data: { success: false } });
    render(<RequesterInline displayName="Viewer" twitchId="8" />);
    expect(screen.getByText("Viewer")).toBeInTheDocument();
  });
});
