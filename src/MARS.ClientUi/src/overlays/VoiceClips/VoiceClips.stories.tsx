/* eslint-disable unicorn/filename-case -- каталог оверлея назван по компоненту, как остальные оверлеи */
import type { Decorator, Meta, StoryObj } from "@storybook/react-vite";
import { expect, within } from "storybook/test";

import VoiceClipsDemo from "./VoiceClipsDemo";
import styles from "./VoiceClipsDemo.module.scss";

const stage: Decorator = Story => (
  <div className={styles.stage}>
    <Story />
  </div>
);

const meta: Meta<typeof VoiceClipsDemo> = {
  title: "OBS Components/VoiceClips",
  component: VoiceClipsDemo,
  parameters: {
    layout: "fullscreen",
    docs: {
      description: {
        component:
          "Демонстрация локального распознавания речи tinyasr без backend: живой микрофон, переключение языка ru/en и транскрипт (committed + partial). Оверлей и страница Voice Clips в OBS-режиме — отдельные компоненты; здесь только демо распознавания, клипы не создаются и запросы к API не отправляются.",
      },
    },
  },
  decorators: [stage],
  tags: ["autodocs", "overlay"],
};

export default meta;
type Story = StoryObj<typeof meta>;

export const Default: Story = {
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement);

    expect(
      canvas.getByRole("heading", { name: "Распознавание голоса" })
    ).toBeTruthy();
    expect(canvas.getByTestId("voice-clips-demo-toggle").textContent).toContain(
      "Начать запись"
    );
    expect(
      (canvas.getByTestId("voice-clips-demo-language") as HTMLSelectElement)
        .value
    ).toBe("ru");
    expect(
      canvas.getByTestId("voice-clips-demo-transcript").textContent
    ).toContain("Здесь появится распознанная речь.");
  },
};
