import { createContext, useContext } from "react";

/** Признак главного OBS-плеера: только он играет звук и шлёт события в хаб. */
export const PrimaryPlayerContext = createContext(true);

export const useIsPrimaryPlayer = (): boolean =>
  useContext(PrimaryPlayerContext);
