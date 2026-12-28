# ASR-слой (`src/shared/asr`)

Клиентское распознавание речи на tinyasr (single-thread WASM, ассеты лежат в
`public/tinyasr/`). UI импортирует всё из `@/shared/asr` и не знает про
WASM/worker.

```ts
import {
  decodeAudioFile,
  openMicrophone,
  TinyAsrEngine,
  type AsrEvent,
  type AsrLanguage,
} from "@/shared/asr";

const engine = new TinyAsrEngine({
  onEvent: event => {
    // reset / commit / replace / partial
  },
  onError: error => {
    // error.message уже на русском, error.code — стабильный код
  },
  onProgress: progress => {
    // phase: "wasm" | "vad" | "model", loadedBytes/totalBytes
  },
});

await engine.init();
const language: AsrLanguage = "ru";
await engine.start(language);

const mic = await openMicrophone(deviceId, chunk => engine.push(chunk));
// ...
mic.stop();
await engine.finish();
engine.dispose();

// Файл в тестовом режиме:
const pcm = await decodeAudioFile(file); // Float32Array, 16 кГц, моно
```

## Замена модели

`AsrEngine` (`types.ts`) — единственный контракт для UI: `init`, `start(language)`,
`push(Float32Array 16 кГц)`, `finish`, `dispose` и колбэки в `AsrEngineOptions`.
`TinyAsrEngine` — реализация поверх tinyasr. Чтобы подключить другую модель,
нужно реализовать `AsrEngine` и подставить новый класс на странице; UI-код и
`audioCapture.ts` менять не нужно.

## Ассеты

`public/tinyasr/` вендорится из `dkaraush/tinyasr` (GPL-3.0-or-later), см.
`public/tinyasr/NOTICE.md`. Worker сам выбирает `tinyasr-relaxed.wasm` через
`WebAssembly.validate`, иначе `tinyasr.wasm`. Модель — `en-ru-uk.tzf.gz`
(ru/en). Многопоточный режим и COOP/COEP не используются.
