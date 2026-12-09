import { describe, expect, it } from "vitest";

import { grafanaLogsUrl, grafanaServicesUrl } from "./grafanaLinks";

describe("grafanaLinks", () => {
  it("builds a services dashboard link with the instance filter", () => {
    expect(grafanaServicesUrl("tts")).toBe(
      "/grafana/d/mars-services?from=now-6h&to=now&var-instance=tts"
    );
  });

  it("builds a logs dashboard link without filters", () => {
    expect(grafanaLogsUrl()).toBe(
      "/grafana/d/mars-logs?from=now-6h&to=now"
    );
  });
});
