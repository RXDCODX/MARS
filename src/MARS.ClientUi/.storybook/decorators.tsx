// eslint-disable-next-line no-restricted-imports
import React, { useEffect } from "react";

import { ThemeProvider } from "../src/contexts/ThemeContext";
import { ToastModalProvider } from "../src/shared/utils/ToastModal";

export const withStorybookAttribute = (Story) => {
  const Wrapper = (props) => {
    useEffect(() => {
      document.documentElement.setAttribute("data-storybook", "true");
      return () => {
        document.documentElement.removeAttribute("data-storybook");
      };
    }, []);
    return <Story {...props} />;
  };
  return <Wrapper />;
};

export const withThemeProvider = (Story) => {
  return (
    <ThemeProvider>
      <Story />
    </ThemeProvider>
  );
};

/**
 * Провайдер тостов нужен почти всем интерактивным экранам: кнопки плеера,
 * рулетки и админ-панели зовут `useToastModal`, а без провайдера он бросает
 * исключение. В приложении провайдер стоит на корне, в сторибуке его не было.
 */
export const withToastModalProvider = (Story) => {
  return (
    <ToastModalProvider>
      <Story />
    </ToastModalProvider>
  );
};
