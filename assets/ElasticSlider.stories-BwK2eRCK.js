import{n as e}from"./rolldown-runtime-C0FnF6B9.js";import{t}from"./react-IpA8Qn9U.js";import{t as n}from"./jsx-runtime-CA2T8_y1.js";import{n as r,t as i}from"./ElasticSlider-B68pui8y.js";function a(e){let[t,n]=(0,o.useState)(e.value);return(0,s.jsx)(`div`,{style:{width:`400px`,padding:`2rem`},children:(0,s.jsx)(i,{...e,value:t,onChange:n})})}var o,s,c,l,u,d,f,p,m;function h(){return(h=e((()=>{o=t(),r(),s=n(),c={title:`Stream Components/SoundRequest/Player/ElasticSlider`,component:i,parameters:{layout:`centered`,docs:{description:{component:`Интерактивный слайдер с эластичной анимацией для управления громкостью. Основан на framer-motion для плавных анимаций.`}}},tags:[`autodocs`],argTypes:{value:{control:{type:`range`,min:0,max:100,step:1},description:`Текущее значение слайдера`},min:{control:{type:`number`},description:`Минимальное значение`},max:{control:{type:`number`},description:`Максимальное значение`},step:{control:{type:`number`},description:`Шаг изменения значения`},disabled:{control:{type:`boolean`},description:`Отключить слайдер`}}},l={args:{value:50,min:0,max:100,step:1,disabled:!1},render:e=>(0,s.jsx)(a,{...e})},u={args:{value:10,min:0,max:100,step:1,disabled:!1},render:e=>(0,s.jsx)(a,{...e})},d={args:{value:90,min:0,max:100,step:1,disabled:!1},render:e=>(0,s.jsx)(a,{...e})},f={args:{value:50,min:0,max:100,step:1,disabled:!0},render:e=>(0,s.jsx)(a,{...e})},p={args:{value:25,min:0,max:50,step:5,disabled:!1},render:e=>(0,s.jsx)(a,{...e})},l.parameters={...l.parameters,docs:{...l.parameters?.docs,source:{originalSource:`{
  args: {
    value: 50,
    min: 0,
    max: 100,
    step: 1,
    disabled: false
  },
  render: arguments_ => <ElasticSliderWithState {...arguments_} />
}`,...l.parameters?.docs?.source}}},u.parameters={...u.parameters,docs:{...u.parameters?.docs,source:{originalSource:`{
  args: {
    value: 10,
    min: 0,
    max: 100,
    step: 1,
    disabled: false
  },
  render: arguments_ => <ElasticSliderWithState {...arguments_} />
}`,...u.parameters?.docs?.source}}},d.parameters={...d.parameters,docs:{...d.parameters?.docs,source:{originalSource:`{
  args: {
    value: 90,
    min: 0,
    max: 100,
    step: 1,
    disabled: false
  },
  render: arguments_ => <ElasticSliderWithState {...arguments_} />
}`,...d.parameters?.docs?.source}}},f.parameters={...f.parameters,docs:{...f.parameters?.docs,source:{originalSource:`{
  args: {
    value: 50,
    min: 0,
    max: 100,
    step: 1,
    disabled: true
  },
  render: arguments_ => <ElasticSliderWithState {...arguments_} />
}`,...f.parameters?.docs?.source}}},p.parameters={...p.parameters,docs:{...p.parameters?.docs,source:{originalSource:`{
  args: {
    value: 25,
    min: 0,
    max: 50,
    step: 5,
    disabled: false
  },
  render: arguments_ => <ElasticSliderWithState {...arguments_} />
}`,...p.parameters?.docs?.source}}},m=[`Default`,`LowVolume`,`HighVolume`,`Disabled`,`CustomRange`]})))()}h();export{p as CustomRange,l as Default,f as Disabled,d as HighVolume,u as LowVolume,m as __namedExportsOrder,c as default};