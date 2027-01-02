import type { Meta, StoryObj } from "@storybook/react-vite";
import { Suspense } from "react";
import { expect } from "storybook/test";

import { waitFor } from "@/overlays/__storybook__/waitFor";

import {
  type ReactBitsBackgroundName,
  reactBitsBackgroundComponentRegistry,
} from "./registry";

const meta: Meta = {
  title: "OBS Components/ReactBits Backgrounds",
  parameters: {
    layout: "fullscreen",
    docs: {
      description: {
        component: "Каталог фонов ReactBits, используемых в титрах Credits.",
      },
    },
  },
  tags: ["overlay"],
};

export default meta;
type Story = StoryObj<typeof meta>;

function createBackgroundStory(
  name: ReactBitsBackgroundName,
  // GridMotion — DOM-фон без canvas, поэтому проверяем его корневой контейнер.
  readySelector = "canvas"
): Story {
  const Background = reactBitsBackgroundComponentRegistry[name];

  return {
    render: () => (
      <div
        data-testid="background-stage"
        style={{
          position: "fixed",
          inset: 0,
          width: "100vw",
          height: "100vh",
          background: "#000",
        }}
      >
        <Suspense fallback={null}>
          <Background />
        </Suspense>
      </div>
    ),
    play: async ({ canvasElement }) => {
      const stage = canvasElement.querySelector(
        '[data-testid="background-stage"]'
      );

      const renderedElement = await waitFor(
        () => {
          const element = stage?.querySelector(readySelector);

          return element !== null &&
            element !== undefined &&
            element.clientWidth > 0 &&
            element.clientHeight > 0
            ? element
            : null;
        },
        { timeout: 8000 }
      );

      expect(renderedElement).toBeTruthy();
    },
  };
}

export const AcidSquares: Story = createBackgroundStory("AcidSquares");
export const Antigravity: Story = createBackgroundStory("Antigravity");
export const Aurora: Story = createBackgroundStory("Aurora");
export const Balatro: Story = createBackgroundStory("Balatro");
export const Ballpit: Story = createBackgroundStory("Ballpit");
export const Beams: Story = createBackgroundStory("Beams");
export const ColorBends: Story = createBackgroundStory("ColorBends");
export const CRTWarp: Story = createBackgroundStory("CRTWarp");
export const DarkVeil: Story = createBackgroundStory("DarkVeil");
export const Dither: Story = createBackgroundStory("Dither");
export const DotField: Story = createBackgroundStory("DotField");
export const DotGrid: Story = createBackgroundStory("DotGrid");
export const EvilEye: Story = createBackgroundStory("EvilEye");
export const FaultyTerminal: Story = createBackgroundStory("FaultyTerminal");
export const Ferrofluid: Story = createBackgroundStory("Ferrofluid");
export const FloatingLines: Story = createBackgroundStory("FloatingLines");
export const FluxLines: Story = createBackgroundStory("FluxLines");
export const Galaxy: Story = createBackgroundStory("Galaxy");
export const GhostFibers: Story = createBackgroundStory("GhostFibers");
export const GradientASCII: Story = createBackgroundStory("GradientASCII");
export const GradientBlinds: Story = createBackgroundStory("GradientBlinds");
export const GradientWaves: Story = createBackgroundStory("GradientWaves");
export const Grainient: Story = createBackgroundStory("Grainient");
export const GridDistortion: Story = createBackgroundStory("GridDistortion");
export const GridMotion: Story = createBackgroundStory(
  "GridMotion",
  ".gridMotion-container"
);
export const GridScan: Story = createBackgroundStory("GridScan");
export const Heatwave: Story = createBackgroundStory("Heatwave");
export const HoloMosaic: Story = createBackgroundStory("HoloMosaic");
export const Hyperspeed: Story = createBackgroundStory("Hyperspeed");
export const Iridescence: Story = createBackgroundStory("Iridescence");
export const LetterGlitch: Story = createBackgroundStory("LetterGlitch");
export const Lightfall: Story = createBackgroundStory("Lightfall");
export const Lightning: Story = createBackgroundStory("Lightning");
export const LightPillar: Story = createBackgroundStory("LightPillar");
export const LightRays: Story = createBackgroundStory("LightRays");
export const LightTunnel: Story = createBackgroundStory("LightTunnel");
export const LineSpiral: Story = createBackgroundStory("LineSpiral");
export const LineWaves: Story = createBackgroundStory("LineWaves");
export const LiquidChrome: Story = createBackgroundStory("LiquidChrome");
export const LiquidEther: Story = createBackgroundStory("LiquidEther");
export const MagicRings: Story = createBackgroundStory("MagicRings");
export const MagnetLines: Story = createBackgroundStory("MagnetLines");
export const MicroSlats: Story = createBackgroundStory("MicroSlats");
export const MoltenMetal: Story = createBackgroundStory("MoltenMetal");
export const NeonGlyphs: Story = createBackgroundStory("NeonGlyphs");
export const Orb: Story = createBackgroundStory("Orb");
export const ParticleRays: Story = createBackgroundStory("ParticleRays");
export const Particles: Story = createBackgroundStory("Particles");
export const PatternWaves: Story = createBackgroundStory("PatternWaves");
export const PixelBlast: Story = createBackgroundStory("PixelBlast");
export const PixelSnow: Story = createBackgroundStory("PixelSnow");
export const Plasma: Story = createBackgroundStory("Plasma");
export const PlasmaWave: Story = createBackgroundStory("PlasmaWave");
export const Prism: Story = createBackgroundStory("Prism");
export const PrismaticBurst: Story = createBackgroundStory("PrismaticBurst");
export const Radar: Story = createBackgroundStory("Radar");
export const RippleGrid: Story = createBackgroundStory("RippleGrid");
export const Scanner: Story = createBackgroundStory("Scanner");
export const ShapeGrid: Story = createBackgroundStory("ShapeGrid");
export const SideRays: Story = createBackgroundStory("SideRays");
export const Silk: Story = createBackgroundStory("Silk");
export const SlicedWaves: Story = createBackgroundStory("SlicedWaves");
export const SoftAurora: Story = createBackgroundStory("SoftAurora");
export const Threads: Story = createBackgroundStory("Threads");
export const Topography: Story = createBackgroundStory("Topography");
export const Waves: Story = createBackgroundStory("Waves");
export const WebThreads: Story = createBackgroundStory("WebThreads");
