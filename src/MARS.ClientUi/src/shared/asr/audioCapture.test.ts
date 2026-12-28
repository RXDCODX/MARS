/* eslint-disable unicorn/consistent-function-scoping -- вложенные классы-заглушки Web Audio замыкают опции теста */
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import {
  ASR_CHUNK_SAMPLES,
  ASR_SAMPLE_RATE,
  decodeAudioFile,
  listMicrophones,
  openMicrophone,
  StreamingPcmResampler,
} from "./audioCapture";
import { AsrError } from "./types";

function constant(length: number, value: number): Float32Array {
  return new Float32Array(length).fill(value);
}

function ramp(length: number): Float32Array {
  return Float32Array.from({ length }, (_, index) => index / length);
}

const namedError = (name: string, message = "failure"): Error => {
  const error = new Error(message);
  Object.defineProperty(error, "name", { value: name, configurable: true });
  return error;
};

describe("StreamingPcmResampler", () => {
  it("passes 16 kHz through in 640-sample chunks", () => {
    const input = ramp(1280);
    const resampler = new StreamingPcmResampler(ASR_SAMPLE_RATE);
    const chunks = resampler.push(input);

    expect(chunks).toHaveLength(2);
    expect(chunks[0]).toHaveLength(ASR_CHUNK_SAMPLES);
    expect(chunks[1]).toHaveLength(ASR_CHUNK_SAMPLES);
    expect(chunks[0]).toEqual(input.slice(0, 640));
    expect(chunks[1]).toEqual(input.slice(640, 1280));
  });

  it("keeps phase across small input blocks at 16 kHz", () => {
    const input = ramp(1280);
    const resampler = new StreamingPcmResampler(ASR_SAMPLE_RATE);
    const chunks: Float32Array[] = [];
    for (let offset = 0; offset < input.length; offset += 128) {
      chunks.push(...resampler.push(input.slice(offset, offset + 128)));
    }

    expect(chunks).toHaveLength(2);
    expect(chunks[0]).toEqual(input.slice(0, 640));
    expect(chunks[1]).toEqual(input.slice(640, 1280));
  });

  it("resamples 48 kHz to 16 kHz and buffers the remainder", () => {
    const resampler = new StreamingPcmResampler(48_000);
    const first = resampler.push(constant(4800, 0.5));
    expect(first).toHaveLength(2);
    expect(first[0]).toHaveLength(640);
    expect(first[1]).toHaveLength(640);
    expect(first[0][0]).toBeCloseTo(0.5, 6);
    expect(first[1][639]).toBeCloseTo(0.5, 6);

    const second = resampler.push(constant(4800, 0.5));
    expect(second).toHaveLength(3);
    for (const chunk of second) {
      expect(chunk).toHaveLength(640);
      expect(chunk[0]).toBeCloseTo(0.5, 6);
    }
  });

  it("downsamples a changing signal without NaN and with finite values", () => {
    const input = Float32Array.from({ length: 4800 }, (_, index) =>
      Math.sin((2 * Math.PI * 440 * index) / 48_000)
    );
    const chunks = new StreamingPcmResampler(48_000).push(input);
    expect(chunks.length).toBeGreaterThan(0);
    for (const chunk of chunks) {
      for (const value of chunk) {
        expect(Number.isFinite(value)).toBe(true);
        expect(Math.abs(value)).toBeLessThanOrEqual(1.0001);
      }
    }
  });

  it("interpolates the first sample of a block against the previous sample when upsampling", () => {
    const resampler = new StreamingPcmResampler(8000, 16_000, 2);
    expect(resampler.push(new Float32Array([1]))).toEqual([]);
    const first = resampler.push(new Float32Array([3]));
    expect(first).toHaveLength(1);
    expect([...first[0]]).toEqual([1, 2]);
    const second = resampler.push(new Float32Array([5]));
    expect(second).toHaveLength(1);
    expect([...second[0]]).toEqual([3, 4]);
  });

  it("ignores empty input and rejects invalid sample rates and chunk sizes", () => {
    const resampler = new StreamingPcmResampler(48_000);
    expect(resampler.push(new Float32Array(0))).toEqual([]);
    expect(() => new StreamingPcmResampler(0)).toThrow(AsrError);
    expect(() => new StreamingPcmResampler(NaN)).toThrow(AsrError);
    expect(() => new StreamingPcmResampler(48_000, 0)).toThrow(AsrError);
    expect(() => new StreamingPcmResampler(48_000, NaN)).toThrow(AsrError);
    expect(() => new StreamingPcmResampler(48_000, 16_000, 0)).toThrow(
      AsrError
    );
    expect(() => new StreamingPcmResampler(48_000, 16_000, 1.5)).toThrow(
      AsrError
    );
  });
});

type Listener = (event: unknown) => void;

class FakeTarget {
  readonly listeners = new Map<string, Set<Listener>>();
  readonly start = vi.fn();
  readonly addEventListener = vi.fn((type: string, listener: Listener) => {
    const set = this.listeners.get(type) ?? new Set<Listener>();
    set.add(listener);
    this.listeners.set(type, set);
  });
  readonly removeEventListener = vi.fn((type: string, listener: Listener) => {
    this.listeners.get(type)?.delete(listener);
  });

  emit(type: string, event: unknown = {}): void {
    const listeners = this.listeners.get(type);
    if (!listeners) return;
    for (const listener of listeners) {
      listener(event);
    }
  }

  listenerCount(type: string): number {
    return this.listeners.get(type)?.size ?? 0;
  }
}

class FakeNode extends FakeTarget {
  readonly connect = vi.fn();
  readonly disconnect = vi.fn();
}

class FakeGain extends FakeNode {
  readonly gain = { value: 1 };
}

class FakeWorkletNode extends FakeNode {
  readonly port = new FakeTarget();

  constructor(
    readonly context: unknown,
    readonly name: string,
    readonly nodeOptions: unknown
  ) {
    super();
  }
}

class FakeScriptNode extends FakeNode {
  constructor(
    readonly bufferSize: number,
    readonly inputs: number,
    readonly outputs: number
  ) {
    super();
  }
}

class FakeBufferSource extends FakeNode {
  buffer: unknown;
  readonly start = vi.fn();
}

class FakeTrack {
  readonly stop = vi.fn();
  getSettings: (() => Partial<MediaTrackSettings>) | undefined;

  constructor(settings?: Partial<MediaTrackSettings>, hasGetSettings = true) {
    const resolvedSettings = settings ?? { deviceId: "track-device" };
    this.getSettings = hasGetSettings
      ? vi.fn(() => resolvedSettings)
      : undefined;
  }
}

class FakeStream {
  readonly getTracks = vi.fn(() => this.tracks);
  readonly getAudioTracks = vi.fn(() => this.audioTracks);

  constructor(
    readonly tracks: FakeTrack[] = [new FakeTrack()],
    readonly audioTracks: FakeTrack[] = tracks
  ) {}
}

interface AudioEnvironmentOptions {
  state?: AudioContextState;
  sampleRate?: number;
  worklet?: boolean;
  addModule?: () => Promise<void>;
  workletNodeError?: unknown;
  createSourceError?: unknown;
  createGainError?: unknown;
  createScriptError?: unknown;
  resumeError?: unknown;
  closeError?: unknown;
  decode?: (raw: ArrayBuffer) => Promise<unknown>;
  createBufferSourceError?: unknown;
  offlineConstructorError?: unknown;
  startRenderingError?: unknown;
  renderedChannel?: Float32Array;
}

interface AudioEnvironment {
  options: AudioEnvironmentOptions;
  contexts: Array<{
    instance: {
      state: AudioContextState;
      sampleRate: number;
      destination: FakeNode;
      audioWorklet?: { addModule: ReturnType<typeof vi.fn> };
      resume: ReturnType<typeof vi.fn>;
      close: ReturnType<typeof vi.fn>;
      decodeAudioData: ReturnType<typeof vi.fn>;
      createMediaStreamSource: ReturnType<typeof vi.fn>;
      createGain: ReturnType<typeof vi.fn>;
      createScriptProcessor: ReturnType<typeof vi.fn>;
    };
  }>;
  workletNodes: FakeWorkletNode[];
  processorNodes: FakeScriptNode[];
  sources: Array<{ node: FakeNode; stream: unknown }>;
  gains: FakeGain[];
  offline: Array<{
    channels: number;
    length: number;
    sampleRate: number;
    destination: FakeNode;
    source: FakeBufferSource;
    startRendering: ReturnType<typeof vi.fn>;
  }>;
  createObjectURL: ReturnType<typeof vi.fn>;
  revokeObjectURL: ReturnType<typeof vi.fn>;
}

const originalCreateObjectURL = Object.getOwnPropertyDescriptor(
  URL,
  "createObjectURL"
);
const originalRevokeObjectURL = Object.getOwnPropertyDescriptor(
  URL,
  "revokeObjectURL"
);

function restoreUrlMethod(
  name: "createObjectURL" | "revokeObjectURL",
  descriptor: PropertyDescriptor | undefined
): void {
  if (descriptor) {
    Object.defineProperty(URL, name, descriptor);
  } else {
    Reflect.deleteProperty(URL, name);
  }
}

function installAudioGlobals(
  overrides: AudioEnvironmentOptions = {}
): AudioEnvironment {
  const options: AudioEnvironmentOptions = { ...overrides };
  const createObjectURL = vi.fn(() => "blob:mock-worklet");
  const revokeObjectURL = vi.fn();
  Object.defineProperties(URL, {
    createObjectURL: {
      configurable: true,
      writable: true,
      value: createObjectURL,
    },
    revokeObjectURL: {
      configurable: true,
      writable: true,
      value: revokeObjectURL,
    },
  });

  const environment: AudioEnvironment = {
    options,
    contexts: [],
    workletNodes: [],
    processorNodes: [],
    sources: [],
    gains: [],
    offline: [],
    createObjectURL,
    revokeObjectURL,
  };

  class FakeAudioContext {
    state: AudioContextState = options.state ?? "running";
    readonly sampleRate = options.sampleRate ?? 48_000;
    readonly destination = new FakeNode();
    readonly audioWorklet =
      options.worklet === false
        ? undefined
        : {
            addModule: vi.fn(() => options.addModule?.() ?? Promise.resolve()),
          };
    readonly decodeAudioData = vi.fn((raw: ArrayBuffer) =>
      options.decode
        ? options.decode(raw)
        : Promise.resolve({ duration: 0.001 })
    );
    readonly resume = vi.fn(async () => {
      if (options.resumeError !== undefined) throw options.resumeError;
      this.state = "running";
    });
    readonly close = vi.fn(async () => {
      if (options.closeError !== undefined) throw options.closeError;
      this.state = "closed";
    });
    readonly createMediaStreamSource = vi.fn((stream: unknown) => {
      if (options.createSourceError !== undefined) {
        throw options.createSourceError;
      }
      const node = new FakeNode();
      environment.sources.push({ node, stream });
      return node;
    });
    readonly createGain = vi.fn(() => {
      if (options.createGainError !== undefined) throw options.createGainError;
      const gain = new FakeGain();
      environment.gains.push(gain);
      return gain;
    });
    readonly createScriptProcessor = vi.fn(
      (bufferSize: number, inputs: number, outputs: number) => {
        if (options.createScriptError !== undefined) {
          throw options.createScriptError;
        }
        const node = new FakeScriptNode(bufferSize, inputs, outputs);
        environment.processorNodes.push(node);
        return node;
      }
    );

    constructor() {
      environment.contexts.push({ instance: this });
    }
  }

  class FakeAudioWorkletNode extends FakeWorkletNode {
    constructor(context: unknown, name: string, nodeOptions: unknown) {
      if (options.workletNodeError !== undefined) {
        throw options.workletNodeError;
      }
      super(context, name, nodeOptions);
      environment.workletNodes.push(this);
    }
  }

  class FakeOfflineAudioContext {
    readonly destination = new FakeNode();
    readonly source = new FakeBufferSource();
    readonly createBufferSource = vi.fn(() => {
      if (options.createBufferSourceError !== undefined) {
        throw options.createBufferSourceError;
      }
      return this.source;
    });
    readonly startRendering = vi.fn(async () => {
      if (options.startRenderingError !== undefined) {
        throw options.startRenderingError;
      }
      const channel =
        options.renderedChannel ?? new Float32Array([0.25, -0.25]);
      return { getChannelData: vi.fn(() => channel) };
    });

    constructor(
      readonly channels: number,
      readonly length: number,
      readonly sampleRate: number
    ) {
      if (options.offlineConstructorError !== undefined) {
        throw options.offlineConstructorError;
      }
    }

    record(): void {
      environment.offline.push({
        channels: this.channels,
        length: this.length,
        sampleRate: this.sampleRate,
        destination: this.destination,
        source: this.source,
        startRendering: this.startRendering,
      });
    }
  }

  // Регистрируем OfflineAudioContext в env после создания экземпляра.
  const OriginalOffline = FakeOfflineAudioContext;
  class TrackedOfflineAudioContext extends OriginalOffline {
    constructor(channels: number, length: number, sampleRate: number) {
      super(channels, length, sampleRate);
      this.record();
    }
  }

  vi.stubGlobal("AudioContext", FakeAudioContext);
  vi.stubGlobal("AudioWorkletNode", FakeAudioWorkletNode);
  vi.stubGlobal("OfflineAudioContext", TrackedOfflineAudioContext);

  return environment;
}

function installMediaDevices(
  getUserMedia: ReturnType<typeof vi.fn>,
  enumerateDevices: ReturnType<typeof vi.fn> = vi.fn(async () => [])
): void {
  Object.defineProperty(navigator, "mediaDevices", {
    configurable: true,
    value: { getUserMedia, enumerateDevices },
  });
}

const outcome = async (promise: Promise<unknown>): Promise<unknown> => {
  try {
    await promise;
  } catch (error) {
    return error;
  }
  return undefined;
};

describe("listMicrophones", () => {
  beforeEach(() => {
    vi.restoreAllMocks();
  });

  afterEach(() => {
    Reflect.deleteProperty(navigator, "mediaDevices");
    vi.unstubAllGlobals();
  });

  it("returns audio inputs with fallback labels and stops the permission stream", async () => {
    const tracks = [new FakeTrack(), new FakeTrack()];
    const stream = new FakeStream(tracks);
    const getUserMedia = vi.fn(async () => stream);
    const enumerateDevices = vi.fn(async () => [
      { kind: "audioinput", deviceId: "mic-1", label: "Встроенный микрофон" },
      { kind: "videoinput", deviceId: "cam-1", label: "Камера" },
      { kind: "audioinput", deviceId: "mic-2", label: "" },
    ]);
    installMediaDevices(getUserMedia, enumerateDevices);

    const result = await listMicrophones();

    expect(getUserMedia).toHaveBeenCalledWith({ audio: true });
    expect(tracks[0].stop).toHaveBeenCalledTimes(1);
    expect(tracks[1].stop).toHaveBeenCalledTimes(1);
    expect(result).toEqual([
      { deviceId: "mic-1", label: "Встроенный микрофон" },
      { deviceId: "mic-2", label: "Микрофон 2" },
    ]);
  });

  it("rejects when mediaDevices or part of its API is unavailable", async () => {
    await expect(listMicrophones()).rejects.toMatchObject({
      code: "unsupported",
    });

    installMediaDevices(vi.fn());
    Reflect.deleteProperty(navigator.mediaDevices, "enumerateDevices");
    await expect(listMicrophones()).rejects.toMatchObject({
      code: "unsupported",
      message:
        "Запись с микрофона недоступна: браузер не поддерживает getUserMedia или страница открыта не по HTTPS.",
    });
  });

  it.each([
    ["NotAllowedError", "permission", /Нет доступа к микрофону/],
    ["SecurityError", "permission", /Нет доступа к микрофону/],
    ["NotFoundError", "no-device", /Микрофон не найден/],
    ["DevicesNotFoundError", "no-device", /Микрофон не найден/],
    ["OverconstrainedError", "no-device", /Микрофон не найден/],
    ["NotReadableError", "device-busy", /устройство занято/],
    ["AbortError", "device-busy", /устройство занято/],
  ])("maps %s from getUserMedia to %s", async (name, code, messagePattern) => {
    const getUserMedia = vi.fn().mockRejectedValue(namedError(name, "raw"));
    installMediaDevices(getUserMedia);

    const error = await outcome(listMicrophones());
    expect(error).toBeInstanceOf(AsrError);
    expect(error).toMatchObject({ code });
    expect((error as AsrError).message).toMatch(messagePattern);
  });

  it("keeps AsrError, describes unknown errors and handles non-Error rejection", async () => {
    installMediaDevices(
      vi.fn().mockRejectedValue(new AsrError("decode", "custom"))
    );
    await expect(listMicrophones()).rejects.toMatchObject({
      code: "decode",
      message: "custom",
    });

    installMediaDevices(
      vi.fn().mockRejectedValue(namedError("WeirdError", "strange"))
    );
    await expect(listMicrophones()).rejects.toMatchObject({
      code: "unknown",
      message: "Не удалось получить доступ к микрофону: strange",
    });

    installMediaDevices(vi.fn().mockRejectedValue("oops"));
    await expect(listMicrophones()).rejects.toMatchObject({
      code: "unknown",
      message: "Не удалось получить доступ к микрофону.",
    });
  });
});

describe("openMicrophone", () => {
  afterEach(() => {
    Reflect.deleteProperty(navigator, "mediaDevices");
    restoreUrlMethod("createObjectURL", originalCreateObjectURL);
    restoreUrlMethod("revokeObjectURL", originalRevokeObjectURL);
    vi.unstubAllGlobals();
    vi.restoreAllMocks();
  });

  it("requires AudioContext and mediaDevices", async () => {
    vi.stubGlobal("AudioContext", undefined);
    await expect(openMicrophone()).rejects.toMatchObject({
      code: "unsupported",
      message: "Браузер не поддерживает Web Audio API для обработки микрофона.",
    });

    installAudioGlobals();
    await expect(openMicrophone()).rejects.toMatchObject({
      code: "unsupported",
      message:
        "Запись с микрофона недоступна: браузер не поддерживает getUserMedia или страница открыта не по HTTPS.",
    });
  });

  it("opens a worklet pipeline, forwards chunks and cleans up on stop", async () => {
    const track = new FakeTrack({ deviceId: "track-device" });
    const stream = new FakeStream([track]);
    const getUserMedia = vi.fn(async () => stream);
    installMediaDevices(getUserMedia);
    const environment = installAudioGlobals();

    const chunks: Float32Array[] = [];
    const session = await openMicrophone("device-1", chunk => {
      chunks.push(chunk);
    });

    expect(getUserMedia).toHaveBeenCalledWith({
      audio: {
        echoCancellation: false,
        noiseSuppression: false,
        autoGainControl: false,
        deviceId: { exact: "device-1" },
      },
      video: false,
    });
    expect(environment.contexts).toHaveLength(1);
    const context = environment.contexts[0].instance;
    expect(context.audioWorklet?.addModule).toHaveBeenCalledWith(
      "blob:mock-worklet"
    );
    expect(environment.createObjectURL).toHaveBeenCalledTimes(1);
    expect(environment.revokeObjectURL).toHaveBeenCalledWith(
      "blob:mock-worklet"
    );
    expect(environment.workletNodes).toHaveLength(1);
    const worklet = environment.workletNodes[0];
    expect(worklet.context).toBe(context);
    expect(worklet.name).toBe("pcm16k-resampler");
    expect(worklet.nodeOptions).toEqual({
      numberOfInputs: 1,
      numberOfOutputs: 1,
      outputChannelCount: [1],
      processorOptions: {
        targetSampleRate: ASR_SAMPLE_RATE,
        chunkSize: ASR_CHUNK_SAMPLES,
      },
    });
    const source = environment.sources[0].node;
    const gain = environment.gains[0];
    expect(source.connect).toHaveBeenCalledWith(worklet);
    expect(worklet.connect).toHaveBeenCalledWith(gain);
    expect(gain.gain.value).toBe(0);
    expect(gain.connect).toHaveBeenCalledWith(context.destination);
    expect(context.resume).not.toHaveBeenCalled();

    const chunk = new Float32Array([0.1, 0.2]);
    expect(worklet.port.start).toHaveBeenCalledTimes(1);
    worklet.port.emit("message", { data: chunk });
    expect(chunks).toEqual([chunk]);

    expect(session.deviceId).toBe("track-device");
    expect(session.cleanup).toBe(session.stop);

    session.stop();
    expect(worklet.port.removeEventListener).toHaveBeenCalledWith(
      "message",
      expect.any(Function)
    );
    expect(worklet.port.listenerCount("message")).toBe(0);
    expect(worklet.disconnect).toHaveBeenCalledTimes(1);
    expect(source.disconnect).toHaveBeenCalledTimes(1);
    expect(gain.disconnect).toHaveBeenCalledTimes(1);
    expect(track.stop).toHaveBeenCalledTimes(1);
    expect(context.close).toHaveBeenCalledTimes(1);

    session.cleanup();
    expect(worklet.disconnect).toHaveBeenCalledTimes(1);
    expect(track.stop).toHaveBeenCalledTimes(1);
    expect(context.close).toHaveBeenCalledTimes(1);
  });

  it("resumes a suspended AudioContext", async () => {
    const getUserMedia = vi.fn(async () => new FakeStream());
    installMediaDevices(getUserMedia);
    const environment = installAudioGlobals({ state: "suspended" });

    const session = await openMicrophone();

    expect(environment.contexts[0].instance.resume).toHaveBeenCalledTimes(1);
    expect(environment.contexts[0].instance.state).toBe("running");
    session.stop();
  });

  it("falls back to ScriptProcessorNode when AudioWorklet is unavailable", async () => {
    const stream = new FakeStream();
    installMediaDevices(vi.fn(async () => stream));
    const environment = installAudioGlobals({
      worklet: false,
      sampleRate: 48_000,
    });

    const chunks: Float32Array[] = [];
    const session = await openMicrophone(undefined, chunk => {
      chunks.push(chunk);
    });

    expect(environment.createObjectURL).not.toHaveBeenCalled();
    expect(environment.processorNodes).toHaveLength(1);
    const processor = environment.processorNodes[0];
    expect(processor.bufferSize).toBe(4096);
    expect(processor.inputs).toBe(1);
    expect(processor.outputs).toBe(1);
    expect(environment.sources[0].node.connect).toHaveBeenCalledWith(processor);
    expect(processor.connect).toHaveBeenCalledWith(environment.gains[0]);

    const input = constant(4800, 0.5);
    processor.emit("audioprocess", {
      inputBuffer: { getChannelData: vi.fn(() => input) },
    });
    expect(chunks).toHaveLength(2);
    for (const chunk of chunks) {
      expect(chunk).toHaveLength(ASR_CHUNK_SAMPLES);
      expect(chunk[0]).toBeCloseTo(0.5, 6);
    }

    expect(session.deviceId).toBe("track-device");
    session.stop();
    expect(processor.removeEventListener).toHaveBeenCalledWith(
      "audioprocess",
      expect.any(Function)
    );
    expect(processor.listenerCount("audioprocess")).toBe(0);
    expect(processor.disconnect).toHaveBeenCalledTimes(1);
  });

  it("falls back to ScriptProcessorNode when addModule fails or worklet node creation throws", async () => {
    installMediaDevices(vi.fn(async () => new FakeStream()));
    const addModuleEnvironment = installAudioGlobals({
      addModule: async () => {
        throw new Error("addModule failed");
      },
    });

    const first = await openMicrophone();
    expect(addModuleEnvironment.revokeObjectURL).toHaveBeenCalledTimes(1);
    expect(addModuleEnvironment.processorNodes).toHaveLength(1);
    first.stop();

    vi.unstubAllGlobals();
    restoreUrlMethod("createObjectURL", originalCreateObjectURL);
    restoreUrlMethod("revokeObjectURL", originalRevokeObjectURL);
    installMediaDevices(vi.fn(async () => new FakeStream()));
    const nodeEnvironment = installAudioGlobals({
      workletNodeError: new Error("node failed"),
    });

    const second = await openMicrophone();
    expect(nodeEnvironment.revokeObjectURL).toHaveBeenCalledTimes(1);
    expect(nodeEnvironment.processorNodes).toHaveLength(1);
    second.stop();
  });

  it("retries with browser-processed constraints on TypeError and NotSupportedError", async () => {
    const stream = new FakeStream();
    const getUserMedia = vi
      .fn()
      .mockRejectedValueOnce(namedError("TypeError"))
      .mockResolvedValueOnce(stream);
    installMediaDevices(getUserMedia);
    const environment = installAudioGlobals();

    const first = await openMicrophone();
    expect(getUserMedia.mock.calls).toEqual([
      [
        {
          audio: {
            echoCancellation: false,
            noiseSuppression: false,
            autoGainControl: false,
          },
          video: false,
        },
      ],
      [
        {
          audio: {
            echoCancellation: true,
            noiseSuppression: true,
            autoGainControl: true,
          },
          video: false,
        },
      ],
    ]);
    first.stop();
    expect(environment.contexts).toHaveLength(1);

    const secondStream = new FakeStream();
    const secondUserMedia = vi
      .fn()
      .mockRejectedValueOnce(namedError("NotSupportedError"))
      .mockResolvedValueOnce(secondStream);
    installMediaDevices(secondUserMedia);
    const second = await openMicrophone("device-2");
    expect(secondUserMedia).toHaveBeenNthCalledWith(2, {
      audio: {
        echoCancellation: true,
        noiseSuppression: true,
        autoGainControl: true,
        deviceId: { exact: "device-2" },
      },
      video: false,
    });
    second.stop();
  });

  it("retries processed constraints on OverconstrainedError only without deviceId", async () => {
    const stream = new FakeStream();
    const getUserMedia = vi
      .fn()
      .mockRejectedValueOnce(namedError("OverconstrainedError"))
      .mockResolvedValueOnce(stream);
    installMediaDevices(getUserMedia);
    installAudioGlobals();

    const session = await openMicrophone();
    expect(getUserMedia).toHaveBeenCalledTimes(2);
    session.stop();

    const deviceUserMedia = vi
      .fn()
      .mockRejectedValue(namedError("OverconstrainedError"));
    installMediaDevices(deviceUserMedia);
    await expect(openMicrophone("device-3")).rejects.toMatchObject({
      code: "no-device",
    });
    expect(deviceUserMedia).toHaveBeenCalledTimes(1);
  });

  it("does not retry other errors and maps retry failures", async () => {
    const denied = vi.fn().mockRejectedValue(namedError("NotAllowedError"));
    installMediaDevices(denied);
    installAudioGlobals();
    await expect(openMicrophone()).rejects.toMatchObject({
      code: "permission",
    });
    expect(denied).toHaveBeenCalledTimes(1);

    const retryFails = vi
      .fn()
      .mockRejectedValueOnce(namedError("TypeError"))
      .mockRejectedValueOnce(namedError("SecurityError"));
    installMediaDevices(retryFails);
    await expect(openMicrophone()).rejects.toMatchObject({
      code: "permission",
    });
    expect(retryFails).toHaveBeenCalledTimes(2);

    const nonError = vi.fn().mockRejectedValue("nope");
    installMediaDevices(nonError);
    await expect(openMicrophone()).rejects.toMatchObject({
      code: "unknown",
      message: "Не удалось получить доступ к микрофону.",
    });
    expect(nonError).toHaveBeenCalledTimes(1);
  });

  it("cleans up stream and context when setup throws a plain Error", async () => {
    const track = new FakeTrack();
    installMediaDevices(vi.fn(async () => new FakeStream([track])));
    const environment = installAudioGlobals({
      createSourceError: new Error("source failed"),
    });

    await expect(openMicrophone()).rejects.toMatchObject({
      code: "unknown",
      message: "Не удалось запустить обработку звука с микрофона.",
    });
    expect(track.stop).toHaveBeenCalledTimes(1);
    expect(environment.contexts[0].instance.close).toHaveBeenCalledTimes(1);
  });

  it("rethrows AsrError from setup after cleanup", async () => {
    const track = new FakeTrack();
    installMediaDevices(vi.fn(async () => new FakeStream([track])));
    const environment = installAudioGlobals({
      createSourceError: new AsrError("decode", "custom setup"),
    });

    await expect(openMicrophone()).rejects.toMatchObject({
      code: "decode",
      message: "custom setup",
    });
    expect(track.stop).toHaveBeenCalledTimes(1);
    expect(environment.contexts[0].instance.close).toHaveBeenCalledTimes(1);
  });

  it("wraps ScriptProcessor and resume errors and disconnects created nodes", async () => {
    installMediaDevices(vi.fn(async () => new FakeStream()));
    installAudioGlobals({
      worklet: false,
      createScriptError: new Error("processor failed"),
    });
    await expect(openMicrophone()).rejects.toMatchObject({
      code: "unknown",
      message: "Не удалось запустить обработку звука с микрофона.",
    });

    vi.unstubAllGlobals();
    restoreUrlMethod("createObjectURL", originalCreateObjectURL);
    restoreUrlMethod("revokeObjectURL", originalRevokeObjectURL);

    const track = new FakeTrack();
    installMediaDevices(vi.fn(async () => new FakeStream([track])));
    const environment = installAudioGlobals({
      state: "suspended",
      resumeError: new Error("resume failed"),
    });
    await expect(openMicrophone()).rejects.toMatchObject({
      code: "unknown",
    });
    const worklet = environment.workletNodes[0];
    expect(worklet.disconnect).toHaveBeenCalledTimes(1);
    expect(environment.sources[0].node.disconnect).toHaveBeenCalledTimes(1);
    expect(environment.gains[0].disconnect).toHaveBeenCalledTimes(1);
    expect(track.stop).toHaveBeenCalledTimes(1);
    expect(environment.contexts[0].instance.close).toHaveBeenCalledTimes(1);
  });

  it("swallows disconnect and close errors and skips closing an already closed context", async () => {
    installMediaDevices(vi.fn(async () => new FakeStream()));
    const environment = installAudioGlobals({
      closeError: new Error("close failed"),
    });
    const session = await openMicrophone();
    const source = environment.sources[0].node;
    const gain = environment.gains[0];
    const worklet = environment.workletNodes[0];
    worklet.disconnect.mockImplementation(() => {
      throw new Error("already disconnected");
    });
    source.disconnect.mockImplementation(() => {
      throw new Error("already disconnected");
    });
    gain.disconnect.mockImplementation(() => {
      throw new Error("already disconnected");
    });

    expect(() => session.stop()).not.toThrow();
    await Promise.resolve();
    expect(environment.contexts[0].instance.close).toHaveBeenCalledTimes(1);

    vi.unstubAllGlobals();
    restoreUrlMethod("createObjectURL", originalCreateObjectURL);
    restoreUrlMethod("revokeObjectURL", originalRevokeObjectURL);

    installMediaDevices(vi.fn(async () => new FakeStream()));
    const closedEnvironment = installAudioGlobals({ state: "closed" });
    const closedSession = await openMicrophone();
    expect(
      closedEnvironment.contexts[0].instance.resume
    ).not.toHaveBeenCalled();
    closedSession.stop();
    expect(closedEnvironment.contexts[0].instance.close).not.toHaveBeenCalled();
  });

  it("resolves deviceId from track settings with fallback to the requested device", async () => {
    const noSettingsTrack = new FakeTrack({}, true);
    const firstStream = new FakeStream([noSettingsTrack]);
    const secondStream = new FakeStream([new FakeTrack()], []);
    const getUserMedia = vi
      .fn()
      .mockResolvedValueOnce(firstStream)
      .mockResolvedValueOnce(secondStream);
    installMediaDevices(getUserMedia);
    installAudioGlobals();

    const first = await openMicrophone("requested-device");
    expect(first.deviceId).toBe("requested-device");
    first.stop();

    const second = await openMicrophone();
    expect(second.deviceId).toBeUndefined();
    second.stop();
  });
});

describe("decodeAudioFile", () => {
  afterEach(() => {
    restoreUrlMethod("createObjectURL", originalCreateObjectURL);
    restoreUrlMethod("revokeObjectURL", originalRevokeObjectURL);
    vi.unstubAllGlobals();
    vi.restoreAllMocks();
  });

  it("requires AudioContext and OfflineAudioContext", async () => {
    const file = { arrayBuffer: vi.fn() } as unknown as Blob;
    vi.stubGlobal("AudioContext", undefined);
    await expect(decodeAudioFile(file)).rejects.toMatchObject({
      code: "unsupported",
    });

    installAudioGlobals();
    vi.stubGlobal("OfflineAudioContext", undefined);
    await expect(decodeAudioFile(file)).rejects.toMatchObject({
      code: "unsupported",
      message: "Браузер не поддерживает декодирование аудио и видео.",
    });
  });

  it("reports unreadable, undecodable and empty files", async () => {
    installAudioGlobals();

    const unreadable = {
      arrayBuffer: vi.fn(async () => {
        throw new Error("io");
      }),
    } as unknown as Blob;
    await expect(decodeAudioFile(unreadable)).rejects.toMatchObject({
      code: "decode",
      message: "Не удалось прочитать выбранный файл.",
    });

    const raw = new ArrayBuffer(4);
    const file = { arrayBuffer: vi.fn(async () => raw) } as unknown as Blob;

    const rejectedEnvironment = installAudioGlobals({
      decode: async () => {
        throw new Error("bad audio");
      },
    });
    await expect(decodeAudioFile(file)).rejects.toMatchObject({
      code: "decode",
      message:
        "Не удалось декодировать аудио или видео из файла. Проверьте формат файла.",
    });
    expect(
      rejectedEnvironment.contexts[0].instance.decodeAudioData
    ).toHaveBeenCalledWith(raw);
    expect(
      rejectedEnvironment.contexts[0].instance.close
    ).toHaveBeenCalledTimes(1);

    const emptyEnvironment = installAudioGlobals({
      decode: async () => {},
    });
    await expect(decodeAudioFile(file)).rejects.toMatchObject({
      code: "decode",
      message: "В файле не найдено аудиодорожки.",
    });
    expect(emptyEnvironment.contexts[0].instance.close).toHaveBeenCalledTimes(
      1
    );
  });

  it("reports OfflineAudioContext and rendering failures", async () => {
    const file = {
      arrayBuffer: vi.fn(async () => new ArrayBuffer(0)),
    } as unknown as Blob;

    installAudioGlobals({
      offlineConstructorError: new Error("offline unavailable"),
    });
    await expect(decodeAudioFile(file)).rejects.toMatchObject({
      code: "decode",
      message: "Не удалось преобразовать аудио из файла к частоте 16 кГц.",
    });

    installAudioGlobals({
      createBufferSourceError: new Error("source unavailable"),
    });
    await expect(decodeAudioFile(file)).rejects.toMatchObject({
      code: "decode",
      message: "Не удалось преобразовать аудио из файла к частоте 16 кГц.",
    });

    installAudioGlobals({
      startRenderingError: new Error("render failed"),
    });
    await expect(decodeAudioFile(file)).rejects.toMatchObject({
      code: "decode",
      message: "Не удалось преобразовать аудио из файла к частоте 16 кГц.",
    });
  });

  it("decodes and resamples to a copied 16 kHz channel", async () => {
    const raw = new ArrayBuffer(8);
    const file = { arrayBuffer: vi.fn(async () => raw) } as unknown as Blob;
    const decoded = { duration: 0.001 };
    const renderedChannel = Float32Array.from([0.1, -0.2, 0.3]);
    const environment = installAudioGlobals({
      decode: async buffer => {
        expect(buffer).toBe(raw);
        return decoded;
      },
      renderedChannel,
    });

    const pcm = await decodeAudioFile(file);

    expect(
      environment.contexts[0].instance.decodeAudioData
    ).toHaveBeenCalledWith(raw);
    expect(environment.contexts[0].instance.close).toHaveBeenCalledTimes(1);
    expect(environment.offline).toHaveLength(1);
    const offline = environment.offline[0];
    expect(offline.channels).toBe(1);
    expect(offline.length).toBe(16);
    expect(offline.sampleRate).toBe(ASR_SAMPLE_RATE);
    expect(offline.source.buffer).toBe(decoded);
    expect(offline.source.connect).toHaveBeenCalledWith(offline.destination);
    expect(offline.source.start).toHaveBeenCalledTimes(1);
    expect(offline.startRendering).toHaveBeenCalledTimes(1);
    expect(pcm).toEqual(renderedChannel);
    expect(pcm).not.toBe(renderedChannel);
  });

  it("uses at least one rendered frame and ignores close errors and closed contexts", async () => {
    const file = {
      arrayBuffer: vi.fn(async () => new ArrayBuffer(0)),
    } as unknown as Blob;
    const environment = installAudioGlobals({
      decode: async () => ({ duration: 0 }),
      closeError: new Error("close failed"),
      state: "closed",
    });

    const pcm = await decodeAudioFile(file);
    expect(environment.offline[0].length).toBe(1);
    expect(environment.contexts[0].instance.close).not.toHaveBeenCalled();
    expect(pcm).toEqual(new Float32Array([0.25, -0.25]));
  });
});
