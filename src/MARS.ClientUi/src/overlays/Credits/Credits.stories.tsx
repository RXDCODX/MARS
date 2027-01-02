import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, userEvent, within } from "storybook/test";

import { OverlayStoryStage } from "@/overlays/__storybook__/OverlayStoryStage";
import { waitFor } from "@/overlays/__storybook__/waitFor";

import Credits from "./Credits";

const meta: Meta<typeof Credits> = {
  title: "OBS Components/Credits",
  component: Credits,
  parameters: {
    layout: "fullscreen",
    docs: {
      description: {
        component:
          "Титры с музыкой и случайным фоном. Событие `Credits` выдаётся кнопкой.",
      },
    },
  },
  tags: ["autodocs", "overlay"],
};

export default meta;
type Story = StoryObj<typeof meta>;

async function activateCredits(canvasElement: HTMLElement): Promise<void> {
  const canvas = within(canvasElement);

  await userEvent.click(canvas.getByTestId("story-activate"));

  expect(
    await waitFor(() => canvasElement.querySelector("audio"))
  ).toBeTruthy();

  // Титры не пустые: MSW отдаёт стримера и двадцать зрителей.
  await waitFor(() =>
    canvasElement.querySelector('[data-testid="text-streamer-name"]')
  );

  expect(
    canvasElement.querySelector('[data-testid="text-streamer-name"]')
      ?.textContent ?? ""
  ).toContain("RXDCODX");
  expect(
    canvasElement.querySelector('[data-testid="credits-moderators"]')
      ?.textContent ?? ""
  ).toContain("MikuFan");
  expect(
    canvasElement.querySelector('[data-testid="credits-followers"]')
      ?.textContent ?? ""
  ).toContain("NightOwl");
}

export const Default: Story = {
  render: () => (
    <OverlayStoryStage event="Credits" variants={[[], []]} label="Credits">
      <Credits backgroundName="LightPillar" />
    </OverlayStoryStage>
  ),
  play: async ({ canvasElement }) => {
    await activateCredits(canvasElement);
  },
};

export const WithNewBackground: Story = {
  render: () => (
    <OverlayStoryStage event="Credits" variants={[[], []]} label="Credits">
      <Credits backgroundName="AcidSquares" />
    </OverlayStoryStage>
  ),
  play: async ({ canvasElement }) => {
    await activateCredits(canvasElement);

    const backgroundCanvas = await waitFor(
      () => {
        const element = canvasElement.querySelector("canvas");

        return element !== null &&
          element.clientWidth > 0 &&
          element.clientHeight > 0
          ? element
          : null;
      },
      { timeout: 8000 }
    );

    expect(backgroundCanvas).toBeTruthy();
  },
};
