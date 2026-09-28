// Nation definitions for the 1900 scenario. Dormant nations exist only as release targets
// (their cores are marked on provinces) until an event or peace treaty creates them.

export type Gov = 'absolute_monarchy' | 'constitutional_monarchy' | 'republic' | 'communist' | 'fascist';
export type Ideology = 'lib' | 'con' | 'soc' | 'nat';

export interface NationDef {
  tag: string;
  name: string;
  adj: string;
  color: string;
  /** Flag mini-language, see ui/flags.ts */
  flag: string;
  gov: Gov;
  /** popularity: liberal, conservative, socialist, nationalist */
  pop?: [number, number, number, number];
  major?: boolean;
  dormant?: boolean;
  /** 0..3 — how many early techs are already known */
  tech?: number;
  /** tax collection efficiency 0.2..1 */
  admin?: number;
  army?: number; // starting divisions
  navy?: [number, number]; // battleships, cruisers
  aggression?: number; // AI personality 0..1
  desc?: string;
}

export const NATIONS: NationDef[] = [
  // ---- Great Powers -------------------------------------------------------
  {
    tag: 'GBR', name: 'United Kingdom', adj: 'British', color: '#c8374a', flag: 'union',
    gov: 'constitutional_monarchy', pop: [45, 45, 7, 3], major: true, tech: 3, admin: 1, army: 13, navy: [44, 60], aggression: 0.3,
    desc: 'Mistress of the seas and ruler of a quarter of the globe. The Boer War drags on in South Africa while Germany\'s fleet grows ever larger across the North Sea.',
  },
  {
    tag: 'FRA', name: 'France', adj: 'French', color: '#3558b0', flag: 'v:#1f3f95,#f4f4f4,#d8283a',
    gov: 'republic', pop: [55, 25, 15, 5], major: true, tech: 3, admin: 0.95, army: 22, navy: [18, 22], aggression: 0.35,
    desc: 'The Third Republic nurses the wound of 1871. Alsace-Lorraine must return — but first France needs allies, industry and a rebuilt army.',
  },
  {
    tag: 'GER', name: 'German Empire', adj: 'German', color: '#6c7179', flag: 'h:#161616,#f4f4f4,#d8283a',
    gov: 'constitutional_monarchy', pop: [30, 45, 20, 5], major: true, tech: 3, admin: 1, army: 20, navy: [14, 20], aggression: 0.55,
    desc: 'Europe\'s rising industrial giant, surrounded by rivals. Build the High Seas Fleet, keep Austria close, and plan for a war on two fronts.',
  },
  {
    tag: 'AUH', name: 'Austria-Hungary', adj: 'Austro-Hungarian', color: '#ece2c4', flag: 'h:#161616,#f3c522',
    gov: 'constitutional_monarchy', pop: [20, 60, 12, 8], major: true, tech: 2, admin: 0.8, army: 14, navy: [6, 8], aggression: 0.45,
    desc: 'An ancient empire of a dozen nations held together by the old Emperor Franz Joseph. The Balkans simmer and Serbia dreams of a southern Slav state.',
  },
  {
    tag: 'RUS', name: 'Russian Empire', adj: 'Russian', color: '#2f6b45', flag: 'h:#f4f4f4,#1f4fa5,#d8283a',
    gov: 'absolute_monarchy', pop: [10, 65, 20, 5], major: true, tech: 1, admin: 0.55, army: 30, navy: [14, 14], aggression: 0.45,
    desc: 'A vast, backward colossus modernising at breakneck speed. Railways push east towards Manchuria, where Japanese ambitions collide with the Tsar\'s.',
  },
  {
    tag: 'ITA', name: 'Kingdom of Italy', adj: 'Italian', color: '#5fae6e', flag: 'v:#1c8a3a,#f4f4f4,#d8283a',
    gov: 'constitutional_monarchy', pop: [45, 35, 15, 5], major: true, tech: 2, admin: 0.75, army: 10, navy: [10, 10], aggression: 0.45,
    desc: 'The youngest of the great powers, bound to Berlin and Vienna by treaty yet coveting Trento and Trieste. Libya lies temptingly across the sea.',
  },
  {
    tag: 'OTT', name: 'Ottoman Empire', adj: 'Ottoman', color: '#b09a64', flag: 'crescent:#d8283a,#f4f4f4',
    gov: 'absolute_monarchy', pop: [10, 60, 5, 25], major: true, tech: 1, admin: 0.45, army: 12, navy: [3, 6], aggression: 0.3,
    desc: '"The sick man of Europe." Reform or collapse — the Balkan states, Italy and Russia all circle the empire\'s remaining provinces.',
  },
  {
    tag: 'USA', name: 'United States', adj: 'American', color: '#5b86c9', flag: 'usa',
    gov: 'republic', pop: [70, 25, 4, 1], major: true, tech: 3, admin: 0.95, army: 5, navy: [12, 20], aggression: 0.2,
    desc: 'The world\'s largest economy, fresh from victory over Spain. Isolationism runs deep — but the Philippines, Panama and the Pacific call.',
  },
  {
    tag: 'JAP', name: 'Empire of Japan', adj: 'Japanese', color: '#f2e3df', flag: 'disc:#f7f7f7,#d8283a',
    gov: 'constitutional_monarchy', pop: [25, 55, 5, 15], major: true, tech: 2, admin: 0.9, army: 8, navy: [6, 16], aggression: 0.6,
    desc: 'Meiji Japan has industrialised in a single generation. Korea and Manchuria stand between Tokyo and Russian expansion.',
  },
  {
    tag: 'CHI', name: 'Qing China', adj: 'Chinese', color: '#e9c46a', flag: 'dragon',
    gov: 'absolute_monarchy', pop: [10, 60, 5, 25], major: true, tech: 0, admin: 0.3, army: 14, navy: [1, 4], aggression: 0.1,
    desc: 'The most populous empire on earth is carved into spheres of influence. The Boxer movement rises in the north. Can the dynasty survive?',
  },

  // ---- Europe -------------------------------------------------------------
  { tag: 'SPA', name: 'Spain', adj: 'Spanish', color: '#d8a13a', flag: 'h3:#c8102e,#f6c700,#c8102e', gov: 'constitutional_monarchy', pop: [35, 50, 10, 5], tech: 2, admin: 0.65, army: 5, navy: [1, 6], aggression: 0.2 },
  { tag: 'POR', name: 'Portugal', adj: 'Portuguese', color: '#2a8f7a', flag: 'vs:#0b6e2e,#d8283a', gov: 'constitutional_monarchy', pop: [40, 45, 10, 5], tech: 1, admin: 0.6, army: 3, navy: [0, 4], aggression: 0.1 },
  { tag: 'HOL', name: 'Netherlands', adj: 'Dutch', color: '#ef7d23', flag: 'h:#ae1c28,#f4f4f4,#21468b', gov: 'constitutional_monarchy', pop: [60, 30, 8, 2], tech: 3, admin: 0.95, army: 3, navy: [2, 8], aggression: 0.05 },
  { tag: 'BEL', name: 'Belgium', adj: 'Belgian', color: '#e9d85c', flag: 'v:#161616,#f6d500,#e8283a', gov: 'constitutional_monarchy', pop: [55, 30, 13, 2], tech: 3, admin: 0.95, army: 4, navy: [0, 0], aggression: 0.05 },
  { tag: 'SWI', name: 'Switzerland', adj: 'Swiss', color: '#c96b7c', flag: 'cross:#d8283a,#f4f4f4', gov: 'republic', pop: [70, 25, 5, 0], tech: 3, admin: 1, army: 3, navy: [0, 0], aggression: 0 },
  { tag: 'DEN', name: 'Denmark', adj: 'Danish', color: '#b8604f', flag: 'nordic:#c8102e,#f4f4f4', gov: 'constitutional_monarchy', pop: [60, 30, 10, 0], tech: 3, admin: 0.95, army: 2, navy: [1, 3], aggression: 0.05 },
  { tag: 'SWE', name: 'Sweden-Norway', adj: 'Swedish', color: '#3b8fd4', flag: 'nordic:#006aa7,#fecc00', gov: 'constitutional_monarchy', pop: [50, 40, 10, 0], tech: 3, admin: 0.95, army: 4, navy: [4, 6], aggression: 0.05 },
  { tag: 'NOR', name: 'Norway', adj: 'Norwegian', color: '#8e3b46', flag: 'nordic:#ba0c2f,#f4f4f4,#00205b', gov: 'constitutional_monarchy', pop: [65, 25, 10, 0], dormant: true, tech: 3, admin: 0.95, army: 1, aggression: 0 },
  { tag: 'GRE', name: 'Greece', adj: 'Greek', color: '#7fc0e6', flag: 'greece', gov: 'constitutional_monarchy', pop: [40, 40, 5, 15], tech: 1, admin: 0.6, army: 3, navy: [0, 3], aggression: 0.35 },
  { tag: 'SER', name: 'Serbia', adj: 'Serbian', color: '#a8653a', flag: 'h:#c6363c,#0c4076,#f4f4f4', gov: 'constitutional_monarchy', pop: [25, 45, 5, 25], tech: 1, admin: 0.6, army: 3, aggression: 0.45 },
  { tag: 'MNT', name: 'Montenegro', adj: 'Montenegrin', color: '#7d5aa6', flag: 'h:#c6363c,#0c4076,#f4f4f4', gov: 'absolute_monarchy', pop: [10, 70, 0, 20], tech: 0, admin: 0.5, army: 1, aggression: 0.3 },
  { tag: 'ROM', name: 'Romania', adj: 'Romanian', color: '#d4b03a', flag: 'v:#002b7f,#fcd116,#ce1126', gov: 'constitutional_monarchy', pop: [30, 50, 5, 15], tech: 1, admin: 0.6, army: 4, aggression: 0.3 },
  { tag: 'BUL', name: 'Bulgaria', adj: 'Bulgarian', color: '#8fae4d', flag: 'h:#f4f4f4,#00966e,#d62612', gov: 'constitutional_monarchy', pop: [30, 40, 10, 20], tech: 1, admin: 0.6, army: 4, aggression: 0.45 },
  { tag: 'ALB', name: 'Albania', adj: 'Albanian', color: '#9c3a2a', flag: 'plain:#e41e20', gov: 'constitutional_monarchy', pop: [20, 60, 0, 20], dormant: true, tech: 0, admin: 0.4, army: 1 },
  { tag: 'POL', name: 'Poland', adj: 'Polish', color: '#d4506e', flag: 'h:#f4f4f4,#dc143c', gov: 'republic', pop: [40, 35, 10, 15], dormant: true, tech: 2, admin: 0.7, army: 4, aggression: 0.3 },
  { tag: 'CZE', name: 'Czechoslovakia', adj: 'Czechoslovak', color: '#4aa0a8', flag: 'czech', gov: 'republic', pop: [60, 25, 13, 2], dormant: true, tech: 3, admin: 0.9, army: 3 },
  { tag: 'FIN', name: 'Finland', adj: 'Finnish', color: '#dfe7f2', flag: 'nordic:#f4f4f4,#003580', gov: 'republic', pop: [45, 35, 15, 5], dormant: true, tech: 2, admin: 0.9, army: 2 },
  { tag: 'EST', name: 'Estonia', adj: 'Estonian', color: '#4f7fbf', flag: 'h:#0072ce,#161616,#f4f4f4', gov: 'republic', pop: [50, 35, 10, 5], dormant: true, tech: 2, admin: 0.85, army: 1 },
  { tag: 'LAT', name: 'Latvia', adj: 'Latvian', color: '#9b3d52', flag: 'h3:#9e3039,#f4f4f4,#9e3039', gov: 'republic', pop: [50, 35, 10, 5], dormant: true, tech: 2, admin: 0.85, army: 1 },
  { tag: 'LIT', name: 'Lithuania', adj: 'Lithuanian', color: '#c9b93f', flag: 'h:#fdb913,#006a44,#c1272d', gov: 'republic', pop: [45, 40, 10, 5], dormant: true, tech: 2, admin: 0.8, army: 1 },
  { tag: 'AUS', name: 'Austria', adj: 'Austrian', color: '#ddd3bd', flag: 'h3:#ed2939,#f4f4f4,#ed2939', gov: 'republic', pop: [45, 35, 15, 5], dormant: true, tech: 3, admin: 0.9, army: 2 },
  { tag: 'HUN', name: 'Hungary', adj: 'Hungarian', color: '#d98b52', flag: 'h:#ce2939,#f4f4f4,#477050', gov: 'constitutional_monarchy', pop: [25, 50, 10, 15], dormant: true, tech: 2, admin: 0.8, army: 2 },
  { tag: 'IRE', name: 'Ireland', adj: 'Irish', color: '#4fa35a', flag: 'v:#169b62,#f4f4f4,#ff883e', gov: 'republic', pop: [55, 30, 10, 5], dormant: true, tech: 2, admin: 0.85, army: 1 },

  // ---- Middle East & Asia -------------------------------------------------
  { tag: 'PER', name: 'Persia', adj: 'Persian', color: '#4a9c8c', flag: 'h:#239f40,#f4f4f4,#da0000', gov: 'absolute_monarchy', pop: [15, 70, 5, 10], tech: 0, admin: 0.35, army: 3, aggression: 0.1 },
  { tag: 'AFG', name: 'Afghanistan', adj: 'Afghan', color: '#a08050', flag: 'plain:#161616', gov: 'absolute_monarchy', pop: [5, 85, 0, 10], tech: 0, admin: 0.3, army: 2, aggression: 0.1 },
  { tag: 'NEP', name: 'Nepal', adj: 'Nepalese', color: '#5a7ab0', flag: 'plain:#dc143c', gov: 'absolute_monarchy', pop: [5, 90, 0, 5], tech: 0, admin: 0.3, army: 1 },
  { tag: 'OMA', name: 'Oman', adj: 'Omani', color: '#c2503a', flag: 'plain:#c8102e', gov: 'absolute_monarchy', pop: [0, 95, 0, 5], tech: 0, admin: 0.3, army: 1 },
  { tag: 'ARA', name: 'Arabia', adj: 'Arabian', color: '#9c6b3c', flag: 'plain:#006c35', gov: 'absolute_monarchy', pop: [0, 80, 0, 20], tech: 0, admin: 0.25, army: 2, aggression: 0.3 },
  { tag: 'SIA', name: 'Siam', adj: 'Siamese', color: '#7a5fb0', flag: 'h3:#d8283a,#f4f4f4,#d8283a', gov: 'absolute_monarchy', pop: [10, 80, 5, 5], tech: 1, admin: 0.5, army: 2, aggression: 0.1 },
  { tag: 'KOR', name: 'Korea', adj: 'Korean', color: '#6aa9d6', flag: 'disc:#f4f4f4,#1c4fa0', gov: 'absolute_monarchy', pop: [10, 80, 5, 5], tech: 0, admin: 0.4, army: 2, aggression: 0 },
  { tag: 'MON', name: 'Mongolia', adj: 'Mongolian', color: '#5a86b8', flag: 'v:#c4272f,#015197,#c4272f', gov: 'absolute_monarchy', pop: [0, 90, 5, 5], dormant: true, tech: 0, admin: 0.3, army: 1 },

  // ---- Americas -----------------------------------------------------------
  { tag: 'MEX', name: 'Mexico', adj: 'Mexican', color: '#3f8a55', flag: 'v:#006847,#f4f4f4,#ce1126', gov: 'republic', pop: [20, 60, 10, 10], tech: 1, admin: 0.5, army: 4, aggression: 0.1 },
  { tag: 'GUA', name: 'Guatemala', adj: 'Guatemalan', color: '#6fa0d0', flag: 'v:#4997d0,#f4f4f4,#4997d0', gov: 'republic', pop: [20, 70, 5, 5], tech: 0, admin: 0.4, army: 1 },
  { tag: 'SAL', name: 'El Salvador', adj: 'Salvadoran', color: '#8fc3e6', flag: 'h:#0f47af,#f4f4f4,#0f47af', gov: 'republic', pop: [25, 65, 5, 5], tech: 0, admin: 0.4, army: 1 },
  { tag: 'HON', name: 'Honduras', adj: 'Honduran', color: '#2c7fa5', flag: 'h:#0073cf,#f4f4f4,#0073cf', gov: 'republic', pop: [25, 65, 5, 5], tech: 0, admin: 0.4, army: 1 },
  { tag: 'NIC', name: 'Nicaragua', adj: 'Nicaraguan', color: '#c9a24a', flag: 'h:#0067c6,#f4f4f4,#0067c6', gov: 'republic', pop: [25, 65, 5, 5], tech: 0, admin: 0.4, army: 1 },
  { tag: 'COS', name: 'Costa Rica', adj: 'Costa Rican', color: '#b04a60', flag: 'h:#002b7f,#f4f4f4,#ce1126,#f4f4f4,#002b7f', gov: 'republic', pop: [50, 45, 5, 0], tech: 1, admin: 0.6, army: 1 },
  { tag: 'PAN', name: 'Panama', adj: 'Panamanian', color: '#5ab08a', flag: 'v:#f4f4f4,#d21034', gov: 'republic', pop: [40, 50, 5, 5], dormant: true, tech: 1, admin: 0.5, army: 1 },
  { tag: 'CUB', name: 'Cuba', adj: 'Cuban', color: '#3f5fae', flag: 'h:#002a8f,#f4f4f4,#002a8f,#f4f4f4,#002a8f', gov: 'republic', pop: [40, 45, 10, 5], tech: 1, admin: 0.5, army: 1 },
  { tag: 'HAI', name: 'Haiti', adj: 'Haitian', color: '#7c4a9e', flag: 'h:#00209f,#d21034', gov: 'republic', pop: [20, 70, 5, 5], tech: 0, admin: 0.3, army: 1 },
  { tag: 'DOM', name: 'Dominican Republic', adj: 'Dominican', color: '#c0674a', flag: 'cross:#002d62,#f4f4f4', gov: 'republic', pop: [20, 70, 5, 5], tech: 0, admin: 0.3, army: 1 },
  { tag: 'COL', name: 'Colombia', adj: 'Colombian', color: '#e3c34a', flag: 'h2:#fcd116,#003893,#ce1126', gov: 'republic', pop: [30, 60, 5, 5], tech: 0, admin: 0.4, army: 2, aggression: 0.1 },
  { tag: 'VEN', name: 'Venezuela', adj: 'Venezuelan', color: '#b8413c', flag: 'h:#ffcc00,#00247d,#cf142b', gov: 'republic', pop: [20, 70, 5, 5], tech: 0, admin: 0.4, army: 2 },
  { tag: 'ECU', name: 'Ecuador', adj: 'Ecuadorian', color: '#8a6ab0', flag: 'h2:#ffdd00,#034ea2,#ed1c24', gov: 'republic', pop: [30, 60, 5, 5], tech: 0, admin: 0.4, army: 1 },
  { tag: 'PRU', name: 'Peru', adj: 'Peruvian', color: '#d9705a', flag: 'v:#d91023,#f4f4f4,#d91023', gov: 'republic', pop: [30, 60, 5, 5], tech: 0, admin: 0.4, army: 2, aggression: 0.1 },
  { tag: 'BOL', name: 'Bolivia', adj: 'Bolivian', color: '#c8a466', flag: 'h:#d52b1e,#f9e300,#007934', gov: 'republic', pop: [25, 65, 5, 5], tech: 0, admin: 0.35, army: 2, aggression: 0.2 },
  { tag: 'CHL', name: 'Chile', adj: 'Chilean', color: '#b03a3a', flag: 'chile', gov: 'republic', pop: [45, 45, 5, 5], tech: 1, admin: 0.65, army: 2, navy: [2, 4], aggression: 0.15 },
  { tag: 'ARG', name: 'Argentina', adj: 'Argentine', color: '#8ec5e8', flag: 'h:#74acdf,#f4f4f4,#74acdf', gov: 'republic', pop: [40, 50, 5, 5], tech: 1, admin: 0.65, army: 3, navy: [2, 4], aggression: 0.1 },
  { tag: 'URU', name: 'Uruguay', adj: 'Uruguayan', color: '#3f68b8', flag: 'h:#f4f4f4,#0038a8,#f4f4f4,#0038a8,#f4f4f4', gov: 'republic', pop: [50, 45, 5, 0], tech: 1, admin: 0.6, army: 1 },
  { tag: 'PAR', name: 'Paraguay', adj: 'Paraguayan', color: '#b06a8a', flag: 'h:#d52b1e,#f4f4f4,#0038a8', gov: 'republic', pop: [20, 70, 5, 5], tech: 0, admin: 0.35, army: 1, aggression: 0.2 },
  { tag: 'BRA', name: 'Brazil', adj: 'Brazilian', color: '#4caf50', flag: 'brazil', gov: 'republic', pop: [35, 55, 5, 5], tech: 1, admin: 0.5, army: 4, navy: [2, 4], aggression: 0.1 },

  // ---- Africa -------------------------------------------------------------
  { tag: 'MOR', name: 'Morocco', adj: 'Moroccan', color: '#a8443c', flag: 'plain:#c1272d', gov: 'absolute_monarchy', pop: [0, 90, 0, 10], tech: 0, admin: 0.3, army: 2 },
  { tag: 'ETH', name: 'Ethiopia', adj: 'Ethiopian', color: '#4f9a50', flag: 'h:#078930,#fcdd09,#da121a', gov: 'absolute_monarchy', pop: [0, 90, 0, 10], tech: 0, admin: 0.3, army: 4, aggression: 0.1 },
  { tag: 'LBR', name: 'Liberia', adj: 'Liberian', color: '#b0485a', flag: 'liberia', gov: 'republic', pop: [40, 55, 0, 5], tech: 0, admin: 0.3, army: 1 },
  { tag: 'TRA', name: 'Transvaal', adj: 'Boer', color: '#6a8f3f', flag: 'transvaal', gov: 'republic', pop: [30, 40, 0, 30], tech: 2, admin: 0.7, army: 4, aggression: 0.3 },
  { tag: 'ORA', name: 'Orange Free State', adj: 'Free State', color: '#e0913c', flag: 'h:#f47d20,#f4f4f4,#f47d20,#f4f4f4,#f47d20', gov: 'republic', pop: [30, 40, 0, 30], tech: 2, admin: 0.7, army: 2, aggression: 0.3 },
];

export const NATION_BY_TAG: Record<string, NationDef> = Object.fromEntries(NATIONS.map((n) => [n.tag, n]));
