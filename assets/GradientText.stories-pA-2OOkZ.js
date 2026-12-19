import{n as e}from"./rolldown-runtime-C0FnF6B9.js";import{n as t,t as n}from"./GradientText-BdRciNdk.js";var r,i,a,o,s,c,l,u,d,f;function p(){return(p=e((()=>{t(),{expect:r}=__STORYBOOK_MODULE_TEST__,i={title:`Animations/GradientText`,component:n,parameters:{layout:`centered`,docs:{description:{component:`Компонент для отображения текста с градиентной анимацией.`}}},tags:[`autodocs`],argTypes:{text:{control:`text`},fontWeight:{control:`number`},speed:{control:`select`,options:[`slow`,`normal`,`fast`,`very-slow`]}}},a={args:{text:`Gradient Text! ✨`,fontWeight:600,speed:`normal`},play:async({canvasElement:e})=>{await new Promise(e=>setTimeout(e,100)),r(e).toBeInTheDocument();let t=e.querySelector(`[class*="gradient"]`);r(t).toBeInTheDocument(),r(t).toHaveTextContent(`Gradient Text! ✨`);let n=globalThis.getComputedStyle(t);r(n.fontWeight).toBe(`600`)}},o={args:{text:`Slow Gradient`,fontWeight:400,speed:`slow`},play:async({canvasElement:e})=>{await new Promise(e=>setTimeout(e,100)),r(e).toBeInTheDocument();let t=e.querySelector(`[class*="gradient"]`);r(t).toBeInTheDocument();let n=globalThis.getComputedStyle(t);r(n.fontWeight).toBe(`400`)}},s={args:{text:`Fast Gradient`,fontWeight:700,speed:`fast`},play:async({canvasElement:e})=>{await new Promise(e=>setTimeout(e,100)),r(e).toBeInTheDocument();let t=e.querySelector(`[class*="gradient"]`);r(t),r(t).toBeInTheDocument();let n=globalThis.getComputedStyle(t);r(n.fontWeight).toBe(`700`)}},c={args:{text:`This is a very long gradient text that demonstrates the animation effect across multiple words and characters with different speeds and weights!`,fontWeight:500,speed:`very-slow`},play:async({canvasElement:e})=>{await new Promise(e=>setTimeout(e,100)),r(e).toBeInTheDocument();let t=e.querySelector(`[class*="gradient"]`);r(t).toBeInTheDocument(),r(t).toHaveTextContent(`This is a very long gradient text`);let n=globalThis.getComputedStyle(t);r(n.fontWeight).toBe(`500`)}},l={args:{text:`Text with Shadow`,speed:`normal`,shadow:{enabled:!0,color:`rgba(0, 0, 0, 0.5)`,blur:6,offsetX:3,offsetY:3}}},u={args:{text:`Large Gradient Text`,fontSize:`48px`,fontWeight:`bold`}},d={args:{text:`Custom Colors`,colors:[`#ff0000`,`#00ff00`,`#0000ff`,`#ffff00`,`#ff00ff`]}},a.parameters={...a.parameters,docs:{...a.parameters?.docs,source:{originalSource:`{
  args: {
    text: "Gradient Text! ✨",
    fontWeight: 600,
    speed: "normal"
  },
  play: async ({
    canvasElement
  }) => {
    // const canvas = within(canvasElement); // Unused variable

    // Ждем появления компонента
    await new Promise(resolve => setTimeout(resolve, 100));

    // Проверяем, что компонент отрендерился
    expect(canvasElement).toBeInTheDocument();

    // Проверяем наличие текста
    const textElement = canvasElement.querySelector('[class*="gradient"]');
    expect(textElement).toBeInTheDocument();

    // Проверяем, что текст отображается
    expect(textElement).toHaveTextContent("Gradient Text! ✨");

    // Проверяем стили
    const computedStyle = globalThis.getComputedStyle(textElement!);
    expect(computedStyle.fontWeight).toBe("600");
  }
}`,...a.parameters?.docs?.source}}},o.parameters={...o.parameters,docs:{...o.parameters?.docs,source:{originalSource:`{
  args: {
    text: "Slow Gradient",
    fontWeight: 400,
    speed: "slow"
  },
  play: async ({
    canvasElement
  }) => {
    // const canvas = within(canvasElement); // Unused variable

    // Ждем появления компонента
    await new Promise(resolve => setTimeout(resolve, 100));

    // Проверяем, что компонент отрендерился
    expect(canvasElement).toBeInTheDocument();

    // Проверяем медленную анимацию
    const textElement = canvasElement.querySelector('[class*="gradient"]');
    expect(textElement).toBeInTheDocument();

    // Проверяем стили для медленной анимации
    const computedStyle = globalThis.getComputedStyle(textElement!);
    expect(computedStyle.fontWeight).toBe("400");
  }
}`,...o.parameters?.docs?.source}}},s.parameters={...s.parameters,docs:{...s.parameters?.docs,source:{originalSource:`{
  args: {
    text: "Fast Gradient",
    fontWeight: 700,
    speed: "fast"
  },
  play: async ({
    canvasElement
  }) => {
    // const canvas = within(canvasElement); // Unused variable

    // Ждем появления компонента
    await new Promise(resolve => setTimeout(resolve, 100));

    // Проверяем, что компонент отрендерился
    expect(canvasElement).toBeInTheDocument();

    // Проверяем быструю анимацию
    const textElement = canvasElement.querySelector('[class*="gradient"]');
    expect(textElement!);
    expect(textElement).toBeInTheDocument();

    // Проверяем стили для быстрой анимации
    const computedStyle = globalThis.getComputedStyle(textElement!);
    expect(computedStyle.fontWeight).toBe("700");
  }
}`,...s.parameters?.docs?.source}}},c.parameters={...c.parameters,docs:{...c.parameters?.docs,source:{originalSource:`{
  args: {
    text: "This is a very long gradient text that demonstrates the animation effect across multiple words and characters with different speeds and weights!",
    fontWeight: 500,
    speed: "very-slow"
  },
  play: async ({
    canvasElement
  }) => {
    // const canvas = within(canvasElement); // Unused variable

    // Ждем появления компонента
    await new Promise(resolve => setTimeout(resolve, 100));

    // Проверяем, что компонент отрендерился
    expect(canvasElement).toBeInTheDocument();

    // Проверяем длинный текст
    const textElement = canvasElement.querySelector('[class*="gradient"]');
    expect(textElement).toBeInTheDocument();

    // Проверяем, что весь текст отображается
    expect(textElement).toHaveTextContent("This is a very long gradient text");

    // Проверяем стили для очень медленной анимации
    const computedStyle = globalThis.getComputedStyle(textElement!);
    expect(computedStyle.fontWeight).toBe("500");
  }
}`,...c.parameters?.docs?.source}}},l.parameters={...l.parameters,docs:{...l.parameters?.docs,source:{originalSource:`{
  args: {
    text: "Text with Shadow",
    speed: "normal",
    shadow: {
      enabled: true,
      color: "rgba(0, 0, 0, 0.5)",
      blur: 6,
      offsetX: 3,
      offsetY: 3
    }
  }
}`,...l.parameters?.docs?.source}}},u.parameters={...u.parameters,docs:{...u.parameters?.docs,source:{originalSource:`{
  args: {
    text: "Large Gradient Text",
    fontSize: "48px",
    fontWeight: "bold"
  }
}`,...u.parameters?.docs?.source}}},d.parameters={...d.parameters,docs:{...d.parameters?.docs,source:{originalSource:`{
  args: {
    text: "Custom Colors",
    colors: ["#ff0000", "#00ff00", "#0000ff", "#ffff00", "#ff00ff"]
  }
}`,...d.parameters?.docs?.source}}},f=[`Default`,`SlowSpeed`,`FastSpeed`,`LongText`,`WithShadow`,`LargeText`,`CustomColors`]})))()}p();export{d as CustomColors,a as Default,s as FastSpeed,u as LargeText,c as LongText,o as SlowSpeed,l as WithShadow,f as __namedExportsOrder,i as default};