import { describe, expect, it } from "vitest";

import {
  ASR_CHUNK_SAMPLES,
  ASR_SAMPLE_RATE,
  StreamingPcmResampler,
} from "./audioCapture";
import { AsrError } from "./types";

function constant(length: number, value: number): Float32Array {
  return new Float32Array(length).fill(value);
}

function ramp(length: number): Float32Array {
  return Float32Array.from({ length }, (_, index) => index / length);
}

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

  it("rejects invalid sample rates and chunk sizes", () => {
    expect(() => new StreamingPcmResampler(0)).toThrow(AsrError);
    expect(() => new StreamingPcmResampler(48_000, 0)).toThrow(AsrError);
    expect(() => new StreamingPcmResampler(48_000, 16_000, 0)).toThrow(
      AsrError
    );
  });
});
