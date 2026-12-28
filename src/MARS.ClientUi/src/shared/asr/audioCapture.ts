/* eslint-disable unicorn/filename-case -- имя задано контрактом адаптера */
import type { AsrErrorCode } from "./types";
import { AsrError } from "./types";

export const ASR_SAMPLE_RATE = 16_000;
export const ASR_CHUNK_SAMPLES = 640;

export interface MicrophoneInfo {
  deviceId: string;
  label: string;
}

export interface MicrophoneSession {
  stream: MediaStream;
  deviceId: string | undefined;
  /** Останавливает запись, освобождает микрофон и AudioContext. */
  stop: () => void;
  /** То же, что stop(); для cleanup в эффектах/размонтировании. */
  cleanup: () => void;
}

/**
 * Потоковый ресемплер Float32 → 16 кГц с нарезкой на чанки по 640 сэмплов
 * (40 мс). Чистая логика без Web Audio: используется в fallback на
 * ScriptProcessorNode и покрывается тестами.
 *
 * Интерполяция линейная по соседним сэмплам; последний сэмпл блока
 * переносится в следующий, чтобы стык блоков был непрерывным.
 */
export class StreamingPcmResampler {
  private readonly ratio: number;
  private position = 0;
  private previous = 0;
  private readonly chunkBuffer: Float32Array;
  private chunkLength = 0;

  constructor(
    inputSampleRate: number,
    targetSampleRate = ASR_SAMPLE_RATE,
    private readonly chunkSize = ASR_CHUNK_SAMPLES
  ) {
    if (!Number.isFinite(inputSampleRate) || inputSampleRate <= 0) {
      throw new AsrError("unsupported", "Некорректная частота микрофона.");
    }
    if (!Number.isFinite(targetSampleRate) || targetSampleRate <= 0) {
      throw new AsrError("unsupported", "Некорректная целевая частота аудио.");
    }
    if (!Number.isSafeInteger(chunkSize) || chunkSize <= 0) {
      throw new AsrError("unsupported", "Некорректный размер аудиочунка.");
    }
    this.ratio = inputSampleRate / targetSampleRate;
    this.chunkBuffer = new Float32Array(chunkSize);
  }

  push(input: Float32Array): Float32Array[] {
    const chunks: Float32Array[] = [];
    const length = input.length;
    if (length === 0) return chunks;

    const lastIndex = length - 1;
    while (this.position <= lastIndex) {
      const index = Math.floor(this.position);
      const fraction = this.position - index;
      let from: number;
      let to: number;
      if (index < 0) {
        from = this.previous;
        to = input[0];
      } else {
        from = input[index];
        to = input[Math.min(index + 1, lastIndex)];
      }
      this.chunkBuffer[this.chunkLength] = from + (to - from) * fraction;
      this.chunkLength += 1;
      if (this.chunkLength >= this.chunkSize) {
        chunks.push(this.chunkBuffer.slice(0, this.chunkSize));
        this.chunkLength = 0;
      }
      this.position += this.ratio;
    }

    this.previous = input[lastIndex];
    this.position -= length;
    return chunks;
  }
}

function toMicrophoneError(error: unknown): AsrError {
  if (error instanceof AsrError) return error;
  const name = error instanceof Error ? error.name : "";
  const message = error instanceof Error ? error.message : "";

  let code: AsrErrorCode = "unknown";
  let text = `Не удалось получить доступ к микрофону${message ? `: ${message}` : "."}`;

  switch (name) {
    case "NotAllowedError":
    case "SecurityError": {
      code = "permission";
      text =
        "Нет доступа к микрофону. Разрешите использование микрофона в настройках браузера.";

      break;
    }
    case "NotFoundError":
    case "DevicesNotFoundError":
    case "OverconstrainedError": {
      code = "no-device";
      text = "Микрофон не найден. Подключите устройство и попробуйте снова.";

      break;
    }
    case "NotReadableError":
    case "AbortError": {
      code = "device-busy";
      text =
        "Не удалось открыть микрофон: устройство занято другим приложением.";

      break;
    }
    // No default
  }

  return new AsrError(code, text);
}

function assertMediaDevices(): MediaDevices {
  const mediaDevices = globalThis.navigator?.mediaDevices;
  if (!mediaDevices?.getUserMedia || !mediaDevices.enumerateDevices) {
    throw new AsrError(
      "unsupported",
      "Запись с микрофона недоступна: браузер не поддерживает getUserMedia или страница открыта не по HTTPS."
    );
  }
  return mediaDevices;
}

function isProcessedConstraintsError(error: unknown): boolean {
  const name = error instanceof Error ? error.name : "";
  return name === "TypeError" || name === "NotSupportedError";
}

async function requestMicrophoneStream(
  mediaDevices: MediaDevices,
  deviceId?: string
): Promise<MediaStream> {
  const raw: MediaTrackConstraints = {
    echoCancellation: false,
    noiseSuppression: false,
    autoGainControl: false,
  };
  if (deviceId) raw.deviceId = { exact: deviceId };

  try {
    return await mediaDevices.getUserMedia({ audio: raw, video: false });
  } catch (error) {
    const name = error instanceof Error ? error.name : "";
    const shouldRetryProcessed =
      isProcessedConstraintsError(error) ||
      (name === "OverconstrainedError" && !deviceId);
    if (!shouldRetryProcessed) throw toMicrophoneError(error);

    const processed: MediaTrackConstraints = {
      echoCancellation: true,
      noiseSuppression: true,
      autoGainControl: true,
    };
    if (deviceId) processed.deviceId = { exact: deviceId };
    try {
      return await mediaDevices.getUserMedia({
        audio: processed,
        video: false,
      });
    } catch (retryError) {
      throw toMicrophoneError(retryError);
    }
  }
}

/**
 * Список микрофонов с подписями. Спрашивает разрешение (короткий
 * getUserMedia), иначе браузер скрывает label и часть deviceId.
 */
export async function listMicrophones(): Promise<MicrophoneInfo[]> {
  const mediaDevices = assertMediaDevices();
  try {
    const stream = await mediaDevices.getUserMedia({ audio: true });
    for (const track of stream.getTracks()) track.stop();
  } catch (error) {
    throw toMicrophoneError(error);
  }

  const devices = await mediaDevices.enumerateDevices();
  return devices
    .filter(device => device.kind === "audioinput")
    .map((device, index) => ({
      deviceId: device.deviceId,
      label: device.label || `Микрофон ${index + 1}`,
    }));
}

const PCM_WORKLET_SOURCE = `
class Pcm16kProcessor extends AudioWorkletProcessor {
  constructor(options) {
    super();
    const opts = (options && options.processorOptions) || {};
    this.chunkSize = opts.chunkSize || 640;
    this.ratio = sampleRate / (opts.targetSampleRate || 16000);
    this.position = 0;
    this.previous = 0;
    this.chunk = new Float32Array(this.chunkSize);
    this.chunkLength = 0;
  }
  write(sample) {
    this.chunk[this.chunkLength++] = sample;
    if (this.chunkLength >= this.chunkSize) {
      const out = this.chunk;
      this.chunk = new Float32Array(this.chunkSize);
      this.chunkLength = 0;
      this.port.postMessage(out, [out.buffer]);
    }
  }
  process(inputs) {
    const input = inputs[0];
    if (!input || !input.length) return true;
    const frames = input[0].length;
    if (!frames) return true;
    let mono = input[0];
    if (input.length > 1) {
      mono = new Float32Array(frames);
      for (let c = 0; c < input.length; c++) {
        const data = input[c];
        for (let i = 0; i < frames; i++) mono[i] += data[i] / input.length;
      }
    }
    const lastIndex = frames - 1;
    while (this.position <= lastIndex) {
      const index = Math.floor(this.position);
      const fraction = this.position - index;
      let a, b;
      if (index < 0) { a = this.previous; b = mono[0]; }
      else { a = mono[index]; b = mono[Math.min(index + 1, lastIndex)]; }
      this.write(a + (b - a) * fraction);
      this.position += this.ratio;
    }
    this.previous = mono[lastIndex];
    this.position -= frames;
    return true;
  }
}
registerProcessor("pcm16k-resampler", Pcm16kProcessor);
`;

interface WorkletPipeline {
  node: AudioWorkletNode;
  handleMessage: (event: Event) => void;
}

interface ScriptPipeline {
  node: ScriptProcessorNode;
  handleAudioProcess: (event: AudioProcessingEvent) => void;
}

interface AudioPipelineNodes {
  source: MediaStreamAudioSourceNode;
  worklet: WorkletPipeline | undefined;
  processor: ScriptPipeline | undefined;
  silentGain: GainNode;
}

async function setupWorklet(
  context: AudioContext,
  source: MediaStreamAudioSourceNode,
  destination: AudioNode,
  onChunk: (chunk: Float32Array) => void
): Promise<WorkletPipeline> {
  if (!context.audioWorklet) {
    throw new AsrError(
      "unsupported",
      "AudioWorklet недоступен, используется резервный режим обработки."
    );
  }
  const workletUrl = URL.createObjectURL(
    new Blob([PCM_WORKLET_SOURCE], { type: "text/javascript" })
  );
  try {
    await context.audioWorklet.addModule(workletUrl);
  } finally {
    URL.revokeObjectURL(workletUrl);
  }

  const node = new AudioWorkletNode(context, "pcm16k-resampler", {
    numberOfInputs: 1,
    numberOfOutputs: 1,
    outputChannelCount: [1],
    processorOptions: {
      targetSampleRate: ASR_SAMPLE_RATE,
      chunkSize: ASR_CHUNK_SAMPLES,
    },
  });
  const handleMessage = (event: Event): void => {
    onChunk((event as MessageEvent<Float32Array>).data);
  };
  node.port.addEventListener("message", handleMessage);
  node.port.start();
  source.connect(node);
  node.connect(destination);
  return { node, handleMessage };
}

function setupScriptProcessor(
  context: AudioContext,
  source: MediaStreamAudioSourceNode,
  destination: AudioNode,
  onChunk: (chunk: Float32Array) => void
): ScriptPipeline {
  const node = context.createScriptProcessor(4096, 1, 1);
  const resampler = new StreamingPcmResampler(context.sampleRate);
  const handleAudioProcess = (event: AudioProcessingEvent): void => {
    const input = event.inputBuffer.getChannelData(0);
    for (const chunk of resampler.push(input)) onChunk(chunk);
  };
  node.addEventListener("audioprocess", handleAudioProcess);
  source.connect(node);
  node.connect(destination);
  return { node, handleAudioProcess };
}

function disconnectNode(node: { disconnect: () => void } | undefined): void {
  if (!node) return;
  try {
    node.disconnect();
  } catch {
    // узел уже отключён
  }
}

async function closeAudioContext(context: AudioContext): Promise<void> {
  if (context.state === "closed") return;
  try {
    await context.close();
  } catch {
    // контекст уже закрыт
  }
}

/**
 * Открывает микрофон и отдаёт 16 кГц моно чанками по 40 мс (640 сэмплов).
 * Сырые ограничения браузерной обработки выключены; если они не
 * поддерживаются, открывает с обработкой браузера. Основной путь —
 * AudioWorklet-ресемплер, при его недоступности — ScriptProcessorNode.
 */
export async function openMicrophone(
  deviceId?: string,
  onChunk: (chunk: Float32Array) => void = () => {}
): Promise<MicrophoneSession> {
  if (typeof AudioContext === "undefined") {
    throw new AsrError(
      "unsupported",
      "Браузер не поддерживает Web Audio API для обработки микрофона."
    );
  }
  const mediaDevices = assertMediaDevices();

  const stream = await requestMicrophoneStream(mediaDevices, deviceId);
  let context: AudioContext | undefined;
  let nodes: AudioPipelineNodes | undefined;
  let isStopped = false;

  const stop = () => {
    if (isStopped) return;
    isStopped = true;
    if (nodes) {
      if (nodes.worklet) {
        nodes.worklet.node.port.removeEventListener(
          "message",
          nodes.worklet.handleMessage
        );
        disconnectNode(nodes.worklet.node);
      }
      if (nodes.processor) {
        nodes.processor.node.removeEventListener(
          "audioprocess",
          nodes.processor.handleAudioProcess
        );
        disconnectNode(nodes.processor.node);
      }
      disconnectNode(nodes.source);
      disconnectNode(nodes.silentGain);
      nodes = undefined;
    }
    for (const track of stream.getTracks()) track.stop();
    if (context) void closeAudioContext(context);
  };

  try {
    context = new AudioContext();
    const source = context.createMediaStreamSource(stream);
    const silentGain = context.createGain();
    silentGain.gain.value = 0;
    silentGain.connect(context.destination);

    let worklet: WorkletPipeline | undefined;
    let processor: ScriptPipeline | undefined;
    try {
      worklet = await setupWorklet(context, source, silentGain, onChunk);
    } catch {
      processor = setupScriptProcessor(context, source, silentGain, onChunk);
    }
    nodes = { source, worklet, processor, silentGain };

    if (context.state === "suspended") await context.resume();
  } catch (error) {
    stop();
    if (error instanceof AsrError) throw error;
    throw new AsrError(
      "unknown",
      "Не удалось запустить обработку звука с микрофона."
    );
  }

  const track = stream.getAudioTracks()[0];
  const resolvedDeviceId = track?.getSettings?.().deviceId ?? deviceId;

  return {
    stream,
    deviceId: resolvedDeviceId,
    stop,
    cleanup: stop,
  };
}

/**
 * Декодирует загруженный аудио/видео файл в моно Float32Array 16 кГц.
 * Подходит для тестового режима: кормит те же чанки, что и микрофон.
 */
export async function decodeAudioFile(file: Blob): Promise<Float32Array> {
  if (
    typeof AudioContext === "undefined" ||
    typeof OfflineAudioContext === "undefined"
  ) {
    throw new AsrError(
      "unsupported",
      "Браузер не поддерживает декодирование аудио и видео."
    );
  }

  let raw: ArrayBuffer;
  try {
    raw = await file.arrayBuffer();
  } catch {
    throw new AsrError("decode", "Не удалось прочитать выбранный файл.");
  }

  let decoded: AudioBuffer | undefined;
  const context = new AudioContext();
  try {
    decoded = await context.decodeAudioData(raw);
  } catch {
    throw new AsrError(
      "decode",
      "Не удалось декодировать аудио или видео из файла. Проверьте формат файла."
    );
  } finally {
    void closeAudioContext(context);
  }

  if (!decoded) {
    throw new AsrError("decode", "В файле не найдено аудиодорожки.");
  }

  const frames = Math.max(1, Math.ceil(decoded.duration * ASR_SAMPLE_RATE));
  let rendered: AudioBuffer;
  try {
    const offline = new OfflineAudioContext(1, frames, ASR_SAMPLE_RATE);
    const source = offline.createBufferSource();
    source.buffer = decoded;
    source.connect(offline.destination);
    source.start();
    rendered = await offline.startRendering();
  } catch {
    throw new AsrError(
      "decode",
      "Не удалось преобразовать аудио из файла к частоте 16 кГц."
    );
  }

  const channel = rendered.getChannelData(0);
  const pcm = new Float32Array(channel.length);
  pcm.set(channel);
  return pcm;
}
