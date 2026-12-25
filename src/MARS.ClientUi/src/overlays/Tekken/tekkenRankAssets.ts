import { findTekkenRankById } from "./tekkenRanks";

const rankFiles = import.meta.glob<string>("./assets/ranks/*.{png,svg}", {
  eager: true,
  import: "default",
  query: "?url",
});

const characterFiles = import.meta.glob<string>(
  "./assets/characters/*.{png,svg}",
  {
    eager: true,
    import: "default",
    query: "?url",
  }
);

const GENERIC_RANK_FILE = "generic.svg";
const GENERIC_CHARACTER_FILE = "generic.svg";

/** TekkenCatalog.chr_XXXX → официальная игровая иконка с TekkenWarehouse. */
export const CHARACTER_ICON_FILES: Readonly<Record<string, string>> = {
  chr_0000: "T_UI_HUD_Character_Icon_L_grf.png",
  chr_0001: "T_UI_HUD_Character_Icon_L_pig.png",
  chr_0002: "T_UI_HUD_Character_Icon_L_pgn.png",
  chr_0003: "T_UI_HUD_Character_Icon_L_cml.png",
  chr_0004: "T_UI_HUD_Character_Icon_L_snk.png",
  chr_0005: "T_UI_HUD_Character_Icon_L_rat.png",
  chr_0006: "T_UI_HUD_Character_Icon_L_ant.png",
  chr_0007: "T_UI_HUD_Character_Icon_L_cht.png",
  chr_0008: "T_UI_HUD_Character_Icon_L_grl.png",
  chr_0009: "T_UI_HUD_Character_Icon_L_bsn.png",
  chr_0010: "T_UI_HUD_Character_Icon_L_ccn.png",
  chr_0011: "T_UI_HUD_Character_Icon_L_der.png",
  chr_0012: "T_UI_HUD_Character_Icon_L_swl.png",
  chr_0013: "T_UI_HUD_Character_Icon_L_klw.png",
  chr_0014: "T_UI_HUD_Character_Icon_L_hms.png",
  chr_0015: "T_UI_HUD_Character_Icon_L_kmd.png",
  chr_0016: "T_UI_HUD_Character_Icon_L_ghp.png",
  chr_0017: "T_UI_HUD_Character_Icon_L_lzd.png",
  chr_0018: "T_UI_HUD_Character_Icon_L_mnt.png",
  chr_0019: "T_UI_HUD_Character_Icon_L_ctr.png",
  chr_0020: "T_UI_HUD_Character_Icon_L_hrs.png",
  chr_0021: "T_UI_HUD_Character_Icon_L_kal.png",
  chr_0022: "T_UI_HUD_Character_Icon_L_wlf.png",
  chr_0023: "T_UI_HUD_Character_Icon_L_rbt.png",
  chr_0024: "T_UI_HUD_Character_Icon_L_ttr.png",
  chr_0028: "T_UI_HUD_Character_Icon_L_crw.png",
  chr_0029: "T_UI_HUD_Character_Icon_L_jly.png",
  chr_0032: "T_UI_HUD_Character_Icon_L_aml.png",
  chr_0033: "T_UI_HUD_Character_Icon_L_zbr.png",
  chr_0034: "T_UI_HUD_Character_Icon_L_cat.png",
  chr_0035: "T_UI_HUD_Character_Icon_L_lon.png",
  chr_0036: "T_UI_HUD_Character_Icon_L_bbn.png",
  chr_0037: "T_UI_HUD_Character_Icon_L_got.png",
  chr_0038: "T_UI_CS_Character_Thumb_Selected_dog.png",
  chr_0039: "T_UI_CS_Character_Thumb_Normal_cbr.png",
  chr_0040: "T_UI_HUD_Character_Icon_L_bee.png",
  chr_0041: "T_UI_HUD_Character_Icon_L_okm.png",
  chr_0042: "T_UI_CMN_Character_Icon_M_kgr.png",
  chr_0043: "T_UI_CMN_Character_Icon_M_tgr.png",
  chr_0044: "T_UI_CMN_Character_Icon_M_knk.png",
  chr_0045: "T_UI_CMN_Character_Icon_M_wkz.png",
  chr_0046: "T_UI_CMN_Character_Icon_M_ker.png",
  chr_0047: "T_UI_CS_Character_Thumb_Selected_usi.png",
  chr_0048: "T_UI_CS_Character_Thumb_Selected_inu.png",
};

/** Портреты 4:5 с главной TekkenWarehouse вместо широких HUD-иконок 2:1. */
const PORTRAIT_CHARACTER_IDS = new Set([
  "chr_0038",
  "chr_0039",
  "chr_0047",
  "chr_0048",
]);

export function isPortraitCharacterIcon(
  charaId: string | null | undefined
): boolean {
  return Boolean(charaId && PORTRAIT_CHARACTER_IDS.has(charaId.trim()));
}

function assetUrl(files: Record<string, string>, folder: string, file: string) {
  return files[`./assets/${folder}/${file}`];
}

export function rankIconUrl(rankId: number | null | undefined): string {
  const file = findTekkenRankById(rankId)?.iconFile ?? GENERIC_RANK_FILE;

  return (
    assetUrl(rankFiles, "ranks", file) ??
    assetUrl(rankFiles, "ranks", GENERIC_RANK_FILE) ??
    ""
  );
}

export function characterIconUrl(charaId: string | null | undefined): string {
  const file =
    (charaId && CHARACTER_ICON_FILES[charaId.trim()]) ?? GENERIC_CHARACTER_FILE;

  return (
    assetUrl(characterFiles, "characters", file) ??
    assetUrl(characterFiles, "characters", GENERIC_CHARACTER_FILE) ??
    ""
  );
}
