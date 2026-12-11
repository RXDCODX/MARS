import{n as e}from"./rolldown-runtime-C0FnF6B9.js";import{t}from"./jsx-runtime-CA2T8_y1.js";import{n,t as r}from"./ColorPresetCard-DBX0mdKI.js";var i,a,o,s,c,l,u,d,f,p;function m(){return(m=e((()=>{n(),i=t(),{expect:a}=__STORYBOOK_MODULE_TEST__,o={title:`Stream Components/Scoreboard/AdminPanel/ColorPresetCard`,component:r,parameters:{layout:`centered`,docs:{description:{component:`Карточка для настройки цветовой схемы скорборда. Позволяет изменять все цвета элементов интерфейса.`}}},tags:[`autodocs`],argTypes:{onColorChange:{action:`color changed`}},decorators:[e=>(0,i.jsx)(`div`,{style:{width:`600px`,padding:`20px`,background:`#f8f9fa`},children:(0,i.jsx)(e,{})})]},s={args:{},play:async({canvasElement:e})=>{await new Promise(e=>setTimeout(e,100)),a(e).toBeInTheDocument();let t=e.querySelector(`[class*="color-preset-card"]`);a(t).toBeInTheDocument()}},c={args:{},parameters:{docs:{description:{story:`Синяя цветовая схема для скорборда.`}}},play:async({canvasElement:e})=>{await new Promise(e=>setTimeout(e,100)),a(e).toBeInTheDocument();let t=e.querySelectorAll(`input[type="color"]`);a(t.length).toBeGreaterThan(0)}},l={args:{},parameters:{docs:{description:{story:`Красная цветовая схема для скорборда.`}}},play:async({canvasElement:e})=>{await new Promise(e=>setTimeout(e,100)),a(e).toBeInTheDocument();let t=e.querySelectorAll(`button`);a(t.length).toBeGreaterThan(0)}},u={args:{},parameters:{docs:{description:{story:`Зеленая цветовая схема для скорборда.`}}},play:async({canvasElement:e})=>{await new Promise(e=>setTimeout(e,100)),a(e).toBeInTheDocument();let t=e.querySelectorAll(`input[type="range"]`);a(t.length).toBeGreaterThan(0)}},d={args:{},parameters:{docs:{description:{story:`Фиолетовая цветовая схема для скорборда.`}}},play:async({canvasElement:e})=>{await new Promise(e=>setTimeout(e,100)),a(e).toBeInTheDocument();let t=e.querySelectorAll(`label`);a(t.length).toBeGreaterThan(0)}},f={args:{},parameters:{docs:{description:{story:`Кастомная цветовая схема с индивидуальными настройками.`}}},play:async({canvasElement:e})=>{await new Promise(e=>setTimeout(e,100)),a(e).toBeInTheDocument();let t=e.querySelectorAll(`[class*="color-control"]`);a(t.length).toBeGreaterThan(0)}},s.parameters={...s.parameters,docs:{...s.parameters?.docs,source:{originalSource:`{
  args: {},
  play: async ({
    canvasElement
  }) => {
    await new Promise(resolve => setTimeout(resolve, 100));
    expect(canvasElement).toBeInTheDocument();

    // Проверяем наличие карточки цветов
    const card = canvasElement.querySelector('[class*="color-preset-card"]');
    expect(card).toBeInTheDocument();
  }
}`,...s.parameters?.docs?.source}}},c.parameters={...c.parameters,docs:{...c.parameters?.docs,source:{originalSource:`{
  args: {},
  parameters: {
    docs: {
      description: {
        story: "Синяя цветовая схема для скорборда."
      }
    }
  },
  play: async ({
    canvasElement
  }) => {
    await new Promise(resolve => setTimeout(resolve, 100));
    expect(canvasElement).toBeInTheDocument();

    // Проверяем наличие цветовых полей
    const colorInputs = canvasElement.querySelectorAll('input[type="color"]');
    expect(colorInputs.length).toBeGreaterThan(0);
  }
}`,...c.parameters?.docs?.source}}},l.parameters={...l.parameters,docs:{...l.parameters?.docs,source:{originalSource:`{
  args: {},
  parameters: {
    docs: {
      description: {
        story: "Красная цветовая схема для скорборда."
      }
    }
  },
  play: async ({
    canvasElement
  }) => {
    await new Promise(resolve => setTimeout(resolve, 100));
    expect(canvasElement).toBeInTheDocument();

    // Проверяем наличие пресетов
    const presetButtons = canvasElement.querySelectorAll("button");
    expect(presetButtons.length).toBeGreaterThan(0);
  }
}`,...l.parameters?.docs?.source}}},u.parameters={...u.parameters,docs:{...u.parameters?.docs,source:{originalSource:`{
  args: {},
  parameters: {
    docs: {
      description: {
        story: "Зеленая цветовая схема для скорборда."
      }
    }
  },
  play: async ({
    canvasElement
  }) => {
    await new Promise(resolve => setTimeout(resolve, 100));
    expect(canvasElement).toBeInTheDocument();

    // Проверяем наличие полей прозрачности
    const transparencyInputs = canvasElement.querySelectorAll('input[type="range"]');
    expect(transparencyInputs.length).toBeGreaterThan(0);
  }
}`,...u.parameters?.docs?.source}}},d.parameters={...d.parameters,docs:{...d.parameters?.docs,source:{originalSource:`{
  args: {},
  parameters: {
    docs: {
      description: {
        story: "Фиолетовая цветовая схема для скорборда."
      }
    }
  },
  play: async ({
    canvasElement
  }) => {
    await new Promise(resolve => setTimeout(resolve, 100));
    expect(canvasElement).toBeInTheDocument();

    // Проверяем наличие лейблов цветов
    const labels = canvasElement.querySelectorAll("label");
    expect(labels.length).toBeGreaterThan(0);
  }
}`,...d.parameters?.docs?.source}}},f.parameters={...f.parameters,docs:{...f.parameters?.docs,source:{originalSource:`{
  args: {},
  parameters: {
    docs: {
      description: {
        story: "Кастомная цветовая схема с индивидуальными настройками."
      }
    }
  },
  play: async ({
    canvasElement
  }) => {
    await new Promise(resolve => setTimeout(resolve, 100));
    expect(canvasElement).toBeInTheDocument();

    // Проверяем наличие всех элементов управления цветом
    const colorControls = canvasElement.querySelectorAll('[class*="color-control"]');
    expect(colorControls.length).toBeGreaterThan(0);
  }
}`,...f.parameters?.docs?.source}}},p=[`Default`,`BlueTheme`,`RedTheme`,`GreenTheme`,`PurpleTheme`,`CustomColors`]})))()}m();export{c as BlueTheme,f as CustomColors,s as Default,u as GreenTheme,d as PurpleTheme,l as RedTheme,p as __namedExportsOrder,o as default};