/**
 * contracts.js
 *
 * Офлайн-харнесс контрактов MARS для MARS.ClientUi:
 *   generate — экспортирует OpenAPI всех сервисов через --generate-api,
 *              сливает swagger_api.json/swagger_hubs.json, обновляет снимки
 *              Alerts и перегенерирует src/shared/api;
 *   check    — делает то же во временный каталог и сверяет с репозиторием
 *              (с нормализацией CRLF/LF).
 *
 * Использование:
 *   node scripts/contracts.js generate [--output <каталог api>]
 *   node scripts/contracts.js check
 */

import { spawnSync } from "node:child_process";
import fs from "node:fs";
import os from "node:os";
import { dirname, relative, resolve } from "node:path";
import process from "node:process";
import { fileURLToPath } from "node:url";

const SCRIPT_DIR = dirname(fileURLToPath(import.meta.url));
const CLIENT_UI_DIR = resolve(SCRIPT_DIR, "..");
const REPO_ROOT = resolve(CLIENT_UI_DIR, "../..");
const DEFAULT_API_DIR = resolve(CLIENT_UI_DIR, "api");
const DEFAULT_SHARED_API_DIR = resolve(CLIENT_UI_DIR, "src/shared/api");
const BUILD_API_SCRIPT = resolve(SCRIPT_DIR, "build-api.js");

// Совпадает с servers[0].url в закоммиченных merged-схемах: офлайн-экспорт
// не ходит через Gateway, а значение не должно давать ложный дрейф.
const GATEWAY_URL = "http://localhost:9155";

// Порядок важен: при совпадении путей и схем побеждает первый сервис.
// Состав совпадает с SERVICES в fetch-swagger-specs.js.
export const SERVICES = [
  {
    name: "TwitchCore",
    project: "src/MARS.Twitch/MARS.Twitch.Host/MARS.Twitch.Host.csproj",
  },
  {
    name: "WaifuGacha",
    project: "src/MARS.WaifuGacha/MARS.WaifuGacha.Host/MARS.WaifuGacha.Host.csproj",
  },
  {
    name: "Shikimori",
    project: "src/MARS.Shikimori/MARS.Shikimori.Host/MARS.Shikimori.Host.csproj",
  },
  {
    name: "Settings",
    project: "src/MARS.Settings/MARS.Settings.Host/MARS.Settings.Host.csproj",
  },
  {
    name: "Telegram",
    project: "src/MARS.Telegram/MARS.Telegram.Host/MARS.Telegram.Host.csproj",
  },
  {
    name: "Discord",
    project: "src/MARS.Discord/MARS.Discord.Host/MARS.Discord.Host.csproj",
  },
  {
    name: "Commands",
    project: "src/MARS.Commands/MARS.Commands.Host/MARS.Commands.Host.csproj",
  },
  {
    name: "SoundRequest",
    project:
      "src/MARS.SoundRequest/MARS.SoundRequest.Host/MARS.SoundRequest.Host.csproj",
  },
  { name: "TTS", project: "src/MARS.TTS/MARS.TTS.Host/MARS.TTS.Host.csproj" },
  { name: "OBS", project: "src/MARS.OBS/MARS.OBS.Host/MARS.OBS.Host.csproj" },
  {
    name: "Alerts",
    project: "src/MARS.Alerts/MARS.Alerts.Api/MARS.Alerts.Api.csproj",
  },
  {
    name: "Scoreboard",
    project: "src/MARS.Scoreboard/MARS.Scoreboard.Host/MARS.Scoreboard.Host.csproj",
  },
  {
    name: "MediaStorage",
    project:
      "src/MARS.MediaStorage/MARS.MediaStorage.Host/MARS.MediaStorage.Host.csproj",
  },
  {
    name: "Admin",
    project: "src/MARS.Admin/MARS.Admin.Api/MARS.Admin.Api.csproj",
  },
];

export const API_SNAPSHOT_FILES = [
  "swagger_api.json",
  "swagger_hubs.json",
  "swagger_alerts_v1.json",
  "swagger_alerts_hubs.json",
];

export const GENERATED_DIRECTORIES = [
  "types",
  "http-clients",
  "signalr-clients",
];
export const GENERATED_ROOT_FILES = ["api-config.ts", "index.ts"];

// Поддерживаются вручную внутри генерируемых каталогов, см. build-api.js.
export const PRESERVED_FILES = new Set([
  "types/README.md",
  "http-clients/README.md",
  "http-clients/httpClients.test.ts",
]);

function log(message) {
  console.log(message);
}

function runOrFail(
  command,
  args,
  description,
  { cwd = REPO_ROOT, env = process.env } = {}
) {
  const result = spawnSync(command, args, {
    cwd,
    env,
    encoding: "utf8",
    maxBuffer: 128 * 1024 * 1024,
  });

  if (result.error) {
    throw new Error(`${description}: ${result.error.message}`);
  }

  if (result.status !== 0) {
    if (result.stdout) {
      process.stderr.write(result.stdout);
    }
    if (result.stderr) {
      process.stderr.write(result.stderr);
    }
    throw new Error(
      `${description} завершилась с кодом ${result.status ?? "unknown"}`
    );
  }

  return result;
}

function payloadTypeName(schema) {
  if (!schema) {
    return "Any";
  }

  if (schema.$ref) {
    return schema.$ref.split("/").pop().replace(/\W/g, "");
  }

  if (schema.type === "array" && schema.items) {
    return `${payloadTypeName(schema.items)}List`;
  }

  const firstRef = schema.allOf?.find(item => item.$ref)?.$ref;
  if (firstRef) {
    return firstRef.split("/").pop().replace(/\W/g, "");
  }

  const primitiveNames = {
    string: "String",
    integer: "Int32",
    number: "Number",
    boolean: "Boolean",
    object: "Object",
  };

  return primitiveNames[schema.type] || "Any";
}

function rewriteRefs(value, rewrites) {
  if (Array.isArray(value)) {
    value.forEach(item => rewriteRefs(item, rewrites));
    return;
  }

  if (!value || typeof value !== "object") {
    return;
  }

  if (typeof value.$ref === "string" && rewrites.has(value.$ref)) {
    value.$ref = rewrites.get(value.$ref);
  }

  for (const nested of Object.values(value)) {
    rewriteRefs(nested, rewrites);
  }
}

// Swashbuckle выдаёт первому дженерику OperationResult<T> в каждом сервисе
// короткое имя OperationResult`1 (и DiscordOperationResult`1 и т.п.). При
// слиянии сервисов такие имена сталкиваются с разной полезной нагрузкой, и
// правило «первый победил» подменило бы тип ответа чужим сервисом. Даём им
// уникальные имена по сервису и типу нагрузки и обновляем ссылки.
export function normalizeServiceSchemaNames(spec, serviceName) {
  const schemas = spec.components?.schemas;
  if (!schemas) {
    return spec;
  }

  const existingNames = new Set(Object.keys(schemas));
  const renames = new Map();

  for (const [key, schema] of Object.entries(schemas)) {
    if (key === "OperationResult" || !key.includes("OperationResult")) {
      continue;
    }

    const properties = schema?.properties;
    if (
      !properties?.success ||
      (!Object.hasOwn(properties, "result") &&
        !Object.hasOwn(properties, "data"))
    ) {
      continue;
    }

    const payload = payloadTypeName(properties.result ?? properties.data);
    const baseName = `${serviceName}_${payload}OperationResult`;
    let newName = baseName;
    let suffix = 2;
    while (existingNames.has(newName)) {
      newName = `${baseName}_${suffix}`;
      suffix++;
    }

    existingNames.add(newName);
    renames.set(key, newName);
  }

  if (renames.size === 0) {
    return spec;
  }

  const rewrites = new Map(
    [...renames].map(([oldName, newName]) => [
      `#/components/schemas/${oldName}`,
      `#/components/schemas/${newName}`,
    ])
  );
  rewriteRefs(spec, rewrites);

  const renamedSchemas = {};
  for (const [key, schema] of Object.entries(schemas)) {
    renamedSchemas[renames.get(key) ?? key] = schema;
  }
  spec.components.schemas = renamedSchemas;

  return spec;
}

export function mergeSpecs(specs) {
  const mergedPaths = {};
  const mergedSchemas = {};

  for (const spec of Object.values(specs)) {
    for (const [path, methods] of Object.entries(spec.paths || {})) {
      if (mergedPaths[path]) {
        continue;
      }
      mergedPaths[path] = methods;
    }

    for (const [name, schema] of Object.entries(spec.components?.schemas || {})) {
      if (!mergedSchemas[name]) {
        mergedSchemas[name] = schema;
      }
    }
  }

  return {
    openapi: "3.0.1",
    info: {
      title: "MARS API — All Services",
      version: "1.0.0",
      description: "Merged API specification from all MARS microservices",
    },
    servers: [{ url: GATEWAY_URL }],
    paths: mergedPaths,
    components: { schemas: mergedSchemas },
  };
}

function exportServices(exportRoot) {
  log("🔨 Сборка проектов сервисов...");

  for (const service of SERVICES) {
    const projectPath = resolve(REPO_ROOT, service.project);
    if (!fs.existsSync(projectPath)) {
      throw new Error(`Не найден проект сервиса ${service.name}: ${projectPath}`);
    }

    runOrFail(
      "dotnet",
      ["build", projectPath, "-c", "Release", "--nologo", "-v:q"],
      `Сборка ${service.name}`
    );
    log(`   ✓ ${service.name}`);
  }

  log("📥 Экспорт OpenAPI через --generate-api...");
  const restSpecs = {};
  const hubsSpecs = {};

  for (const service of SERVICES) {
    const projectPath = resolve(REPO_ROOT, service.project);
    const serviceDir = resolve(exportRoot, service.name);
    fs.mkdirSync(serviceDir, { recursive: true });

    runOrFail(
      "dotnet",
      [
        "run",
        "--project",
        projectPath,
        "-c",
        "Release",
        "--no-build",
        "--no-launch-profile",
        "--",
        "--generate-api",
        serviceDir,
      ],
      `Экспорт OpenAPI ${service.name}`
    );

    const restPath = resolve(serviceDir, "swagger_v1.json");
    if (!fs.existsSync(restPath)) {
      throw new Error(`${service.name}: не создан swagger_v1.json`);
    }

    const restSpec = JSON.parse(fs.readFileSync(restPath, "utf8"));
    restSpecs[service.name] = restSpec;

    const hubsPath = resolve(serviceDir, "swagger_hubs.json");
    if (fs.existsSync(hubsPath)) {
      hubsSpecs[service.name] = JSON.parse(fs.readFileSync(hubsPath, "utf8"));
    }

    log(
      `   ✓ ${service.name}: ${Object.keys(restSpec.paths || {}).length} paths` +
        (fs.existsSync(hubsPath) ? " + hubs" : "")
    );
  }

  return { restSpecs, hubsSpecs };
}

function writeMergedSpecs(exportRoot, targetApiDir) {
  fs.mkdirSync(targetApiDir, { recursive: true });

  const { restSpecs, hubsSpecs } = exportServices(exportRoot);

  for (const [serviceName, spec] of Object.entries(restSpecs)) {
    normalizeServiceSchemaNames(spec, serviceName);
  }
  for (const [serviceName, spec] of Object.entries(hubsSpecs)) {
    normalizeServiceSchemaNames(spec, serviceName);
  }

  const mergedRest = mergeSpecs(restSpecs);
  const mergedHubs = mergeSpecs(hubsSpecs);

  fs.writeFileSync(
    resolve(targetApiDir, "swagger_api.json"),
    JSON.stringify(mergedRest, null, 2)
  );
  fs.writeFileSync(
    resolve(targetApiDir, "swagger_hubs.json"),
    JSON.stringify(mergedHubs, null, 2)
  );

  // Свежие снимки Alerts: сырой экспорт сервиса, как их ждёт check-contracts.
  fs.writeFileSync(
    resolve(targetApiDir, "swagger_alerts_v1.json"),
    readAlertsSnapshot(exportRoot, "swagger_v1.json")
  );
  fs.writeFileSync(
    resolve(targetApiDir, "swagger_alerts_hubs.json"),
    readAlertsSnapshot(exportRoot, "swagger_hubs.json")
  );

  log(
    `📊 swagger_api.json: ${Object.keys(mergedRest.paths).length} путей, ` +
      `${Object.keys(mergedRest.components.schemas).length} схем`
  );
  log(
    `📊 swagger_hubs.json: ${Object.keys(mergedHubs.paths).length} путей, ` +
      `${Object.keys(mergedHubs.components.schemas).length} схем`
  );
}

function generateSharedApi(apiDir, outputDir) {
  log("⚙️  Генерация src/shared/api...");
  runOrFail(
    "node",
    [BUILD_API_SCRIPT, "--api", apiDir, "--output", outputDir],
    "Генерация src/shared/api",
    { cwd: CLIENT_UI_DIR }
  );
}

function withTempDirectory(callback) {
  const tempRoot = fs.mkdtempSync(resolve(os.tmpdir(), "mars-contracts-"));
  try {
    return callback(tempRoot);
  } finally {
    fs.rmSync(tempRoot, { recursive: true, force: true });
  }
}

export function readAlertsSnapshot(exportRoot, fileName) {
  const filePath = resolve(exportRoot, "Alerts", fileName);
  if (!fs.existsSync(filePath)) {
    throw new Error(
      `Alerts: не создан ${fileName} (${filePath}); проверьте экспорт сервиса Alerts`
    );
  }
  return fs.readFileSync(filePath);
}

export function normalizeText(text) {
  return text.replace(/\r\n/g, "\n");
}

export function normalizePath(value) {
  return value.replace(/\\/g, "/");
}

function relativeToRepo(filePath, displayRoot = REPO_ROOT) {
  return normalizePath(relative(displayRoot, filePath));
}

export function collectGeneratedFiles(root) {
  const files = new Map();

  if (!fs.existsSync(root)) {
    return files;
  }

  for (const name of GENERATED_ROOT_FILES) {
    const fullPath = resolve(root, name);
    if (fs.existsSync(fullPath)) {
      files.set(name, fullPath);
    }
  }

  const visit = (baseDir, relativeDir) => {
    if (!fs.existsSync(baseDir)) {
      return;
    }

    for (const entry of fs.readdirSync(baseDir, { withFileTypes: true })) {
      const fullPath = resolve(baseDir, entry.name);
      const rel = normalizePath(`${relativeDir}/${entry.name}`);

      if (entry.isDirectory()) {
        visit(fullPath, rel);
      } else if (!PRESERVED_FILES.has(rel)) {
        files.set(rel, fullPath);
      }
    }
  };

  for (const directory of GENERATED_DIRECTORIES) {
    visit(resolve(root, directory), directory);
  }

  return files;
}

export function compareTextFiles(committedPath, freshPath) {
  const committed = normalizeText(fs.readFileSync(committedPath, "utf8"));
  const fresh = normalizeText(fs.readFileSync(freshPath, "utf8"));
  return committed === fresh;
}

export function collectSnapshotDrift(
  committedDir,
  freshDir,
  { snapshotFiles = API_SNAPSHOT_FILES, displayRoot = REPO_ROOT } = {}
) {
  const mismatches = [];

  for (const file of snapshotFiles) {
    const committedPath = resolve(committedDir, file);
    const freshPath = resolve(freshDir, file);

    if (!fs.existsSync(committedPath)) {
      mismatches.push(
        `${relativeToRepo(committedPath, displayRoot)} (отсутствует в репозитории)`
      );
      continue;
    }

    if (!fs.existsSync(freshPath) || !compareTextFiles(committedPath, freshPath)) {
      mismatches.push(relativeToRepo(committedPath, displayRoot));
    }
  }

  return mismatches;
}

export function collectGeneratedFileDrift(
  committedDir,
  freshDir,
  { displayPrefix = "src/MARS.ClientUi/src/shared/api/" } = {}
) {
  const committedFiles = collectGeneratedFiles(committedDir);
  const freshFiles = collectGeneratedFiles(freshDir);
  const allRelativePaths = [
    ...new Set([...committedFiles.keys(), ...freshFiles.keys()]),
  ].sort();
  const mismatches = [];

  for (const relativePath of allRelativePaths) {
    const committedPath = committedFiles.get(relativePath);
    const freshPath = freshFiles.get(relativePath);
    const displayPath = `${displayPrefix}${relativePath}`;

    if (!committedPath) {
      mismatches.push(`${displayPath} (отсутствует в репозитории)`);
    } else if (!freshPath) {
      mismatches.push(`${displayPath} (лишний сгенерированный файл)`);
    } else if (!compareTextFiles(committedPath, freshPath)) {
      mismatches.push(displayPath);
    }
  }

  return mismatches;
}

function checkContracts() {
  return withTempDirectory(tempRoot => {
    const tempApiDir = resolve(tempRoot, "api");
    const tempSharedApiDir = resolve(tempRoot, "shared-api");
    const exportRoot = resolve(tempRoot, "services");

    writeMergedSpecs(exportRoot, tempApiDir);
    generateSharedApi(tempApiDir, tempSharedApiDir);

    const mismatches = [
      ...collectSnapshotDrift(DEFAULT_API_DIR, tempApiDir),
      ...collectGeneratedFileDrift(DEFAULT_SHARED_API_DIR, tempSharedApiDir),
    ];

    if (mismatches.length > 0) {
      console.error("");
      console.error("❌ Контракты MARS устарели. Расхождения:");
      for (const item of mismatches) {
        console.error(`   - ${item}`);
      }
      console.error("");
      console.error(
        "Запусти generate-contracts: scripts/windows/generate-contracts.ps1 " +
          "(Windows) или scripts/unix/generate-contracts.sh (Unix), затем закоммить результат."
      );
      return 1;
    }

    log("✅ Контракты MARS актуальны (REST, хабы, Alerts, shared/api).");
    return 0;
  });
}

function generateContracts(outputArg) {
  const apiDir = outputArg
    ? resolve(process.cwd(), outputArg)
    : DEFAULT_API_DIR;

  return withTempDirectory(tempRoot => {
    const exportRoot = resolve(tempRoot, "services");
    writeMergedSpecs(exportRoot, apiDir);
    generateSharedApi(apiDir, DEFAULT_SHARED_API_DIR);
    log(`✅ Контракты MARS обновлены: ${apiDir} и ${DEFAULT_SHARED_API_DIR}`);
    return 0;
  });
}

function parseOutput(args) {
  const index = args.indexOf("--output");
  if (index < 0) {
    return undefined;
  }

  if (index + 1 >= args.length || !args[index + 1].trim()) {
    throw new Error("После --output нужен каталог");
  }

  return args[index + 1];
}

function main() {
  const [command, ...args] = process.argv.slice(2);

  if (command === "generate") {
    return generateContracts(parseOutput(args));
  }

  if (command === "check") {
    return checkContracts();
  }

  console.error(
    "Использование: contracts.js generate [--output <каталог>] | check"
  );
  return 2;
}

function isMainModule() {
  const entry = process.argv[1];
  if (!entry) {
    return false;
  }
  const entryPath = resolve(entry);
  const modulePath = fileURLToPath(import.meta.url);
  return process.platform === "win32"
    ? entryPath.toLowerCase() === modulePath.toLowerCase()
    : entryPath === modulePath;
}

if (isMainModule()) {
  try {
    process.exitCode = main();
  } catch (error) {
    console.error(`❌ ${error instanceof Error ? error.message : error}`);
    process.exitCode = 1;
  }
}
