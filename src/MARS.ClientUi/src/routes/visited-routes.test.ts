import { beforeEach, describe, expect, it, vi } from "vitest";

import { getVisitedRoutes, markRouteVisited } from "./visited-routes";

describe("visitedRoutes", () => {
  beforeEach(() => {
    localStorage.clear();
  });

  it("returns an empty set when nothing was visited", () => {
    expect(getVisitedRoutes().size).toBe(0);
  });

  it("remembers a visited path", () => {
    markRouteVisited("/commands");
    expect([...getVisitedRoutes()]).toEqual(["/commands"]);
  });

  it("ignores a corrupted storage value", () => {
    localStorage.setItem("mars.visitedRoutes", "{not-json");
    expect(getVisitedRoutes().size).toBe(0);
  });

  it("ignores non-string entries in storage", () => {
    localStorage.setItem(
      "mars.visitedRoutes",
      JSON.stringify(["/", 42, { path: "/x" }])
    );
    expect([...getVisitedRoutes()]).toEqual(["/"]);
  });

  it("keeps working when storage refuses to write", () => {
    const spy = vi
      .spyOn(Storage.prototype, "setItem")
      .mockImplementation(() => {
        throw new Error("QuotaExceededError");
      });
    try {
      expect(() => markRouteVisited("/commands")).not.toThrow();
    } finally {
      spy.mockRestore();
    }
  });
});
