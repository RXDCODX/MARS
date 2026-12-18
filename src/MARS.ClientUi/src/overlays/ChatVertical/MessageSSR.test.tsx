import { renderToStaticMarkup } from "react-dom/server";
import { beforeEach, describe, expect, it, vi } from "vitest";

import useTwitchStore from "@/shared/stores/twitchStore";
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

// У Message есть эффекты (таймер жизни, ResizeObserver), поэтому ветки
// рендера проверяем через SSR, как в ChatHorizontal/MessageSSR.test.tsx:
// эффекты не выполняются, но разметка та же.
beforeEach(() => {
  useTwitchStore.setState({ badges: [] });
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

describe("ChatVertical Message (SSR)", () => {
  it("broadcaster: текст через GradientText, image/video/link — родные элементы и стаб ссылки", () => {
    const message = createTestMessage(
      "b1",
      "hello casters https://example.com/pic.png https://example.com/clip.mp4 https://example.com/page",
      "Caster",
      "#ff0000",
      false,
      false,
      true
    );
    const markup = renderToStaticMarkup(<Message message={message} />);

    expect(markup).toContain("Caster");
    expect(markup).toContain("hello casters");
    expect(markup).toContain('src="https://example.com/pic.png"');
    expect(markup).toContain('src="https://example.com/clip.mp4"');
    expect(markup).toContain("ссылка");
  });

  it("broadcaster с обычным текстом рендерится как строка", () => {
    const message = createTestMessage(
      "b2",
      "plain caster text",
      "CasterTwo",
      "#ff0000",
      false,
      false,
      true
    );
    const markup = renderToStaticMarkup(<Message message={message} />);

    expect(markup).toContain("CasterTwo");
    expect(markup).toContain("plain caster text");
  });

  it("обычный пользователь: текст белый, image/video/link — все три стабом «ссылка»", () => {
    const message = createTestMessage(
      "v1",
      "hi all https://example.com/pic.png https://example.com/clip.mp4 https://example.com/page tail",
      "ViewerOne",
      "#00ff00"
    );
    const markup = renderToStaticMarkup(<Message message={message} />);

    expect(markup).toContain("ViewerOne");
    expect(markup).toContain("hi all");
    expect(markup).toContain("tail");
    // Три части (image, video, link) схлопнуты в стаб, родных src нет.
    expect(markup.match(/ссылка/g)).toHaveLength(3);
    expect(markup).not.toContain("pic.png");
    expect(markup).not.toContain("clip.mp4");
  });

  it("обычный пользователь: эмодзи рендерится картинкой из стора", () => {
    const message = createTestMessage(
      "e1",
      "привет peepoShy",
      "ViewerEmote",
      "#00ff00"
    );
    const markup = renderToStaticMarkup(<Message message={message} />);

    expect(markup).toContain('alt="peepoShy"');
    expect(markup).toContain('src="/api/Twitch/emotes/7tv/channel/e1/image"');
  });

  it("broadcaster: эмодзи рендерится картинкой внутри градиентной ветки", () => {
    const message = createTestMessage(
      "e2",
      "стрим peepoShy",
      "CasterEmote",
      "#ff0000",
      false,
      false,
      true
    );
    const markup = renderToStaticMarkup(<Message message={message} />);

    expect(markup).toContain('alt="peepoShy"');
    expect(markup).toContain('src="/api/Twitch/emotes/7tv/channel/e1/image"');
  });

  it("обычный пользователь: текст как строка", () => {
    const message = createTestMessage(
      "v2",
      "just text",
      "ViewerTwo",
      "#00ff00"
    );
    const markup = renderToStaticMarkup(<Message message={message} />);

    expect(markup).toContain("ViewerTwo");
    expect(markup).toContain("just text");
  });
});
