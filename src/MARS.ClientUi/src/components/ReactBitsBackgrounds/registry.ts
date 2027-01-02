import type { ComponentType, LazyExoticComponent } from "react";
import { lazy } from "react";

type AnyComponent = ComponentType<any>;

export const allReactBitsBackgroundNames = [
  "AcidSquares",
  "Antigravity",
  "Aurora",
  "Balatro",
  "Ballpit",
  "Beams",
  "ColorBends",
  "CRTWarp",
  "DarkVeil",
  "Dither",
  "DotField",
  "DotGrid",
  "EvilEye",
  "FaultyTerminal",
  "Ferrofluid",
  "FloatingLines",
  "FluxLines",
  "Galaxy",
  "GhostFibers",
  "GradientASCII",
  "GradientBlinds",
  "GradientWaves",
  "Grainient",
  "GridDistortion",
  "GridMotion",
  "GridScan",
  "Heatwave",
  "HoloMosaic",
  "Hyperspeed",
  "Iridescence",
  "LetterGlitch",
  "Lightfall",
  "Lightning",
  "LightPillar",
  "LightRays",
  "LightTunnel",
  "LineSpiral",
  "LineWaves",
  "LiquidChrome",
  "LiquidEther",
  "MagicRings",
  "MagnetLines",
  "MicroSlats",
  "MoltenMetal",
  "NeonGlyphs",
  "Orb",
  "ParticleRays",
  "Particles",
  "PatternWaves",
  "PixelBlast",
  "PixelSnow",
  "Plasma",
  "PlasmaWave",
  "Prism",
  "PrismaticBurst",
  "Radar",
  "RippleGrid",
  "Scanner",
  "ShapeGrid",
  "SideRays",
  "Silk",
  "SlicedWaves",
  "SoftAurora",
  "Threads",
  "Topography",
  "Waves",
  "WebThreads",
] as const;

export type ReactBitsBackgroundName =
  (typeof allReactBitsBackgroundNames)[number];

export const reactBitsBackgroundComponentRegistry: Record<
  ReactBitsBackgroundName,
  LazyExoticComponent<AnyComponent>
> = {
  AcidSquares: lazy(() =>
    import("@/components/ReactBitsBackgrounds/AcidSquares/AcidSquares").then(
      module => ({
        default:
          (module as Record<string, AnyComponent>).default ??
          (module as Record<string, AnyComponent>)["AcidSquares"],
      })
    )
  ),
  Antigravity: lazy(() =>
    import("@/components/ReactBitsBackgrounds/Antigravity/Antigravity").then(
      module => ({
        default:
          (module as Record<string, AnyComponent>).default ??
          (module as Record<string, AnyComponent>)["Antigravity"],
      })
    )
  ),
  Aurora: lazy(() =>
    import("@/components/ReactBitsBackgrounds/Aurora/Aurora").then(module => ({
      default:
        (module as Record<string, AnyComponent>).default ??
        (module as Record<string, AnyComponent>)["Aurora"],
    }))
  ),
  Balatro: lazy(() =>
    import("@/components/ReactBitsBackgrounds/Balatro/Balatro").then(
      module => ({
        default:
          (module as Record<string, AnyComponent>).default ??
          (module as Record<string, AnyComponent>)["Balatro"],
      })
    )
  ),
  Ballpit: lazy(() =>
    import("@/components/ReactBitsBackgrounds/Ballpit/Ballpit").then(
      module => ({
        default:
          (module as Record<string, AnyComponent>).default ??
          (module as Record<string, AnyComponent>)["Ballpit"],
      })
    )
  ),
  Beams: lazy(() =>
    import("@/components/ReactBitsBackgrounds/Beams/Beams").then(module => ({
      default:
        (module as Record<string, AnyComponent>).default ??
        (module as Record<string, AnyComponent>)["Beams"],
    }))
  ),
  ColorBends: lazy(() =>
    import("@/components/ReactBitsBackgrounds/ColorBends/ColorBends").then(
      module => ({
        default:
          (module as Record<string, AnyComponent>).default ??
          (module as Record<string, AnyComponent>)["ColorBends"],
      })
    )
  ),
  CRTWarp: lazy(() =>
    import("@/components/ReactBitsBackgrounds/CRTWarp/CRTWarp").then(
      module => ({
        default:
          (module as Record<string, AnyComponent>).default ??
          (module as Record<string, AnyComponent>)["CRTWarp"],
      })
    )
  ),
  DarkVeil: lazy(() =>
    import("@/components/ReactBitsBackgrounds/DarkVeil/DarkVeil").then(
      module => ({
        default:
          (module as Record<string, AnyComponent>).default ??
          (module as Record<string, AnyComponent>)["DarkVeil"],
      })
    )
  ),
  Dither: lazy(() =>
    import("@/components/ReactBitsBackgrounds/Dither/Dither").then(module => ({
      default:
        (module as Record<string, AnyComponent>).default ??
        (module as Record<string, AnyComponent>)["Dither"],
    }))
  ),
  DotField: lazy(() =>
    import("@/components/ReactBitsBackgrounds/DotField/DotField").then(
      module => ({
        default:
          (module as Record<string, AnyComponent>).default ??
          (module as Record<string, AnyComponent>)["DotField"],
      })
    )
  ),
  DotGrid: lazy(() =>
    import("@/components/ReactBitsBackgrounds/DotGrid/DotGrid").then(
      module => ({
        default:
          (module as Record<string, AnyComponent>).default ??
          (module as Record<string, AnyComponent>)["DotGrid"],
      })
    )
  ),
  EvilEye: lazy(() =>
    import("@/components/ReactBitsBackgrounds/EvilEye/EvilEye").then(
      module => ({
        default:
          (module as Record<string, AnyComponent>).default ??
          (module as Record<string, AnyComponent>)["EvilEye"],
      })
    )
  ),
  FaultyTerminal: lazy(() =>
    import("@/components/ReactBitsBackgrounds/FaultyTerminal/FaultyTerminal").then(
      module => ({
        default:
          (module as Record<string, AnyComponent>).default ??
          (module as Record<string, AnyComponent>)["FaultyTerminal"],
      })
    )
  ),
  Ferrofluid: lazy(() =>
    import("@/components/ReactBitsBackgrounds/Ferrofluid/Ferrofluid").then(
      module => ({
        default:
          (module as Record<string, AnyComponent>).default ??
          (module as Record<string, AnyComponent>)["Ferrofluid"],
      })
    )
  ),
  FloatingLines: lazy(() =>
    import("@/components/ReactBitsBackgrounds/FloatingLines/FloatingLines").then(
      module => ({
        default:
          (module as Record<string, AnyComponent>).default ??
          (module as Record<string, AnyComponent>)["FloatingLines"],
      })
    )
  ),
  FluxLines: lazy(() =>
    import("@/components/ReactBitsBackgrounds/FluxLines/FluxLines").then(
      module => ({
        default:
          (module as Record<string, AnyComponent>).default ??
          (module as Record<string, AnyComponent>)["FluxLines"],
      })
    )
  ),
  Galaxy: lazy(() =>
    import("@/components/ReactBitsBackgrounds/Galaxy/Galaxy").then(module => ({
      default:
        (module as Record<string, AnyComponent>).default ??
        (module as Record<string, AnyComponent>)["Galaxy"],
    }))
  ),
  GhostFibers: lazy(() =>
    import("@/components/ReactBitsBackgrounds/GhostFibers/GhostFibers").then(
      module => ({
        default:
          (module as Record<string, AnyComponent>).default ??
          (module as Record<string, AnyComponent>)["GhostFibers"],
      })
    )
  ),
  GradientASCII: lazy(() =>
    import("@/components/ReactBitsBackgrounds/GradientASCII/GradientASCII").then(
      module => ({
        default:
          (module as Record<string, AnyComponent>).default ??
          (module as Record<string, AnyComponent>)["GradientASCII"],
      })
    )
  ),
  GradientBlinds: lazy(() =>
    import("@/components/ReactBitsBackgrounds/GradientBlinds/GradientBlinds").then(
      module => ({
        default:
          (module as Record<string, AnyComponent>).default ??
          (module as Record<string, AnyComponent>)["GradientBlinds"],
      })
    )
  ),
  GradientWaves: lazy(() =>
    import("@/components/ReactBitsBackgrounds/GradientWaves/GradientWaves").then(
      module => ({
        default:
          (module as Record<string, AnyComponent>).default ??
          (module as Record<string, AnyComponent>)["GradientWaves"],
      })
    )
  ),
  Grainient: lazy(() =>
    import("@/components/ReactBitsBackgrounds/Grainient/Grainient").then(
      module => ({
        default:
          (module as Record<string, AnyComponent>).default ??
          (module as Record<string, AnyComponent>)["Grainient"],
      })
    )
  ),
  GridDistortion: lazy(() =>
    import("@/components/ReactBitsBackgrounds/GridDistortion/GridDistortion").then(
      module => ({
        default:
          (module as Record<string, AnyComponent>).default ??
          (module as Record<string, AnyComponent>)["GridDistortion"],
      })
    )
  ),
  GridMotion: lazy(() =>
    import("@/components/ReactBitsBackgrounds/GridMotion/GridMotion").then(
      module => ({
        default:
          (module as Record<string, AnyComponent>).default ??
          (module as Record<string, AnyComponent>)["GridMotion"],
      })
    )
  ),
  GridScan: lazy(() =>
    import("@/components/ReactBitsBackgrounds/GridScan/GridScan").then(
      module => ({
        default:
          (module as Record<string, AnyComponent>).default ??
          (module as Record<string, AnyComponent>)["GridScan"],
      })
    )
  ),
  Heatwave: lazy(() =>
    import("@/components/ReactBitsBackgrounds/Heatwave/Heatwave").then(
      module => ({
        default:
          (module as Record<string, AnyComponent>).default ??
          (module as Record<string, AnyComponent>)["Heatwave"],
      })
    )
  ),
  HoloMosaic: lazy(() =>
    import("@/components/ReactBitsBackgrounds/HoloMosaic/HoloMosaic").then(
      module => ({
        default:
          (module as Record<string, AnyComponent>).default ??
          (module as Record<string, AnyComponent>)["HoloMosaic"],
      })
    )
  ),
  Hyperspeed: lazy(() =>
    import("@/components/ReactBitsBackgrounds/Hyperspeed/Hyperspeed").then(
      module => ({
        default:
          (module as Record<string, AnyComponent>).default ??
          (module as Record<string, AnyComponent>)["Hyperspeed"],
      })
    )
  ),
  Iridescence: lazy(() =>
    import("@/components/ReactBitsBackgrounds/Iridescence/Iridescence").then(
      module => ({
        default:
          (module as Record<string, AnyComponent>).default ??
          (module as Record<string, AnyComponent>)["Iridescence"],
      })
    )
  ),
  LetterGlitch: lazy(() =>
    import("@/components/ReactBitsBackgrounds/LetterGlitch/LetterGlitch").then(
      module => ({
        default:
          (module as Record<string, AnyComponent>).default ??
          (module as Record<string, AnyComponent>)["LetterGlitch"],
      })
    )
  ),
  Lightfall: lazy(() =>
    import("@/components/ReactBitsBackgrounds/Lightfall/Lightfall").then(
      module => ({
        default:
          (module as Record<string, AnyComponent>).default ??
          (module as Record<string, AnyComponent>)["Lightfall"],
      })
    )
  ),
  Lightning: lazy(() =>
    import("@/components/ReactBitsBackgrounds/Lightning/Lightning").then(
      module => ({
        default:
          (module as Record<string, AnyComponent>).default ??
          (module as Record<string, AnyComponent>)["Lightning"],
      })
    )
  ),
  LightPillar: lazy(() =>
    import("@/components/ReactBitsBackgrounds/LightPillar/LightPillar").then(
      module => ({
        default:
          (module as Record<string, AnyComponent>).default ??
          (module as Record<string, AnyComponent>)["LightPillar"],
      })
    )
  ),
  LightRays: lazy(() =>
    import("@/components/ReactBitsBackgrounds/LightRays/LightRays").then(
      module => ({
        default:
          (module as Record<string, AnyComponent>).default ??
          (module as Record<string, AnyComponent>)["LightRays"],
      })
    )
  ),
  LightTunnel: lazy(() =>
    import("@/components/ReactBitsBackgrounds/LightTunnel/LightTunnel").then(
      module => ({
        default:
          (module as Record<string, AnyComponent>).default ??
          (module as Record<string, AnyComponent>)["LightTunnel"],
      })
    )
  ),
  LineSpiral: lazy(() =>
    import("@/components/ReactBitsBackgrounds/LineSpiral/LineSpiral").then(
      module => ({
        default:
          (module as Record<string, AnyComponent>).default ??
          (module as Record<string, AnyComponent>)["LineSpiral"],
      })
    )
  ),
  LineWaves: lazy(() =>
    import("@/components/ReactBitsBackgrounds/LineWaves/LineWaves").then(
      module => ({
        default:
          (module as Record<string, AnyComponent>).default ??
          (module as Record<string, AnyComponent>)["LineWaves"],
      })
    )
  ),
  LiquidChrome: lazy(() =>
    import("@/components/ReactBitsBackgrounds/LiquidChrome/LiquidChrome").then(
      module => ({
        default:
          (module as Record<string, AnyComponent>).default ??
          (module as Record<string, AnyComponent>)["LiquidChrome"],
      })
    )
  ),
  LiquidEther: lazy(() =>
    import("@/components/ReactBitsBackgrounds/LiquidEther/LiquidEther").then(
      module => ({
        default:
          (module as Record<string, AnyComponent>).default ??
          (module as Record<string, AnyComponent>)["LiquidEther"],
      })
    )
  ),
  MagicRings: lazy(() =>
    import("@/components/ReactBitsBackgrounds/MagicRings/MagicRings").then(
      module => ({
        default:
          (module as Record<string, AnyComponent>).default ??
          (module as Record<string, AnyComponent>)["MagicRings"],
      })
    )
  ),
  MagnetLines: lazy(() =>
    import("@/components/ReactBitsBackgrounds/MagnetLines/MagnetLines").then(
      module => ({
        default:
          (module as Record<string, AnyComponent>).default ??
          (module as Record<string, AnyComponent>)["MagnetLines"],
      })
    )
  ),
  MicroSlats: lazy(() =>
    import("@/components/ReactBitsBackgrounds/MicroSlats/MicroSlats").then(
      module => ({
        default:
          (module as Record<string, AnyComponent>).default ??
          (module as Record<string, AnyComponent>)["MicroSlats"],
      })
    )
  ),
  MoltenMetal: lazy(() =>
    import("@/components/ReactBitsBackgrounds/MoltenMetal/MoltenMetal").then(
      module => ({
        default:
          (module as Record<string, AnyComponent>).default ??
          (module as Record<string, AnyComponent>)["MoltenMetal"],
      })
    )
  ),
  NeonGlyphs: lazy(() =>
    import("@/components/ReactBitsBackgrounds/NeonGlyphs/NeonGlyphs").then(
      module => ({
        default:
          (module as Record<string, AnyComponent>).default ??
          (module as Record<string, AnyComponent>)["NeonGlyphs"],
      })
    )
  ),
  Orb: lazy(() =>
    import("@/components/ReactBitsBackgrounds/Orb/Orb").then(module => ({
      default:
        (module as Record<string, AnyComponent>).default ??
        (module as Record<string, AnyComponent>)["Orb"],
    }))
  ),
  ParticleRays: lazy(() =>
    import("@/components/ReactBitsBackgrounds/ParticleRays/ParticleRays").then(
      module => ({
        default:
          (module as Record<string, AnyComponent>).default ??
          (module as Record<string, AnyComponent>)["ParticleRays"],
      })
    )
  ),
  Particles: lazy(() =>
    import("@/components/ReactBitsBackgrounds/Particles/Particles").then(
      module => ({
        default:
          (module as Record<string, AnyComponent>).default ??
          (module as Record<string, AnyComponent>)["Particles"],
      })
    )
  ),
  PatternWaves: lazy(() =>
    import("@/components/ReactBitsBackgrounds/PatternWaves/PatternWaves").then(
      module => ({
        default:
          (module as Record<string, AnyComponent>).default ??
          (module as Record<string, AnyComponent>)["PatternWaves"],
      })
    )
  ),
  PixelBlast: lazy(() =>
    import("@/components/ReactBitsBackgrounds/PixelBlast/PixelBlast").then(
      module => ({
        default:
          (module as Record<string, AnyComponent>).default ??
          (module as Record<string, AnyComponent>)["PixelBlast"],
      })
    )
  ),
  PixelSnow: lazy(() =>
    import("@/components/ReactBitsBackgrounds/PixelSnow/PixelSnow").then(
      module => ({
        default:
          (module as Record<string, AnyComponent>).default ??
          (module as Record<string, AnyComponent>)["PixelSnow"],
      })
    )
  ),
  Plasma: lazy(() =>
    import("@/components/ReactBitsBackgrounds/Plasma/Plasma").then(module => ({
      default:
        (module as Record<string, AnyComponent>).default ??
        (module as Record<string, AnyComponent>)["Plasma"],
    }))
  ),
  PlasmaWave: lazy(() =>
    import("@/components/ReactBitsBackgrounds/PlasmaWave/PlasmaWave").then(
      module => ({
        default:
          (module as Record<string, AnyComponent>).default ??
          (module as Record<string, AnyComponent>)["PlasmaWave"],
      })
    )
  ),
  Prism: lazy(() =>
    import("@/components/ReactBitsBackgrounds/Prism/Prism").then(module => ({
      default:
        (module as Record<string, AnyComponent>).default ??
        (module as Record<string, AnyComponent>)["Prism"],
    }))
  ),
  PrismaticBurst: lazy(() =>
    import("@/components/ReactBitsBackgrounds/PrismaticBurst/PrismaticBurst").then(
      module => ({
        default:
          (module as Record<string, AnyComponent>).default ??
          (module as Record<string, AnyComponent>)["PrismaticBurst"],
      })
    )
  ),
  Radar: lazy(() =>
    import("@/components/ReactBitsBackgrounds/Radar/Radar").then(module => ({
      default:
        (module as Record<string, AnyComponent>).default ??
        (module as Record<string, AnyComponent>)["Radar"],
    }))
  ),
  RippleGrid: lazy(() =>
    import("@/components/ReactBitsBackgrounds/RippleGrid/RippleGrid").then(
      module => ({
        default:
          (module as Record<string, AnyComponent>).default ??
          (module as Record<string, AnyComponent>)["RippleGrid"],
      })
    )
  ),
  Scanner: lazy(() =>
    import("@/components/ReactBitsBackgrounds/Scanner/Scanner").then(
      module => ({
        default:
          (module as Record<string, AnyComponent>).default ??
          (module as Record<string, AnyComponent>)["Scanner"],
      })
    )
  ),
  ShapeGrid: lazy(() =>
    import("@/components/ReactBitsBackgrounds/ShapeGrid/ShapeGrid").then(
      module => ({
        default:
          (module as Record<string, AnyComponent>).default ??
          (module as Record<string, AnyComponent>)["ShapeGrid"],
      })
    )
  ),
  SideRays: lazy(() =>
    import("@/components/ReactBitsBackgrounds/SideRays/SideRays").then(
      module => ({
        default:
          (module as Record<string, AnyComponent>).default ??
          (module as Record<string, AnyComponent>)["SideRays"],
      })
    )
  ),
  Silk: lazy(() =>
    import("@/components/ReactBitsBackgrounds/Silk/Silk").then(module => ({
      default:
        (module as Record<string, AnyComponent>).default ??
        (module as Record<string, AnyComponent>)["Silk"],
    }))
  ),
  SlicedWaves: lazy(() =>
    import("@/components/ReactBitsBackgrounds/SlicedWaves/SlicedWaves").then(
      module => ({
        default:
          (module as Record<string, AnyComponent>).default ??
          (module as Record<string, AnyComponent>)["SlicedWaves"],
      })
    )
  ),
  SoftAurora: lazy(() =>
    import("@/components/ReactBitsBackgrounds/SoftAurora/SoftAurora").then(
      module => ({
        default:
          (module as Record<string, AnyComponent>).default ??
          (module as Record<string, AnyComponent>)["SoftAurora"],
      })
    )
  ),
  Threads: lazy(() =>
    import("@/components/ReactBitsBackgrounds/Threads/Threads").then(
      module => ({
        default:
          (module as Record<string, AnyComponent>).default ??
          (module as Record<string, AnyComponent>)["Threads"],
      })
    )
  ),
  Topography: lazy(() =>
    import("@/components/ReactBitsBackgrounds/Topography/Topography").then(
      module => ({
        default:
          (module as Record<string, AnyComponent>).default ??
          (module as Record<string, AnyComponent>)["Topography"],
      })
    )
  ),
  Waves: lazy(() =>
    import("@/components/ReactBitsBackgrounds/Waves/Waves").then(module => ({
      default:
        (module as Record<string, AnyComponent>).default ??
        (module as Record<string, AnyComponent>)["Waves"],
    }))
  ),
  WebThreads: lazy(() =>
    import("@/components/ReactBitsBackgrounds/WebThreads/WebThreads").then(
      module => ({
        default:
          (module as Record<string, AnyComponent>).default ??
          (module as Record<string, AnyComponent>)["WebThreads"],
      })
    )
  ),
};
