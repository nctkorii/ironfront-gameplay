import * as THREE from 'three';
import { WORLD_H, WORLD_W, WRAPS, worldToPx, wrapX, type MapData } from '../map/world';
import { groundAt, raycastGround } from './ground';
import { Terrain } from './terrain';
import { borderLayer, riverLayer } from './lines';
import { CloudDeck } from './sky';

export interface PickResult {
  prov: number;
  px: number;
  py: number;
  world: THREE.Vector3;
}

export type Quality = 'low' | 'medium' | 'high';

const QUALITY_KEY = 'iron-front:quality';
const DAYNIGHT_KEY = 'iron-front:daynight';

function savedDayNight() {
  try {
    return localStorage.getItem(DAYNIGHT_KEY) !== '0';
  } catch {
    return true;
  }
}

export function savedQuality(): Quality {
  try {
    const q = localStorage.getItem(QUALITY_KEY);
    if (q === 'low' || q === 'medium' || q === 'high') return q;
  } catch {
    /* storage may be unavailable */
  }
  // a modest default: most machines run medium smoothly, and the frame governor adapts from there
  return 'medium';
}

export function saveQuality(q: Quality) {
  try {
    localStorage.setItem(QUALITY_KEY, q);
  } catch {
    /* ignore */
  }
}

/**
 * A map camera in the manner of Hearts of Iron: high over the world it looks straight down; coming down it tilts
 * towards the horizon so the land, cities and armies are seen at an angle. Zooming is quick and follows the cursor;
 * on a world map, panning past the date line wraps around. The view is held inside the map: it never shows the world's
 * top or bottom edge (nor, on a regional map, its east and west edges), and it stops at a height where the land still
 * reads (on a regional map, where the whole width of the map fits the screen).
 */
export class CameraRig {
  target = new THREE.Vector2(0, 0);
  goalTarget = new THREE.Vector2(0, 0);
  height = 120;
  goalHeight = 120;
  readonly min = 2.8;
  /** The highest the camera goes: fixed on a world map, fitted to the map's width on a regional one (see fit). */
  max = 150;
  private groundY = 0;
  aspect = 1.6;
  private probe = new THREE.PerspectiveCamera();
  constructor(public camera: THREE.PerspectiveCamera) {}

  /** Half the view's east–west extent on the ground at this height (its widest, along the far edge), with a margin. */
  private halfWidth(h: number) {
    const c = this.probe;
    c.fov = this.camera.fov;
    c.aspect = this.aspect;
    c.near = 0.1;
    c.far = 5000;
    const t = this.tilt(h);
    c.position.set(0, h * Math.cos(t), h * Math.sin(t));
    c.lookAt(0, 0, 0);
    c.updateMatrixWorld();
    c.updateProjectionMatrix();
    let half = 0;
    const o = new THREE.Vector3(), d = new THREE.Vector3();
    for (const [nx, ny] of [[-1, 1], [1, 1], [-1, -1], [1, -1]]) {
      o.set(nx, ny, -1).unproject(c);
      d.set(nx, ny, 1).unproject(c).sub(o).normalize();
      // (towards the horizon, only as far as the fog lets one see)
      const k = Math.min(d.y < -1e-4 ? -o.y / d.y : Infinity, h * 6);
      half = Math.max(half, Math.abs(o.x + d.x * k));
    }
    return half + 0.5;
  }

  /** On a regional map, the highest view still inside the map's width and height (after a resize). */
  fit() {
    if (WRAPS) return;
    let lo = this.min, hi = 150;
    for (let i = 0; i < 30; i++) {
      const mid = (lo + hi) / 2;
      const s = this.halfSpan(mid);
      if (this.halfWidth(mid) * 2 <= WORLD_W && s.north + s.south <= WORLD_H) lo = mid;
      else hi = mid;
    }
    this.max = Math.max(this.min * 4, lo);
    this.clampGoal();
  }

  tilt(h = this.height) {
    const t = (Math.log(h) - Math.log(this.min)) / (Math.log(this.max) - Math.log(this.min));
    return THREE.MathUtils.lerp(0.8, 0.1, THREE.MathUtils.clamp(t, 0, 1)); // radians from vertical
  }

  /** 0 close to the ground … 1 the strategic view. */
  far(h = this.height) {
    return THREE.MathUtils.clamp((Math.log(h) - Math.log(14)) / (Math.log(Math.min(150, this.max)) - Math.log(14)), 0, 1);
  }

  /** Half the view's north–south extent on the ground (world units), with a margin. */
  private halfSpan(h: number) {
    const half = Math.tan(THREE.MathUtils.degToRad(this.camera.fov / 2));
    const t = this.tilt(h);
    // the far edge of a tilted view reaches further than the near edge
    const north = h * Math.cos(t) * Math.tan(t + Math.atan(half)) - h * Math.sin(t);
    const south = h * Math.sin(t) - h * Math.cos(t) * Math.tan(t - Math.atan(half));
    return { north: north + 2, south: south + 2 };
  }

  clampGoal() {
    this.goalHeight = THREE.MathUtils.clamp(this.goalHeight, this.min, this.max);
    const s = this.halfSpan(this.goalHeight);
    const lo = -WORLD_H / 2 + s.north, hi = WORLD_H / 2 - s.south;
    this.goalTarget.y = lo < hi ? THREE.MathUtils.clamp(this.goalTarget.y, lo, hi) : (lo + hi) / 2;
    if (!WRAPS) {
      const w = this.halfWidth(this.goalHeight);
      const west = -WORLD_W / 2 + w, east = WORLD_W / 2 - w;
      this.goalTarget.x = west < east ? THREE.MathUtils.clamp(this.goalTarget.x, west, east) : 0;
    }
  }

  /** Keep the camera on the central copy of the world (the neighbours are drawn either side). */
  private wrap() {
    if (WRAPS && Math.abs(this.target.x) > WORLD_W / 2) {
      const shift = wrapX(this.target.x) - this.target.x;
      this.target.x += shift;
      this.goalTarget.x += shift;
    }
  }

  /** Is the camera still gliding towards where it was sent? */
  moving() {
    return Math.abs(this.target.x - this.goalTarget.x) + Math.abs(this.target.y - this.goalTarget.y) > 1e-3 || Math.abs(this.height / this.goalHeight - 1) > 1e-3;
  }

  update(dt: number) {
    const k = 1 - Math.exp(-dt * 12);
    this.target.lerp(this.goalTarget, k);
    this.height = Math.exp(THREE.MathUtils.lerp(Math.log(this.height), Math.log(this.goalHeight), k));
    this.wrap();
    this.groundY += (groundAt(this.target.x, this.target.y) - this.groundY) * (1 - Math.exp(-dt * 4));
    this.apply();
  }

  apply() {
    const t = this.tilt();
    const gy = this.groundY * THREE.MathUtils.clamp(1.4 - this.height / 30, 0, 1);
    this.camera.position.set(this.target.x, gy + this.height * Math.cos(t), this.target.y + this.height * Math.sin(t));
    this.camera.lookAt(this.target.x, gy, this.target.y);
    this.camera.near = Math.max(0.01, this.height * 0.02);
    this.camera.far = this.height * 4 + 60;
    this.camera.updateProjectionMatrix();
  }

  flyTo(x: number, z: number, h?: number) {
    this.goalTarget.set(WRAPS ? x + Math.round((this.target.x - x) / WORLD_W) * WORLD_W : x, z);
    if (h) this.goalHeight = h;
    this.clampGoal();
  }

  jump(x: number, z: number, h: number) {
    this.flyTo(x, z, h);
    this.target.copy(this.goalTarget);
    this.height = this.goalHeight;
    this.apply();
  }
}

export class MapRenderer {
  renderer: THREE.WebGLRenderer;
  scene = new THREE.Scene();
  camera: THREE.PerspectiveCamera;
  rig: CameraRig;
  terrain: Terrain;
  sun: THREE.DirectionalLight;
  borders: ReturnType<typeof borderLayer>;
  rivers: ReturnType<typeof riverLayer>;
  physical = false;
  quality: Quality;
  /** The drifting cloud deck over the operational and strategic views. */
  clouds: CloudDeck;
  /** Local solar time at 120°E (hours), set by the game clock; how dark the night is drawn (0 = always day). */
  hour = 10;
  nightK = 0;
  /** Whether day and night sweep over the map (a setting). */
  dayNight = savedDayNight();
  /** 0 high summer … 1 midwinter: snow on the northern plains and lower snow lines. */
  winter = 0;
  /** The wind the clouds drift on (world units a second) and how far they have come. */
  private wind = new THREE.Vector2(0.55, 0.12);
  /** Frames per second over the last second (for the status bar). */
  fps = 60;
  /** Draw every frame regardless (the benchmark). */
  forceBusy = false;
  /** The last frame: CPU milliseconds, draw calls, triangles; GPU milliseconds of recent frames where measurable. */
  stats = { cpu: 0, calls: 0, tris: 0, gpuSamples: [] as number[] };
  private timerExt: any = null;
  private queries: { q: WebGLQuery; used: boolean }[] = [];
  private raycaster = new THREE.Raycaster();
  private timer = new THREE.Timer();
  private frameHooks: ((dt: number, t: number) => void)[] = [];
  private busyChecks: (() => boolean)[] = [];
  private running = false;
  private dirty = 3;
  private lastRender = 0;
  private dpr = 1;
  private maxDpr = 1;
  private frameTimes: number[] = [];
  private lastAdjust = 0;
  /** The minimap: the map itself seen from high above, drawn into the overview map's frame (bottom right). */
  private mini: null | {
    el: HTMLElement;
    rt: THREE.WebGLRenderTarget;
    cam: THREE.OrthographicCamera;
    qScene: THREE.Scene;
    qCam: THREE.OrthographicCamera;
    span: number;
    cx: number;
    cz: number;
    sig: string;
    at: number;
  } = null;
  /** What the minimap draws besides the land, borders and rivers (the road network). */
  private miniShow = new Set<THREE.Object3D>();

  constructor(public canvas: HTMLCanvasElement, public map: MapData) {
    this.quality = savedQuality();
    this.renderer = new THREE.WebGLRenderer({ canvas, antialias: this.quality !== 'low', powerPreference: 'high-performance', stencil: false });
    this.maxDpr = this.quality === 'high' ? Math.min(window.devicePixelRatio, 2) : this.quality === 'medium' ? Math.min(window.devicePixelRatio, 1.5) : 1;
    this.dpr = this.maxDpr;
    this.renderer.setPixelRatio(this.dpr);
    this.renderer.outputColorSpace = THREE.SRGBColorSpace;
    this.renderer.toneMapping = THREE.ACESFilmicToneMapping;
    this.renderer.toneMappingExposure = 1.1;
    this.renderer.shadowMap.enabled = this.quality === 'high';
    this.renderer.shadowMap.type = THREE.PCFShadowMap;
    this.scene.background = new THREE.Color('#0a1218');
    // a cool, dark haze towards the horizon (the war map's mood rather than a summer's day)
    this.scene.fog = new THREE.Fog('#5d6b76', 100, 600);

    this.camera = new THREE.PerspectiveCamera(36, 1, 0.1, 2000);
    this.rig = new CameraRig(this.camera);

    const hemi = new THREE.HemisphereLight(0xcfdbe8, 0x2e2a22, 1.1);
    this.scene.add(hemi);
    this.miniShow.add(hemi);
    this.sun = new THREE.DirectionalLight(0xffeedb, 2.55);
    this.sun.castShadow = this.quality === 'high';
    this.sun.shadow.mapSize.set(1024, 1024);
    this.sun.shadow.bias = -0.0004;
    this.sun.shadow.normalBias = 0.02;
    this.scene.add(this.sun, this.sun.target);

    this.terrain = new Terrain(map);
    this.scene.add(this.terrain.group);
    this.rivers = riverLayer(map);
    this.scene.add(this.rivers.group);
    this.borders = borderLayer(map, this.terrain.provB);
    this.scene.add(this.borders.group);
    this.clouds = new CloudDeck(this.terrain);
    this.scene.add(this.clouds.mesh);
    for (const o of [this.sun, this.sun.target, this.terrain.group, this.rivers.group, this.borders.group]) this.miniShow.add(o);

    this.rig.apply();
    this.resize();
    window.addEventListener('resize', () => this.resize());
    try {
      this.timerExt = this.renderer.getContext().getExtension('EXT_disjoint_timer_query_webgl2');
    } catch {
      this.timerExt = null;
    }
  }

  /** Render with a GPU timer query around it (results are read back a few frames later). */
  private renderTimed() {
    const gl = this.renderer.getContext() as WebGL2RenderingContext;
    const ext = this.timerExt;
    if (!ext || !this.forceBusy) { this.renderer.render(this.scene, this.camera); return; }
    // collect finished queries
    for (const item of this.queries) {
      if (!item.used) continue;
      const ready = gl.getQueryParameter(item.q, gl.QUERY_RESULT_AVAILABLE);
      const disjoint = gl.getParameter(ext.GPU_DISJOINT_EXT);
      if (ready) {
        if (!disjoint) this.stats.gpuSamples.push(gl.getQueryParameter(item.q, gl.QUERY_RESULT) / 1e6);
        item.used = false;
      }
    }
    let slot = this.queries.find((x) => !x.used);
    if (!slot && this.queries.length < 8) { slot = { q: gl.createQuery()!, used: false }; this.queries.push(slot); }
    if (slot) gl.beginQuery(ext.TIME_ELAPSED_EXT, slot.q);
    this.renderer.render(this.scene, this.camera);
    if (slot) { gl.endQuery(ext.TIME_ELAPSED_EXT); slot.used = true; }
  }

  resize() {
    const w = this.canvas.clientWidth || window.innerWidth;
    const h = this.canvas.clientHeight || window.innerHeight;
    this.renderer.setSize(w, h, false);
    this.camera.aspect = w / h;
    this.rig.aspect = w / h;
    this.camera.updateProjectionMatrix();
    this.rig.fit();
    this.invalidate();
  }

  /** Ask for a redraw (something changed on the map). */
  invalidate(frames = 2) {
    this.dirty = Math.max(this.dirty, frames);
  }

  /** Register a check that keeps the map redrawing every frame while it returns true (moving armies, effects). */
  keepBusy(fn: () => boolean) {
    this.busyChecks.push(fn);
  }

  setQuality(q: Quality) {
    saveQuality(q);
    this.quality = q;
    this.maxDpr = q === 'high' ? Math.min(window.devicePixelRatio, 2) : q === 'medium' ? Math.min(window.devicePixelRatio, 1.5) : 1;
    this.dpr = this.maxDpr;
    this.renderer.setPixelRatio(this.dpr);
    this.renderer.shadowMap.enabled = q === 'high';
    this.sun.castShadow = q === 'high';
    this.resize();
  }

  /** World units covered by one screen pixel at the view centre. */
  pxWorld() {
    const h = this.canvas.clientHeight || window.innerHeight;
    return (2 * this.rig.height * Math.tan(THREE.MathUtils.degToRad(this.camera.fov / 2))) / h;
  }

  setSelected(id: number) {
    this.terrain.uniforms.uSelected.value = id;
    this.borders.material.uniforms.uSelected.value = id;
    this.invalidate();
  }

  setHover(id: number) {
    this.terrain.uniforms.uHover.value = id;
    this.invalidate();
  }

  setDayNight(on: boolean) {
    this.dayNight = on;
    try {
      localStorage.setItem(DAYNIGHT_KEY, on ? '1' : '0');
    } catch {
      /* ignore */
    }
    this.invalidate();
  }

  setPhysical(on: boolean) {
    this.physical = on;
    this.invalidate();
  }

  /** A data map mode (supply): the provinces' colours stay strong close up too, where they are the point of the map. */
  private dataFill = false;
  setDataFill(on: boolean) {
    this.dataFill = on;
    this.invalidate();
  }

  pick(clientX: number, clientY: number): PickResult | null {
    const rect = this.canvas.getBoundingClientRect();
    const ndc = new THREE.Vector2(((clientX - rect.left) / rect.width) * 2 - 1, -((clientY - rect.top) / rect.height) * 2 + 1);
    this.raycaster.setFromCamera(ndc, this.camera);
    const hit = raycastGround(this.raycaster.ray);
    if (!hit) return null;
    const [px, py] = worldToPx(hit.x, hit.z);
    if (py < 0 || py >= this.map.height) return { prov: 0, px, py, world: hit };
    return { prov: this.map.ids[Math.floor(py) * this.map.width + Math.floor(px)], px, py, world: hit };
  }

  project(v: THREE.Vector3) {
    const p = v.clone().project(this.camera);
    const w = this.canvas.clientWidth, h = this.canvas.clientHeight;
    return { x: ((p.x + 1) / 2) * w, y: ((1 - p.y) / 2) * h, visible: p.z < 1 && p.x > -1.2 && p.x < 1.2 && p.y > -1.2 && p.y < 1.2 };
  }

  // ---- the minimap ------------------------------------------------------------------------------------------------

  /** Show the minimap in this element (a circle over the canvas), or stop (null). */
  setMinimap(el: HTMLElement | null) {
    if (!el) { this.mini?.rt.dispose(); this.mini = null; return; }
    if (this.mini) { this.mini.el = el; return; }
    // (no multisampling: the picture is small and redrawn only when the view moves)
    const rt = new THREE.WebGLRenderTarget(320, 320, { type: THREE.HalfFloatType });
    const cam = new THREE.OrthographicCamera(-1, 1, 1, -1, 1, 3000);
    cam.up.set(0, 0, -1);
    const quad = new THREE.Mesh(
      new THREE.PlaneGeometry(2, 2),
      new THREE.ShaderMaterial({
        uniforms: { tMap: { value: rt.texture } },
        depthTest: false,
        depthWrite: false,
        vertexShader: 'varying vec2 vUv; void main() { vUv = uv; gl_Position = vec4(position.xy, 0.0, 1.0); }',
        fragmentShader: `
          uniform sampler2D tMap;
          varying vec2 vUv;
          void main() {
            gl_FragColor = texture2D(tMap, vUv);
            #include <tonemapping_fragment>
            #include <colorspace_fragment>
          }`,
      }),
    );
    quad.frustumCulled = false;
    const qScene = new THREE.Scene();
    qScene.add(quad);
    this.mini = { el, rt, cam, qScene, qCam: new THREE.OrthographicCamera(-1, 1, 1, -1, 0, 1), span: 40, cx: 0, cz: 0, sig: '', at: 0 };
    this.invalidate();
  }

  /** Draw this object on the minimap too. */
  showOnMinimap(o: THREE.Object3D) {
    this.miniShow.add(o);
  }

  /**
   * Where the minimap looks (world units: its centre and the width it spans), and the outline of the main view on
   * the ground in the minimap's own 0–1 coordinates (top left 0,0).
   */
  minimapView(): { cx: number; cz: number; span: number; frame: [number, number][] } | null {
    const m = this.mini;
    if (!m) return null;
    const frame: [number, number][] = [];
    const cam = this.camera;
    for (const [nx, ny] of [[-1, 1], [1, 1], [1, -1], [-1, -1]]) {
      const o = new THREE.Vector3(nx, ny, -1).unproject(cam);
      const d = new THREE.Vector3(nx, ny, 1).unproject(cam).sub(o).normalize();
      // where the ray meets the ground; towards the horizon, as far as the fog lets one see
      let t = d.y < -1e-4 ? -o.y / d.y : Infinity;
      t = Math.min(t, this.rig.height * 6);
      const x = o.x + d.x * t, z = o.z + d.z * t;
      frame.push([(x - m.cx) / m.span + 0.5, (z - m.cz) / m.span + 0.5]);
    }
    return { cx: m.cx, cz: m.cz, span: m.span, frame };
  }

  private renderMini(now: number) {
    const m = this.mini;
    if (!m || !m.el.isConnected) return;
    const r = m.el.getBoundingClientRect(), c = this.canvas.getBoundingClientRect();
    if (r.width < 8 || r.bottom < c.top || r.top > c.bottom) return;
    const R = this.renderer;
    // the picture itself: again when the camera has moved, and now and then for the sea and the seasons
    m.cx = this.rig.target.x;
    m.cz = this.rig.target.y;
    m.span = THREE.MathUtils.clamp(this.rig.height * 4.5, 18, WORLD_H * 0.95);
    // (kept off the ends of the world, north and south, and on a regional map east and west)
    m.cz = THREE.MathUtils.clamp(m.cz, -WORLD_H / 2 + m.span / 2, WORLD_H / 2 - m.span / 2);
    if (!WRAPS) m.cx = WORLD_W > m.span ? THREE.MathUtils.clamp(m.cx, -WORLD_W / 2 + m.span / 2, WORLD_W / 2 - m.span / 2) : 0;
    const sig = `${m.cx.toFixed(2)}:${m.cz.toFixed(2)}:${m.span.toFixed(2)}`;
    if (sig !== m.sig || now - m.at > 4000) {
      m.sig = sig;
      m.at = now;
      const h = m.span / 2;
      m.cam.left = -h; m.cam.right = h; m.cam.top = h; m.cam.bottom = -h;
      m.cam.position.set(m.cx, 1500, m.cz);
      m.cam.lookAt(m.cx, 0, m.cz);
      m.cam.updateProjectionMatrix();
      const hidden: THREE.Object3D[] = [];
      for (const o of this.scene.children) if (o.visible && !this.miniShow.has(o)) { o.visible = false; hidden.push(o); }
      const fog = this.scene.fog;
      this.scene.fog = null;
      const shadows = R.shadowMap.autoUpdate;
      R.shadowMap.autoUpdate = false;
      R.setRenderTarget(m.rt);
      R.clear();
      R.render(this.scene, m.cam);
      R.setRenderTarget(null);
      R.shadowMap.autoUpdate = shadows;
      this.scene.fog = fog;
      for (const o of hidden) o.visible = true;
    }
    // laid into the globe's circle on the main canvas
    const x = r.left - c.left, y = c.bottom - r.bottom;
    R.setScissorTest(true);
    R.setScissor(x, y, r.width, r.height);
    R.setViewport(x, y, r.width, r.height);
    const ac = R.autoClear;
    R.autoClear = false;
    R.render(m.qScene, m.qCam);
    R.autoClear = ac;
    R.setScissorTest(false);
    R.setViewport(0, 0, c.width, c.height);
  }

  onFrame(fn: (dt: number, t: number) => void) {
    this.frameHooks.push(fn);
  }

  /** Lower the resolution when frames run long, raise it again when there is headroom. */
  private govern(ms: number, now: number) {
    this.frameTimes.push(ms);
    if (this.frameTimes.length > 90) this.frameTimes.shift();
    if (now - this.lastAdjust < 1500 || this.frameTimes.length < 60) return;
    const sorted = [...this.frameTimes].sort((a, b) => a - b);
    const p80 = sorted[Math.floor(sorted.length * 0.8)];
    if (p80 > 21 && this.dpr > 0.75) {
      this.dpr = Math.max(0.75, this.dpr - 0.25);
      this.renderer.setPixelRatio(this.dpr);
      this.resize();
      this.lastAdjust = now;
      this.frameTimes = [];
    } else if (p80 < 11 && this.dpr < this.maxDpr) {
      this.dpr = Math.min(this.maxDpr, this.dpr + 0.25);
      this.renderer.setPixelRatio(this.dpr);
      this.resize();
      this.lastAdjust = now;
      this.frameTimes = [];
    }
  }

  start() {
    if (this.running) return;
    this.running = true;
    let fpsCount = 0, fpsT = performance.now();
    let lastFrame = performance.now();
    const loop = () => {
      if (!this.running) return;
      requestAnimationFrame(loop);
      this.timer.update();
      const dt = Math.min(0.05, this.timer.getDelta());
      const t = this.timer.getElapsed();
      const now = performance.now();
      const moving = this.rig.moving();
      this.rig.update(dt);
      const busy = this.forceBusy || moving || this.busyChecks.some((f) => f());
      // idle: redraw at a gentle pace (the sea still moves); busy: every frame
      if (!busy && this.dirty <= 0 && now - this.lastRender < 66) return;
      if (this.dirty > 0) this.dirty--;
      this.lastRender = now;
      const pxw = this.pxWorld();
      const h = this.rig.height;
      const far = this.rig.far();
      // realm colours: flat and strong from afar, only a hint close up (the border bands carry them)
      const s = far * far * (3 - 2 * far);
      const pol = Math.max(THREE.MathUtils.lerp(0.06, 0.8, s), this.dataFill ? 0.62 : 0);
      this.terrain.frame(t, far, pxw, this.terrain.uniforms.uSelected.value, this.terrain.uniforms.uHover.value, this.physical, pol);
      // the sky: clouds drifting on the wind (and their shadows), the hour of the day, the season
      const tu = this.terrain.uniforms;
      (tu.uWind.value as THREE.Vector2).addScaledVector(this.wind, dt);
      tu.uCloudShadow.value = THREE.MathUtils.lerp(0.1, 0.26, far);
      tu.uHour.value = this.hour;
      tu.uNightK.value = this.dayNight ? this.nightK : 0;
      tu.uWinter.value = this.winter;
      this.clouds.frame(this.rig.target.x, this.rig.target.y, h, WORLD_W, WORLD_H);
      this.terrain.updateLod(this.camera, this.canvas.clientHeight || window.innerHeight);
      for (const m of [this.borders.material, this.rivers.material]) {
        m.uniforms.uPx.value = pxw;
        m.uniforms.uFar.value = far;
        m.uniforms.uTime.value = t;
      }
      const fog = this.scene.fog as THREE.Fog;
      fog.near = h * 2.2;
      fog.far = h * 6 + 50;
      // keep the sun's shadow frustum on what the camera looks at
      const tx = this.rig.target.x, tz = this.rig.target.y;
      const span = Math.min(40, Math.max(3, h * 1.1));
      this.sun.position.set(tx - span * 0.55, span * 1.5, tz + span * 0.45);
      this.sun.target.position.set(tx, 0, tz);
      if (this.sun.castShadow) {
        const cam = this.sun.shadow.camera as THREE.OrthographicCamera;
        cam.left = -span; cam.right = span; cam.top = span; cam.bottom = -span;
        cam.near = 0.1; cam.far = span * 4;
        cam.updateProjectionMatrix();
        this.sun.shadow.needsUpdate = true;
      }
      for (const f of this.frameHooks) f(dt, t);
      this.renderTimed();
      this.renderMini(now);
      const ms = performance.now() - now;
      this.stats.cpu = ms;
      this.stats.calls = this.renderer.info.render.calls;
      this.stats.tris = this.renderer.info.render.triangles;
      if (busy) this.govern(Math.max(ms, now - lastFrame), now);
      lastFrame = now;
      fpsCount++;
      if (now - fpsT > 1000) {
        this.fps = Math.round((fpsCount * 1000) / (now - fpsT));
        fpsCount = 0;
        fpsT = now;
      }
    };
    loop();
  }

  stop() {
    this.running = false;
  }
}
