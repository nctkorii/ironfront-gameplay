// The 3D pilot's viewer (?stands=view): the Blender-made stand of four Beiyang infantrymen on a turntable, drawn by
// three.js as the game draws it (vertex colours, Lambert shading), with its four levels of detail to switch between —
// or chosen by distance, as on the map — and what it costs: triangles, draw calls, frame time.
import * as THREE from 'three';
import { OrbitControls } from 'three/examples/jsm/controls/OrbitControls.js';
import { LOD_PX, loadStand, standMaterial, triangles } from './stands';

export async function openStandView() {
  const wrap = document.createElement('div');
  wrap.className = 'stand-view';
  wrap.innerHTML = `<canvas></canvas>
    <div class="sv-bar">
      <b>Beiyang infantry, 1912 — 3D pilot</b>
      <span class="sv-lods"></span>
      <label><input type="checkbox" class="sv-spin" checked> Turntable</label>
      <button class="btn small ghost sv-close">Close</button>
    </div>
    <div class="sv-stats">Loading…</div>`;
  document.body.appendChild(wrap);
  const canvas = wrap.querySelector('canvas')!;
  const stats = wrap.querySelector('.sv-stats') as HTMLDivElement;
  const renderer = new THREE.WebGLRenderer({ canvas, antialias: true });
  renderer.setPixelRatio(Math.min(2, window.devicePixelRatio));
  const scene = new THREE.Scene();
  scene.background = new THREE.Color('#1c2227');
  scene.add(new THREE.HemisphereLight('#dfe8f0', '#3a3026', 1.3));
  const sun = new THREE.DirectionalLight('#fff3dc', 2.4);
  sun.position.set(3, 6, 4);
  scene.add(sun);
  const cam = new THREE.PerspectiveCamera(35, 1, 0.05, 200);
  cam.position.set(3.4, 2.1, 4.8);
  const controls = new OrbitControls(cam, canvas);
  controls.target.set(0, 0.95, 0);
  controls.enableDamping = true;
  const ground = new THREE.Mesh(new THREE.CircleGeometry(12, 64), new THREE.MeshLambertMaterial({ color: '#34362b' }));
  ground.rotation.x = -Math.PI / 2;
  ground.position.y = -0.11;
  scene.add(ground);
  const t0 = performance.now();
  const [far, near] = await Promise.all([loadStand('infantry_stand.glb'), loadStand('infantry_stand_lod0.glb')]);
  const loadMs = Math.round(performance.now() - t0);
  const mat = standMaterial();
  const group = new THREE.Group();
  scene.add(group);
  const meshes = [0, 1, 2, 3].map((k) => {
    const g = (k === 0 ? near : far).geos.get(`stand_lod${k}`)!;
    const m = new THREE.Mesh(g, mat);
    m.visible = false;
    group.add(m);
    return m;
  });
  let choice: number | 'auto' = 'auto';
  const lodsEl = wrap.querySelector('.sv-lods')!;
  for (const c of ['auto', 0, 1, 2, 3] as const) {
    const b = document.createElement('button');
    b.className = 'btn small ghost';
    b.textContent = c === 'auto' ? 'Auto' : `LOD${c}`;
    b.dataset.tip = c === 'auto' ? 'Chosen by distance, as on the map (by the stand\'s height on screen)' : `${triangles(meshes[c].geometry).toLocaleString()} triangles`;
    b.onclick = () => { choice = c; lodsEl.querySelectorAll('button').forEach((x) => x.classList.toggle('on', x === b)); };
    if (c === 'auto') b.classList.add('on');
    lodsEl.appendChild(b);
  }
  let open = true;
  (wrap.querySelector('.sv-close') as HTMLButtonElement).onclick = () => { open = false; renderer.dispose(); wrap.remove(); };
  const spin = wrap.querySelector('.sv-spin') as HTMLInputElement;
  const times: number[] = [];
  let last = performance.now();
  const kb = (b: number) => `${Math.round(b / 1024)} KB`;
  const loop = () => {
    if (!open) return;
    const now = performance.now();
    times.push(now - last);
    if (times.length > 120) times.shift();
    last = now;
    const w = canvas.clientWidth, h = canvas.clientHeight;
    if (canvas.width !== Math.round(w * renderer.getPixelRatio()) || canvas.height !== Math.round(h * renderer.getPixelRatio())) {
      renderer.setSize(w, h, false);
      cam.aspect = w / Math.max(1, h);
      cam.updateProjectionMatrix();
    }
    if (spin.checked) group.rotation.y += 0.004;
    controls.update();
    // (the stand is 2.5 m to the top of the flag)
    const px = (2.5 * h) / (2 * Math.tan(THREE.MathUtils.degToRad(cam.fov / 2)) * cam.position.distanceTo(controls.target));
    const lod = choice === 'auto' ? (px >= LOD_PX[0] ? 0 : px >= LOD_PX[1] ? 1 : px >= LOD_PX[2] ? 2 : 3) : choice;
    meshes.forEach((m, i) => (m.visible = i === lod));
    renderer.render(scene, cam);
    const avg = times.reduce((a, b) => a + b, 0) / times.length;
    stats.textContent = `LOD${lod} · ${renderer.info.render.triangles.toLocaleString()} triangles · ${renderer.info.render.calls} draw calls · ${avg.toFixed(1)} ms/frame · `
      + `stand ${Math.round(px)} px tall · files ${kb(far.bytes)} + ${kb(near.bytes)} (loaded in ${loadMs} ms)`;
    requestAnimationFrame(loop);
  };
  requestAnimationFrame(loop);
  (window as any).__standView = { meshes, renderer, cam, controls, setLod: (c: number | 'auto') => (choice = c) };
}
