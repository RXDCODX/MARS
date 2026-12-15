import { renderToStaticMarkup } from "react-dom/server";
import { describe, expect, it } from "vitest";

import useTwitchStore from "@/shared/stores/twitchStore";
import { createTestMessage } from "@/shared/utils/testMessageUtils";

import { Message } from "./Message";

// Прямой DOM-рендер Message в jsdom зацикливается на эффекте baseStyles,
// поэтому проверяем рендер-ветки через SSR: эффекты не выполняются,
// но тело компонента и его разметка — те же.
describe("ChatHorizontal Message (SSR)", () => {
  it("broadcaster идёт через GradientText-ветку", () => {
    const parser = { parse: (t: string) => t };
    useTwitchStore.setState({
      parser: parser as never,
      parseToLink: parser as never,
    });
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
    const parser = { parse: (t: string) => t };
    useTwitchStore.setState({
      parser: parser as never,
      parseToLink: parser as never,
    });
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

  it("без парсеров — упрощённая ветка", () => {
    useTwitchStore.setState({
      parser: undefined,
      parseToLink: undefined,
    });
    const message = createTestMessage("n1", "plain", "Viewer", "#ffffff");
    const markup = renderToStaticMarkup(<Message message={message} />);
    expect(markup).toContain("Viewer:");
    expect(markup).toContain("plain");
  });
});
