import { render } from "@testing-library/react";
import { describe, expect, it } from "vitest";

import { FitnessVideo } from "./FitnessVideo";
import { GTAVideo } from "./GTAVideo";
import { HydraulicMobileVideo } from "./HydraulicMobileVideo";
import { MukbangVideo } from "./MukbangVideo";
import { SlimeVideo } from "./SlimeVideo";
import { StreamerVideo } from "./StreamerVideo";

const videos: Array<[string, React.ComponentType]> = [
  ["Fitness", FitnessVideo],
  ["GTA", GTAVideo],
  ["Hydraulic", HydraulicMobileVideo],
  ["Mukbang", MukbangVideo],
  ["Slime", SlimeVideo],
  ["Streamer", StreamerVideo],
];

describe("ADHD video components", () => {
  it.each(videos)("%s рендерит video с webm-источником", (_name, Component) => {
    const { container } = render(<Component />);
    const video = container.querySelector("video");
    expect(video).toBeTruthy();
    const src =
      video?.getAttribute("src") ??
      video?.querySelector("source")?.getAttribute("src");
    expect(src).toMatch(/\.(webm|mp4)/);
  });

  it("HydraulicMobileVideo ставит playbackRate 2.5", () => {
    const { container } = render(<HydraulicMobileVideo />);
    const video = container.querySelector("video") as HTMLVideoElement;
    expect(video.playbackRate).toBe(2.5);
  });
});
