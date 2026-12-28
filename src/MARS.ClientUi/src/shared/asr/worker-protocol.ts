import type {
  AsrErrorCode,
  AsrEvent,
  AsrLanguage,
  AsrLoadProgress,
} from "./types";

export type MainToWorkerMessage =
  | { type: "init"; assetsBaseUrl: string }
  | { type: "start"; language: AsrLanguage }
  | { type: "audio"; pcm: Float32Array }
  | { type: "stop" };

export type WorkerToMainMessage =
  | { type: "ready" }
  | { type: "progress"; progress: AsrLoadProgress }
  | { type: "started" }
  | { type: "events"; events: AsrEvent[] }
  | { type: "stopped" }
  | { type: "error"; code: AsrErrorCode; message: string };
