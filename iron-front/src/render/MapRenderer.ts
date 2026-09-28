import * as THREE from 'three';
import type { MapData } from '../map/generate';
import { MAP_W, MAP_H, WORLD_W, WORLD_H, WORLD_PER_PX, pxToWorld } from '../map/projection';
import { MAP_VERT, MAP_FRAG, BORDER_VERT, BORDER_FRAG } from './shaders';

export const PROV_TEX_W = 2048;

export interface PickResult {
  prov: number;
  px: number;
  py: number;
  world: THREE.Vector3;
}

/** Camera that looks at a point on the map; tilts more as it zooms in (HOI style). */
export class CameraRig {
  target = new THREE.Vector2(0, -20);
  height = 120;
  goalTarget = new THREE.Vector2(0, -20);
  goalHeight = 120;
  readonly min = 7;
  readonly max = 270;
  constructor(public camera: THREE.PerspectiveCamera) {}

  tilt(h = this.height) {
    const t = (Math.log(h) - Math.log(this.min)) / (Math.log(this.max) - Math.log(this.min));
    return THREE.MathUtils.lerp(0.95, 0.12, THREE.MathUtils.clamp(t, 0, 1)); // radians from vertical
  }

  clampGoal() {
    this.goalHeight = THREE.MathUtils.clamp(this.goalHeight, this.min, this.max);
    const halfW = WORLD_W / 2, halfH = WORLD_H / 2;
    this.goalTarget.x = THREE.MathUtils.clamp(this.goalTarget.x, -halfW, halfW);
    this.goalTarget.y = THREE.MathUtils.clamp(this.goalTarget.y, -halfH + 5, halfH - 5);
  }

  update(dt: number) {
    const k = 1 - Math.exp(-dt * 10);
    this.target.lerp(this.goalTarget, k);
    this.height += (this.goalHeight - this.height) * k;
    this.apply();
  }

  apply() {
    const t = this.tilt();
    this.camera.position.set(this.target.x, this.height * Math.cos(t), this.target.y + this.height * Math.sin(t));
    this.camera.lookAt(this.target.x, 0, this.target.y);
  }

  flyTo(x: number, z: number, h?: number) {
    this.goalTarget.set(x, z);
    if (h) this.goalHeight = h;
    this.clampGoal();
  }
}

export class MapRenderer {
  renderer: THREE.WebGLRenderer;
  scene = new THREE.Scene();
  camera: THREE.PerspectiveCamera;
  rig: CameraRig;
  map: MapData;
  provA: THREE.DataTexture;
  provB: THREE.DataTexture;
  provAData: Uint8Array;
  provBData: Uint8Array;
  mapMaterial: THREE.ShaderMaterial;
  borderMaterial: THREE.ShaderMaterial;
  sun: THREE.DirectionalLight;
  raycaster = new THREE.Raycaster();
  plane = new THREE.Plane(new THREE.Vector3(0, 1, 0), 0);
  private timer = new THREE.Timer();
  private frameHooks: ((dt: number, t: number) => void)[] = [];
  private running = false;
  private shadowPlane: THREE.Mesh;

  constructor(public canvas: HTMLCanvasElement, map: MapData) {
    this.map = map;
    this.renderer = new THREE.WebGLRenderer({ canvas, antialias: true, powerPreference: 'high-performance' });
    this.renderer.setPixelRatio(Math.min(window.devicePixelRatio, 2));
    this.renderer.outputColorSpace = THREE.SRGBColorSpace;
    this.renderer.shadowMap.enabled = true;
    this.renderer.shadowMap.type = THREE.PCFShadowMap;
    this.scene.background = new THREE.Color('#0b1520');

    this.camera = new THREE.PerspectiveCamera(38, 1, 0.5, 2000);
    this.rig = new CameraRig(this.camera);

    // lights
    const hemi = new THREE.HemisphereLight(0xdfe8ff, 0x3a3020, 1.1);
    this.scene.add(hemi);
    this.sun = new THREE.DirectionalLight(0xfff1dc, 2.2);
    this.sun.castShadow = true;
    this.sun.shadow.mapSize.set(2048, 2048);
    this.sun.shadow.bias = -0.0005;
    this.sun.shadow.normalBias = 0.02;
    this.scene.add(this.sun);
    this.scene.add(this.sun.target);

    // textures
    const idTex = new THREE.DataTexture(map.renderIds, MAP_W, MAP_H, THREE.RedIntegerFormat, THREE.UnsignedShortType);
    idTex.internalFormat = 'R16UI';
    idTex.magFilter = THREE.NearestFilter;
    idTex.minFilter = THREE.NearestFilter;
    idTex.generateMipmaps = false;
    idTex.needsUpdate = true;

    const coastTex = new THREE.DataTexture(map.coast, MAP_W, MAP_H, THREE.RGFormat, THREE.UnsignedByteType);
    coastTex.magFilter = THREE.LinearFilter;
    coastTex.minFilter = THREE.LinearMipmapLinearFilter;
    coastTex.generateMipmaps = true;
    coastTex.anisotropy = 4;
    coastTex.needsUpdate = true;

    const rows = Math.ceil(map.provinces.length / PROV_TEX_W);
    this.provAData = new Uint8Array(PROV_TEX_W * rows * 4);
    this.provBData = new Uint8Array(PROV_TEX_W * rows * 4);
    this.provA = new THREE.DataTexture(this.provAData, PROV_TEX_W, rows, THREE.RGBAFormat, THREE.UnsignedByteType);
    this.provB = new THREE.DataTexture(this.provBData, PROV_TEX_W, rows, THREE.RGBAFormat, THREE.UnsignedByteType);
    for (const t of [this.provA, this.provB]) {
      t.magFilter = THREE.NearestFilter;
      t.minFilter = THREE.NearestFilter;
      t.generateMipmaps = false;
      t.needsUpdate = true;
    }

    // map surface
    this.mapMaterial = new THREE.ShaderMaterial({
      glslVersion: THREE.GLSL3,
      vertexShader: MAP_VERT,
      fragmentShader: MAP_FRAG,
      uniforms: {
        uIds: { value: idTex },
        uCoast: { value: coastTex },
        uProvA: { value: this.provA },
        uProvB: { value: this.provB },
        uSelected: { value: 0 },
        uHover: { value: 0 },
        uTime: { value: 0 },
        uSize: { value: new THREE.Vector2(MAP_W, MAP_H) },
        uPxWorld: { value: 0.1 },
        uGrid: { value: MAP_W / 24 },
      },
    });
    const geo = new THREE.PlaneGeometry(WORLD_W, WORLD_H, 1, 1);
    geo.rotateX(-Math.PI / 2);
    const mapMesh = new THREE.Mesh(geo, this.mapMaterial);
    mapMesh.renderOrder = 0;
    this.scene.add(mapMesh);

    // shadow catcher slightly above the map
    this.shadowPlane = new THREE.Mesh(new THREE.PlaneGeometry(WORLD_W, WORLD_H).rotateX(-Math.PI / 2), new THREE.ShadowMaterial({ opacity: 0.28, depthWrite: false }));
    this.shadowPlane.position.y = 0.004;
    this.shadowPlane.receiveShadow = true;
    this.shadowPlane.renderOrder = 1;
    this.scene.add(this.shadowPlane);

    // borders
    this.borderMaterial = new THREE.ShaderMaterial({
      glslVersion: THREE.GLSL3,
      vertexShader: BORDER_VERT,
      fragmentShader: BORDER_FRAG,
      transparent: true,
      depthWrite: false,
      uniforms: {
        uProvB: { value: this.provB },
        uCountryW: { value: 0.08 },
        uProvW: { value: 0.03 },
        uSelected: { value: 0 },
        uProvAlpha: { value: 0.35 },
        uTime: { value: 0 },
      },
    });
    const borderMesh = new THREE.Mesh(buildBorderGeometry(map), this.borderMaterial);
    borderMesh.renderOrder = 2;
    borderMesh.frustumCulled = false;
    this.scene.add(borderMesh);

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

  /** World units covered by one screen pixel at the camera target. */
  pxWorld() {
    const dist = this.camera.position.distanceTo(new THREE.Vector3(this.rig.target.x, 0, this.rig.target.y));
    const h = this.canvas.clientHeight || window.innerHeight;
    return (2 * dist * Math.tan(THREE.MathUtils.degToRad(this.camera.fov / 2))) / h;
  }

  uploadProvinces() {
    this.provA.needsUpdate = true;
    this.provB.needsUpdate = true;
  }

  setSelected(id: number) {
    this.mapMaterial.uniforms.uSelected.value = id;
    this.borderMaterial.uniforms.uSelected.value = id;
  }

  setHover(id: number) {
    this.mapMaterial.uniforms.uHover.value = id;
  }

  pick(clientX: number, clientY: number): PickResult | null {
    const rect = this.canvas.getBoundingClientRect();
    const ndc = new THREE.Vector2(((clientX - rect.left) / rect.width) * 2 - 1, -((clientY - rect.top) / rect.height) * 2 + 1);
    this.raycaster.setFromCamera(ndc, this.camera);
    const hit = new THREE.Vector3();
    if (!this.raycaster.ray.intersectPlane(this.plane, hit)) return null;
    const px = (hit.x + WORLD_W / 2) / WORLD_PER_PX;
    const py = (hit.z + WORLD_H / 2) / WORLD_PER_PX;
    if (px < 0 || py < 0 || px >= MAP_W || py >= MAP_H) return { prov: 0, px, py, world: hit };
    const i = Math.floor(py) * MAP_W + Math.floor(px);
    return { prov: this.map.land[i] ? this.map.ids[i] : 0, px, py, world: hit };
  }

  worldOf(px: number, py: number, y = 0) {
    const [x, z] = pxToWorld(px, py);
    return new THREE.Vector3(x, y, z);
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
      this.mapMaterial.uniforms.uTime.value = t;
      this.mapMaterial.uniforms.uPxWorld.value = pxw;
      this.borderMaterial.uniforms.uTime.value = t;
      this.borderMaterial.uniforms.uCountryW.value = Math.max(0.05, pxw * 1.6);
      this.borderMaterial.uniforms.uProvW.value = Math.max(0.014, pxw * 0.6);
      const h = this.rig.height;
      this.borderMaterial.uniforms.uProvAlpha.value = THREE.MathUtils.clamp(1 - (h - 40) / 140, 0, 1) * 0.42;
      // keep the shadow frustum around what the camera looks at
      const tx = this.rig.target.x, tz = this.rig.target.y;
      const span = Math.min(80, Math.max(12, h * 0.9));
      this.sun.position.set(tx - span * 0.6, span * 1.4, tz + span * 0.35);
      this.sun.target.position.set(tx, 0, tz);
      const cam = this.sun.shadow.camera as THREE.OrthographicCamera;
      cam.left = -span;
      cam.right = span;
      cam.top = span;
      cam.bottom = -span;
      cam.near = 1;
      cam.far = span * 4;
      cam.updateProjectionMatrix();
      this.sun.castShadow = h < 90;
      for (const f of this.frameHooks) f(dt, t);
      this.renderer.render(this.scene, this.camera);
    };
    loop();
  }

  stop() {
    this.running = false;
  }
}

function buildBorderGeometry(map: MapData): THREE.BufferGeometry {
  let verts = 0, quads = 0;
  for (const b of map.borders) {
    const n = b.pts.length / 2;
    verts += n * 2;
    quads += n - 1;
  }
  const pos = new Float32Array(verts * 3);
  const nrm = new Float32Array(verts * 2);
  const side = new Float32Array(verts);
  const prov = new Float32Array(verts * 2);
  const index = new Uint32Array(quads * 6);
  let v = 0, q = 0;
  const y = 0.012;
  for (const b of map.borders) {
    const pts = b.pts;
    const n = pts.length / 2;
    const base = v;
    for (let i = 0; i < n; i++) {
      const x = pts[i * 2] * WORLD_PER_PX - WORLD_W / 2;
      const z = pts[i * 2 + 1] * WORLD_PER_PX - WORLD_H / 2;
      // miter normal
      const pi = Math.max(0, i - 1), ni = Math.min(n - 1, i + 1);
      let dx1 = pts[i * 2] - pts[pi * 2], dz1 = pts[i * 2 + 1] - pts[pi * 2 + 1];
      let dx2 = pts[ni * 2] - pts[i * 2], dz2 = pts[ni * 2 + 1] - pts[i * 2 + 1];
      const l1 = Math.hypot(dx1, dz1) || 1, l2 = Math.hypot(dx2, dz2) || 1;
      dx1 /= l1; dz1 /= l1; dx2 /= l2; dz2 /= l2;
      if (i === 0) { dx1 = dx2; dz1 = dz2; }
      if (i === n - 1) { dx2 = dx1; dz2 = dz1; }
      let tx = dx1 + dx2, tz = dz1 + dz2;
      const tl = Math.hypot(tx, tz) || 1;
      tx /= tl; tz /= tl;
      let nx = -tz, nz = tx;
      const dot = nx * -dz1 + nz * dx1;
      const scale = 1 / Math.max(0.5, Math.abs(dot) || 1);
      nx *= scale; nz *= scale;
      for (const s of [-1, 1]) {
        pos[v * 3] = x;
        pos[v * 3 + 1] = y;
        pos[v * 3 + 2] = z;
        nrm[v * 2] = nx;
        nrm[v * 2 + 1] = nz;
        side[v] = s;
        prov[v * 2] = b.a;
        prov[v * 2 + 1] = b.b;
        v++;
      }
    }
    for (let i = 0; i < n - 1; i++) {
      const a = base + i * 2;
      // counter-clockwise seen from above
      index[q++] = a;
      index[q++] = a + 1;
      index[q++] = a + 2;
      index[q++] = a + 1;
      index[q++] = a + 3;
      index[q++] = a + 2;
    }
  }
  const g = new THREE.BufferGeometry();
  g.setAttribute('position', new THREE.BufferAttribute(pos, 3));
  g.setAttribute('aNormal', new THREE.BufferAttribute(nrm, 2));
  g.setAttribute('aSide', new THREE.BufferAttribute(side, 1));
  g.setAttribute('aProv', new THREE.BufferAttribute(prov, 2));
  g.setIndex(new THREE.BufferAttribute(index, 1));
  return g;
}
