import { Textfit } from "react-textfit";

import { MediaDto } from "@/shared/api";
import EmoteText from "@/components/EmoteText";

import styles from "./BigTextStyles.module.scss";

interface Properties {
  content: MediaDto | string;
}

export function BigTextBlockForAudio({ content: mediaInfo }: Properties) {
  const text =
    typeof mediaInfo === "string"
      ? mediaInfo
      : mediaInfo.mediaInfo.textInfo.text;

  if (!text) {
    return null;
  }

  const splits = text.split("=");
  if (splits.length > 2) {
    console.error("Дохуя разделителей в тексте алерта");
    return null;
  }

  const first = splits[0]?.trim() ?? "";
  const second = splits[1]?.trim();
  const is2Exists = second !== undefined && second.length > 0;

  return (
    <div className={styles.grid}>
      <div className={styles.grid_cell}>
        <Textfit
          forceSingleModeWidth
          style={{
            width: "100%",
            height: "100%",
            marginLeft: "auto",
            marginRight: "auto",
            textAlign: "center",
            display: "flex",
            justifyContent: "center",
            alignContent: "center",
            flexWrap: "nowrap",
            alignItems: "stretch",
          }}
          max={2000}
        >
          <EmoteText text={first} />
        </Textfit>
      </div>
      <div className={styles.grid_cell}></div>
      <div className={styles.grid_cell}></div>
      <div className={styles.grid_cell}></div>
      <div
        className={
          styles.grid_cell + ` down-cell ${is2Exists ? " bg-black" : ""}`
        }
      >
        <Textfit
          forceSingleModeWidth
          style={{
            width: "100%",
            height: "100%",
            marginLeft: "auto",
            marginRight: "auto",
            textAlign: "center",
            display: "flex",
            justifyContent: "center",
            alignContent: "center",
            flexWrap: "nowrap",
            alignItems: "stretch",
          }}
          max={2000}
        >
          {is2Exists ? <EmoteText text={second} /> : ""}
        </Textfit>
      </div>
    </div>
  );
}
