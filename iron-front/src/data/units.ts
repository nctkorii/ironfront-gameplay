import type { AirType, BuildKind, ShipType, UnitType } from '../game/types';

export interface LandUnitDef {
  type: UnitType;
  name: string;
  short: string;
  industry: number;
  money: number;
  manpower: number; // thousands
  months: number;
  upkeep: number; // money / month
  oil: number; // oil / month
  atk: number;
  def: number;
  move: number;
  tech?: string;
  desc: string;
}

export const LAND_UNITS: Record<UnitType, LandUnitDef> = {
  inf: { type: 'inf', name: 'Infantry', short: 'INF', industry: 12, money: 10, manpower: 20, months: 2, upkeep: 0.5, oil: 0, atk: 4, def: 5, move: 1, desc: 'The backbone of every army. Cheap, sturdy and good at holding ground.' },
  cav: { type: 'cav', name: 'Cavalry', short: 'CAV', industry: 14, money: 14, manpower: 15, months: 2, upkeep: 0.7, oil: 0, atk: 5, def: 3, move: 2, desc: 'Fast and dashing — until it meets a machine gun.' },
  art: { type: 'art', name: 'Artillery', short: 'ART', industry: 20, money: 16, manpower: 10, months: 3, upkeep: 0.8, oil: 0, atk: 7, def: 3, move: 1, desc: 'Breaks fortifications and entrenched defenders. Weak on its own.' },
  tank: { type: 'tank', name: 'Armor', short: 'ARM', industry: 40, money: 30, manpower: 10, months: 4, upkeep: 1.5, oil: 1, atk: 12, def: 5, move: 2, tech: 'tanks', desc: 'Punches through trenches and exploits breakthroughs. Needs oil.' },
  mot: { type: 'mot', name: 'Motorized', short: 'MOT', industry: 28, money: 20, manpower: 20, months: 3, upkeep: 1.0, oil: 0.5, atk: 6, def: 6, move: 2, tech: 'motorization', desc: 'Truck-borne infantry that keeps pace with the tanks. Needs oil.' },
};

export interface ShipDef {
  type: ShipType;
  name: string;
  industry: number;
  money: number;
  months: number;
  upkeep: number;
  oil: number;
  power: number;
  raid: number;
  tech?: string;
  desc: string;
}

export const SHIPS: Record<ShipType, ShipDef> = {
  bb: { type: 'bb', name: 'Battleship', industry: 90, money: 60, months: 18, upkeep: 0.5, oil: 0.3, power: 10, raid: 0, desc: 'Capital ships decide who rules the waves — and who gets blockaded.' },
  cr: { type: 'cr', name: 'Cruiser', industry: 30, money: 20, months: 8, upkeep: 0.15, oil: 0.1, power: 3, raid: 1, desc: 'Escorts convoys, hunts raiders and protects troop transports.' },
  sub: { type: 'sub', name: 'Submarine', industry: 14, money: 8, months: 5, upkeep: 0.1, oil: 0, power: 0.5, raid: 3, tech: 'submarines', desc: 'Strangles enemy trade. Does little against battle fleets.' },
  cv: { type: 'cv', name: 'Carrier', industry: 110, money: 70, months: 20, upkeep: 0.8, oil: 0.5, power: 14, raid: 1, tech: 'naval_aviation', desc: 'Projects air power across the oceans.' },
};

export interface AirDef {
  type: AirType;
  name: string;
  industry: number;
  money: number;
  months: number;
  upkeep: number;
  oil: number;
  power: number;
  tech: string;
  desc: string;
}

export const AIRCRAFT: Record<AirType, AirDef> = {
  ftr: { type: 'ftr', name: 'Fighter Wing', industry: 16, money: 8, months: 2, upkeep: 0.3, oil: 0.2, power: 1, tech: 'fighters', desc: 'Wins air superiority, boosting every battle your armies fight.' },
  bmb: { type: 'bmb', name: 'Bomber Wing', industry: 24, money: 12, months: 3, upkeep: 0.4, oil: 0.3, power: 1.5, tech: 'bombers', desc: 'Adds weight to air superiority and bombs enemy industry.' },
};

export function buildCost(kind: BuildKind): { industry: number; money: number; manpower: number; months: number; name: string; tech?: string } {
  if (kind in LAND_UNITS) {
    const d = LAND_UNITS[kind as UnitType];
    return { industry: d.industry, money: d.money, manpower: d.manpower, months: d.months, name: d.name, tech: d.tech };
  }
  if (kind in SHIPS) {
    const d = SHIPS[kind as ShipType];
    return { industry: d.industry, money: d.money, manpower: 0, months: d.months, name: d.name, tech: d.tech };
  }
  const d = AIRCRAFT[kind as AirType];
  return { industry: d.industry, money: d.money, manpower: 2, months: d.months, name: d.name, tech: d.tech };
}

export const TERRAIN_DEF: Record<string, number> = { P: 1, F: 1.15, H: 1.25, M: 1.5, D: 1, J: 1.3, S: 1.2, T: 1 };
export const TERRAIN_MOVE: Record<string, number> = { P: 1, F: 1, H: 1, M: 2, D: 1, J: 2, S: 2, T: 1 };
