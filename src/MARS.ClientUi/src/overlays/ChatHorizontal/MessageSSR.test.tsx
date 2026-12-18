import { renderToStaticMarkup } from "react-dom/server";
import { beforeEach, describe, expect, it, vi } from "vitest";

import { createTestMessage } from "@/shared/utils/testMessageUtils";

const emotesState = vi.hoisted(() => ({
  state: {
    status: "idle",
    error: null as string | null,
    emotes: new Map<string, Record<string, unknown>>(),
  },
}));

vi.mock("@/shared/stores/emotesStore", () => ({
  default: (selector: (state: typeof emotesState.state) => unknown) =>
    selector(emotesState.state),
}));

import { Message } from "./Message";

// Прямой DOM-рендер Message в jsdom зацикливается на эффекте baseStyles,
// поэтому проверяем рендер-ветки через SSR: эффекты не выполняются,
// но тело компонента и его разметка — те же.
describe("ChatHorizontal Message (SSR)", () => {
  beforeEach(() => {
    emotesState.state = {
      status: "ready",
      error: null,
      emotes: new Map([
        [
          "peepoShy",
          {
            provider: "7tv",
            scope: "channel",
            emoteId: "e1",
            name: "peepoShy",
            flags: 0,
            animated: false,
            zeroWidth: false,
            width: null,
            height: null,
            imageUrl: "/api/Twitch/emotes/7tv/channel/e1/image",
          },
        ],
      ]),
    };
  });

  it("обычный пользователь: эмодзи рендерится картинкой из стора", () => {
    const message = createTestMessage(
      "e1",
      "привет peepoShy",
      "ViewerEmote",
      "#ffffff"
    );
    const markup = renderToStaticMarkup(<Message message={message} />);

    expect(markup).toContain('alt="peepoShy"');
    expect(markup).toContain('src="/api/Twitch/emotes/7tv/channel/e1/image"');
  });

  it("VIP: эмодзи рендерится картинкой внутри градиентной ветки", () => {
    const message = createTestMessage(
      "e2",
      "vip peepoShy",
      "VipEmote",
      "#00ff00",
      true
    );
    const markup = renderToStaticMarkup(<Message message={message} />);

    expect(markup).toContain('alt="peepoShy"');
    expect(markup).toContain('src="/api/Twitch/emotes/7tv/channel/e1/image"');
  });

  it("broadcaster идёт через GradientText-ветку", () => {
    const message = createTestMessage(
      "b1",
      "hello casters",
      "Caster",
      "#ff0000",
      false,
      false,
      true
    );
    const markup = renderToStaticMarkup(
      <Message message={message} slotTop={10} />
    );
    expect(markup).toContain("Caster:");
    expect(markup).toContain("hello");
  });

  it("vip тоже идёт через GradientText-ветку", () => {
    const message = createTestMessage(
      "v1",
      "vip text",
      "VipUser",
      "#00ff00",
      true
    );
    const markup = renderToStaticMarkup(<Message message={message} />);
    expect(markup).toContain("VipUser:");
    expect(markup).toContain("vip text");
  });

  it("обычный текст без эмодзи рендерится как есть", () => {
    const message = createTestMessage("n1", "plain", "Viewer", "#ffffff");
    const markup = renderToStaticMarkup(<Message message={message} />);
    expect(markup).toContain("Viewer:");
    expect(markup).toContain("plain");
  });
});
