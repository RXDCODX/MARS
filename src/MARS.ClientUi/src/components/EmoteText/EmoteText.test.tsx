import { render, screen } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";

import useEmotesStore from "@/shared/stores/emotesStore";

import EmoteText from "./EmoteText";

describe("EmoteText", () => {
  beforeEach(() => {
    useEmotesStore.getState().reset();
  });

  it("показывает обычный текст, пока каталог не загружен", async () => {
    vi.stubGlobal(
      "fetch",
      vi.fn().mockResolvedValue({
        ok: true,
        json: async () => ({ success: true, result: [] }),
      })
    );
    render(<EmoteText text="Привет мир" />);
    expect(screen.getByText("Привет мир")).toBeTruthy();
    expect(screen.queryByRole("img")).not.toBeInTheDocument();
  });

  it("рендерит эмодзи картинками с alt и src из стора", async () => {
    useEmotesStore.setState({
      status: "ready",
      error: null,
      emotes: new Map([
        [
          "pepeLaugh",
          {
            provider: "7tv",
            scope: "channel",
            emoteId: "e1",
            name: "pepeLaugh",
            flags: 0,
            animated: false,
            zeroWidth: false,
            width: null,
            height: null,
            imageUrl: "/api/Twitch/emotes/7tv/channel/e1/image",
          },
        ],
      ]),
    });

    const { container } = render(
      <EmoteText text="Привет pepeLaugh" className="wrap" />
    );

    const image = screen.getByRole("img", { name: "pepeLaugh" });
    expect(image.getAttribute("src")).toBe(
      "/api/Twitch/emotes/7tv/channel/e1/image"
    );
    expect(image.className).toBe("emote");
    expect(container.querySelector("span.wrap")?.textContent).toContain(
      "Привет"
    );
  });
});
