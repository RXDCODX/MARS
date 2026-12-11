import{n as e}from"./rolldown-runtime-C0FnF6B9.js";import{t}from"./jsx-runtime-CA2T8_y1.js";import{n,t as r}from"./VisibilityCard-BGcIk5Y9.js";var i,a,o,s,c,l,u,d,f,p,m;function h(){return(h=e((()=>{n(),i=t(),{expect:a}=__STORYBOOK_MODULE_TEST__,o={title:`Stream Components/Scoreboard/AdminPanel/VisibilityCard`,component:r,parameters:{layout:`centered`,docs:{description:{component:`Карточка для управления видимостью скорборда и настройки времени анимации.`}}},tags:[`autodocs`],argTypes:{onVisibilityChange:{action:`visibility changed`},onAnimationDurationChange:{action:`animation duration changed`}},decorators:[e=>(0,i.jsx)(`div`,{style:{width:`400px`,padding:`20px`,background:`#f8f9fa`},children:(0,i.jsx)(e,{})})]},s={args:{isVisible:!0,animationDuration:800},play:async({canvasElement:e})=>{await new Promise(e=>setTimeout(e,100)),a(e).toBeInTheDocument();let t=e.querySelector(`[class*="visibility-card"]`);a(t).toBeInTheDocument()}},c={args:{isVisible:!0,animationDuration:800},parameters:{docs:{description:{story:`Скорборд видим на экране.`}}},play:async({canvasElement:e})=>{await new Promise(e=>setTimeout(e,100)),a(e).toBeInTheDocument();let t=e.querySelector(`input[type="checkbox"]`);a(t).toBeInTheDocument()}},l={args:{isVisible:!1,animationDuration:800},parameters:{docs:{description:{story:`Скорборд скрыт с экрана.`}}},play:async({canvasElement:e})=>{await new Promise(e=>setTimeout(e,100)),a(e).toBeInTheDocument();let t=e.querySelector(`input[type="checkbox"]`);a(t).toBeInTheDocument()}},u={args:{isVisible:!0,animationDuration:300},parameters:{docs:{description:{story:`Быстрая анимация появления/исчезновения.`}}},play:async({canvasElement:e})=>{await new Promise(e=>setTimeout(e,100)),a(e).toBeInTheDocument();let t=e.querySelector(`input[type="range"]`);a(t).toBeInTheDocument()}},d={args:{isVisible:!0,animationDuration:1500},parameters:{docs:{description:{story:`Медленная анимация появления/исчезновения.`}}},play:async({canvasElement:e})=>{await new Promise(e=>setTimeout(e,100)),a(e).toBeInTheDocument();let t=e.querySelectorAll(`label`);a(t.length).toBeGreaterThan(0)}},f={args:{isVisible:!0,animationDuration:0},parameters:{docs:{description:{story:`Без анимации (мгновенное появление/исчезновение).`}}},play:async({canvasElement:e})=>{await new Promise(e=>setTimeout(e,100)),a(e).toBeInTheDocument();let t=e.querySelector(`[class*="card"]`);a(t).toBeInTheDocument()}},p={args:{isVisible:!0,animationDuration:3e3},parameters:{docs:{description:{story:`Максимальное время анимации.`}}},play:async({canvasElement:e})=>{await new Promise(e=>setTimeout(e,100)),a(e).toBeInTheDocument();let t=e.querySelectorAll(`[class*="form-control"]`);a(t.length).toBeGreaterThan(0)}},s.parameters={...s.parameters,docs:{...s.parameters?.docs,source:{originalSource:`{
  args: {
    isVisible: true,
    animationDuration: 800
  },
  play: async ({
    canvasElement
  }) => {
    await new Promise(resolve => setTimeout(resolve, 100));
    expect(canvasElement).toBeInTheDocument();

    // Проверяем наличие карточки видимости
    const card = canvasElement.querySelector('[class*="visibility-card"]');
    expect(card).toBeInTheDocument();
  }
}`,...s.parameters?.docs?.source}}},c.parameters={...c.parameters,docs:{...c.parameters?.docs,source:{originalSource:`{
  args: {
    isVisible: true,
    animationDuration: 800
  },
  parameters: {
    docs: {
      description: {
        story: "Скорборд видим на экране."
      }
    }
  },
  play: async ({
    canvasElement
  }) => {
    await new Promise(resolve => setTimeout(resolve, 100));
    expect(canvasElement).toBeInTheDocument();

    // Проверяем наличие переключателя видимости
    const toggle = canvasElement.querySelector('input[type="checkbox"]');
    expect(toggle).toBeInTheDocument();
  }
}`,...c.parameters?.docs?.source}}},l.parameters={...l.parameters,docs:{...l.parameters?.docs,source:{originalSource:`{
  args: {
    isVisible: false,
    animationDuration: 800
  },
  parameters: {
    docs: {
      description: {
        story: "Скорборд скрыт с экрана."
      }
    }
  },
  play: async ({
    canvasElement
  }) => {
    await new Promise(resolve => setTimeout(resolve, 100));
    expect(canvasElement).toBeInTheDocument();

    // Проверяем состояние переключателя
    const toggle = canvasElement.querySelector('input[type="checkbox"]');
    expect(toggle).toBeInTheDocument();
  }
}`,...l.parameters?.docs?.source}}},u.parameters={...u.parameters,docs:{...u.parameters?.docs,source:{originalSource:`{
  args: {
    isVisible: true,
    animationDuration: 300
  },
  parameters: {
    docs: {
      description: {
        story: "Быстрая анимация появления/исчезновения."
      }
    }
  },
  play: async ({
    canvasElement
  }) => {
    await new Promise(resolve => setTimeout(resolve, 100));
    expect(canvasElement).toBeInTheDocument();

    // Проверяем наличие слайдера времени анимации
    const slider = canvasElement.querySelector('input[type="range"]');
    expect(slider).toBeInTheDocument();
  }
}`,...u.parameters?.docs?.source}}},d.parameters={...d.parameters,docs:{...d.parameters?.docs,source:{originalSource:`{
  args: {
    isVisible: true,
    animationDuration: 1500
  },
  parameters: {
    docs: {
      description: {
        story: "Медленная анимация появления/исчезновения."
      }
    }
  },
  play: async ({
    canvasElement
  }) => {
    await new Promise(resolve => setTimeout(resolve, 100));
    expect(canvasElement).toBeInTheDocument();

    // Проверяем наличие лейбла времени анимации
    const labels = canvasElement.querySelectorAll("label");
    expect(labels.length).toBeGreaterThan(0);
  }
}`,...d.parameters?.docs?.source}}},f.parameters={...f.parameters,docs:{...f.parameters?.docs,source:{originalSource:`{
  args: {
    isVisible: true,
    animationDuration: 0
  },
  parameters: {
    docs: {
      description: {
        story: "Без анимации (мгновенное появление/исчезновение)."
      }
    }
  },
  play: async ({
    canvasElement
  }) => {
    await new Promise(resolve => setTimeout(resolve, 100));
    expect(canvasElement).toBeInTheDocument();

    // Проверяем наличие карточки
    const card = canvasElement.querySelector('[class*="card"]');
    expect(card).toBeInTheDocument();
  }
}`,...f.parameters?.docs?.source}}},p.parameters={...p.parameters,docs:{...p.parameters?.docs,source:{originalSource:`{
  args: {
    isVisible: true,
    animationDuration: 3000
  },
  parameters: {
    docs: {
      description: {
        story: "Максимальное время анимации."
      }
    }
  },
  play: async ({
    canvasElement
  }) => {
    await new Promise(resolve => setTimeout(resolve, 100));
    expect(canvasElement).toBeInTheDocument();

    // Проверяем наличие всех элементов управления
    const controls = canvasElement.querySelectorAll('[class*="form-control"]');
    expect(controls.length).toBeGreaterThan(0);
  }
}`,...p.parameters?.docs?.source}}},m=[`Default`,`Visible`,`Hidden`,`FastAnimation`,`SlowAnimation`,`NoAnimation`,`MaximumAnimation`]})))()}h();export{s as Default,u as FastAnimation,l as Hidden,p as MaximumAnimation,f as NoAnimation,d as SlowAnimation,c as Visible,m as __namedExportsOrder,o as default};