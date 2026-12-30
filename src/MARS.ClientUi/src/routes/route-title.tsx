import { useEffect } from "react";
import { matchPath, useLocation } from "react-router-dom";

import { allRoutes } from "./config";

const DEFAULT_TITLE = "MARS";

const resolveRouteTitle = (pathname: string): string => {
  for (const route of allRoutes) {
    const match = matchPath({ path: route.path, end: true }, pathname);
    if (match && route.name) {
      const id = match.params.id;
      return id ? `${id} — ${route.name}` : route.name;
    }
  }
  return DEFAULT_TITLE;
};

export default function RouteTitle() {
  const { pathname } = useLocation();

  useEffect(() => {
    document.title = resolveRouteTitle(pathname);
  }, [pathname]);

  return <></>;
}
