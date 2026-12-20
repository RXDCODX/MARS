import "./LiquidChrome.css";

import { Mesh, Program, Renderer, Triangle } from "ogl";
import { useEffect, useRef } from "react";

// Фон размытый и медленный: в анимации внутренний буфер ограничен 960 px,
// чтобы не жечь GPU. В software-WebGL (выключено аппаратное ускорение)
// рисуется один статичный кадр в высоком разрешении — он ничего не стоит
// после отрисовки и остаётся чётким на HiDPI.
const MAX_RENDER_LONG_SIDE = 960;
const MAX_STATIC_RENDER_LONG_SIDE = 1920;
const MAX_STATIC_DPR = 2;
const TARGET_FPS = 30;
const FRAME_INTERVAL_MS = 1000 / TARGET_FPS;
const SOFTWARE_RENDERER_PATTERN =
  /swiftshader|llvmpipe|software|basic render|warp/i;

export const LiquidChrome = () => {
  const { baseColor, speed, amplitude, frequencyX, frequencyY, interactive } = {
    baseColor: [0.1, 0.05, 0.2],
    speed: 0.2,
    amplitude: 0.3,
    frequencyX: 3,
    frequencyY: 3,
    interactive: false,
  };
  const containerReference = useRef<HTMLDivElement>(null);

  useEffect(() => {
    if (!containerReference.current) return;

    const container = containerReference.current;
    const rootElement = document.documentElement;
    const setSoftwareRendering = (enabled: boolean) => {
      if (enabled) {
        rootElement.dataset.softwareRendering = "true";
      } else if (rootElement.dataset.softwareRendering === "true") {
        delete rootElement.dataset.softwareRendering;
      }
    };
    const reducedMotion =
      globalThis.matchMedia?.("(prefers-reduced-motion: reduce)").matches ??
      false;

    let renderer: Renderer;
    try {
      renderer = new Renderer({ antialias: false, dpr: 1 });
    } catch {
      // WebGL недоступен — остаётся статичный CSS-фон из .liquidChrome-container.
      setSoftwareRendering(true);
      return () => setSoftwareRendering(false);
    }

    const gl = renderer.gl;
    if (!gl) {
      setSoftwareRendering(true);
      return () => setSoftwareRendering(false);
    }

    gl.clearColor(0, 0, 0, 0);

    let glRendererName = "";
    try {
      const glWithParameter = gl as unknown as {
        RENDERER?: number;
        getParameter?: (parameter: number) => unknown;
      };
      if (typeof glWithParameter.getParameter === "function") {
        const debugInfo = gl.getExtension("WEBGL_debug_renderer_info") as {
          UNMASKED_RENDERER_WEBGL?: number;
        } | null;
        const parameter =
          debugInfo?.UNMASKED_RENDERER_WEBGL ?? glWithParameter.RENDERER ?? 0;
        glRendererName = String(glWithParameter.getParameter(parameter) ?? "");
      }
    } catch {
      glRendererName = "";
    }

    const isSoftwareRenderer = SOFTWARE_RENDERER_PATTERN.test(glRendererName);
    const shouldAnimate = !reducedMotion && !isSoftwareRenderer;
    const staticDpr = Math.min(
      Math.max(globalThis.devicePixelRatio || 1, 1),
      MAX_STATIC_DPR
    );
    if (isSoftwareRenderer) {
      // В software-WebGL backdrop-filter над анимированным фоном роняет
      // страницу до ~15-30 fps; отключаем blur через CSS-флаг.
      setSoftwareRendering(true);
    }

    const vertexShader = `
      attribute vec2 position;
      attribute vec2 uv;
      varying vec2 vUv;
      void main() {
        vUv = uv;
        gl_Position = vec4(position, 0.0, 1.0);
      }
    `;

    const fragmentShader = `
      precision highp float;
      uniform float uTime;
      uniform vec3 uResolution;
      uniform vec3 uBaseColor;
      uniform float uAmplitude;
      uniform float uFrequencyX;
      uniform float uFrequencyY;
      uniform vec2 uMouse;
      varying vec2 vUv;

      vec4 renderImage(vec2 uvCoord) {
          vec2 fragCoord = uvCoord * uResolution.xy;
          vec2 uv = (2.0 * fragCoord - uResolution.xy) / min(uResolution.x, uResolution.y);

          for (float i = 1.0; i < 10.0; i++){
              uv.x += uAmplitude / i * cos(i * uFrequencyX * uv.y + uTime + uMouse.x * 3.14159);
              uv.y += uAmplitude / i * cos(i * uFrequencyY * uv.x + uTime + uMouse.y * 3.14159);
          }

          vec2 diff = (uvCoord - uMouse);
          float dist = length(diff);
          float falloff = exp(-dist * 20.0);
          float ripple = sin(10.0 * dist - uTime * 2.0) * 0.03;
          uv += (diff / (dist + 0.0001)) * ripple * falloff;

          vec3 color = uBaseColor / abs(sin(uTime - uv.y - uv.x));
          return vec4(color, 1.0);
      }

      void main() {
          gl_FragColor = renderImage(vUv);
      }
    `;

    const geometry = new Triangle(gl);
    const program = new Program(gl, {
      vertex: vertexShader,
      fragment: fragmentShader,
      uniforms: {
        uTime: { value: 0 },
        uResolution: {
          value: new Float32Array([
            gl.canvas.width,
            gl.canvas.height,
            gl.canvas.width / Math.max(gl.canvas.height, 1),
          ]),
        },
        uBaseColor: { value: new Float32Array(baseColor) },
        uAmplitude: { value: amplitude },
        uFrequencyX: { value: frequencyX },
        uFrequencyY: { value: frequencyY },
        uMouse: { value: new Float32Array([0, 0]) },
      },
    });
    const mesh = new Mesh(gl, { geometry, program });

    function applySize() {
      const width = Math.max(container.offsetWidth, 1);
      const height = Math.max(container.offsetHeight, 1);
      const longestSide = Math.max(width, height, 1);
      const scale = shouldAnimate
        ? Math.min(1, MAX_RENDER_LONG_SIDE / longestSide)
        : Math.min(staticDpr, MAX_STATIC_RENDER_LONG_SIDE / longestSide);

      renderer.setSize(width * scale, height * scale);

      // ogl.setSize пишет inline width/height в пикселях внутреннего буфера;
      // перекрываем их, чтобы canvas занимал весь viewport, а не 960×540 в углу.
      const canvas = gl.canvas as HTMLCanvasElement;
      if (canvas.style) {
        canvas.style.width = "100%";
        canvas.style.height = "100%";
        canvas.style.display = "block";
      }

      const resUniform = program.uniforms.uResolution.value;
      resUniform[0] = gl.canvas.width;
      resUniform[1] = gl.canvas.height;
      resUniform[2] = gl.canvas.width / Math.max(gl.canvas.height, 1);
    }

    function renderFrame(timeMs: number) {
      program.uniforms.uTime.value = timeMs * 0.001 * speed;
      renderer.render({ scene: mesh });
    }

    function handleResize() {
      applySize();
      if (!shouldAnimate) {
        renderFrame(performance.now());
      }
    }

    container.append(gl.canvas);
    window.addEventListener("resize", handleResize);
    applySize();
    if (!shouldAnimate) {
      renderFrame(performance.now());
    }

    function handleMouseMove(event: MouseEvent) {
      const rect = container.getBoundingClientRect();
      const x = (event.clientX - rect.left) / rect.width;
      const y = 1 - (event.clientY - rect.top) / rect.height;
      const mouseUniform = program.uniforms.uMouse.value;
      mouseUniform[0] = x;
      mouseUniform[1] = y;
    }

    function handleTouchMove(event: TouchEvent) {
      if (event.touches.length === 0) {
        return;
      }

      const touch = event.touches[0];
      const rect = container.getBoundingClientRect();
      const x = (touch.clientX - rect.left) / rect.width;
      const y = 1 - (touch.clientY - rect.top) / rect.height;
      const mouseUniform = program.uniforms.uMouse.value;
      mouseUniform[0] = x;
      mouseUniform[1] = y;
    }

    if (interactive) {
      container.addEventListener("mousemove", handleMouseMove);
      container.addEventListener("touchmove", handleTouchMove);
    }

    let animationId: number | null = null;
    let lastRenderAt = -Infinity;

    function update(t: number) {
      animationId = requestAnimationFrame(update);
      if (document.visibilityState !== "visible") {
        lastRenderAt = -Infinity;
        return;
      }
      if (t - lastRenderAt < FRAME_INTERVAL_MS) {
        return;
      }
      lastRenderAt = t;
      renderFrame(t);
    }

    if (shouldAnimate) {
      animationId = requestAnimationFrame(update);
    }

    return () => {
      if (animationId !== null) {
        cancelAnimationFrame(animationId);
      }
      if (isSoftwareRenderer) {
        setSoftwareRendering(false);
      }
      window.removeEventListener("resize", handleResize);
      if (interactive) {
        container.removeEventListener("mousemove", handleMouseMove);
        container.removeEventListener("touchmove", handleTouchMove);
      }
      if (gl.canvas.parentElement) {
        gl.canvas.remove();
      }
      gl.getExtension("WEBGL_lose_context")?.loseContext();
    };
  }, [baseColor, speed, amplitude, frequencyX, frequencyY, interactive]);

  return <div ref={containerReference} className="liquidChrome-container" />;
};

export default LiquidChrome;
