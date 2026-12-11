import{n as e}from"./rolldown-runtime-C0FnF6B9.js";import{t}from"./jsx-runtime-CA2T8_y1.js";import{n,t as r}from"./ActionButtons-BNInbdAU.js";var i,a,o,s,c,l,u,d,f,p,m;function h(){return(h=e((()=>{n(),i=t(),{expect:a}=__STORYBOOK_MODULE_TEST__,o={title:`Stream Components/Scoreboard/AdminPanel/ActionButtons`,component:r,parameters:{layout:`centered`,docs:{description:{component:`Кнопки действий для управления скорбордом: смена имен игроков, смена позиций и сброс настроек.`}}},tags:[`autodocs`],argTypes:{onSwapNames:{action:`swap names clicked`},onSwapPlayers:{action:`swap players clicked`},onReset:{action:`reset clicked`}},decorators:[e=>(0,i.jsx)(`div`,{style:{width:`300px`,padding:`20px`,background:`#f8f9fa`},children:(0,i.jsx)(e,{})})]},s={args:{},play:async({canvasElement:e})=>{await new Promise(e=>setTimeout(e,100)),a(e).toBeInTheDocument();let t=e.querySelectorAll(`button`);a(t.length).toBeGreaterThan(0)}},c={args:{},parameters:{docs:{description:{story:`Все кнопки действий доступны.`}}},play:async({canvasElement:e})=>{await new Promise(e=>setTimeout(e,100)),a(e).toBeInTheDocument();let t=e.querySelectorAll(`button`);a(t.length).toBe(3)}},l={args:{},parameters:{docs:{description:{story:`Кнопка для смены имен игроков.`}}},play:async({canvasElement:e})=>{await new Promise(e=>setTimeout(e,100)),a(e).toBeInTheDocument();let t=e.querySelector(`button[title*="names"]`);a(t).toBeInTheDocument()}},u={args:{},parameters:{docs:{description:{story:`Кнопка для смены позиций игроков.`}}},play:async({canvasElement:e})=>{await new Promise(e=>setTimeout(e,100)),a(e).toBeInTheDocument();let t=e.querySelector(`button[title*="players"]`);a(t).toBeInTheDocument()}},d={args:{},parameters:{docs:{description:{story:`Кнопка для сброса всех настроек.`}}},play:async({canvasElement:e})=>{await new Promise(e=>setTimeout(e,100)),a(e).toBeInTheDocument();let t=e.querySelector(`button[title*="reset"]`);a(t).toBeInTheDocument()}},f={args:{},parameters:{docs:{description:{story:`Различные стили кнопок действий.`}}},play:async({canvasElement:e})=>{await new Promise(e=>setTimeout(e,100)),a(e).toBeInTheDocument();let t=e.querySelectorAll(`i`);a(t.length).toBeGreaterThan(0)}},p={args:{},parameters:{docs:{description:{story:`Адаптивная компоновка кнопок действий.`}}},play:async({canvasElement:e})=>{await new Promise(e=>setTimeout(e,100)),a(e).toBeInTheDocument();let t=e.querySelector(`[class*="action-buttons"]`);a(t).toBeInTheDocument()}},s.parameters={...s.parameters,docs:{...s.parameters?.docs,source:{originalSource:`{
  args: {},
  play: async ({
    canvasElement
  }) => {
    await new Promise(resolve => setTimeout(resolve, 100));
    expect(canvasElement).toBeInTheDocument();

    // Проверяем наличие кнопок действий
    const buttons = canvasElement.querySelectorAll("button");
    expect(buttons.length).toBeGreaterThan(0);
  }
}`,...s.parameters?.docs?.source}}},c.parameters={...c.parameters,docs:{...c.parameters?.docs,source:{originalSource:`{
  args: {},
  parameters: {
    docs: {
      description: {
        story: "Все кнопки действий доступны."
      }
    }
  },
  play: async ({
    canvasElement
  }) => {
    await new Promise(resolve => setTimeout(resolve, 100));
    expect(canvasElement).toBeInTheDocument();

    // Проверяем наличие всех трех кнопок
    const buttons = canvasElement.querySelectorAll("button");
    expect(buttons.length).toBe(3);
  }
}`,...c.parameters?.docs?.source}}},l.parameters={...l.parameters,docs:{...l.parameters?.docs,source:{originalSource:`{
  args: {},
  parameters: {
    docs: {
      description: {
        story: "Кнопка для смены имен игроков."
      }
    }
  },
  play: async ({
    canvasElement
  }) => {
    await new Promise(resolve => setTimeout(resolve, 100));
    expect(canvasElement).toBeInTheDocument();

    // Проверяем наличие кнопки смены имен
    const swapNamesButton = canvasElement.querySelector('button[title*="names"]');
    expect(swapNamesButton).toBeInTheDocument();
  }
}`,...l.parameters?.docs?.source}}},u.parameters={...u.parameters,docs:{...u.parameters?.docs,source:{originalSource:`{
  args: {},
  parameters: {
    docs: {
      description: {
        story: "Кнопка для смены позиций игроков."
      }
    }
  },
  play: async ({
    canvasElement
  }) => {
    await new Promise(resolve => setTimeout(resolve, 100));
    expect(canvasElement).toBeInTheDocument();

    // Проверяем наличие кнопки смены игроков
    const swapPlayersButton = canvasElement.querySelector('button[title*="players"]');
    expect(swapPlayersButton).toBeInTheDocument();
  }
}`,...u.parameters?.docs?.source}}},d.parameters={...d.parameters,docs:{...d.parameters?.docs,source:{originalSource:`{
  args: {},
  parameters: {
    docs: {
      description: {
        story: "Кнопка для сброса всех настроек."
      }
    }
  },
  play: async ({
    canvasElement
  }) => {
    await new Promise(resolve => setTimeout(resolve, 100));
    expect(canvasElement).toBeInTheDocument();

    // Проверяем наличие кнопки сброса
    const resetButton = canvasElement.querySelector('button[title*="reset"]');
    expect(resetButton).toBeInTheDocument();
  }
}`,...d.parameters?.docs?.source}}},f.parameters={...f.parameters,docs:{...f.parameters?.docs,source:{originalSource:`{
  args: {},
  parameters: {
    docs: {
      description: {
        story: "Различные стили кнопок действий."
      }
    }
  },
  play: async ({
    canvasElement
  }) => {
    await new Promise(resolve => setTimeout(resolve, 100));
    expect(canvasElement).toBeInTheDocument();

    // Проверяем наличие иконок в кнопках
    const icons = canvasElement.querySelectorAll("i");
    expect(icons.length).toBeGreaterThan(0);
  }
}`,...f.parameters?.docs?.source}}},p.parameters={...p.parameters,docs:{...p.parameters?.docs,source:{originalSource:`{
  args: {},
  parameters: {
    docs: {
      description: {
        story: "Адаптивная компоновка кнопок действий."
      }
    }
  },
  play: async ({
    canvasElement
  }) => {
    await new Promise(resolve => setTimeout(resolve, 100));
    expect(canvasElement).toBeInTheDocument();

    // Проверяем наличие контейнера кнопок
    const container = canvasElement.querySelector('[class*="action-buttons"]');
    expect(container).toBeInTheDocument();
  }
}`,...p.parameters?.docs?.source}}},m=[`Default`,`AllButtons`,`SwapNamesButton`,`SwapPlayersButton`,`ResetButton`,`ButtonStyles`,`ResponsiveLayout`]})))()}h();export{c as AllButtons,f as ButtonStyles,s as Default,d as ResetButton,p as ResponsiveLayout,l as SwapNamesButton,u as SwapPlayersButton,m as __namedExportsOrder,o as default};