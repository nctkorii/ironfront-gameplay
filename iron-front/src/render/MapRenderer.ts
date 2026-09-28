import * as THREE from 'three';
import { WORLD_H, WORLD_W, worldToPx, wrapX, type MapData } from '../map/world';
import { groundAt, raycastGround } from './ground';
import { Terrain } from './terrain';
import { borderLayer, riverLayer } from './lines';

export interface PickResult {
  prov: number;
  px: number;
  py: number;
  world: THREE.Vector3;
}

/**
 * A map camera in the manner of Hearts of Iron: high over the world it looks straight down; coming down it tilts
 * towards the horizon so the land, cities and armies are seen at an angle. Zooming is quick and follows the cursor;
 * panning past the date line wraps around the world.
 */
export class CameraRig {
  target = new THREE.Vector2(0, 0);
  goalTarget = new THREE.Vector2(0, 0);
  height = 140;
  goalHeight = 140;
  readonly min = 1.4;
  readonly max = 320;
  private groundY = 0;
  constructor(public camera: THREE.PerspectiveCamera) {}

  tilt(h = this.height) {
    const t = (Math.log(h) - Math.log(this.min)) / (Math.log(this.max) - Math.log(this.min));
    return THREE.MathUtils.lerp(1.05, 0.1, THREE.MathUtils.clamp(t, 0, 1)); // radians from vertical
  }

  /** 0 close to the ground … 1 the strategic view. */
  far(h = this.height) {
    return THREE.MathUtils.clamp((Math.log(h) - Math.log(14)) / (Math.log(150) - Math.log(14)), 0, 1);
  }

  clampGoal() {
    this.goalHeight = THREE.MathUtils.clamp(this.goalHeight, this.min, this.max);
    this.goalTarget.y = THREE.MathUtils.clamp(this.goalTarget.y, -WORLD_H / 2 + 4, WORLD_H / 2 - 4);
  }

  /** Keep the camera on the central copy of the world (the neighbours are drawn either side). */
  private wrap() {
    if (Math.abs(this.target.x) > WORLD_W / 2) {
      const shift = wrapX(this.target.x) - this.target.x;
      this.target.x += shift;
      this.goalTarget.x += shift;
    }
  }

  update(dt: number) {
    const k = 1 - Math.exp(-dt * 14);
    this.target.lerp(this.goalTarget, k);
    this.height = Math.exp(THREE.MathUtils.lerp(Math.log(this.height), Math.log(this.goalHeight), k));
    this.wrap();
    this.groundY += (groundAt(this.target.x, this.target.y) - this.groundY) * (1 - Math.exp(-dt * 5));
    this.apply();
  }

  apply() {
    const t = this.tilt();
    const gy = this.groundY * THREE.MathUtils.clamp(1.4 - this.height / 30, 0, 1);
    this.camera.position.set(this.target.x, gy + this.height * Math.cos(t), this.target.y + this.height * Math.sin(t));
    this.camera.lookAt(this.target.x, gy, this.target.y);
    this.camera.near = Math.max(0.01, this.height * 0.02);
    this.camera.far = this.height * 5 + 80;
    this.camera.updateProjectionMatrix();
  }

  flyTo(x: number, z: number, h?: number) {
    this.goalTarget.set(x + Math.round((this.target.x - x) / WORLD_W) * WORLD_W, z);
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
  private raycaster = new THREE.Raycaster();
  private timer = new THREE.Timer();
  private frameHooks: ((dt: number, t: number) => void)[] = [];
  private running = false;

  constructor(public canvas: HTMLCanvasElement, public map: MapData) {
    this.renderer = new THREE.WebGLRenderer({ canvas, antialias: true, powerPreference: 'high-performance' });
    this.renderer.setPixelRatio(Math.min(window.devicePixelRatio, 2));
    this.renderer.outputColorSpace = THREE.SRGBColorSpace;
    this.renderer.toneMapping = THREE.ACESFilmicToneMapping;
    this.renderer.toneMappingExposure = 1.08;
    this.renderer.shadowMap.enabled = true;
    this.renderer.shadowMap.type = THREE.PCFSoftShadowMap;
    this.scene.background = new THREE.Color('#0b1620');
    this.scene.fog = new THREE.Fog('#8fa2b0', 100, 600);

    this.camera = new THREE.PerspectiveCamera(36, 1, 0.1, 2000);
    this.rig = new CameraRig(this.camera);

    const hemi = new THREE.HemisphereLight(0xdfe8f2, 0x3a3326, 1.05);
    this.scene.add(hemi);
    this.sun = new THREE.DirectionalLight(0xfff0dc, 2.5);
    this.sun.castShadow = true;
    this.sun.shadow.mapSize.set(2048, 2048);
    this.sun.shadow.bias = -0.0004;
    this.sun.shadow.normalBias = 0.02;
    this.scene.add(this.sun, this.sun.target);

    this.terrain = new Terrain(map);
    this.scene.add(this.terrain.group);
    this.rivers = riverLayer(map);
    this.scene.add(this.rivers.group);
    this.borders = borderLayer(map, this.terrain.provB);
    this.scene.add(this.borders.group);

    this.rig.apply();
    this.resize();
    window.addEventListener('resize', () => this.resize());
  }

  resize() {
    const w = this.canvas.clientWidth || window.innerWidth;
    const h = this.canvas.clientHeight || window.innerHeight;
    this.renderer.setSize(w, h, false);
    this.camera.aspect = w / h;
    this.camera.updateProjectionMatrix();
  }

  /** World units covered by one screen pixel at the view centre. */
  pxWorld() {
    const h = this.canvas.clientHeight || window.innerHeight;
    return (2 * this.rig.height * Math.tan(THREE.MathUtils.degToRad(this.camera.fov / 2))) / h;
  }

  setSelected(id: number) {
    this.terrain.uniforms.uSelected.value = id;
    this.borders.material.uniforms.uSelected.value = id;
  }

  setHover(id: number) {
    this.terrain.uniforms.uHover.value = id;
  }

  setPhysical(on: boolean) {
    this.physical = on;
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

  onFrame(fn: (dt: number, t: number) => void) {
    this.frameHooks.push(fn);
  }

  start() {
    if (this.running) return;
    this.running = true;
    const loop = () => {
      if (!this.running) return;
      requestAnimationFrame(loop);
      this.timer.update();
      const dt = Math.min(0.05, this.timer.getDelta());
      const t = this.timer.getElapsed();
      this.rig.update(dt);
      const pxw = this.pxWorld();
      const h = this.rig.height;
      const far = this.rig.far();
      // realm colours: flat and strong from afar, only a hint close up (the border bands carry them)
      const s = far * far * (3 - 2 * far);
      const pol = THREE.MathUtils.lerp(0.06, 0.8, s);
      this.terrain.frame(t, far, pxw, this.terrain.uniforms.uSelected.value, this.terrain.uniforms.uHover.value, this.physical, pol);
      for (const m of [this.borders.material, this.rivers.material]) {
        m.uniforms.uPx.value = pxw;
        m.uniforms.uFar.value = far;
        m.uniforms.uTime.value = t;
      }
      const fog = this.scene.fog as THREE.Fog;
      fog.near = h * 2.2;
      fog.far = h * 7 + 60;
      // keep the sun's shadow frustum on what the camera looks at
      const tx = this.rig.target.x, tz = this.rig.target.y;
      const span = Math.min(70, Math.max(3, h * 1.1));
      this.sun.position.set(tx - span * 0.55, span * 1.5, tz + span * 0.45);
      this.sun.target.position.set(tx, 0, tz);
      const cam = this.sun.shadow.camera as THREE.OrthographicCamera;
      cam.left = -span; cam.right = span; cam.top = span; cam.bottom = -span;
      cam.near = 0.1; cam.far = span * 4;
      cam.updateProjectionMatrix();
      this.sun.castShadow = h < 80;
      for (const f of this.frameHooks) f(dt, t);
      this.renderer.render(this.scene, this.camera);
    };
    loop();
  }

  stop() {
    this.running = false;
  }
}
