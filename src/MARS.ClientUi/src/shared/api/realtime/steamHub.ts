/**
 * События хаба `/hubs/steam`.
 *
 * На подключении сервис присылает `Snapshot`, дальше — только дельты:
 * `TargetStateChanged` по одной цели и `AccountStatusChanged` по аккаунту.
 * Имена совпадают с методами `ISteamHubClient` на сервере.
 */
export const STEAM_HUB_EVENTS = {
  snapshot: "Snapshot",
  targetStateChanged: "TargetStateChanged",
  accountStatusChanged: "AccountStatusChanged",
} as const;
