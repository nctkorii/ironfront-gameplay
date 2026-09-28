// Historical and random events, 1900–1945. Each historical event has a default (historical)
// choice that the AI takes most of the time; the player may steer history elsewhere.
import type { EventDef } from '../game/events';
import { registerEvents, triggerEvent } from '../game/events';
import type { GameState, Tag, War } from '../game/types';
import { P, controls, exists, fx, inWar, owns, warById } from '../game/effects';
import { atWar, isAtWar, sideOf } from '../game/query';
import { capitulate, capitulationHooks, endWar, applyTerms, leaveWar, releaseNation, type PeaceTerms } from '../game/diplomacy';
import { getRel, log, nowIndex } from '../game/util';

const MAJORS_AND = (...extra: Tag[]) => (g: GameState) => [g.player, ...extra, ...Object.values(g.nations).filter((n) => n.major).map((n) => n.tag)];

const greatWar = (g: GameState) => warById(g, g.flags.great_war);
const ww2 = (g: GameState) => warById(g, g.flags.ww2);

function cedeIfOwned(g: GameState, names: string[], from: Tag, to: Tag) {
  if (!exists(g, to)) return;
  fx.transfer(g, names, to, (o) => o === from);
}

const HIST: EventDef[] = [
  // ---------------------------------------------------------------- 1900–1905
  {
    id: 'boer_reinforcements', title: 'Black Week', pic: 'war', who: ['GBR'], date: [1900, 1],
    trigger: (g) => !!g.wars.find((w) => w.name === 'Second Boer War'),
    desc: 'Three stinging defeats in a single week have shocked the Empire. Lord Roberts and Kitchener are ready to sail for the Cape with a great army — if Parliament pays for it.',
    options: [
      { label: 'Send Roberts with the army', tooltip: '−60 money. 5 infantry and 1 artillery arrive at Cape Town.', ai: 10, effect: (g) => { fx.money(g, 'GBR', -60); fx.units(g, 'GBR', 'Cape Town', 'inf', 5); fx.units(g, 'GBR', 'Cape Town', 'art', 1); } },
      { label: 'Make do with the garrison', tooltip: '+5 stability, no reinforcements', ai: 0, effect: (g) => fx.stability(g, 'GBR', 5) },
    ],
  },
  {
    id: 'boxer_rebellion', title: 'The Boxer Uprising', pic: 'revolution', who: ['CHI'], date: [1900, 6], news: true,
    trigger: (g) => owns(g, 'CHI', 'Peking'),
    desc: 'The "Righteous and Harmonious Fists" besiege the foreign legations in Peking. The Empress Dowager must decide: embrace the Boxers and declare war on the foreign powers, or crush them to appease the Eight Nations.',
    options: [
      {
        label: 'Support the Boxers — drive out the foreigners!', tooltip: 'War with Japan, Russia, Britain, Germany, France and the USA. They must take Peking to win.', ai: 10,
        effect: (g) => {
          const war = fx.war(g, 'JAP', 'CHI', { name: 'Boxer Rebellion', isolated: true, goal: { type: 'capture', provinces: [P(g, 'Peking')], eventOnWin: 'boxer_protocol', eventTag: 'CHI' } });
          for (const t of ['RUS', 'GBR', 'GER', 'FRA', 'USA'] as Tag[]) fx.join(g, war, t, 'A');
          fx.units(g, 'JAP', 'Port Arthur', 'inf', 3);
          fx.units(g, 'RUS', 'Port Arthur', 'inf', 1);
          fx.units(g, 'GBR', 'Weihaiwei', 'inf', 2);
          fx.units(g, 'GER', 'Tsingtao', 'inf', 1);
          fx.units(g, 'USA', 'Weihaiwei', 'inf', 1);
          fx.access(g, 'JAP', 'RUS');
          fx.access(g, 'USA', 'GBR');
          fx.warSupport(g, 'CHI', 25);
          fx.pop(g, 'CHI', 'nat', 8);
        },
      },
      { label: 'Suppress the Boxers', tooltip: '−15 stability, better relations with the powers', ai: 2, effect: (g) => { fx.stability(g, 'CHI', -15); for (const t of ['GBR', 'JAP', 'RUS', 'USA']) fx.rel(g, 'CHI', t, 15); } },
    ],
  },
  {
    id: 'boxer_protocol', manual: true, title: 'The Boxer Protocol', pic: 'peace', who: ['CHI'], scope: 'global',
    desc: 'Allied columns have marched into Peking and the court has fled to Xi\'an. The powers dictate an indemnity so vast it will cripple the treasury for a generation.',
    options: [
      {
        label: 'Sign the Protocol', tooltip: 'War ends. China pays 3% of its income to each of six powers for ten years.', ai: 10,
        effect: (g) => {
          const war = g.wars.find((w) => w.name === 'Boxer Rebellion');
          fx.endWar(g, war);
          for (const t of ['GBR', 'RUS', 'JAP', 'GER', 'FRA', 'USA'] as Tag[]) fx.reparations(g, 'CHI', t, 0.03, 120);
          fx.stability(g, 'CHI', -10);
          fx.pop(g, 'CHI', 'nat', 10);
          fx.pop(g, 'CHI', 'lib', 5);
        },
      },
    ],
  },
  {
    id: 'anglo_japanese_alliance', title: 'The Anglo-Japanese Alliance', pic: 'diplomacy', who: ['GBR'], date: [1902, 1], news: true,
    trigger: (g) => exists(g, 'JAP') && !g.nations.GBR.faction && getRel(g, 'GBR', 'JAP') > 0,
    desc: 'Splendid isolation grows lonely as Russia pushes towards India and China. Tokyo proposes a formal alliance: each will fight if the other faces two enemies at once.',
    options: [
      { label: 'Sign the alliance', tooltip: 'Form an alliance with Japan', ai: 10, effect: (g) => { fx.faction(g, 'GBR', 'Anglo-Japanese Alliance', ['JAP'], '#c8374a'); fx.rel(g, 'GBR', 'JAP', 30); } },
      { label: 'Remain in splendid isolation', ai: 1, effect: (g) => fx.stability(g, 'GBR', 3) },
    ],
  },
  {
    id: 'treaty_of_vereeniging', title: 'Treaty of Vereeniging', pic: 'peace', who: ['GBR'], date: [1902, 5],
    trigger: (g) => !!g.wars.find((w) => w.name === 'Second Boer War') && controls(g, 'GBR', 'Pretoria') && controls(g, 'GBR', 'Bloemfontein'),
    desc: 'With their capitals lost and their farms burned, the last Boer commandos agree to lay down their arms in exchange for self-government in the future.',
    options: [{ label: 'Annex the Boer republics', ai: 10, effect: (g) => boerAnnex(g) }],
  },
  {
    id: 'panama_independence', title: 'Panama Secedes', pic: 'diplomacy', who: ['USA'], date: [1903, 11], news: true,
    trigger: (g) => owns(g, 'COL', 'Panama'),
    desc: 'Colombia has rejected the canal treaty. In Panama City, rebels ready to declare independence ask whether American gunboats will keep Colombian troops away.',
    options: [
      {
        label: 'Recognise Panama — the canal will be dug', tooltip: 'Panama becomes independent. The Panama Canal will open in 1914.', ai: 10,
        effect: (g) => { releaseNation(g, 'PAN', 'COL'); fx.rel(g, 'USA', 'PAN', 60); fx.rel(g, 'USA', 'COL', -40); fx.flag(g, 'panama_canal'); fx.guarantee(g, 'USA', 'PAN'); },
      },
      { label: 'Respect Colombian sovereignty', ai: 1, effect: (g) => fx.rel(g, 'USA', 'COL', 20) },
    ],
  },
  {
    id: 'panama_canal', title: 'The Panama Canal Opens', pic: 'economy', who: ['USA'], date: [1914, 8],
    trigger: (g) => !!g.flags.panama_canal,
    desc: 'After a decade of toil and disease, the canal joins the Atlantic and the Pacific. American commerce — and the American fleet — can now pass between the oceans in days.',
    options: [{ label: 'A triumph of engineering', tooltip: '+10% money permanently', effect: (g) => fx.modifier(g, 'USA', 'panama_canal', 'Panama Canal', -1, { money: 0.1 }) }],
  },
  {
    id: 'may_coup', title: 'The May Coup', pic: 'revolution', who: ['SER'], date: [1903, 6], news: true,
    desc: 'Army officers storm the palace in Belgrade and murder King Alexander. The new Karađorđević king looks to St. Petersburg rather than Vienna for protection.',
    options: [
      { label: 'Turn to Russia', tooltip: 'Russia guarantees Serbia. Relations with Austria-Hungary collapse.', ai: 10, effect: (g) => { fx.guarantee(g, 'RUS', 'SER'); fx.rel(g, 'SER', 'RUS', 40); fx.rel(g, 'SER', 'AUH', -50); fx.pop(g, 'SER', 'nat', 10); } },
      { label: 'Keep good terms with Vienna', ai: 1, effect: (g) => { fx.rel(g, 'SER', 'AUH', 10); fx.stability(g, 'SER', -10); } },
    ],
  },
  {
    id: 'entente_cordiale', title: 'The Entente Cordiale', pic: 'diplomacy', who: ['GBR'], date: [1904, 4], news: true,
    trigger: (g) => exists(g, 'FRA') && !atWar(g, 'GBR', 'FRA'),
    desc: 'Centuries of rivalry end in a series of agreements: Egypt for Britain, Morocco for France. Not an alliance — but no longer enemies.',
    options: [
      { label: 'Sign the Entente Cordiale', ai: 10, effect: (g) => { fx.rel(g, 'GBR', 'FRA', 45); fx.rel(g, 'GBR', 'GER', -10); fx.flag(g, 'entente_cordiale'); } },
      { label: 'Keep France at arm\'s length', ai: 1, effect: (g) => fx.rel(g, 'GBR', 'GER', 10) },
    ],
  },
  {
    id: 'russo_japanese_war', title: 'War over Manchuria', pic: 'war', who: ['JAP'], date: [1904, 2], until: [1906, 12], news: true,
    trigger: (g) => owns(g, 'RUS', 'Port Arthur') && !isAtWar(g, 'JAP') && exists(g, 'KOR'),
    desc: 'Russia refuses to withdraw from Manchuria and eyes Korea. The Navy proposes a surprise torpedo attack on the Russian squadron at Port Arthur, before the Trans-Siberian Railway can bring reinforcements.',
    options: [
      {
        label: 'Attack Port Arthur!', tooltip: 'War with Russia. Korea and China grant passage. Take Port Arthur to win.', ai: 10,
        effect: (g) => {
          fx.war(g, 'JAP', 'RUS', { name: 'Russo-Japanese War', isolated: true, goal: { type: 'capture', provinces: [P(g, 'Port Arthur')], eventOnWin: 'treaty_of_portsmouth', eventTag: 'RUS' } });
          fx.access(g, 'JAP', 'KOR');
          fx.access(g, 'JAP', 'CHI');
          fx.access(g, 'RUS', 'CHI');
          fx.units(g, 'JAP', 'Busan', 'inf', 3);
          fx.units(g, 'JAP', 'Seoul', 'inf', 2);
          fx.units(g, 'JAP', 'Seoul', 'art', 1);
          fx.units(g, 'RUS', 'Port Arthur', 'inf', 1);
          fx.units(g, 'RUS', 'Mukden', 'inf', 3);
          g.provinces[P(g, 'Mukden')].controller = 'RUS';
          fx.warSupport(g, 'JAP', 20);
        },
      },
      { label: 'Negotiate a settlement', tooltip: '−10 stability', ai: 1, effect: (g) => { fx.stability(g, 'JAP', -10); fx.rel(g, 'JAP', 'RUS', 20); } },
    ],
  },
  {
    id: 'treaty_of_portsmouth', manual: true, title: 'Treaty of Portsmouth', pic: 'peace', who: ['RUS'], scope: 'global',
    desc: 'Port Arthur has fallen and the Baltic Fleet lies at the bottom of the Tsushima Strait. President Roosevelt offers to mediate. Japan demands Port Arthur, Sakhalin and a free hand in Korea.',
    options: [
      {
        label: 'Accept American mediation', tooltip: 'Japan gains Port Arthur and Sakhalin and dominates Korea.', ai: 10,
        effect: (g) => {
          const war = g.wars.find((w) => w.name === 'Russo-Japanese War');
          fx.endWar(g, war);
          fx.transfer(g, ['Port Arthur', 'Sakhalin'], 'JAP');
          g.provinces[P(g, 'Mukden')].controller = g.provinces[P(g, 'Mukden')].owner;
          fx.revokeAccess(g, 'JAP', 'CHI');
          fx.revokeAccess(g, 'RUS', 'CHI');
          fx.claim(g, 'JAP', ['Seoul', 'Busan', 'Pyongyang', 'Hamhung', 'Jeolla']);
          fx.flag(g, 'korea_protectorate');
          fx.stability(g, 'RUS', -15);
          fx.warSupport(g, 'RUS', -15);
          fx.pop(g, 'RUS', 'soc', 8);
          fx.flag(g, 'russia_humiliated');
          fx.stability(g, 'JAP', 10);
        },
      },
    ],
  },
  {
    id: 'revolution_1905', title: 'Bloody Sunday', pic: 'revolution', who: ['RUS'], date: [1905, 1], until: [1907, 12],
    trigger: (g) => g.nations.RUS.gov === 'absolute_monarchy' && (!!g.flags.russia_humiliated || g.nations.RUS.stability < 45),
    desc: 'Troops fire on a peaceful procession of workers bearing icons of the Tsar. Strikes spread from St. Petersburg to every corner of the empire; sailors mutiny on the Potemkin.',
    options: [
      { label: 'Issue the October Manifesto', tooltip: 'Create the Duma: +8 stability for 5 years, liberals strengthen', ai: 10, effect: (g) => { fx.modifier(g, 'RUS', 'duma', 'The State Duma', 60, { stability: 8 }); fx.pop(g, 'RUS', 'lib', 10); fx.stability(g, 'RUS', 5); } },
      { label: 'Crush the revolution', tooltip: '−10 stability, socialists grow', ai: 2, effect: (g) => { fx.stability(g, 'RUS', -10); fx.pop(g, 'RUS', 'soc', 10); fx.warSupport(g, 'RUS', 5); } },
    ],
  },
  {
    id: 'norway_independence', title: 'Dissolution of the Union', pic: 'crown', who: ['SWE'], date: [1905, 6], news: true,
    trigger: (g) => owns(g, 'SWE', 'Christiania'),
    desc: 'The Storting has declared the union with Sweden dissolved. Norwegians vote overwhelmingly for independence. Stockholm must decide whether to accept — or fight.',
    options: [
      { label: 'Let Norway go in peace', ai: 10, effect: (g) => { releaseNation(g, 'NOR', 'SWE'); fx.rel(g, 'SWE', 'NOR', 60); } },
      { label: 'Preserve the union by force', tooltip: 'War with Norway', ai: 0, effect: (g) => { releaseNation(g, 'NOR', 'SWE'); fx.war(g, 'SWE', 'NOR', { isolated: true }); } },
    ],
  },
  {
    id: 'tangier_crisis', title: 'The Tangier Crisis', pic: 'diplomacy', who: ['GER'], date: [1905, 3],
    trigger: (g) => exists(g, 'MOR') && !!g.flags.entente_cordiale,
    desc: 'The Kaiser can land at Tangier and proclaim support for Moroccan independence — testing the new Anglo-French friendship. Or Berlin can let Paris have its way in North Africa.',
    options: [
      { label: 'The Kaiser lands at Tangier', tooltip: 'Relations with France and Britain worsen; they draw closer together', ai: 10, effect: (g) => { fx.rel(g, 'GER', 'FRA', -15); fx.rel(g, 'GER', 'GBR', -10); fx.rel(g, 'GBR', 'FRA', 15); fx.rel(g, 'GER', 'MOR', 30); } },
      { label: 'Let France have Morocco', ai: 2, effect: (g) => { fx.rel(g, 'GER', 'FRA', 10); fx.stability(g, 'GER', -3); } },
    ],
  },
  {
    id: 'dreadnought', title: 'HMS Dreadnought', pic: 'navy', who: ['GBR'], date: [1906, 2], news: true,
    desc: 'Admiral Fisher\'s new battleship carries ten 12-inch guns and steam turbines. At a stroke she makes every battleship afloat — including Britain\'s own — obsolete.',
    options: [
      { label: 'Launch her!', tooltip: 'Gain All-Big-Gun Battleships. The naval race begins.', effect: (g) => { fx.tech(g, 'GBR', 'dreadnought'); fx.flag(g, 'naval_race'); } },
    ],
  },
  {
    id: 'naval_race', title: 'The Naval Race', pic: 'navy', who: ['GER'], date: [1906, 6],
    trigger: (g) => !!g.flags.naval_race,
    desc: 'Tirpitz argues that only a fleet of dreadnoughts can make Britain respect Germany. Every ship we build, the Admiralty will answer with two.',
    options: [
      { label: 'Build the High Seas Fleet', tooltip: 'Gain All-Big-Gun Battleships; relations with Britain worsen', ai: 10, effect: (g) => { fx.tech(g, 'GER', 'dreadnought'); fx.rel(g, 'GER', 'GBR', -25); fx.warSupport(g, 'GER', 5); } },
      { label: 'Concede the seas to Britain', tooltip: 'Relations with Britain improve', ai: 1, effect: (g) => fx.rel(g, 'GER', 'GBR', 25) },
    ],
  },
  {
    id: 'triple_entente', title: 'The Anglo-Russian Convention', pic: 'diplomacy', who: ['GBR'], date: [1907, 8], news: true,
    trigger: (g) => !!g.flags.entente_cordiale && exists(g, 'RUS') && !!g.nations.FRA.faction && g.nations.FRA.faction === g.nations.RUS.faction && !atWar(g, 'GBR', 'RUS'),
    desc: 'Persia, Afghanistan and Tibet are divided into spheres of influence and the Great Game is called off. Britain, France and Russia now stand together — the Triple Entente.',
    options: [
      {
        label: 'Join the Triple Entente', tooltip: 'Britain (and its allies) join France and Russia', ai: 10,
        effect: (g) => {
          const partners = g.nations.GBR.faction ? g.factions.find((f) => f.id === g.nations.GBR.faction)!.members.filter((m) => m !== 'GBR') : [];
          fx.joinFactionOf(g, 'GBR', 'FRA');
          for (const m of partners) fx.joinFactionOf(g, m, 'FRA');
          const f = g.factions.find((x) => x.id === g.nations.FRA.faction);
          if (f) f.name = 'Triple Entente';
          fx.rel(g, 'GBR', 'RUS', 40);
          fx.rel(g, 'JAP', 'RUS', 30);
        },
      },
      { label: 'Splendid isolation it is', ai: 1, effect: (g) => fx.rel(g, 'GBR', 'GER', 15) },
    ],
  },
  {
    id: 'young_turks', title: 'The Young Turk Revolution', pic: 'revolution', who: ['OTT'], date: [1908, 7], news: true,
    trigger: (g) => g.nations.OTT.gov === 'absolute_monarchy',
    desc: 'Officers of the Committee of Union and Progress march on Constantinople and force the Sultan to restore the constitution of 1876. Crowds of Turks, Greeks, Armenians and Arabs celebrate together — for now.',
    options: [
      { label: 'Restore the constitution', tooltip: 'Constitutional monarchy; nationalists strengthen', ai: 10, effect: (g) => { fx.gov(g, 'OTT', 'constitutional_monarchy'); fx.pop(g, 'OTT', 'nat', 10); fx.stability(g, 'OTT', 5); } },
      { label: 'Crush the Committee', tooltip: '−15 stability', ai: 1, effect: (g) => fx.stability(g, 'OTT', -15) },
    ],
  },
  {
    id: 'bosnian_crisis', title: 'The Bosnian Crisis', pic: 'diplomacy', who: ['AUH'], date: [1908, 10], news: true,
    trigger: (g) => owns(g, 'AUH', 'Sarajevo'),
    desc: 'Occupied since 1878, Bosnia-Herzegovina is still nominally Ottoman. Foreign Minister Aehrenthal proposes formal annexation — Serbia will be furious, and Russia humiliated.',
    options: [
      { label: 'Annex Bosnia-Herzegovina', tooltip: 'Serbia and Russia are enraged', ai: 10, effect: (g) => { fx.rel(g, 'AUH', 'SER', -30); fx.rel(g, 'AUH', 'RUS', -25); fx.warSupport(g, 'SER', 15); fx.flag(g, 'bosnian_crisis'); fx.core(g, 'AUH', ['Sarajevo', 'Banja Luka']); } },
      { label: 'Leave matters as they are', ai: 1, effect: (g) => fx.rel(g, 'AUH', 'SER', 10) },
    ],
  },
  {
    id: 'korea_annexed', title: 'Annexation of Korea', pic: 'crown', who: ['JAP'], date: [1910, 8], news: true,
    trigger: (g) => !!g.flags.korea_protectorate && exists(g, 'KOR'),
    desc: 'Korea has been a Japanese protectorate since 1905. The Resident-General proposes to end the pretence and annex the peninsula outright.',
    options: [
      { label: 'Annex Korea', ai: 10, effect: (g) => { fx.annex(g, 'KOR', 'JAP'); for (const p of g.provinces) if (p.owner === 'JAP' && p.cores.includes('KOR')) p.colony = true; } },
      { label: 'Maintain the protectorate', ai: 1, effect: (g) => fx.access(g, 'JAP', 'KOR') },
    ],
  },
  {
    id: 'mexican_revolution', title: 'The Mexican Revolution', pic: 'revolution', who: ['MEX'], date: [1910, 11],
    desc: 'After thirty years of Porfirio Díaz, Francisco Madero calls for revolution. Villa rides in the north and Zapata in the south.',
    options: [{ label: '¡Viva la revolución!', tooltip: '−25 stability, socialists and liberals grow', effect: (g) => { fx.stability(g, 'MEX', -25); fx.pop(g, 'MEX', 'soc', 12); fx.pop(g, 'MEX', 'lib', 8); } }],
  },
  {
    id: 'xinhai_revolution', title: 'The Xinhai Revolution', pic: 'revolution', who: ['CHI'], date: [1911, 10], news: true,
    trigger: (g) => g.nations.CHI.gov === 'absolute_monarchy',
    desc: 'An accidental bomb blast in Wuchang sparks a mutiny, and province after province declares for the revolutionaries. Sun Yat-sen returns from exile. The child emperor\'s regents weigh abdication.',
    options: [
      { label: 'The Qing abdicate — a Republic is born', tooltip: 'China becomes a republic; Mongolia breaks away', ai: 10, effect: (g) => { fx.gov(g, 'CHI', 'republic'); fx.stability(g, 'CHI', -15); releaseNation(g, 'MON', 'CHI'); fx.rel(g, 'MON', 'RUS', 40); } },
      { label: 'Fight for the Dragon Throne', tooltip: '−25 stability', ai: 1, effect: (g) => { fx.stability(g, 'CHI', -25); fx.pop(g, 'CHI', 'lib', 15); } },
    ],
  },
  {
    id: 'treaty_of_fez', title: 'The Treaty of Fez', pic: 'crown', who: ['FRA'], date: [1912, 3], news: true,
    trigger: (g) => exists(g, 'MOR') && !isAtWar(g, 'MOR') && getRel(g, 'FRA', 'GER') < 30,
    desc: 'After the Agadir Crisis, Germany accepts French predominance in Morocco in return for part of the Congo. The Sultan is left no choice but to accept a French protectorate.',
    options: [
      { label: 'Establish the protectorate', tooltip: 'France annexes Morocco (Spain takes Tangier)', ai: 10, effect: (g) => { fx.transfer(g, ['Tangier'], 'SPA', (o) => o === 'MOR'); fx.annex(g, 'MOR', 'FRA'); for (const p of g.provinces) if (p.owner === 'FRA' && p.cores.includes('MOR')) p.colony = true; fx.rel(g, 'FRA', 'GER', -10); } },
      { label: 'Leave the Sultan his throne', ai: 1, effect: (g) => fx.rel(g, 'FRA', 'MOR', 20) },
    ],
  },
  {
    id: 'italo_turkish_war', title: 'The Italo-Turkish War', pic: 'war', who: ['ITA'], date: [1911, 9], until: [1913, 12], news: true,
    trigger: (g) => owns(g, 'OTT', 'Tripoli') && !isAtWar(g, 'ITA'),
    desc: 'Rome has long considered Tripolitania its natural share of the Mediterranean. The Ottoman garrison is weak and the fleet is ready. An ultimatum could be delivered within days.',
    options: [
      {
        label: 'Seize Libya', tooltip: 'War with the Ottoman Empire; Italian troops land at Tripoli', ai: 10,
        effect: (g) => {
          const war = fx.war(g, 'ITA', 'OTT', { name: 'Italo-Turkish War', isolated: true, goal: { type: 'capture', provinces: [P(g, 'Tripoli'), P(g, 'Benghazi')], eventOnWin: 'treaty_of_ouchy', eventTag: 'OTT' } });
          if (war) {
            for (const u of Object.values(g.units)) if (u.owner === 'OTT' && u.prov === P(g, 'Tripoli')) u.str = 40;
            fx.control(g, 'Tripoli', 'ITA');
            for (const u of Object.values(g.units)) if (u.owner === 'OTT' && u.prov === P(g, 'Tripoli')) u.prov = P(g, 'Fezzan');
            fx.units(g, 'ITA', 'Tripoli', 'inf', 4);
            fx.units(g, 'ITA', 'Tripoli', 'art', 1);
          }
        },
      },
      { label: 'Leave Libya to the Turks', ai: 1, effect: (g) => fx.stability(g, 'ITA', -5) },
    ],
  },
  {
    id: 'treaty_of_ouchy', manual: true, title: 'Treaty of Ouchy', pic: 'peace', who: ['OTT'], scope: 'global',
    desc: 'With Tripoli and Benghazi in Italian hands and the Balkan states mobilising, the Porte must make peace quickly.',
    options: [{ label: 'Cede Libya to Italy', ai: 10, effect: (g) => { fx.endWar(g, g.wars.find((w) => w.name === 'Italo-Turkish War')); fx.transfer(g, ['Tripoli', 'Benghazi', 'Fezzan', 'Kufra', 'Sirte'], 'ITA', (o) => o === 'OTT'); for (const n of ['Tripoli', 'Benghazi', 'Fezzan', 'Kufra', 'Sirte']) g.provinces[P(g, n)].colony = true; } }],
  },
  {
    id: 'balkan_league', title: 'The Balkan League', pic: 'diplomacy', who: ['SER'], date: [1912, 3], news: true,
    trigger: (g) => ['BUL', 'GRE', 'MNT'].every((t) => exists(g, t)) && owns(g, 'OTT', 'Salonika'),
    desc: 'Encouraged by Russia and the Ottoman defeat in Libya, Serbia, Bulgaria, Greece and Montenegro sign secret treaties. Their target: the last Ottoman lands in Europe.',
    options: [
      { label: 'Form the Balkan League', ai: 10, effect: (g) => { for (const t of ['BUL', 'GRE', 'MNT']) { fx.rel(g, 'SER', t, 50); fx.rel(g, 'BUL', 'GRE', 40); } fx.flag(g, 'balkan_league'); } },
      { label: 'Go it alone', ai: 1 },
    ],
  },
  {
    id: 'first_balkan_war', title: 'The First Balkan War', pic: 'war', who: ['SER'], date: [1912, 10], until: [1914, 6], news: true,
    trigger: (g) => !!g.flags.balkan_league && owns(g, 'OTT', 'Salonika') && !isAtWar(g, 'OTT') && !isAtWar(g, 'SER'),
    desc: 'Montenegro fires the first shot. Serbia, Bulgaria and Greece follow within days. Four armies converge on Macedonia and Thrace.',
    options: [
      {
        label: 'Liberate Macedonia!', ai: 10,
        effect: (g) => {
          const goals = ['Üsküp', 'Monastir', 'Salonika', 'Priština', 'Janina', 'Scutari', 'Berat', 'Kavala', 'Adrianople'].map((n) => P(g, n));
          const war = fx.war(g, 'SER', 'OTT', { name: 'First Balkan War', isolated: true, goal: { type: 'capture', provinces: goals, threshold: 0.6, eventOnWin: 'treaty_of_london', eventTag: 'OTT' } });
          for (const t of ['BUL', 'GRE', 'MNT'] as Tag[]) fx.join(g, war, t, 'A');
          for (const t of ['SER', 'BUL', 'GRE'] as Tag[]) fx.warSupport(g, t, 20);
        },
      },
      { label: 'Wait for a better moment', ai: 1 },
    ],
  },
  {
    id: 'treaty_of_london', manual: true, title: 'Treaty of London', pic: 'peace', who: ['OTT'], scope: 'global',
    desc: 'The Ottoman armies in Europe have been routed. The great powers impose a settlement: everything west of the Enos–Midia line is lost, and a new state of Albania is to be created.',
    options: [{ label: 'Sign the treaty', ai: 10, effect: (g) => londonTreaty(g) }],
  },
  {
    id: 'second_balkan_war', title: 'The Second Balkan War', pic: 'war', who: ['BUL'], date: [1913, 6], until: [1913, 12], news: true,
    trigger: (g) => !!g.flags.london_treaty && !isAtWar(g, 'BUL') && (owns(g, 'SER', 'Üsküp') || owns(g, 'GRE', 'Salonika')),
    desc: 'Bulgaria bore the brunt of the fighting, yet Serbia and Greece have divided Macedonia between them. Tsar Ferdinand\'s generals propose a surprise attack on our former allies.',
    options: [
      {
        label: 'Attack Serbia and Greece', ai: 6,
        effect: (g) => {
          const war = fx.war(g, 'BUL', 'SER', { name: 'Second Balkan War', isolated: true });
          fx.join(g, war, 'GRE', 'D');
          fx.join(g, war, 'ROM', 'D');
          fx.join(g, war, 'MNT', 'D');
          if (exists(g, 'OTT') && owns(g, 'BUL', 'Adrianople')) fx.join(g, war, 'OTT', 'D');
        },
      },
      { label: 'Accept the partition', tooltip: '−10 stability, nationalists grow', ai: 4, effect: (g) => { fx.stability(g, 'BUL', -10); fx.pop(g, 'BUL', 'nat', 10); } },
    ],
  },
  // ---------------------------------------------------------------- The Great War
  {
    id: 'sarajevo', title: 'Assassination in Sarajevo', pic: 'war', who: ['AUH'], date: [1914, 6], until: [1916, 12], news: true,
    trigger: (g) => owns(g, 'AUH', 'Sarajevo') && exists(g, 'SER') && !atWar(g, 'AUH', 'SER') && !g.flags.great_war,
    desc: 'Archduke Franz Ferdinand and his wife Sophie have been shot dead in Sarajevo by a young Bosnian Serb. The trail leads to Belgrade. Berlin promises its full support — whatever we decide.',
    options: [
      {
        label: 'Deliver an ultimatum Serbia cannot accept', tooltip: 'War with Serbia. Russia, Germany, France and Britain must choose sides.', ai: 10,
        effect: (g) => {
          const war = fx.war(g, 'AUH', 'SER', { name: 'The Great War', isolated: true, total: true });
          if (war) {
            g.flags.great_war = war.id;
            g.flags.world_war = 1;
            fx.join(g, war, 'MNT', 'D');
            fx.warSupport(g, 'AUH', 20);
            fx.warSupport(g, 'SER', 30);
          }
        },
      },
      { label: 'Accept Serbia\'s concessions', tooltip: '−15 stability; war is avoided — for now', ai: 1, effect: (g) => { fx.stability(g, 'AUH', -15); fx.flag(g, 'july_crisis_averted'); } },
    ],
  },
  {
    id: 'russia_mobilizes', title: 'General Mobilisation', pic: 'war', who: ['RUS'], news: true,
    trigger: (g) => { const w = greatWar(g); return !!w && inWar(g, w, 'SER') && inWar(g, w, 'AUH') && !inWar(g, w, 'RUS'); },
    desc: 'Austria-Hungary has declared war on Serbia. Pan-Slav opinion demands that Russia protect her little Slav brother. The generals warn that mobilisation, once begun, cannot be stopped.',
    options: [
      { label: 'Mobilise in defence of Serbia', tooltip: 'Join the Great War against Austria-Hungary', ai: 10, effect: (g) => { fx.join(g, greatWar(g), 'RUS', 'D'); fx.warSupport(g, 'RUS', 25); } },
      { label: 'Abandon Serbia', tooltip: '−15 stability', ai: 1, effect: (g) => { fx.stability(g, 'RUS', -15); fx.rel(g, 'RUS', 'SER', -40); } },
    ],
  },
  {
    id: 'blank_cheque', title: 'The Schlieffen Plan', pic: 'war', who: ['GER'], news: true,
    trigger: (g) => { const w = greatWar(g); return !!w && inWar(g, w, 'RUS') && inWar(g, w, 'AUH') && !inWar(g, w, 'GER'); },
    desc: 'Russia is mobilising against our Austrian ally. The General Staff\'s plan is clear: knock out France in six weeks by marching through Belgium, then turn east against Russia.',
    options: [
      {
        label: 'Execute the Schlieffen Plan', tooltip: 'War with Russia, France and Belgium', ai: 10,
        effect: (g) => {
          const w = greatWar(g);
          fx.join(g, w, 'GER', 'A');
          fx.join(g, w, 'FRA', 'D');
          fx.join(g, w, 'BEL', 'D');
          fx.warSupport(g, 'GER', 25);
          fx.warSupport(g, 'FRA', 30);
        },
      },
      { label: 'Stand by Austria — but only in the East', tooltip: 'War with Russia and France; Belgium stays neutral', ai: 2, effect: (g) => { const w = greatWar(g); fx.join(g, w, 'GER', 'A'); fx.join(g, w, 'FRA', 'D'); } },
      { label: 'Leave Austria to her fate', tooltip: 'Stay out of the war', ai: 0, effect: (g) => { fx.rel(g, 'GER', 'AUH', -50); fx.stability(g, 'GER', -10); } },
    ],
  },
  {
    id: 'britain_enters', title: 'A Scrap of Paper', pic: 'war', who: ['GBR'], news: true,
    trigger: (g) => { const w = greatWar(g); return !!w && inWar(g, w, 'GER') && (inWar(g, w, 'BEL') || inWar(g, w, 'FRA')) && !inWar(g, w, 'GBR'); },
    desc: (g) => inWar(g, greatWar(g), 'BEL')
      ? 'German armies have crossed into Belgium, whose neutrality Britain guaranteed in 1839. Berlin asks whether we really mean to go to war over "a scrap of paper".'
      : 'Germany is at war with France. Belgium is untouched, and many in the Cabinet argue Britain has no obligation to fight.',
    options: [
      { label: 'Declare war on Germany', ai: 10, effect: (g) => { fx.join(g, greatWar(g), 'GBR', 'D'); fx.warSupport(g, 'GBR', 30); } },
      { label: 'Stay out of the Continental war', ai: 1, effect: (g) => fx.rel(g, 'GBR', 'FRA', -40) },
    ],
  },
  {
    id: 'japan_enters', title: 'Japan and the Great War', pic: 'war', who: ['JAP'], news: true,
    trigger: (g) => { const w = greatWar(g); return !!w && inWar(g, w, 'GBR') && inWar(g, w, 'GER') && !inWar(g, w, 'JAP') && !atWar(g, 'JAP', 'GBR'); },
    desc: 'Britain invokes the alliance. With Germany\'s armies in Europe, Tsingtao and Germany\'s Pacific islands are there for the taking.',
    options: [
      { label: 'Declare war on Germany', ai: 10, effect: (g) => fx.join(g, greatWar(g), 'JAP', 'D') },
      { label: 'Stay neutral', ai: 1 },
    ],
  },
  {
    id: 'ottoman_enters', title: 'The Goeben and the Breslau', pic: 'war', who: ['OTT'], date: [1914, 10], news: true,
    trigger: (g) => { const w = greatWar(g); return !!w && inWar(g, w, 'GER') && !inWar(g, w, 'OTT') && !atWar(g, 'OTT', 'GER'); },
    desc: 'Two German warships have fled into the Dardanelles and been "sold" to us. Enver Pasha wants them to shell the Russian Black Sea ports and bring us into the war on Germany\'s side.',
    options: [
      { label: 'Join the Central Powers', ai: 9, effect: (g) => fx.join(g, greatWar(g), 'OTT', 'A') },
      { label: 'Stay neutral', ai: 1 },
    ],
  },
  {
    id: 'italy_enters', title: 'The Treaty of London', pic: 'diplomacy', who: ['ITA'], date: [1915, 5], news: true,
    trigger: (g) => { const w = greatWar(g); return !!w && inWar(g, w, 'AUH') && !inWar(g, w, 'ITA'); },
    desc: 'Both sides court Rome. The Entente offers Trento, Trieste, Dalmatia and colonies; the Central Powers offer far less. Italy\'s treaty with Vienna is only defensive — and Austria attacked first.',
    options: [
      { label: 'Join the Entente', tooltip: 'War with Austria-Hungary', ai: 8, effect: (g) => { fx.leaveFaction(g, 'ITA'); fx.join(g, greatWar(g), 'ITA', 'D'); fx.claim(g, 'ITA', ['Spalato', 'Laibach']); } },
      { label: 'Honour the Triple Alliance', tooltip: 'War with France and Britain', ai: 1, effect: (g) => fx.join(g, greatWar(g), 'ITA', 'A') },
      { label: 'Remain neutral', ai: 2 },
    ],
  },
  {
    id: 'bulgaria_enters', title: 'Bulgaria Chooses', pic: 'war', who: ['BUL'], date: [1915, 10], news: true,
    trigger: (g) => { const w = greatWar(g); return !!w && inWar(g, w, 'SER') && !inWar(g, w, 'BUL'); },
    desc: 'Berlin promises all of Macedonia if we strike Serbia in the back while Mackensen attacks from the north.',
    options: [
      { label: 'Join the Central Powers', ai: 8, effect: (g) => fx.join(g, greatWar(g), 'BUL', 'A') },
      { label: 'Stay neutral', ai: 2 },
    ],
  },
  {
    id: 'romania_enters', title: 'Romania Enters the War', pic: 'war', who: ['ROM'], date: [1916, 8], news: true,
    trigger: (g) => { const w = greatWar(g); return !!w && inWar(g, w, 'AUH') && !inWar(g, w, 'ROM'); },
    desc: 'The Brusilov Offensive has shaken Austria-Hungary. The Entente promises Transylvania, Bukovina and the Banat if we attack now.',
    options: [
      { label: 'Join the Entente', ai: 7, effect: (g) => fx.join(g, greatWar(g), 'ROM', 'D') },
      { label: 'Stay neutral', ai: 3 },
    ],
  },
  {
    id: 'unrestricted_uboat', title: 'Unrestricted Submarine Warfare', pic: 'navy', who: ['GER'], date: [1917, 1],
    trigger: (g) => { const w = greatWar(g); return !!w && inWar(g, w, 'GER') && inWar(g, w, 'GBR'); },
    desc: 'The Admiralty promises to starve Britain into surrender within six months if the U-boats may sink every ship around the British Isles without warning. The Americans will be outraged.',
    options: [
      { label: 'Unleash the U-boats', tooltip: 'Britain\'s income −20% for a year; the USA turns hostile', ai: 10, effect: (g) => { fx.modifier(g, 'GBR', 'uboats', 'U-boat Campaign', 12, { money: -0.2 }); fx.rel(g, 'GER', 'USA', -50); fx.flag(g, 'uboat_war'); } },
      { label: 'Respect the prize rules', ai: 1 },
    ],
  },
  {
    id: 'usa_enters', title: 'The Zimmermann Telegram', pic: 'war', who: ['USA'], date: [1917, 4], news: true,
    trigger: (g) => { const w = greatWar(g); return !!w && inWar(g, w, 'GER') && !inWar(g, w, 'USA') && (!!g.flags.uboat_war || g.date.y >= 1918); },
    desc: 'British codebreakers have intercepted a German offer to Mexico: Texas, New Mexico and Arizona in return for an alliance. Together with the sinking of American ships, the country is ready for war.',
    options: [
      { label: 'Make the world safe for democracy', tooltip: 'Declare war on Germany; an expeditionary force lands in France', ai: 10, effect: (g) => { fx.join(g, greatWar(g), 'USA', 'D'); fx.warSupport(g, 'USA', 30); if (owns(g, 'FRA', 'Bordeaux')) fx.units(g, 'USA', 'Bordeaux', 'inf', 4); } },
      { label: 'Keep America out of the war', ai: 1, effect: (g) => fx.stability(g, 'USA', 5) },
    ],
  },
  {
    id: 'february_revolution', title: 'The February Revolution', pic: 'revolution', who: ['RUS'], date: [1917, 2], until: [1920, 12], news: true,
    trigger: (g) => g.nations.RUS.gov === 'absolute_monarchy' && isAtWar(g, 'RUS') && (g.nations.RUS.stability < 40 || g.nations.RUS.warExhaustion > 30),
    desc: 'Bread riots in Petrograd; the garrison refuses to fire on the crowds and joins them instead. The Tsar\'s generals advise abdication.',
    options: [
      { label: 'Nicholas II abdicates', tooltip: 'Russia becomes a republic', ai: 10, effect: (g) => { fx.gov(g, 'RUS', 'republic'); fx.stability(g, 'RUS', -5); fx.pop(g, 'RUS', 'soc', 15); fx.flag(g, 'rus_february', nowIndex(g)); } },
      { label: 'Suppress the mutiny', tooltip: '−20 stability', ai: 1, effect: (g) => { fx.stability(g, 'RUS', -20); fx.pop(g, 'RUS', 'soc', 10); } },
    ],
  },
  {
    id: 'october_revolution', title: 'The October Revolution', pic: 'revolution', who: ['RUS'], news: true,
    trigger: (g) => !!g.flags.rus_february && nowIndex(g) - g.flags.rus_february >= 7 && g.nations.RUS.gov === 'republic' && (isAtWar(g, 'RUS') || g.nations.RUS.stability < 40),
    desc: 'The Bolsheviks storm the Winter Palace. Lenin promises "Peace, Land and Bread" — which means peace with Germany at any price.',
    options: [
      {
        label: 'All power to the Soviets!', tooltip: 'Russia becomes the Soviet Union and makes a separate peace (Brest-Litovsk)', ai: 10,
        effect: (g) => {
          fx.gov(g, 'RUS', 'communist');
          fx.stability(g, 'RUS', -10);
          const w = greatWar(g);
          if (w && inWar(g, w, 'RUS')) brestLitovsk(g, w);
          fx.flag(g, 'soviet_union');
        },
      },
    ],
  },
  {
    id: 'armistice', title: 'The Armistice', pic: 'peace', who: ['GER'], date: [1918, 9], news: true,
    trigger: (g) => { const w = greatWar(g); if (!w || !inWar(g, w, 'GER')) return false; const n = g.nations.GER; return n.warExhaustion > 30 || n.stability < 30 || (inWar(g, w, 'USA') && g.date.y >= 1918 && g.date.m >= 10); },
    desc: 'Our allies are collapsing, the Americans arrive by the hundred thousand and the fleet mutinies at Kiel. Ludendorff himself demands an immediate armistice.',
    options: [
      { label: 'Seek an armistice', tooltip: 'Germany capitulates', ai: 9, effect: (g) => { const w = greatWar(g); if (w) capitulate(g, w, 'GER'); } },
      { label: 'Fight to the last man', tooltip: '−20 stability', ai: 1, effect: (g) => fx.stability(g, 'GER', -20) },
    ],
  },
  // ---------------------------------------------------------------- Interwar
  {
    id: 'irish_free_state', title: 'The Anglo-Irish Treaty', pic: 'diplomacy', who: ['GBR'], date: [1921, 12], news: true,
    trigger: (g) => owns(g, 'GBR', 'Dublin'),
    desc: 'After the Easter Rising and a bitter guerrilla war, Sinn Féin\'s delegates are in London. They will accept a Free State in the south; the six counties of Ulster will stay British.',
    options: [
      { label: 'Recognise the Irish Free State', ai: 10, effect: (g) => { releaseNation(g, 'IRE', 'GBR', ['Dublin', 'Cork', 'Galway'].map((n) => P(g, n)).filter((id) => g.provinces[id].owner === 'GBR')); fx.rel(g, 'GBR', 'IRE', 20); } },
      { label: 'Crush the rebellion', tooltip: '−15 stability', ai: 0, effect: (g) => { fx.stability(g, 'GBR', -15); fx.warSupport(g, 'GBR', -10); } },
    ],
  },
  {
    id: 'turkish_republic', title: 'The Republic of Turkey', pic: 'revolution', who: ['OTT'], date: [1922, 9], until: [1930, 12], news: true,
    trigger: (g) => g.nations.OTT.gov !== 'republic' && (!!g.flags.sevres || !owns(g, 'OTT', 'Baghdad')),
    desc: 'Mustafa Kemal\'s nationalists have driven the invaders from Anatolia. The sultanate is abolished. A new, secular Turkey rises from the ruins of the Ottoman Empire.',
    options: [{ label: 'Proclaim the Republic', ai: 10, effect: (g) => { fx.gov(g, 'OTT', 'republic'); fx.rename(g, 'OTT', 'Turkey', '#b0564a', 'Turkish'); fx.pop(g, 'OTT', 'nat', 15); fx.stability(g, 'OTT', 15); cedeIfOwned(g, ['Smyrna', 'Adrianople'], 'GRE', 'OTT'); } }],
  },
  {
    id: 'march_on_rome', title: 'The March on Rome', pic: 'revolution', who: ['ITA'], date: [1922, 10], until: [1930, 12], news: true,
    trigger: (g) => g.nations.ITA.gov !== 'fascist' && g.nations.ITA.gov !== 'communist' && (g.nations.ITA.pop.nat >= 15 || g.nations.ITA.stability < 55),
    desc: 'Thousands of Blackshirts converge on Rome. The King can declare a state of siege — or invite Benito Mussolini to form a government.',
    options: [
      { label: 'Invite Mussolini to govern', tooltip: 'Italy becomes a fascist state', ai: 10, effect: (g) => { fx.gov(g, 'ITA', 'fascist'); g.nations.ITA.aggression = 0.7; fx.warSupport(g, 'ITA', 10); } },
      { label: 'Declare a state of siege', tooltip: '−10 stability', ai: 2, effect: (g) => { fx.stability(g, 'ITA', -10); fx.pop(g, 'ITA', 'nat', -10); } },
    ],
  },
  {
    id: 'ruhr_occupation', title: 'The Occupation of the Ruhr', pic: 'economy', who: ['FRA'], date: [1923, 1], until: [1925, 12],
    trigger: (g) => g.nations.GER?.reparations.some((r) => r.to === 'FRA') && owns(g, 'GER', 'Essen'),
    desc: 'Germany has defaulted on its coal deliveries. Poincaré proposes to send troops into the Ruhr to take what is owed.',
    options: [
      { label: 'Occupy the Ruhr', tooltip: '+80 money; Germany suffers hyperinflation', ai: 10, effect: (g) => { fx.money(g, 'FRA', 80); fx.stability(g, 'GER', -15); fx.pop(g, 'GER', 'nat', 8); fx.pop(g, 'GER', 'soc', 5); fx.rel(g, 'FRA', 'GER', -20); fx.modifier(g, 'GER', 'hyperinflation', 'Hyperinflation', 12, { money: -0.3 }); } },
      { label: 'Negotiate', ai: 2, effect: (g) => fx.rel(g, 'FRA', 'GER', 10) },
    ],
  },
  {
    id: 'dawes_plan', title: 'The Dawes Plan', pic: 'economy', who: ['USA'], date: [1924, 8],
    trigger: (g) => !!g.nations.GER?.reparations.length,
    desc: 'American bankers propose to lend Germany the money to pay its reparations, and to stretch the payments out.',
    options: [{ label: 'Lend to Germany', ai: 10, effect: (g) => { const n = g.nations.GER; for (const r of n.reparations) r.share /= 2; fx.stability(g, 'GER', 10); fx.rel(g, 'USA', 'GER', 20); fx.modifier(g, 'GER', 'golden_twenties', 'Golden Twenties', 60, { money: 0.1, stability: 5 }); } }],
  },
  {
    id: 'great_depression', title: 'Black Tuesday', pic: 'economy', who: ['USA'], date: [1929, 10], news: true,
    desc: 'The New York Stock Exchange has collapsed. Banks fail, loans are recalled from Europe, and world trade shrivels. Across the world, desperate voters turn to the extremes.',
    options: [{ label: 'Brother, can you spare a dime?', effect: (g) => greatDepression(g) }],
  },
  {
    id: 'depression_ends', title: 'Recovery', pic: 'economy', who: ['USA'], date: [1934, 6],
    trigger: (g) => !!g.flags.depression,
    desc: 'Public works, rearmament and cheap money have finally lifted the world out of the worst of the Depression.',
    options: [{ label: 'Happy days are here again', effect: (g) => { g.flags.depression = 0; } }],
  },
  {
    id: 'mukden_incident', title: 'The Mukden Incident', pic: 'war', who: ['JAP'], date: [1931, 9], until: [1936, 12], news: true,
    trigger: (g) => owns(g, 'JAP', 'Port Arthur') && owns(g, 'CHI', 'Mukden') && !isAtWar(g, 'JAP'),
    desc: 'Officers of the Kwantung Army have blown up a stretch of the South Manchuria Railway and blamed Chinese saboteurs. They are already moving on Mukden — Tokyo can support them or rein them in.',
    options: [
      {
        label: 'Occupy Manchuria', tooltip: 'War with China for Manchuria', ai: 10,
        effect: (g) => {
          fx.war(g, 'JAP', 'CHI', { name: 'Manchurian Incident', isolated: true, goal: { type: 'capture', provinces: ['Mukden', 'Kirin', 'Harbin'].map((n) => P(g, n)), threshold: 0.66, eventOnWin: 'manchukuo', eventTag: 'CHI' } });
          fx.units(g, 'JAP', 'Port Arthur', 'inf', 3);
          fx.rel(g, 'JAP', 'USA', -20);
          fx.rel(g, 'JAP', 'GBR', -10);
        },
      },
      { label: 'Rein in the Kwantung Army', tooltip: '−10 stability', ai: 1, effect: (g) => fx.stability(g, 'JAP', -10) },
    ],
  },
  {
    id: 'manchukuo', manual: true, title: 'Manchukuo', pic: 'peace', who: ['CHI'], scope: 'global',
    desc: 'Manchuria is lost. Japan installs the last Qing emperor, Puyi, as the puppet ruler of "Manchukuo". China can only protest to the League of Nations.',
    options: [{ label: 'Sign the Tanggu Truce', effect: (g) => { fx.endWar(g, g.wars.find((w) => w.name === 'Manchurian Incident')); fx.transfer(g, ['Mukden', 'Kirin', 'Harbin', 'Tsitsihar', 'Nenjiang', 'Mudanjiang', 'Hulunbuir', 'Jehol'], 'JAP', (o) => o === 'CHI'); fx.pop(g, 'CHI', 'nat', 10); } }],
  },
  {
    id: 'japanese_militarism', title: 'The May 15 Incident', pic: 'revolution', who: ['JAP'], date: [1932, 5], until: [1938, 12],
    trigger: (g) => g.nations.JAP.gov === 'constitutional_monarchy' && (!!g.flags.depression || g.nations.JAP.pop.nat > 25),
    desc: 'Young naval officers murder Prime Minister Inukai. Party government is finished; the army and navy now decide who governs Japan.',
    options: [
      { label: 'The military takes control', tooltip: 'Japan becomes a militarist (fascist) state', ai: 10, effect: (g) => { fx.gov(g, 'JAP', 'fascist'); g.nations.JAP.aggression = 0.85; } },
      { label: 'Restore civilian government', tooltip: '−15 stability', ai: 1, effect: (g) => fx.stability(g, 'JAP', -15) },
    ],
  },
  {
    id: 'hitler_chancellor', title: 'Hitler Becomes Chancellor', pic: 'revolution', who: ['GER'], date: [1933, 1], until: [1938, 12], news: true,
    trigger: (g) => g.nations.GER.gov !== 'fascist' && g.nations.GER.gov !== 'communist' && g.nations.GER.pop.nat >= 25 && g.nations.GER.stability < 65,
    desc: 'The Depression has made the National Socialists the largest party in the Reichstag. Conservatives around President Hindenburg believe they can control Hitler if they make him Chancellor.',
    options: [
      {
        label: 'Appoint Hitler Chancellor', tooltip: 'Germany becomes a fascist dictatorship, repudiates reparations and rearms', ai: 10,
        effect: (g) => {
          fx.gov(g, 'GER', 'fascist');
          const n = g.nations.GER;
          n.aggression = 0.95;
          n.reparations = [];
          fx.modifier(g, 'GER', 'rearmament', 'Rearmament', 96, { industry: 0.25, manpower: 0.2 });
          fx.claim(g, 'GER', ['Vienna', 'Linz', 'Innsbruck', 'Graz', 'Reichenberg', 'Danzig', 'Posen', 'Kattowitz', 'Strasbourg', 'Metz']);
          fx.warSupport(g, 'GER', 20);
        },
      },
      { label: 'Keep the Weimar coalition', tooltip: '−15 stability', ai: 1, effect: (g) => { fx.stability(g, 'GER', -15); fx.pop(g, 'GER', 'nat', -10); } },
    ],
  },
  {
    id: 'ethiopia_war', title: 'The Abyssinia Crisis', pic: 'war', who: ['ITA'], date: [1935, 10], until: [1938, 12], news: true,
    trigger: (g) => exists(g, 'ETH') && owns(g, 'ITA', 'Eritrea') && !isAtWar(g, 'ITA') && !isAtWar(g, 'ETH'),
    desc: 'A border skirmish at Walwal gives Rome its pretext. Forty years after Adwa, the humiliation can be avenged — whatever the League of Nations says.',
    options: [
      {
        label: 'Invade Ethiopia', ai: 10,
        effect: (g) => {
          fx.war(g, 'ITA', 'ETH', { name: 'Second Italo-Ethiopian War', isolated: true, goal: { type: 'capture', provinces: [P(g, 'Addis Ababa')], eventOnWin: 'ethiopia_falls', eventTag: 'ETH' } });
          fx.units(g, 'ITA', 'Eritrea', 'inf', 4);
          fx.units(g, 'ITA', 'Eritrea', 'art', 2);
          fx.units(g, 'ITA', 'Mogadishu', 'inf', 2);
          fx.rel(g, 'ITA', 'GBR', -25);
          fx.rel(g, 'ITA', 'FRA', -15);
          fx.rel(g, 'ITA', 'GER', 20);
        },
      },
      { label: 'Respect the League', ai: 1, effect: (g) => fx.rel(g, 'ITA', 'GBR', 15) },
    ],
  },
  {
    id: 'ethiopia_falls', manual: true, title: 'The Fall of Addis Ababa', pic: 'peace', who: ['ETH'], scope: 'global',
    desc: 'Emperor Haile Selassie flees into exile and appeals in vain to the League of Nations.',
    options: [{ label: 'Ethiopia is annexed', effect: (g) => { fx.endWar(g, g.wars.find((w) => w.name === 'Second Italo-Ethiopian War')); fx.annex(g, 'ETH', 'ITA'); for (const p of g.provinces) if (p.cores.includes('ETH')) p.colony = true; } }],
  },
  {
    id: 'spanish_civil_war', title: 'The Spanish Civil War', pic: 'revolution', who: ['SPA'], date: [1936, 7], news: true,
    trigger: (g) => g.nations.SPA.gov !== 'fascist',
    desc: 'General Franco\'s Army of Africa rises against the Popular Front government. Germany and Italy send aid to the Nationalists, the Soviet Union to the Republic.',
    options: [
      { label: 'The Nationalists win', tooltip: 'Spain becomes a fascist state', ai: 6, effect: (g) => { fx.gov(g, 'SPA', 'fascist'); fx.stability(g, 'SPA', -20); fx.rel(g, 'SPA', 'GER', 30); fx.rel(g, 'SPA', 'ITA', 30); } },
      { label: 'The Republic survives', tooltip: 'Spain stays a republic', ai: 4, effect: (g) => { fx.gov(g, 'SPA', 'republic'); fx.stability(g, 'SPA', -20); fx.pop(g, 'SPA', 'soc', 15); } },
    ],
  },
  {
    id: 'maginot_line', title: 'The Maginot Line', pic: 'war', who: ['FRA'], date: [1930, 1],
    trigger: (g) => owns(g, 'FRA', 'Metz') || owns(g, 'FRA', 'Nancy'),
    desc: 'Never again will French soil be the battlefield. War Minister André Maginot proposes a chain of concrete fortresses along the German border — at a price that will leave little for tanks and aircraft.',
    options: [
      { label: 'Build the Maginot Line', tooltip: '−120 money; forts along the border; a defensive doctrine (−10% attack) until 1941', ai: 10, effect: (g) => { fx.money(g, 'FRA', -120); for (const n of ['Metz', 'Strasbourg', 'Nancy']) if (owns(g, 'FRA', n)) g.provinces[P(g, n)].fort = 3; fx.modifier(g, 'FRA', 'maginot', 'Maginot Mentality', 132, { atk: -0.1, def: 0.05 }); } },
      { label: 'Invest in a mobile army instead', tooltip: '+10% attack for armour and motorised units', ai: 1, effect: (g) => fx.modifier(g, 'FRA', 'mobile_army', 'Mobile Army', -1, { atk_tank: 0.1, atk_mot: 0.1 }) },
    ],
  },
  {
    id: 'wehrmacht', title: 'The Wehrmacht', pic: 'war', who: ['GER'], date: [1935, 3],
    trigger: (g) => g.nations.GER.gov === 'fascist',
    desc: 'Hitler repudiates the military clauses of Versailles and announces conscription. Guderian\'s panzer theories find a receptive audience.',
    options: [{ label: 'Rebuild the army', tooltip: 'Conscription, experienced cadres and panzer doctrine (+15% attack for 8 years)', ai: 10, effect: (g) => { g.nations.GER.laws.conscription = 'extensive'; fx.modifier(g, 'GER', 'wehrmacht', 'Wehrmacht Doctrine', 96, { atk: 0.15, atk_tank: 0.15 }); for (const u of Object.values(g.units)) if (u.owner === 'GER') u.exp = Math.max(u.exp, 0.3); fx.money(g, 'GER', 150); } }],
  },
  {
    id: 'axis', title: 'The Rome–Berlin Axis', pic: 'diplomacy', who: ['GER'], date: [1936, 10], news: true,
    trigger: (g) => g.nations.GER.gov === 'fascist' && exists(g, 'ITA') && g.nations.ITA.gov === 'fascist',
    desc: 'Mussolini speaks of an "axis" around which the other states of Europe will revolve. Hitler proposes to make it a formal alliance.',
    options: [
      { label: 'Form the Axis', ai: 10, effect: (g) => { fx.faction(g, 'GER', 'Axis', ['ITA', ...(g.nations.JAP?.gov === 'fascist' ? ['JAP'] : [])], '#5a5a5a'); fx.rel(g, 'GER', 'ITA', 40); } },
      { label: 'Go alone', ai: 1 },
    ],
  },
  {
    id: 'marco_polo_bridge', title: 'The Marco Polo Bridge Incident', pic: 'war', who: ['JAP'], date: [1937, 7], until: [1941, 12], news: true,
    trigger: (g) => g.nations.JAP.gov === 'fascist' && exists(g, 'CHI') && !atWar(g, 'JAP', 'CHI') && owns(g, 'JAP', 'Mukden'),
    desc: 'Shots in the night near Peking. The army demands a decisive blow that will bring China to its knees in three months.',
    options: [
      { label: 'Total war with China', ai: 10, effect: (g) => { fx.war(g, 'JAP', 'CHI', { name: 'Second Sino-Japanese War', isolated: true }); fx.rel(g, 'JAP', 'USA', -20); fx.units(g, 'JAP', 'Mukden', 'inf', 4); } },
      { label: 'Localise the incident', ai: 1 },
    ],
  },
  {
    id: 'anschluss', title: 'Anschluss', pic: 'crown', who: ['GER'], date: [1938, 3], until: [1941, 12], news: true,
    trigger: (g) => g.nations.GER.gov === 'fascist' && exists(g, 'AUS') && !isAtWar(g, 'AUS'),
    desc: 'Austrian Nazis demand union with the Reich. Chancellor Schuschnigg\'s plebiscite must be stopped before it can be held.',
    options: [
      { label: 'Unite Austria with the Reich', tooltip: 'Austria decides whether to resist', ai: 10, effect: (g) => triggerEvent(g, 'anschluss_demand', 'AUS') },
      { label: 'Not yet', ai: 1 },
    ],
  },
  {
    id: 'anschluss_demand', manual: true, title: 'German Ultimatum', pic: 'crown', who: [], scope: 'global',
    desc: 'German troops are massing on the border. Berlin demands that the government resign and invite the Wehrmacht in.',
    options: [
      { label: 'Yield', tooltip: 'Austria is annexed by Germany', ai: 9, effect: (g, tag) => fx.annex(g, tag, 'GER') },
      { label: 'Resist', tooltip: 'War with Germany', ai: 1, effect: (g, tag) => fx.war(g, 'GER', tag) },
    ],
  },
  {
    id: 'munich', title: 'The Sudeten Crisis', pic: 'diplomacy', who: ['GER'], date: [1938, 9], until: [1941, 12], news: true,
    trigger: (g) => g.nations.GER.gov === 'fascist' && owns(g, 'CZE', 'Reichenberg') && !isAtWar(g, 'GER'),
    desc: 'Hitler demands the German-speaking Sudetenland. Britain and France call a conference at Munich to preserve the peace.',
    options: [
      { label: 'Demand the Sudetenland', ai: 10, effect: (g) => triggerEvent(g, 'munich_agreement', 'CZE') },
      { label: 'Drop the demand', ai: 1 },
    ],
  },
  {
    id: 'munich_agreement', manual: true, title: 'The Munich Agreement', pic: 'diplomacy', who: [], scope: 'global',
    desc: 'Chamberlain and Daladier have agreed to Hitler\'s demands over our heads. We can yield — or fight alone.',
    options: [
      { label: 'Yield the Sudetenland', tooltip: 'Reichenberg goes to Germany', ai: 9, effect: (g) => { fx.transfer(g, ['Reichenberg'], 'GER', (o) => o === 'CZE'); fx.flag(g, 'munich'); fx.stability(g, 'CZE', -20); } },
      { label: 'Fight!', ai: 1, effect: (g, tag) => fx.war(g, 'GER', tag, { name: 'Sudeten War' }) },
    ],
  },
  {
    id: 'guarantee_poland', title: 'Peace for Our Time?', pic: 'diplomacy', who: ['GBR'], date: [1939, 3], until: [1941, 12], news: true,
    trigger: (g) => exists(g, 'POL') && g.nations.GER.gov === 'fascist' && (!!g.flags.munich || !exists(g, 'CZE') || g.date.y >= 1939),
    desc: 'The Wehrmacht has marched into Prague — Munich is torn up. Poland is plainly next. The Cabinet proposes a guarantee of Polish independence, together with France.',
    options: [
      { label: 'Guarantee Poland', ai: 10, effect: (g) => { fx.guarantee(g, 'GBR', 'POL'); fx.guarantee(g, 'FRA', 'POL'); if (g.flags.munich) fx.annex(g, 'CZE', 'GER'); fx.warSupport(g, 'GBR', 20); fx.warSupport(g, 'FRA', 15); } },
      { label: 'Poland is not our concern', ai: 1, effect: (g) => { if (g.flags.munich) fx.annex(g, 'CZE', 'GER'); } },
    ],
  },
  {
    id: 'molotov_ribbentrop', title: 'The Molotov–Ribbentrop Pact', pic: 'diplomacy', who: ['GER'], date: [1939, 8], until: [1941, 5], news: true,
    trigger: (g) => g.nations.GER.gov === 'fascist' && exists(g, 'RUS') && g.nations.RUS.gov === 'communist' && !atWar(g, 'GER', 'RUS'),
    desc: 'The world is stunned: the sworn enemies, Nazi Germany and the Soviet Union, sign a pact of non-aggression. A secret protocol divides Eastern Europe between them.',
    options: [
      { label: 'Sign the pact', ai: 10, effect: (g) => { fx.nap(g, 'GER', 'RUS', 120); fx.claim(g, 'RUS', ['Vilna', 'Lemberg', 'Brest-Litovsk', 'Pinsk', 'Białystok', 'Riga', 'Reval', 'Kovno', 'Kishinev']); fx.flag(g, 'mr_pact'); } },
      { label: 'Never deal with the Bolsheviks', ai: 1 },
    ],
  },
  {
    id: 'case_white', title: 'Case White', pic: 'war', who: ['GER'], date: [1939, 8], until: [1942, 12], news: true,
    trigger: (g) => g.nations.GER.gov === 'fascist' && exists(g, 'POL') && !atWar(g, 'GER', 'POL') && !g.flags.ww2,
    desc: 'Danzig and the Corridor. Poland refuses every demand, trusting in London and Paris. The generals are ready; a staged "Polish attack" on a radio station at Gleiwitz will provide the pretext.',
    options: [
      {
        label: 'Invade Poland', tooltip: 'Britain and France will declare war', ai: 10,
        effect: (g) => {
          const war = fx.war(g, 'GER', 'POL', { name: 'Second World War', total: true, callAllies: false });
          if (war) {
            g.flags.ww2 = war.id;
            g.flags.world_war = 1;
          }
        },
      },
      { label: 'Negotiate over Danzig', ai: 1, effect: (g) => fx.stability(g, 'GER', -5) },
    ],
  },
  {
    id: 'soviet_poland', title: 'The Soviet Invasion of Poland', pic: 'war', who: ['RUS'], news: true,
    trigger: (g) => !!g.flags.mr_pact && !!ww2(g) && inWar(g, ww2(g), 'POL') && g.nations.RUS.gov === 'communist',
    desc: 'The Polish army is collapsing before the German onslaught. The Red Army is poised to cross the eastern border "to protect Ukrainians and Belorussians".',
    options: [
      { label: 'Take our share', ai: 10, effect: (g) => { cedeIfOwned(g, ['Vilna', 'Lemberg', 'Brest-Litovsk', 'Pinsk', 'Białystok'], 'POL', 'RUS'); } },
      { label: 'Stay behind our borders', ai: 1 },
    ],
  },
  {
    id: 'italy_ww2', title: 'Italy Enters the War', pic: 'war', who: ['ITA'], date: [1940, 6], news: true,
    trigger: (g) => { const w = ww2(g); return !!w && inWar(g, w, 'GER') && inWar(g, w, 'FRA') && !inWar(g, w, 'ITA') && g.nations.ITA.gov === 'fascist'; },
    desc: 'France is collapsing. Mussolini needs "a few thousand dead" to sit at the peace table as a victor.',
    options: [
      { label: 'Declare war on France and Britain', ai: 10, effect: (g) => fx.join(g, ww2(g), 'ITA', 'A') },
      { label: 'Stay non-belligerent', ai: 1 },
    ],
  },
  {
    id: 'barbarossa', title: 'Operation Barbarossa', pic: 'war', who: ['GER'], date: [1941, 6], until: [1943, 12], news: true,
    trigger: (g) => g.nations.GER.gov === 'fascist' && exists(g, 'RUS') && g.nations.RUS.gov === 'communist' && !atWar(g, 'GER', 'RUS') && !!ww2(g) && (!exists(g, 'FRA') || !inWar(g, ww2(g), 'FRA')),
    desc: 'France has fallen. Three million men stand along the Soviet border. "We have only to kick in the door and the whole rotten structure will come crashing down."',
    options: [
      { label: 'Launch Barbarossa', ai: 10, effect: (g) => { g.nations.GER.naps = g.nations.GER.naps.filter((x) => x.tag !== 'RUS'); const w = ww2(g); if (w) fx.join(g, w, 'RUS', 'D'); else fx.war(g, 'GER', 'RUS'); for (const t of ['ROM', 'HUN', 'FIN']) if (exists(g, t) && getRel(g, t, 'GER') > 20) fx.join(g, ww2(g), t, 'A'); } },
      { label: 'Keep the pact', ai: 1 },
    ],
  },
  {
    id: 'pearl_harbor', title: 'Pearl Harbor', pic: 'war', who: ['JAP'], date: [1941, 12], until: [1944, 12], news: true,
    trigger: (g) => g.nations.JAP.gov === 'fascist' && exists(g, 'USA') && !atWar(g, 'JAP', 'USA') && (!!ww2(g) || isAtWar(g, 'JAP')),
    desc: 'The American oil embargo leaves the fleet a year of fuel. Admiral Yamamoto\'s carriers can strike the Pacific Fleet at anchor in Hawaii while the army seizes the oil of the Dutch East Indies.',
    options: [
      {
        label: 'Climb Mount Niitaka', tooltip: 'War with the USA, Britain and the Netherlands', ai: 10,
        effect: (g) => {
          const w = ww2(g);
          if (w && exists(g, 'USA')) {
            fx.join(g, w, 'JAP', 'A');
            fx.join(g, w, 'USA', 'D');
            fx.join(g, w, 'HOL', 'D');
            fx.join(g, w, 'GBR', 'D');
          } else fx.war(g, 'JAP', 'USA', { name: 'Pacific War' });
          const us = g.nations.USA;
          if (us) us.navy.bb = Math.max(0, us.navy.bb - 6);
          fx.warSupport(g, 'USA', 40);
        },
      },
      { label: 'Accept the American terms', tooltip: '−25 stability', ai: 1, effect: (g) => fx.stability(g, 'JAP', -25) },
    ],
  },
  {
    id: 'usa_ww2', title: 'The Arsenal of Democracy', pic: 'war', who: ['USA'], date: [1941, 12], until: [1945, 6], news: true,
    trigger: (g) => { const w = ww2(g); return !!w && !inWar(g, w, 'USA') && inWar(g, w, 'GBR') && inWar(g, w, 'GER') && (g.date.y >= 1942 || isAtWar(g, 'USA')); },
    desc: 'Britain fights on, but cannot win alone. The President believes America can no longer stand aside.',
    options: [
      { label: 'Declare war on the Axis', ai: 10, effect: (g) => fx.join(g, ww2(g), 'USA', 'D') },
      { label: 'Stay neutral', ai: 1 },
    ],
  },
  {
    id: 'atomic_bomb', title: 'Trinity', pic: 'science', who: ['USA'], date: [1945, 7],
    trigger: (g) => exists(g, 'JAP') && atWar(g, 'USA', 'JAP'),
    desc: 'In the New Mexico desert, the Manhattan Project has detonated the first atomic bomb. It can be used on Japan within weeks.',
    options: [
      { label: 'Drop the bomb', tooltip: 'Japan\'s stability and war support collapse', ai: 10, effect: (g) => { fx.stability(g, 'JAP', -50); fx.warSupport(g, 'JAP', -50); g.nations.JAP.warExhaustion += 40; } },
      { label: 'Invade the home islands', ai: 1 },
    ],
  },
];

// ---- random events (majors and the player) -------------------------------------------------

const RANDOM: EventDef[] = [
  { id: 'r_strike', title: 'General Strike', pic: 'revolution', aiRandom: true, scope: 'repeat', cooldown: 36, chance: 0.004, who: MAJORS_AND(), date: [1900, 6],
    trigger: (g, t) => g.nations[t].pop.soc > 12,
    desc: 'Dockers, miners and railwaymen have walked out together. The country is at a standstill.',
    options: [
      { label: 'Meet their demands', tooltip: '−40 money, +5 stability', effect: (g, t) => { fx.money(g, t, -40); fx.stability(g, t, 5); fx.pop(g, t, 'soc', 2); } },
      { label: 'Send in the troops', tooltip: '−8 stability, socialists grow', effect: (g, t) => { fx.stability(g, t, -8); fx.pop(g, t, 'soc', 5); } },
    ] },
  { id: 'r_harvest', title: 'Bumper Harvest', pic: 'economy', aiRandom: true, scope: 'repeat', cooldown: 36, chance: 0.004, who: MAJORS_AND(),
    desc: 'Granaries overflow and bread is cheap. The countryside is content.',
    options: [{ label: 'Excellent', tooltip: '+30 money, +3 stability', effect: (g, t) => { fx.money(g, t, 30); fx.stability(g, t, 3); } }] },
  { id: 'r_accident', title: 'Industrial Disaster', pic: 'disaster', aiRandom: true, scope: 'repeat', cooldown: 48, chance: 0.003, who: MAJORS_AND(),
    desc: 'A boiler explosion has torn through one of our largest works. Dozens are dead and production has stopped.',
    options: [
      { label: 'Rebuild at once', tooltip: '−30 money', effect: (g, t) => fx.money(g, t, -30) },
      { label: 'Let the owners pay', tooltip: '−20 industry, −3 stability', effect: (g, t) => { fx.industry(g, t, -20); fx.stability(g, t, -3); } },
    ] },
  { id: 'r_breakthrough', title: 'Scientific Breakthrough', pic: 'science', aiRandom: true, scope: 'repeat', cooldown: 48, chance: 0.003, who: MAJORS_AND(),
    desc: 'Our universities report a remarkable discovery that promises to transform an entire field.',
    options: [{ label: 'Fund the research', tooltip: '+40 research progress', effect: (g, t) => { g.nations[t].research.progress += 40; } }] },
  { id: 'r_anarchist', title: 'Anarchist Outrage', pic: 'revolution', aiRandom: true, scope: 'repeat', cooldown: 60, chance: 0.002, who: MAJORS_AND(), until: [1925, 1],
    desc: 'A bomb has been thrown at a minister\'s carriage. The press demands a crackdown on radicals.',
    options: [
      { label: 'Crack down', tooltip: '+5 stability, liberals lose ground', effect: (g, t) => { fx.stability(g, t, 5); fx.pop(g, t, 'lib', -3); } },
      { label: 'Uphold civil liberties', tooltip: '−3 stability, liberals gain', effect: (g, t) => { fx.stability(g, t, -3); fx.pop(g, t, 'lib', 3); } },
    ] },
  { id: 'r_boom', title: 'Economic Boom', pic: 'economy', aiRandom: true, scope: 'repeat', cooldown: 60, chance: 0.003, who: MAJORS_AND(),
    trigger: (g) => !g.flags.depression,
    desc: 'Share prices are soaring, factories are hiring and the tax receipts have never been better.',
    options: [{ label: 'Prosperity!', tooltip: '+10% money for a year', effect: (g, t) => fx.modifier(g, t, 'boom', 'Economic Boom', 12, { money: 0.1 }) }] },
  { id: 'r_panic', title: 'Financial Panic', pic: 'economy', aiRandom: true, scope: 'repeat', cooldown: 72, chance: 0.002, who: MAJORS_AND(),
    desc: 'A great bank has failed and depositors are queuing around the block at every other.',
    options: [
      { label: 'Bail out the banks', tooltip: '−50 money', effect: (g, t) => fx.money(g, t, -50) },
      { label: 'Let them fail', tooltip: '−10% money for a year, −5 stability', effect: (g, t) => { fx.modifier(g, t, 'panic', 'Financial Panic', 12, { money: -0.1 }); fx.stability(g, t, -5); } },
    ] },
  { id: 'r_rally', title: 'Patriotic Rally', pic: 'politics', aiRandom: true, scope: 'repeat', cooldown: 48, chance: 0.003, who: MAJORS_AND(),
    desc: 'Tens of thousands march behind the flag, singing of past glories and future greatness.',
    options: [
      { label: 'Encourage them', tooltip: '+8 war support, nationalists gain', effect: (g, t) => { fx.warSupport(g, t, 8); fx.pop(g, t, 'nat', 3); } },
      { label: 'Discourage jingoism', tooltip: '+3 stability', effect: (g, t) => fx.stability(g, t, 3) },
    ] },
  { id: 'r_scandal', title: 'Corruption Scandal', pic: 'politics', aiRandom: true, scope: 'repeat', cooldown: 60, chance: 0.003, who: MAJORS_AND(),
    desc: 'A newspaper has revealed that ministers took bribes from armaments contractors.',
    options: [
      { label: 'Sack the ministers', tooltip: '−30 political power', effect: (g, t) => fx.pp(g, t, -30) },
      { label: 'Deny everything', tooltip: '−6 stability', effect: (g, t) => fx.stability(g, t, -6) },
    ] },
  { id: 'r_emigration', title: 'Wave of Emigration', pic: 'economy', aiRandom: true, scope: 'repeat', cooldown: 60, chance: 0.002, who: MAJORS_AND(), until: [1925, 1],
    trigger: (g, t) => g.nations[t].stability < 55,
    desc: 'Ships leave every week crowded with families bound for the Americas.',
    options: [{ label: 'Let them go', tooltip: '−40k manpower, +3 stability', effect: (g, t) => { fx.manpower(g, t, -40); fx.stability(g, t, 3); } }] },
  { id: 'r_army_reform', title: 'Army Reform', pic: 'war', aiRandom: true, scope: 'repeat', cooldown: 72, chance: 0.002, who: MAJORS_AND(),
    desc: 'A reforming general proposes to modernise training and drill across the army.',
    options: [
      { label: 'Approve the reforms', tooltip: '−40 money; all divisions gain experience', effect: (g, t) => { fx.money(g, t, -40); for (const u of Object.values(g.units)) if (u.owner === t) u.exp = Math.min(1, u.exp + 0.2); } },
      { label: 'Tradition is good enough', tooltip: '+20 political power', effect: (g, t) => fx.pp(g, t, 20) },
    ] },
  { id: 'r_epidemic', title: 'Epidemic', pic: 'disaster', aiRandom: true, scope: 'repeat', cooldown: 72, chance: 0.002, who: MAJORS_AND(),
    desc: 'Disease sweeps through the crowded cities. Hospitals are overwhelmed.',
    options: [
      { label: 'Emergency public health measures', tooltip: '−40 money', effect: (g, t) => fx.money(g, t, -40) },
      { label: 'Ride it out', tooltip: '−60k manpower, −4 stability', effect: (g, t) => { fx.manpower(g, t, -60); fx.stability(g, t, -4); } },
    ] },
  { id: 'r_gold', title: 'Gold Strike!', pic: 'economy', scope: 'nation', chance: 0.002, who: MAJORS_AND(),
    desc: 'Prospectors have struck a rich vein of gold in one of our remote provinces.',
    options: [{ label: 'Stake our claim', tooltip: '+80 money', effect: (g, t) => fx.money(g, t, 80) }] },
  { id: 'r_spanish_flu', title: 'The Spanish Flu', pic: 'disaster', scope: 'nation', date: [1918, 10], until: [1919, 12], chance: 0.5, who: MAJORS_AND(),
    desc: 'A new influenza, deadlier than any in living memory, spreads along the troop trains and ships of a world at war.',
    options: [{ label: 'Close the schools and theatres', tooltip: '−80k manpower, −5 stability', effect: (g, t) => { fx.manpower(g, t, -80); fx.stability(g, t, -5); } }] },
];

registerEvents(HIST);
registerEvents(RANDOM);

// ---- helpers used by events ---------------------------------------------------------------

function boerAnnex(g: GameState) {
  const war = g.wars.find((w) => w.name === 'Second Boer War');
  if (war) endWar(g, war, { cede: [], reparations: [], release: [] }, 'peace');
  fx.annex(g, 'TRA', 'GBR');
  fx.annex(g, 'ORA', 'GBR');
  for (const p of g.provinces) if (p.cores.includes('TRA') || p.cores.includes('ORA')) {
    if (!p.cores.includes('GBR')) p.cores.push('GBR');
  }
  g.flags.boer_war = 0;
  fx.stability(g, 'GBR', 5);
}

function londonTreaty(g: GameState) {
  const war = g.wars.find((w) => w.name === 'First Balkan War');
  const europe = ['Üsküp', 'Monastir', 'Salonika', 'Priština', 'Janina', 'Kavala', 'Adrianople', 'Crete'];
  const terms: PeaceTerms = { cede: [], reparations: [], release: [] };
  for (const name of europe) {
    const p = g.provinces[P(g, name)];
    if (p.owner !== 'OTT') continue;
    if (p.controller !== 'OTT') terms.cede.push({ prov: p.id, to: p.controller });
    else if (name === 'Crete' && exists(g, 'GRE')) terms.cede.push({ prov: p.id, to: 'GRE' });
  }
  const alb = ['Scutari', 'Berat'].map((n) => P(g, n)).filter((id) => g.provinces[id].owner === 'OTT' || g.provinces[id].cores.includes('ALB'));
  if (alb.length) terms.release.push({ tag: 'ALB', from: 'OTT', provs: alb.filter((id) => g.provinces[id].owner === 'OTT') });
  if (war) endWar(g, war, terms, 'peace');
  else applyTerms(g, terms);
  g.flags.london_treaty = 1;
}

function brestLitovsk(g: GameState, war: War) {
  leaveWar(g, war, 'RUS');
  for (const tag of ['FIN', 'EST', 'LAT', 'LIT', 'POL'] as Tag[]) {
    const provs = g.provinces.filter((p) => p.id && p.owner === 'RUS' && p.cores.includes(tag)).map((p) => p.id);
    if (provs.length) {
      releaseNation(g, tag, 'RUS', provs);
      fx.rel(g, tag, 'GER', 40);
      fx.rel(g, tag, 'RUS', -40);
    }
  }
  fx.stability(g, 'RUS', -10);
  log(g, 'The Treaty of Brest-Litovsk: Russia leaves the war and gives up Poland, Finland and the Baltic lands.', 'diplo', { tags: ['RUS', 'GER'] });
}

function greatDepression(g: GameState) {
  g.flags.depression = 1;
  for (const n of Object.values(g.nations)) {
    if (!n.alive) continue;
    fx.modifier(g, n.tag, 'depression', 'Great Depression', 54, { money: -0.2, industry: -0.1 });
    fx.stability(g, n.tag, -10);
  }
}

// ---- peace treaties hooked into capitulation ------------------------------------------------

capitulationHooks.push((g, war, loser) => {
  if (war.name === 'Second Boer War' && (loser === 'TRA' || loser === 'ORA')) {
    boerAnnex(g);
    fx.news(g, 'Treaty of Vereeniging', 'The Boer republics have surrendered and are annexed to the British Empire.');
    return true;
  }
  if (war.name === 'Second Boer War' && loser === 'GBR') {
    endWar(g, war, { cede: [{ prov: P(g, 'Kimberley'), to: 'ORA' }, { prov: P(g, 'Natal'), to: 'TRA' }], reparations: [], release: [] }, 'peace');
    return true;
  }
  if (war.id !== g.flags.great_war) return false;
  if (loser === 'GER' && sideOf(war, 'GER')) {
    versailles(g, war);
    return true;
  }
  if (loser === 'AUH' && sideOf(war, 'AUH') && (war.attackers.length > 1 || war.defenders.length > 1)) {
    dissolveAustria(g, war);
    return true;
  }
  if (loser === 'OTT' && sideOf(war, 'OTT')) {
    sevres(g, war);
    return true;
  }
  return false;
});

function versailles(g: GameState, war: War) {
  const winners = sideOf(war, 'GER') === 'A' ? war.defenders : war.attackers;
  const win = (t: Tag) => winners.includes(t) && exists(g, t);
  // every remaining Central Power surrenders with Germany
  for (const t of (sideOf(war, 'GER') === 'A' ? war.attackers : war.defenders).filter((x) => x !== 'GER')) {
    if (t === 'AUH') dissolveAustria(g, war, true);
    else if (t === 'OTT') sevres(g, war, true);
  }
  if (win('FRA')) cedeIfOwned(g, ['Strasbourg', 'Metz'], 'GER', 'FRA');
  cedeIfOwned(g, ['Hadersleben'], 'GER', 'DEN');
  const polish = ['Posen', 'Danzig', 'Kattowitz'].map((n) => P(g, n)).filter((id) => g.provinces[id].owner === 'GER');
  if (polish.length) releaseNation(g, 'POL', 'GER', polish);
  const colonies: [string[], Tag][] = [
    [['Togoland', 'Duala', 'Yaoundé', 'Garoua', 'East Kamerun'], 'FRA'],
    [['Dar es Salaam', 'Tabora', 'Kilimanjaro', 'Mwanza', 'Dodoma', 'Mbeya', 'Lindi', 'Windhoek', 'Lüderitz', 'Ovamboland', 'Gobabis', 'Kaiser-Wilhelmsland', 'New Britain'], 'GBR'],
    [['Ruanda-Urundi'], 'BEL'],
    [['Tsingtao'], 'JAP'],
  ];
  for (const [names, to] of colonies) {
    const target = win(to) ? to : winners.find((w) => exists(g, w) && g.nations[w].major) ?? to;
    cedeIfOwned(g, names, 'GER', target);
  }
  fx.reparations(g, 'GER', winners.includes('FRA') ? 'FRA' : winners[0], 0.15, 150);
  if (win('GBR')) fx.reparations(g, 'GER', 'GBR', 0.08, 150);
  fx.modifier(g, 'GER', 'versailles', 'Versailles Diktat', 180, { stability: -8 });
  fx.pop(g, 'GER', 'nat', 12);
  fx.pop(g, 'GER', 'soc', 8);
  if (g.nations.GER.gov !== 'communist') fx.gov(g, 'GER', 'republic');
  fx.disbandTo(g, 'GER', 8);
  const w = g.wars.find((x) => x.id === war.id);
  if (w) endWar(g, w, { cede: [], reparations: [], release: [] }, 'peace');
  g.flags.world_war = 0;
  g.flags.versailles = 1;
  g.pending.push({
    id: g.nextPendingId++, kind: 'notice', title: 'The Treaty of Versailles',
    desc: 'In the Hall of Mirrors, Germany signs the peace. Alsace-Lorraine returns to France, Poland is reborn, the German colonies are divided among the victors, the army is cut to a shadow and Germany must pay reparations for years to come. Many Germans call it a "Diktat" — and swear it will not stand.',
    options: [{ label: 'The war to end all wars is over' }], data: { pic: 'peace', news: true },
  });
}

function dissolveAustria(g: GameState, war: War, silent = false) {
  const winners = sideOf(war, 'AUH') === 'A' ? war.defenders : war.attackers;
  const won = (t: Tag) => winners.includes(t) && exists(g, t);
  const auh = (id: number) => g.provinces[id].owner === 'AUH';
  const byCore = (tag: string) => g.provinces.filter((p) => p.id && p.owner === 'AUH' && p.cores.includes(tag)).map((p) => p.id);
  if (won('ITA')) for (const id of byCore('ITA')) fx.transfer(g, [g.provinces[id].name], 'ITA');
  if (won('ROM') || exists(g, 'ROM')) for (const id of byCore('ROM')) fx.transfer(g, [g.provinces[id].name], 'ROM');
  if (exists(g, 'POL')) for (const id of byCore('POL')) fx.transfer(g, [g.provinces[id].name], 'POL');
  else releaseNation(g, 'POL', 'AUH', byCore('POL'));
  const yug = byCore('YUG');
  if (exists(g, 'SER')) {
    for (const id of yug) fx.transfer(g, [g.provinces[id].name], 'SER');
    fx.rename(g, 'SER', 'Yugoslavia', '#7a6fb5', 'Yugoslav');
  }
  releaseNation(g, 'CZE', 'AUH', byCore('CZE'));
  releaseNation(g, 'HUN', 'AUH', byCore('HUN'));
  const rest = g.provinces.filter((p) => p.id && auh(p.id)).map((p) => p.id);
  releaseNation(g, 'AUS', 'AUH', rest);
  if (exists(g, 'AUH')) fx.annex(g, 'AUH', 'AUS');
  if (exists(g, 'AUS')) fx.reparations(g, 'AUS', winners.find((w) => exists(g, w) && g.nations[w].major) ?? winners[0], 0.1, 120);
  if (!silent) {
    const w = g.wars.find((x) => x.id === war.id);
    if (w && sideOf(w, 'AUH')) leaveWar(g, w, 'AUH');
    fx.news(g, 'The Dual Monarchy Dissolves', 'Austria-Hungary has fallen apart. Czechoslovakia, Hungary and Austria declare independence; the South Slavs unite with Serbia in a new Kingdom of Yugoslavia; Galicia goes to Poland and Transylvania to Romania.');
  }
}

function sevres(g: GameState, war: War, silent = false) {
  const winners = sideOf(war, 'OTT') === 'A' ? war.defenders : war.attackers;
  const pickWinner = (pref: Tag) => (winners.includes(pref) && exists(g, pref) ? pref : winners.find((w) => exists(g, w) && g.nations[w].major) ?? pref);
  cedeIfOwned(g, ['Baghdad', 'Mosul', 'Basra', 'Jerusalem', 'Amman'], 'OTT', pickWinner('GBR'));
  cedeIfOwned(g, ['Aleppo', 'Damascus', 'Beirut', 'Deir ez-Zor'], 'OTT', pickWinner('FRA'));
  cedeIfOwned(g, ['Mecca', 'Medina', 'Tabuk', 'Asir', 'Hasa', 'Qatar', "Sana'a"], 'OTT', exists(g, 'ARA') ? 'ARA' : pickWinner('GBR'));
  if (exists(g, 'GRE')) cedeIfOwned(g, ['Smyrna', 'Adrianople'], 'OTT', 'GRE');
  for (const p of g.provinces) if (p.id && ['Baghdad', 'Mosul', 'Basra', 'Jerusalem', 'Amman', 'Aleppo', 'Damascus', 'Beirut', 'Deir ez-Zor'].includes(p.name) && p.owner !== 'OTT') p.colony = true;
  g.flags.sevres = 1;
  if (!silent) {
    const w = g.wars.find((x) => x.id === war.id);
    if (w && sideOf(w, 'OTT')) leaveWar(g, w, 'OTT');
    fx.news(g, 'The Treaty of Sèvres', 'The Ottoman Empire is partitioned. Mesopotamia and Palestine become British mandates, Syria and Lebanon French; the Hejaz goes to the Arabs and Smyrna to Greece.');
  }
}
