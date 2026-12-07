import { useEffect } from "react";
import FireworksModule from "react-canvas-confetti/dist/presets/fireworks";

import { interopDefault } from "@/shared/utils/interopDefault";

const Fireworks = interopDefault(FireworksModule);

interface Properties {
  callback: () => void;
}

export default function Firework({ callback }: Properties) {
  const duration = 10_000;

  useEffect(() => {
    setTimeout(() => callback(), duration);
  }, [callback]);

  return (
    <Fireworks width="100%" height="100%" autorun={{ speed: 3, duration }} />
  );
}
