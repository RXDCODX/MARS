import type { CSSProperties } from "react";

export interface PeelBackMask {
  source: string;
  left: number;
  top: number;
  width: number;
  height: number;
}

const MAX_VISUAL_MASK_SIZE = 512;

interface SnapshotPlayer extends HTMLElement {
  snapshot?: (isDownload?: boolean) => string | undefined;
}

function measurePeelBackMask(
  element: HTMLElement,
  source: string
): PeelBackMask | undefined {
  const width = element.offsetWidth;
  const height = element.offsetHeight;

  if (!width || !height) {
    return undefined;
  }

  const root = element.closest<HTMLElement>("[data-peel-root]");

  if (!root) {
    return undefined;
  }

  let left = 0;
  let top = 0;
  let node: HTMLElement | undefined = element;

  while (node && node !== root) {
    left += node.offsetLeft;
    top += node.offsetTop;
    node =
      node.offsetParent instanceof HTMLElement ? node.offsetParent : undefined;
  }

  return { source, left, top, width, height };
}

/**
 * Снимок img/video в PNG-маску. Для кросс-доменного медиа без CORS canvas
 * будет tainted — возвращаем undefined, и изнанка остаётся прямоугольной.
 */
export function snapshotVisualMask(
  element: HTMLImageElement | HTMLVideoElement | undefined
): PeelBackMask | undefined {
  if (!element) {
    return undefined;
  }

  // Нет текущего кадра — не рисуем пустой canvas, оставляем прямоугольный fallback.
  if (element instanceof HTMLVideoElement && element.readyState < 2) {
    return undefined;
  }

  const width = element.offsetWidth;
  const height = element.offsetHeight;

  if (!width || !height) {
    return undefined;
  }

  const scale = Math.min(1, MAX_VISUAL_MASK_SIZE / Math.max(width, height));
  const canvasWidth = Math.max(1, Math.round(width * scale));
  const canvasHeight = Math.max(1, Math.round(height * scale));
  const canvas = document.createElement("canvas");
  canvas.width = canvasWidth;
  canvas.height = canvasHeight;
  const context = canvas.getContext("2d");

  if (!context) {
    return undefined;
  }

  try {
    context.drawImage(element, 0, 0, canvasWidth, canvasHeight);
    return measurePeelBackMask(element, canvas.toDataURL("image/png"));
  } catch {
    return undefined;
  }
}

/** TGS-плеер отдаёт SVG текущего кадра — используем его как альфа-маску. */
export function snapshotSvgMask(
  element: HTMLElement | undefined
): PeelBackMask | undefined {
  if (!element) {
    return undefined;
  }

  const player = element as SnapshotPlayer;

  if (typeof player.snapshot !== "function") {
    return undefined;
  }

  let svg: string | undefined;

  try {
    svg = player.snapshot(false);
  } catch {
    return undefined;
  }

  if (!svg || !svg.trimStart().startsWith("<svg")) {
    return undefined;
  }

  return measurePeelBackMask(
    element,
    `data:image/svg+xml;charset=utf-8,${encodeURIComponent(svg)}`
  );
}

export function getPeelBackMaskStyle(
  mask: PeelBackMask | undefined
): CSSProperties | undefined {
  if (!mask) {
    return undefined;
  }

  const url = `url("${mask.source.replaceAll('"', "%22")}")`;
  const size = `${mask.width}px ${mask.height}px`;
  const position = `${mask.left}px ${mask.top}px`;

  return {
    WebkitMaskImage: url,
    WebkitMaskRepeat: "no-repeat",
    WebkitMaskSize: size,
    WebkitMaskPosition: position,
    maskImage: url,
    maskRepeat: "no-repeat",
    maskSize: size,
    maskPosition: position,
    maskMode: "alpha",
  };
}
