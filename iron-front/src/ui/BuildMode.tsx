// Build mode (B): the rest of the interface stands aside for the map. Along the top, the province being built in (or
// the prompt to choose one) and the construction slots; along the bottom, the builder's tray — five categories of
// buildings, each card a picture of its 3D model with its price and time, or what stands in its way. Pick a card,
// then place it on the map (city works: click the town); R turns it, right-click puts it down; right-click a
// building on the map to pull it down.
import { useEffect, useState } from 'preact/hooks';
import * as THREE from 'three';
import { store, useStore, provName } from '../app/store';
import { buildRoad, enterBuildMode, pickBuildItem, pickRoadTool, refreshBuildOptions, undoDrawPoint } from '../app/controller';
import type { StructureDef } from '../types';
import { structureGeometry } from '../render/structures';
import { Icon } from './icons';
import { money, plural } from './fmt';

/** The tray's tabs: roads and railways (drawn on the map, any shape) first, then the buildings by category. */
type TrayCat = StructureDef['cat'] | 'Roads';
const CATS: TrayCat[] = ['Roads', 'City', 'Industry', 'Military', 'Naval', 'Infrastructure'];
const CAT_ICON: Record<string, string> = { Roads: 'road', City: 'build', Industry: 'factory', Military: 'fort', Naval: 'ship', Infrastructure: 'rail' };
const CAT_NAME: Record<string, string> = { Roads: 'Roads & Railways' };

/** Pictures of the models for the tray, rendered once with a small renderer of their own. */
const thumbs = new Map<string, string>();
function thumbnail(kind: string): string | null {
  if (thumbs.has(kind)) return thumbs.get(kind)!;
  const geo = structureGeometry(kind);
  if (!geo) return null;
  const canvas = document.createElement('canvas');
  canvas.width = 220; canvas.height = 120;
  const r = new THREE.WebGLRenderer({ canvas, antialias: true, alpha: true, preserveDrawingBuffer: true });
  const scene = new THREE.Scene();
  scene.add(new THREE.HemisphereLight('#fff4dc', '#40382c', 1.6));
  const sun = new THREE.DirectionalLight('#fff0d0', 1.6);
  sun.position.set(40, 60, 30);
  scene.add(sun);
  const mesh = new THREE.Mesh(geo, new THREE.MeshStandardMaterial({ vertexColors: true, roughness: 0.85 }));
  scene.add(mesh);
  const ground = new THREE.Mesh(new THREE.CircleGeometry(60, 32).rotateX(-Math.PI / 2), new THREE.MeshStandardMaterial({ color: '#6e6a50', roughness: 1 }));
  scene.add(ground);
  const rad = geo.boundingSphere?.radius ?? 30;
  const cam = new THREE.PerspectiveCamera(30, 220 / 120, 1, 1000);
  cam.position.set(rad * 1.6, rad * 1.25, rad * 2.1);
  cam.lookAt(0, rad * 0.25, 0);
  r.render(scene, cam);
  const url = canvas.toDataURL('image/png');
  r.dispose();
  r.forceContextLoss();
  thumbs.set(kind, url);
  return url;
}

/** Roads and railways in the Infrastructure tray: kind, level, and a painted strip of it for the card. */
const LINES: { kind: 'road' | 'rail'; level: number; name: string; desc: string }[] = [
  { kind: 'road', level: 1, name: 'Dirt track', desc: 'A graded earth track: cheap and quick, slow in the wet' },
  { kind: 'road', level: 2, name: 'Paved road', desc: 'A metalled road: columns and lorries move at full pace in any weather' },
  { kind: 'road', level: 3, name: 'Highway', desc: 'A wide motor road: the fastest way for motorised forces and trade' },
  { kind: 'rail', level: 1, name: 'Railway', desc: 'A single-track line: troops and freight at rail speed' },
  { kind: 'rail', level: 2, name: 'Double track', desc: 'A double-track main line: far more trains, far more supply' },
];

function lineThumb(kind: 'road' | 'rail', level: number): string {
  const key = `line:${kind}:${level}`;
  if (thumbs.has(key)) return thumbs.get(key)!;
  const c = document.createElement('canvas');
  c.width = 220; c.height = 120;
  const g = c.getContext('2d')!;
  const sky = g.createLinearGradient(0, 0, 0, 120);
  sky.addColorStop(0, '#6f7a55'); sky.addColorStop(1, '#4a5236');
  g.fillStyle = sky; g.fillRect(0, 0, 220, 120);
  for (let i = 0; i < 90; i++) { g.fillStyle = `rgba(${30 + (i * 37) % 40}, ${50 + (i * 53) % 40}, 20, 0.25)`; g.fillRect((i * 97) % 220, (i * 61) % 120, 6, 3); }
  // the line sweeping from the foreground into the distance
  const path = () => { g.beginPath(); g.moveTo(40, 130); g.bezierCurveTo(90, 80, 150, 70, 230, 22); };
  const w = kind === 'rail' ? (level === 2 ? 30 : 20) : [0, 14, 18, 30][level];
  g.lineCap = 'butt';
  if (kind === 'road') {
    path(); g.strokeStyle = level === 1 ? '#8a6b44' : '#3b3d3f'; g.lineWidth = w + 6; g.stroke();
    path(); g.strokeStyle = level === 1 ? '#a88558' : '#55585b'; g.lineWidth = w; g.stroke();
    if (level >= 2) { path(); g.setLineDash([9, 9]); g.strokeStyle = '#e8e0c0'; g.lineWidth = 1.6; g.stroke(); g.setLineDash([]); }
    if (level === 3) { g.save(); g.translate(0, -7); path(); g.setLineDash([9, 9]); g.strokeStyle = '#e8e0c0'; g.lineWidth = 1.2; g.stroke(); g.restore(); g.setLineDash([]); }
  } else {
    path(); g.strokeStyle = '#6d6453'; g.lineWidth = w + 8; g.stroke();
    const track = (dy: number) => {
      g.save(); g.translate(0, dy);
      path(); g.setLineDash([2.5, 4]); g.strokeStyle = '#3a2a1a'; g.lineWidth = 12; g.stroke(); g.setLineDash([]);
      for (const o of [-3.5, 3.5]) { g.save(); g.translate(0, o); path(); g.strokeStyle = '#c9ccd0'; g.lineWidth = 1.4; g.stroke(); g.restore(); }
      g.restore();
    };
    if (level === 2) { track(-7); track(7); } else track(0);
  }
  const url = c.toDataURL('image/png');
  thumbs.set(key, url);
  return url;
}

export function BuildMode() {
  const s = useStore();
  const v = s.v!;
  const b = s.ui.build!;
  const defs = s.cat?.structureDefs ?? [];
  const [cat, setCat] = useState<TrayCat>(s.ui.roads.build ? 'Roads' : 'Industry');
  const opts = s.ui.buildOptions?.prov === b.prov ? s.ui.buildOptions : null;
  useEffect(() => { if (!opts && b.prov > 0) void refreshBuildOptions(); }, [b.prov, !!opts]);
  const inProv = (v.structures ?? []).filter((x) => x.prov === b.prov && x.owner === v.player);
  const rt = s.ui.roads.build, q = s.ui.roads.quote, drawing = !!s.ui.roads.draw?.pts.length;
  const tool = rt ? LINES.find((l) => l.kind === rt.kind && l.level === rt.level) : null;
  if (tool) {
    return (
      <>
        <div class="cmd-plate build-banner">
          <div class="bb-title">Build mode — {tool.name}</div>
          <div class="bb-sub">Click to set points (each stretch curves on from the last) · press and drag for a straight stretch · the line is drawn gently to easier ground and snaps to towns</div>
          <div class="bb-slots">
            {!drawing ? 'Click where the line should begin'
              : q?.error ? <span class="bad">{q.error}</span>
              : q ? `${Math.round(q.km)} km · ${money(q.cost)} · ${plural(q.months, 'month')}` : 'Surveying…'}
          </div>
          <div class="bb-actions">
            <button disabled={!drawing} onClick={() => undoDrawPoint()} data-tip="Take back the last stretch (Backspace)">Undo</button>
            <button class="go" disabled={!q || !!q.error || !drawing} onClick={() => buildRoad()} data-tip="Start construction (Enter)">Build</button>
          </div>
          <button class="bb-leave" onClick={() => pickRoadTool(rt!.kind, rt!.level)} data-tip="Put the tool down (right-click with nothing drawn)"><Icon name="close" size={14} /> Done</button>
        </div>
        {tray()}
      </>
    );
  }
  return (
    <>
      <div class="cmd-plate build-banner">
        <div class="bb-title">{b.prov ? `Build mode — ${provName(b.prov)}` : 'Build mode'}</div>
        <div class="bb-sub">
          {!b.prov ? 'Click one of our provinces to build in it'
            : b.item ? 'Place within the province · not on water or mountains · R to turn · right-click to put it down'
            : 'Choose a building below · right-click a building on the map to pull it down · click another province to move'}
        </div>
        {opts && <div class="bb-slots" data-tip="Construction slots in use (factories, forts, harbours and placed buildings share them; more come with a larger economy)">{opts.busy}/{opts.slots} slots · {plural(inProv.length, 'building')} here</div>}
        <button class="bb-leave" onClick={() => enterBuildMode()} data-tip="Leave build mode (B or Esc)"><Icon name="close" size={14} /> Leave</button>
      </div>
      {tray()}
    </>
  );

  function tray() {
    return (
      <div class="cmd-plate build-tray">
        <div class="bt-tabs">
          {CATS.map((c) => (
            <button class={`bt-tab ${cat === c ? 'on' : ''}`} onClick={() => setCat(c)}>
              <Icon name={CAT_ICON[c]} size={15} /> {CAT_NAME[c] ?? c}
            </button>
          ))}
          <span class="bt-money">Treasury {money(v.me!.treasury)}</span>
        </div>
        <div class="bt-cards" key={cat}>
          {defs.filter((d) => d.cat === cat).map((d) => {
            const o = opts?.options.find((x) => x.id === d.id);
            const err = !b.prov ? 'Choose a province first' : o?.err ?? null;
            const pic = thumbnail(d.id);
            return (
              <button
                class={`bt-card ${b.item === d.id ? 'on' : ''} ${err ? 'blocked' : ''}`}
                onClick={() => { if (!err) pickBuildItem(d.id); else store.toast(err, 'bad'); }}
                data-tip={`${d.name}\n${d.desc}${o ? `\nCost ${money(o.cost)} · ${plural(d.months, 'month')}` : ''}${d.city ? '\nBuilt by clicking the town itself' : d.coast ? '\nMust stand on the shore' : ''}${err ? `\n⚠ ${err}` : ''}`}
              >
                <span class="bt-pic">{pic ? <img src={pic} alt="" /> : <Icon name={d.city ? 'build' : 'factory'} size={34} />}</span>
                <span class="bt-name">{d.name}</span>
                <span class="bt-cost">{err ? <i>{err}</i> : o ? `${money(o.cost)} · ${d.months} mo` : '…'}</span>
              </button>
            );
          })}
          {cat === 'Roads' && LINES.map((l) => {
            return (
              <button
                class={`bt-card ${rt && rt.kind === l.kind && rt.level === l.level ? 'on' : ''}`}
                onClick={() => pickRoadTool(l.kind, l.level)}
                data-tip={`${l.name}\n${l.desc}\nDraw it on the map; its cost and time show as you go`}
              >
                <span class="bt-pic"><img src={lineThumb(l.kind, l.level)} alt="" /></span>
                <span class="bt-name">{l.name}</span>
                <span class="bt-cost">priced per km, drawn on the map</span>
              </button>
            );
          })}
        </div>
      </div>
    );
  }
}
