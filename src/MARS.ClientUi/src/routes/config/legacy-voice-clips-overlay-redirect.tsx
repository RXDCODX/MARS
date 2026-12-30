import { Navigate, useLocation } from "react-router-dom";

export const LegacyVoiceClipsOverlayRedirect: React.FC = () => {
  const location = useLocation();

  return (
    <Navigate
      to={{
        pathname: "/speech-recognition",
        search: location.search,
        hash: location.hash,
      }}
      replace
    />
  );
};
