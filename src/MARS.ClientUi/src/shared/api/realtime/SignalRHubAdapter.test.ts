import { describe, expect, it } from "vitest";

import {
  createOverlayHubAdapter,
  createScoreboardHubAdapter,
  createSignalRHubAdapter,
  createSoundRequestHubAdapter,
  createSteamHubAdapter,
} from "./SignalRHubAdapter";

describe("SignalRHubAdapter factories", () => {
  it("создаёт адаптеры", () => {
    expect(
      createSignalRHubAdapter("http://localhost/hub").status
    ).toBeDefined();
    expect(createOverlayHubAdapter().status).toBeDefined();
    expect(createScoreboardHubAdapter().status).toBeDefined();
    expect(createSoundRequestHubAdapter().status).toBeDefined();
    expect(createSteamHubAdapter().status).toBeDefined();
  });
});
