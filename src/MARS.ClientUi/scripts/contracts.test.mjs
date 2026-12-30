import assert from "node:assert/strict";
import fs from "node:fs";
import { tmpdir } from "node:os";
import { dirname, join, resolve } from "node:path";
import { test } from "node:test";

import {
  cleanGeneratedDirectory,
  collectOperationResultReplacements,
} from "./build-api.js";
import {
  API_SNAPSHOT_FILES,
  collectGeneratedFileDrift,
  collectGeneratedFiles,
  collectSnapshotDrift,
  compareTextFiles,
  mergeSpecs,
  normalizeServiceSchemaNames,
  normalizeText,
  readAlertsSnapshot,
} from "./contracts.js";

function withTempDir(callback) {
  const dir = fs.mkdtempSync(join(tmpdir(), "mars-contracts-test-"));
  try {
    return callback(dir);
  } finally {
    fs.rmSync(dir, { recursive: true, force: true });
  }
}

function writeFile(root, relativePath, content) {
  const filePath = resolve(root, relativePath);
  fs.mkdirSync(dirname(filePath), { recursive: true });
  fs.writeFileSync(filePath, content);
  return filePath;
}

test("mergeSpecs keeps first path and schema on collisions", () => {
  const merged = mergeSpecs({
    First: {
      paths: { "/a": { get: { summary: "a" } }, "/same": { get: { summary: "first" } } },
      components: {
        schemas: {
          Same: { title: "first" },
          OnlyFirst: { type: "string" },
        },
      },
    },
    Second: {
      paths: { "/same": { get: { summary: "second" } }, "/b": { post: {} } },
      components: {
        schemas: {
          Same: { title: "second" },
          OnlySecond: { type: "number" },
        },
      },
    },
  });

  assert.equal(merged.openapi, "3.0.1");
  assert.deepEqual(merged.servers, [{ url: "http://localhost:9155" }]);
  assert.deepEqual(Object.keys(merged.paths), ["/a", "/same", "/b"]);
  assert.deepEqual(merged.paths["/same"], { get: { summary: "first" } });
  assert.deepEqual(Object.keys(merged.components.schemas), [
    "Same",
    "OnlyFirst",
    "OnlySecond",
  ]);
  assert.equal(merged.components.schemas.Same.title, "first");
});

test("normalizeServiceSchemaNames renames OperationResult envelopes and rewrites refs", () => {
  const spec = {
    paths: {
      "/api/items": {
        get: {
          responses: {
            200: {
              content: {
                "application/json": {
                  schema: { $ref: "#/components/schemas/DiscordOperationResult" },
                },
              },
            },
          },
        },
      },
      "/api/users": {
        get: {
          responses: {
            200: {
              content: {
                "application/json": {
                  schema: {
                    type: "array",
                    items: { $ref: "#/components/schemas/NestedOperationResult" },
                  },
                },
              },
            },
          },
        },
      },
    },
    components: {
      schemas: {
        OperationResult: {
          properties: { success: { type: "boolean" }, result: {} },
        },
        DiscordOperationResult: {
          properties: {
            success: { type: "boolean" },
            result: { $ref: "#/components/schemas/AutoMessageDto" },
          },
        },
        NestedOperationResult: {
          properties: {
            success: { type: "boolean" },
            data: {
              type: "array",
              items: { $ref: "#/components/schemas/UserDto" },
            },
          },
        },
        NotEnvelopeOperationResult: {
          properties: { value: { type: "string" } },
        },
      },
    },
  };

  const normalized = normalizeServiceSchemaNames(spec, "Discord");

  assert.deepEqual(Object.keys(normalized.components.schemas), [
    "OperationResult",
    "Discord_AutoMessageDtoOperationResult",
    "Discord_UserDtoListOperationResult",
    "NotEnvelopeOperationResult",
  ]);
  assert.equal(
    normalized.paths["/api/items"].get.responses[200].content["application/json"]
      .schema.$ref,
    "#/components/schemas/Discord_AutoMessageDtoOperationResult"
  );
  assert.equal(
    normalized.paths["/api/users"].get.responses[200].content["application/json"]
      .schema.items.$ref,
    "#/components/schemas/Discord_UserDtoListOperationResult"
  );
});

test("normalized service envelopes with the same raw name do not collide on merge", () => {
  const createSpec = payload =>
    ({
      paths: {
        "/api/result": {
          get: {
            responses: {
              200: {
                content: {
                  "application/json": {
                    schema: { $ref: "#/components/schemas/PayloadOperationResult" },
                  },
                },
              },
            },
          },
        },
      },
      components: {
        schemas: {
          PayloadOperationResult: {
            properties: {
              success: { type: "boolean" },
              result: { $ref: `#/components/schemas/${payload}` },
            },
          },
        },
      },
    });

  const first = normalizeServiceSchemaNames(createSpec("AlphaDto"), "Alpha");
  const second = normalizeServiceSchemaNames(createSpec("BetaDto"), "Beta");
  const merged = mergeSpecs({ Alpha: first, Beta: second });

  assert.deepEqual(Object.keys(merged.components.schemas), [
    "Alpha_AlphaDtoOperationResult",
    "Beta_BetaDtoOperationResult",
  ]);
});

test("CRLF and LF are equal for comparison and drift", () => {
  assert.equal(normalizeText("a\r\nb\r\n"), "a\nb\n");

  withTempDir(root => {
    const committed = resolve(root, "committed");
    const fresh = resolve(root, "fresh");
    writeFile(committed, "swagger_api.json", "{\r\n  \"a\": 1\r\n}\r\n");
    writeFile(fresh, "swagger_api.json", "{\n  \"a\": 1\n}\n");

    assert.equal(
      compareTextFiles(
        resolve(committed, "swagger_api.json"),
        resolve(fresh, "swagger_api.json")
      ),
      true
    );
    assert.deepEqual(
      collectSnapshotDrift(committed, fresh, {
        snapshotFiles: ["swagger_api.json"],
        displayRoot: committed,
      }),
      []
    );
  });
});

test("collectSnapshotDrift reports modified and missing snapshot files", () => {
  withTempDir(root => {
    const committed = resolve(root, "committed");
    const fresh = resolve(root, "fresh");
    writeFile(committed, "swagger_api.json", "old");
    writeFile(committed, "swagger_hubs.json", "same");
    writeFile(fresh, "swagger_api.json", "new");
    writeFile(fresh, "swagger_hubs.json", "same");
    writeFile(fresh, "swagger_alerts_v1.json", "new-alerts");

    const mismatches = collectSnapshotDrift(committed, fresh, {
      snapshotFiles: [
        "swagger_api.json",
        "swagger_hubs.json",
        "swagger_alerts_v1.json",
      ],
      displayRoot: committed,
    });

    assert.deepEqual(mismatches, [
      "swagger_api.json",
      "swagger_alerts_v1.json (отсутствует в репозитории)",
    ]);
  });
});

test("drift detects a stale MikuMikuBeamEvent fixture with usersJson instead of users", () => {
  const oldEvent = {
    required: ["usersJson"],
    properties: {
      correlationId: { type: "string", format: "uuid", nullable: true },
      usersJson: { type: "string" },
    },
  };
  const currentEvent = {
    required: ["users"],
    properties: {
      correlationId: { type: "string", format: "uuid", nullable: true },
      users: {
        type: "array",
        items: { $ref: "#/components/schemas/TwitchUserDto" },
      },
    },
  };
  const spec = event => ({
    paths: {
      "/hubs/overlay/MikuMikuBeam": {
        post: {
          requestBody: {
            content: {
              "application/json": {
                schema: { $ref: "#/components/schemas/MikuMikuBeamEvent" },
              },
            },
          },
        },
      },
    },
    components: { schemas: { MikuMikuBeamEvent: event } },
  });

  withTempDir(root => {
    const committed = resolve(root, "committed");
    const fresh = resolve(root, "fresh");
    const options = {
      snapshotFiles: ["swagger_hubs.json"],
      displayRoot: committed,
    };
    writeFile(committed, "swagger_hubs.json", JSON.stringify(spec(oldEvent)));
    writeFile(fresh, "swagger_hubs.json", JSON.stringify(spec(currentEvent)));

    assert.deepEqual(
      collectSnapshotDrift(committed, fresh, options),
      ["swagger_hubs.json"]
    );

    writeFile(fresh, "swagger_hubs.json", JSON.stringify(spec(currentEvent), null, 2));
    writeFile(committed, "swagger_hubs.json", JSON.stringify(spec(currentEvent), null, 2));
    assert.deepEqual(collectSnapshotDrift(committed, fresh, options), []);

    // Проверяем именно форму события: старое поле не должно вернуться в фикстуру.
    const committedEvent = JSON.parse(
      fs.readFileSync(resolve(committed, "swagger_hubs.json"), "utf8")
    ).components.schemas.MikuMikuBeamEvent;
    assert.ok(committedEvent.properties.users);
    assert.equal(committedEvent.properties.usersJson, undefined);
  });
});

test("collectGeneratedFiles skips manual, realtime, tests, README and manual client test", () => {
  withTempDir(root => {
    writeFile(root, "index.ts", "export {};");
    writeFile(root, "api-config.ts", "export {};");
    writeFile(root, "types/README.md", "manual");
    writeFile(root, "types/data-contracts.ts", "generated");
    writeFile(root, "http-clients/README.md", "manual");
    writeFile(root, "http-clients/httpClients.test.ts", "manual");
    writeFile(root, "http-clients/client.ts", "generated");
    writeFile(root, "signalr-clients/Hub/SignalRContext.ts", "generated");
    writeFile(root, "manual/custom.ts", "manual");
    writeFile(root, "realtime/overlay.ts", "manual");
    writeFile(root, "tests/contracts.test.ts", "manual");

    const files = collectGeneratedFiles(root);

    assert.deepEqual([...files.keys()].sort(), [
      "api-config.ts",
      "http-clients/client.ts",
      "index.ts",
      "signalr-clients/Hub/SignalRContext.ts",
      "types/data-contracts.ts",
    ]);
  });
});

test("collectGeneratedFileDrift compares only generated files and reports all drift kinds", () => {
  withTempDir(root => {
    const committed = resolve(root, "committed");
    const fresh = resolve(root, "fresh");

    writeFile(committed, "types/data-contracts.ts", "a\r\n");
    writeFile(fresh, "types/data-contracts.ts", "a\n");
    writeFile(committed, "manual/handwritten.ts", "old manual content");
    writeFile(fresh, "manual/handwritten.ts", "new manual content");
    writeFile(committed, "realtime/only-committed.ts", "manual");
    writeFile(committed, "types/README.md", "manual");
    writeFile(fresh, "http-clients/httpClients.test.ts", "manual");
    writeFile(committed, "http-clients/old.ts", "old");
    writeFile(fresh, "http-clients/new.ts", "new");

    const mismatches = collectGeneratedFileDrift(committed, fresh, {
      displayPrefix: "",
    });

    assert.deepEqual(mismatches, [
      "http-clients/new.ts (отсутствует в репозитории)",
      "http-clients/old.ts (лишний сгенерированный файл)",
    ]);

    writeFile(fresh, "http-clients/old.ts", "old");
    fs.rmSync(resolve(fresh, "http-clients/new.ts"));
    writeFile(committed, "http-clients/old.ts", "changed");

    assert.deepEqual(
      collectGeneratedFileDrift(committed, fresh, { displayPrefix: "" }),
      ["http-clients/old.ts"]
    );
  });
});

test("readAlertsSnapshot explains a missing Alerts exports file", () => {
  withTempDir(root => {
    assert.throws(
      () => readAlertsSnapshot(root, "swagger_hubs.json"),
      /Alerts: не создан swagger_hubs\.json/
    );

    writeFile(root, "Alerts/swagger_hubs.json", "{\"ok\":true}");
    assert.equal(
      readAlertsSnapshot(root, "swagger_hubs.json").toString("utf8"),
      "{\"ok\":true}"
    );
  });
});

test("cleanGeneratedDirectory preserves manual README and httpClients.test.ts", () => {
  withTempDir(root => {
    writeFile(root, "types/README.md", "keep types readme");
    writeFile(root, "types/data-contracts.ts", "delete me");
    writeFile(root, "http-clients/README.md", "keep clients readme");
    writeFile(root, "http-clients/httpClients.test.ts", "keep test");
    writeFile(root, "http-clients/client.ts", "delete me");
    writeFile(root, "signalr-clients/Hub/SignalRContext.ts", "delete me");

    for (const directory of ["types", "http-clients", "signalr-clients"]) {
      cleanGeneratedDirectory(resolve(root, directory), root);
    }

    assert.equal(fs.existsSync(resolve(root, "types/README.md")), true);
    assert.equal(
      fs.existsSync(resolve(root, "http-clients/README.md")),
      true
    );
    assert.equal(
      fs.existsSync(resolve(root, "http-clients/httpClients.test.ts")),
      true
    );
    assert.equal(fs.existsSync(resolve(root, "types/data-contracts.ts")), false);
    assert.equal(fs.existsSync(resolve(root, "http-clients/client.ts")), false);
    assert.equal(fs.existsSync(resolve(root, "signalr-clients/Hub")), false);
  });
});

test("collectOperationResultReplacements maps generated envelopes to OperationResult<T>", () => {
  const content = `export interface OperationResult {
  success: boolean;
  result?: any;
  data?: any;
}

export interface AutoMessageDtoArrayOperationResult {
  success: boolean;
  result?: AutoMessageDto[];
  data?: AutoMessageDto[];
}

export interface FooOperationResult {
  success: boolean;
  result?: (AutoMessageDto)[];
}

export interface BarOperationResult {
  success: boolean;
  data?: string;
}

export interface NotEnvelopeOperationResult {
  value: string;
}
`;

  const replacements = collectOperationResultReplacements(content);

  assert.equal(
    replacements.get("AutoMessageDtoArrayOperationResult"),
    "OperationResult<AutoMessageDto[]>"
  );
  assert.equal(
    replacements.get("FooOperationResult"),
    "OperationResult<AutoMessageDto[]>"
  );
  assert.equal(replacements.get("BarOperationResult"), "OperationResult<string>");
  assert.equal(replacements.has("OperationResult"), false);
  assert.equal(replacements.has("NotEnvelopeOperationResult"), false);
});

test("API snapshot list still covers merged specs and Alerts snapshots", () => {
  assert.deepEqual(API_SNAPSHOT_FILES, [
    "swagger_api.json",
    "swagger_hubs.json",
    "swagger_alerts_v1.json",
    "swagger_alerts_hubs.json",
  ]);
});
