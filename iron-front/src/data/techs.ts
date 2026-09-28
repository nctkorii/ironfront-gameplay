import type { Mods } from '../game/types';

export type TechCategory = 'industry' | 'infantry' | 'artillery' | 'armor' | 'air' | 'naval' | 'doctrine';

export interface TechDef {
  id: string;
  name: string;
  cat: TechCategory;
  year: number;
  req?: string[];
  effects: Partial<Mods>;
  unlock?: string;
  desc: string;
}

export const TECH_CATEGORIES: { id: TechCategory; name: string }[] = [
  { id: 'industry', name: 'Industry' },
  { id: 'infantry', name: 'Infantry' },
  { id: 'artillery', name: 'Artillery' },
  { id: 'armor', name: 'Armor & Motor' },
  { id: 'air', name: 'Aviation' },
  { id: 'naval', name: 'Naval' },
  { id: 'doctrine', name: 'Doctrine' },
];

export const TECHS: TechDef[] = [
  // industry & economy
  { id: 'railways', name: 'Railway Networks', cat: 'industry', year: 1890, effects: { construction: 0.1 }, desc: 'Faster construction and better logistics.' },
  { id: 'electrification', name: 'Electrification', cat: 'industry', year: 1900, req: ['railways'], effects: { industry: 0.1 }, desc: 'Electric power transforms the factory floor.' },
  { id: 'steel', name: 'Open-Hearth Steel', cat: 'industry', year: 1905, req: ['electrification'], effects: { industry: 0.1, construction: 0.1 }, desc: 'Cheaper, stronger steel for every industry.' },
  { id: 'radio', name: 'Wireless Telegraphy', cat: 'industry', year: 1910, req: ['electrification'], effects: { research: 0.1, def: 0.03 }, desc: 'Faster communication for scientists and generals alike.' },
  { id: 'assembly_line', name: 'Assembly Lines', cat: 'industry', year: 1913, req: ['steel'], effects: { industry: 0.15 }, desc: 'Mass production of standardised parts.' },
  { id: 'mass_production', name: 'Mass Production', cat: 'industry', year: 1920, req: ['assembly_line'], effects: { industry: 0.15 }, desc: 'Scientific management squeezes more from every factory.' },
  { id: 'mechanized_farming', name: 'Mechanised Farming', cat: 'industry', year: 1925, req: ['assembly_line'], effects: { money: 0.1, manpower: 0.1 }, desc: 'Tractors free millions of farmhands for factories and armies.' },
  { id: 'synthetic_oil', name: 'Synthetic Oil', cat: 'industry', year: 1932, req: ['mass_production'], effects: { oil: 0.12 }, desc: 'Turn coal into fuel — oil production scales with industry.' },
  { id: 'modern_industry', name: 'Modern Industry', cat: 'industry', year: 1938, req: ['mass_production'], effects: { industry: 0.2 }, desc: 'Machine tools, alloys and electrical grids at national scale.' },
  { id: 'computing', name: 'Electromechanical Computing', cat: 'industry', year: 1940, req: ['modern_industry', 'radio'], effects: { research: 0.15 }, desc: 'Calculating machines accelerate every field of research.' },
  // infantry
  { id: 'bolt_action', name: 'Bolt-Action Rifles', cat: 'infantry', year: 1895, effects: { atk_inf: 0.1, def_inf: 0.1 }, desc: 'Smokeless powder and magazine rifles.' },
  { id: 'machine_guns', name: 'Machine Guns', cat: 'infantry', year: 1905, req: ['bolt_action'], effects: { def_inf: 0.2, entrench: 0.15 }, desc: 'Defensive firepower that makes frontal assaults suicidal.' },
  { id: 'trench_warfare', name: 'Trench Systems', cat: 'infantry', year: 1914, req: ['machine_guns'], effects: { entrench: 0.15, def_inf: 0.1 }, desc: 'Deep trench lines, barbed wire and dugouts.' },
  { id: 'stormtroopers', name: 'Infiltration Tactics', cat: 'infantry', year: 1917, req: ['trench_warfare'], effects: { atk_inf: 0.25, breakthrough: 1 }, desc: 'Small assault groups bypass strongpoints. Ignores one level of enemy entrenchment.' },
  { id: 'semi_auto', name: 'Semi-Automatic Rifles', cat: 'infantry', year: 1936, req: ['stormtroopers'], effects: { atk_inf: 0.2, def_inf: 0.2 }, desc: 'Every rifleman fires faster.' },
  { id: 'infantry_support', name: 'Support Weapons', cat: 'infantry', year: 1940, req: ['semi_auto'], effects: { atk_inf: 0.1, def_inf: 0.15 }, desc: 'Mortars, anti-tank guns and submachine guns at company level.' },
  // artillery
  { id: 'quick_firing', name: 'Quick-Firing Guns', cat: 'artillery', year: 1897, effects: { atk_art: 0.15 }, desc: 'Recoil mechanisms let field guns fire rapidly.' },
  { id: 'heavy_artillery', name: 'Heavy Artillery', cat: 'artillery', year: 1908, req: ['quick_firing'], effects: { atk_art: 0.25 }, desc: 'Siege howitzers that crack concrete forts.' },
  { id: 'indirect_fire', name: 'Indirect Fire', cat: 'artillery', year: 1915, req: ['heavy_artillery'], effects: { atk_art: 0.2, def_art: 0.2 }, desc: 'Map-plotted barrages from beyond the horizon.' },
  { id: 'modern_artillery', name: 'Modern Artillery', cat: 'artillery', year: 1935, req: ['indirect_fire'], effects: { atk_art: 0.25, def_art: 0.25 }, desc: 'Motor-towed guns with radio fire control.' },
  // armor
  { id: 'internal_combustion', name: 'Internal Combustion', cat: 'armor', year: 1905, effects: { industry: 0.05 }, desc: 'The petrol engine opens the age of motor vehicles.' },
  { id: 'tanks', name: 'Landships', cat: 'armor', year: 1916, req: ['internal_combustion'], unlock: 'tank', effects: {}, desc: 'Armoured tracked vehicles. Unlocks Armor.' },
  { id: 'improved_tanks', name: 'Improved Tanks', cat: 'armor', year: 1925, req: ['tanks'], effects: { atk_tank: 0.25, def_tank: 0.25 }, desc: 'Rotating turrets and reliable engines.' },
  { id: 'motorization', name: 'Motorisation', cat: 'armor', year: 1930, req: ['improved_tanks'], unlock: 'mot', effects: {}, desc: 'Trucks for the infantry. Unlocks Motorized.' },
  { id: 'medium_tanks', name: 'Medium Tanks', cat: 'armor', year: 1936, req: ['improved_tanks'], effects: { atk_tank: 0.3, def_tank: 0.3 }, desc: 'Balanced armour, gun and speed.' },
  { id: 'heavy_tanks', name: 'Heavy Tanks', cat: 'armor', year: 1941, req: ['medium_tanks'], effects: { atk_tank: 0.3, def_tank: 0.4 }, desc: 'Monsters of steel.' },
  // air
  { id: 'aviation', name: 'Powered Flight', cat: 'air', year: 1909, req: ['internal_combustion'], effects: {}, desc: 'The aeroplane — for now a curiosity.' },
  { id: 'fighters', name: 'Fighter Aircraft', cat: 'air', year: 1915, req: ['aviation'], unlock: 'ftr', effects: {}, desc: 'Synchronised machine guns. Unlocks Fighter Wings.' },
  { id: 'bombers', name: 'Bombers', cat: 'air', year: 1917, req: ['fighters'], unlock: 'bmb', effects: {}, desc: 'Multi-engine aircraft. Unlocks Bomber Wings.' },
  { id: 'monoplanes', name: 'Monoplane Fighters', cat: 'air', year: 1935, req: ['bombers'], effects: { air_ftr: 0.5 }, desc: 'All-metal monoplanes outclass every biplane.' },
  { id: 'strategic_bombing', name: 'Strategic Bombing', cat: 'air', year: 1939, req: ['monoplanes'], effects: { air_bmb: 0.5 }, desc: 'Four-engine bombers that reach deep into enemy industry.' },
  { id: 'radar', name: 'Radar', cat: 'air', year: 1939, req: ['monoplanes', 'radio'], effects: { air_ftr: 0.25, naval: 0.15 }, desc: 'See the enemy coming — by air and by sea.' },
  // naval
  { id: 'submarines', name: 'Submarines', cat: 'naval', year: 1904, effects: {}, unlock: 'sub', desc: 'Unlocks Submarines.' },
  { id: 'dreadnought', name: 'All-Big-Gun Battleships', cat: 'naval', year: 1906, req: ['steel'], effects: { naval_bb: 0.6 }, desc: 'HMS Dreadnought makes every older battleship obsolete.' },
  { id: 'super_dreadnought', name: 'Super-Dreadnoughts', cat: 'naval', year: 1912, req: ['dreadnought'], effects: { naval_bb: 0.25 }, desc: 'Bigger guns, oil-fired boilers.' },
  { id: 'naval_aviation', name: 'Naval Aviation', cat: 'naval', year: 1922, req: ['super_dreadnought', 'fighters'], unlock: 'cv', effects: {}, desc: 'Unlocks Carriers.' },
  { id: 'fast_battleships', name: 'Fast Battleships', cat: 'naval', year: 1936, req: ['super_dreadnought'], effects: { naval_bb: 0.3, naval: 0.1 }, desc: 'Speed and firepower combined.' },
  // doctrine
  { id: 'general_staff', name: 'General Staff', cat: 'doctrine', year: 1890, effects: { atk: 0.05, def: 0.05 }, desc: 'Professional planning of war.' },
  { id: 'mobilization_plans', name: 'Mobilisation Plans', cat: 'doctrine', year: 1908, req: ['general_staff'], effects: { manpower: 0.15 }, desc: 'Railway timetables that put millions in uniform within weeks.' },
  { id: 'combined_arms', name: 'Combined Arms', cat: 'doctrine', year: 1918, req: ['mobilization_plans'], effects: { atk: 0.1 }, desc: 'Infantry, artillery, tanks and aircraft fight as one.' },
  { id: 'mobile_defense', name: 'Elastic Defence', cat: 'doctrine', year: 1928, req: ['combined_arms'], effects: { def: 0.1 }, desc: 'Give ground, then counter-attack.' },
  { id: 'blitzkrieg', name: 'Mobile Warfare', cat: 'doctrine', year: 1938, req: ['combined_arms', 'motorization'], effects: { atk_tank: 0.25, atk_mot: 0.25, breakthrough: 1 }, desc: 'Concentrated armour tears holes in any line.' },
];

export const TECH_BY_ID: Record<string, TechDef> = Object.fromEntries(TECHS.map((t) => [t.id, t]));

export function startingTechs(tier: number): string[] {
  const out: string[] = [];
  if (tier >= 1) out.push('railways', 'bolt_action');
  if (tier >= 2) out.push('quick_firing', 'general_staff');
  if (tier >= 3) out.push('electrification');
  return out;
}
