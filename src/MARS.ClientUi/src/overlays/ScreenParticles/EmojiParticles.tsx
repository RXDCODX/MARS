import { JSX, useEffect, useMemo, useState } from "react";
import FireworksModule from "react-canvas-confetti/dist/presets/fireworks";

import { ChatMessage } from "@/shared/api";
import { getEmoteUrlsFromText } from "@/shared/emotes/emoteText";
import useEmotesStore from "@/shared/stores/emotesStore";
import { interopDefault } from "@/shared/utils/interopDefault";

import { randomInRange } from ".";

const Fireworks = interopDefault(FireworksModule);

interface imageData {
  src: string;
  scalar?: number;
  x?: number;
  y?: number;
  width?: number;
  height?: number;
}

async function shapeFromImage(imageData: imageData) {
  const { src, scalar = 1 } = imageData;
  const scale = 1 / scalar;

  const img = new Image();
  img.src = src;

  await new Promise(res => img.addEventListener("load", res));

  const size = 10 * scalar;

  const sx = imageData.x ?? 0;
  const sy = imageData.y ?? 0;
  const sWidth = imageData.width ?? img.naturalWidth;
  const sHeight = imageData.height ?? img.naturalHeight;

  const x = 0;
  const y = 0;
  const width = size;
  const height = (size * sHeight) / sWidth;

  const canvas = new OffscreenCanvas(width, height);
  const context = canvas.getContext("2d");
  context?.drawImage(img, sx, sy, sWidth, sHeight, x, y, width, height);

  return {
    type: "bitmap",
    bitmap: canvas.transferToImageBitmap(),
    matrix: [scale, 0, 0, scale, (-width * scale) / 2, (-height * scale) / 2],
  };
}

interface Properties {
  input: string | ChatMessage;
  scalar?: number;
  callback?: () => void;
}

export async function getBase64(url: string): Promise<string> {
  return new Promise((resolve, reject) => {
    const xhr = new XMLHttpRequest();
    xhr.addEventListener("load", () => {
      if (xhr.status === 200) {
        const reader = new FileReader();
        reader.onloadend = function () {
          if (reader.result) {
            resolve(reader.result.toString());
          } else {
            reject(new Error("Failed to read file"));
          }
        };
        reader.onerror = function () {
          reject(new Error("Failed to read file"));
        };
        reader.readAsDataURL(xhr.response);
      } else {
        reject(new Error(`Failed to load file: ${xhr.statusText}`));
      }
    });
    xhr.onerror = function () {
      reject(new Error("Failed to send request"));
    };
    xhr.open("GET", url);
    xhr.responseType = "blob";
    xhr.send();
  });
}

const emojiParticlesDuration = 10_000;

const ConfettiImage = ({ input, scalar = 10, callback }: Properties) => {
  const [shapes, setShapes] = useState<Array<any>>([]);
  const emotes = useEmotesStore(state => state.emotes);
  const ensureLoaded = useEmotesStore(state => state.ensureLoaded);
  const [element, setElement] = useState<JSX.Element | null>(null);

  useEffect(() => {
    void ensureLoaded();
  }, [ensureLoaded]);

  const inputText = useMemo(() => {
    const text = typeof input === "string" ? input : (input.message ?? "");
    return text.replaceAll(/[\u{E0000}-\u{E007F}]/gu, "");
  }, [input]);
  const images = useMemo(
    () => getEmoteUrlsFromText(inputText, emotes),
    [emotes, inputText]
  );

  useEffect(() => {
    if (images.length === 0) {
      return;
    }

    let cancelled = false;
    void Promise.all(
      images.map(async image => {
        const base64 = await getBase64(image);
        return shapeFromImage({ src: base64, scalar });
      })
    )
      .then(newShapes => {
        if (!cancelled) {
          setShapes(previous => [...previous, ...newShapes]);
        }
      })
      .catch(error => {
        if (!cancelled) {
          console.error("Не удалось подготовить частицы эмодзи", error);
        }
      });

    return () => {
      cancelled = true;
    };
  }, [images, scalar]);

  useEffect(() => {
    if (shapes.length === 0 || callback === undefined) {
      return;
    }

    const timer = setTimeout(callback, emojiParticlesDuration);
    return () => clearTimeout(timer);
  }, [callback, shapes.length]);

  useEffect(() => {
    if (shapes.length > 0) {
      setElement(
        <Fireworks
          width="100%"
          height="100%"
          autorun={{ speed: 3, duration: emojiParticlesDuration }}
          decorateOptions={() => ({
            startVelocity: 30,
            spread: 360,
            ticks: 60,
            particleCount: 30,
            shapes,
            scalar,
            origin: {
              x: randomInRange(0, 1),
              y: randomInRange(0, 1),
            },
          })}
        />
      );
    }
  }, [shapes, scalar]);

  return element;
};

export default ConfettiImage;
