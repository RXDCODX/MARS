import { renderToStaticMarkup } from "react-dom/server";
import { beforeEach, describe, expect, it } from "vitest";

import useTwitchStore from "@/shared/stores/twitchStore";
import { createTestMessage } from "@/shared/utils/testMessageUtils";

import { Message } from "./Message";

// У Message есть эффекты (таймер жизни, ResizeObserver), поэтому ветки
// рендера проверяем через SSR, как в ChatHorizontal/MessageSSR.test.tsx:
// эффекты не выполняются, но разметка та же.
const parser = { parse: (text: string) => text };

beforeEach(() => {
  useTwitchStore.setState({
    badges: [],
    parser: parser as never,
    parseToLink: parser as never,
  });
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

  it("broadcaster без парсеров: текст рендерится как строка", () => {
    useTwitchStore.setState({
      parser: undefined as never,
      parseToLink: undefined as never,
    });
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

  it("обычный пользователь без парсеров: текст как строка", () => {
    useTwitchStore.setState({
      parser: undefined as never,
      parseToLink: undefined as never,
    });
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
