// Build mode (B): the interface stands aside for the map and a builder's tray. (Filled in by the build-mode work.)
import { store, useStore } from '../app/store';
import { Icon } from './icons';

export function BuildMode() {
  useStore();
  return (
    <div class="build-banner cmd-plate">
      <span>Build mode</span>
      <button onClick={() => store.set({ build: null })}><Icon name="close" size={14} /> Leave (B)</button>
    </div>
  );
}
