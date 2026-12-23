import { lazy } from "react";

const EmojiRouletteLoader = () => import("@/overlays/EmojiRoulette");
export const EmojiRouletteManager = lazy(EmojiRouletteLoader);
