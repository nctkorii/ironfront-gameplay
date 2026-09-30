// Build mode (B): the rest of the interface stands aside for the map. Along the top, the province being built in (or
// the prompt to choose one) and the construction slots; along the bottom, the builder's tray — five categories of
// buildings, each card a picture of its 3D model with its price and time, or what stands in its way. Pick a card,
// then place it on the map (city works: click the town); R turns it, right-click puts it down; right-click a
// building on the map to pull it down.
import { useEffect, useState } from 'preact/hooks';
import * as THREE from 'three';
import { store, useStore, provName } from '../app/store';
import { enterBuildMode, pickBuildItem, refreshBuildOptions } from '../app/controller';
import type { StructureDef } from '../types';
import { structureGeometry } from '../render/structures';
import { Icon } from './icons';
import { money, plural } from './fmt';

const CATS: StructureDef['cat'][] = ['City', 'Industry', 'Military', 'Naval', 'Infrastructure'];
const CAT_ICON: Record<string, string> = { City: 'build', Industry: 'factory', Military: 'fort', Naval: 'ship', Infrastructure: 'rail' };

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

export function BuildMode() {
  const s = useStore();
  const v = s.v!;
  const b = s.ui.build!;
  const defs = s.cat?.structureDefs ?? [];
  const [cat, setCat] = useState<StructureDef['cat']>('Industry');
  const opts = s.ui.buildOptions?.prov === b.prov ? s.ui.buildOptions : null;
  useEffect(() => { if (!opts && b.prov > 0) void refreshBuildOptions(); }, [b.prov, !!opts]);
  const inProv = (v.structures ?? []).filter((x) => x.prov === b.prov && x.owner === v.player);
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
      <div class="cmd-plate build-tray">
        <div class="bt-tabs">
          {CATS.map((c) => (
            <button class={`bt-tab ${cat === c ? 'on' : ''}`} onClick={() => setCat(c)}>
              <Icon name={CAT_ICON[c]} size={15} /> {c}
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
        </div>
      </div>
    </>
  );
}
