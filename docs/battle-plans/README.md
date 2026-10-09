# Battle plans: milestones 1 and 2

**Milestone 2 (2026-10-08)** fixed the limitations milestone 1 listed, worked through its priority list (combat
feedback, dynamic fronts, the AI on the same plan API, logistics) and built the 3D pilot in Blender. It is described in
section 0; sections 1–8 are milestone 1's write-up, kept as it was except where marked.

## 0. Milestone 2

### What changed for the player

| Limitation or priority | Now | Engine | Interface | Proof (`plantest`, `plans2.mjs`) |
|---|---|---|---|---|
| One objective per plan | A chain of objectives: right-click the first, shift+right-click the next ones. When one falls the plan goes on to the next and says so (panel note, log). | `BattlePlan.Next`, the objective loop in `Step`, `Legs` (the way between objectives). `Shape` carries the chain; `Check` validates every leg (no neutral ground, ≤ 30 provinces). | Drawing bar lists the chain; fainter arrows for the later legs; the panel's Objective field shows the chain. | Kiaochow → Chefoo: "Kiaochow taken: on to Chefoo", the log entry, Chefoo taken; refusal through neutral Weihaiwei. Browser: chain drawn with shift+right-click. |
| No whole-border front | "Whole border: Empire of Japan" in the drawing bar: the front follows the border wherever it runs. Divisions keep to the theatre they stand in. | `Shape.Enemy`, `Border`, `UpdateFront` recomputes it daily; `Pieces` splits a front into theatres and `Distribute` balances within a theatre. | A chip per enemy along the border, with the count. | Border of 7 provinces (Shantung and the Korean/Kwantung border); all 7 corps divisions placed in Shantung; the front follows Kiaochow's recapture. |
| No fallback line | Draw a fallback line (provinces of ours); **Fall back** calls off the attacks and every division retires to its place on the line and digs in; **Back to the front** prepares the plan again. | `BattlePlan.Fallback`, `PlanStatus.FallingBack`, `FallBack`/`ToFront`, `DistributeFallback`; the dug-in task (`Entrench` stance, not a manual order). | Fallback mode in the drawing bar; pale-blue hatching and the line along its forward edge; the two buttons. | Fall back mid-battle: the battle is left, no attacks, all dug in on the line (trench level shown); back in place facing Tsingchow. Browser: same, a month on. |
| Plans were land-only | A landing: choose enemy coast; the divisions make for a harbour of ours with a sea route, embark, cross (troopships needed) and take the shore, then go on overland. (Paradrops: no airborne units in the game.) | `Shape.Landing`, `FindPort` (`SeaLanes.Course`), `Coasts`; Embark orders + `Naval.Sail`; Embarking / AtSea / Landing tasks; a blocked landing is retried every 3 days. | Landing toggle; coast lit; the sea arrow from the harbour. | Kiaochow from Tientsin: blocked with 0 troopships ("Not enough troopships…"), then embarked, at sea, ashore, plan complete; no neutral ground. |
| No AI plans | The computer at war with the player plans as the player does: one plan per stretch of the border, divisions within two links assigned (a capital garrison kept), an objective within reach, executed when ready and the odds are good, paused when they turn bad. It never makes a risky attack (it holds and says why). Held back by its war aims (`hold:`, `sitzkrieg`) it makes no plans. Wars between computer nations keep the ordinary AI. | `AiReview` (in `AI.Military`); the ordinary AI leaves plan divisions alone. | The player does not see enemy plans. | Japan: no plans while held; then two plans (Shantung, Manchuria), its Shantung divisions facing Shantung; no attack below 0.8× in 30 days ("Holding before Tsinan: 0.01×, too risky"); plans given up when held again. |
| Pushback untested | Tested: Japan attacks in strength; our divisions report "Defending Tsinan against an attack: day 1 of the battle, the attackers have broken 36% of the defence"; Tsinan lost, our front is redrawn to take it in. | `BattlePlan.Behind`: ground of ours along the front taken by the enemy joins the front. | — | `planwar-ai` fixture scenario. |
| Flat attack-only planning bonus | The bonus depends on doctrine and the general: base +10%; General Staff +10%, Combined Arms +5%; telephones ×1.15 and radio ×1.25 planning speed; Mobile Warfare ×1.5 speed but a quarter lower; the commanding general's trait (Organiser ×1.5 speed, Offensive +5%, Mobile ×1.25, Defensive: full bonus on defence). On defence half the bonus. | `Planning`, `AttackBonus`, `DefenceBonus` (in `Military`'s defence). | Readiness tooltip lists the cap, days to prepare, each part. | No doctrine: +10%, 1/14 a day; General Staff + telephones + Yuan Shikai: +20%, 1.725/14 a day; defence ×1.10, and ×1.20 under Song Qing. |
| **1. Combat feedback** | Each division's last battle: "Took Chefoo after 5 days of battle (casualties 16k against 21k)", or "The attack on Chefoo failed after 3 days: it ran out of steam (the engine had rated it 2.67×; casualties 10k against 5,433); against us: Hills: attack −20%, Entrenched ×1, Our supply 76%". In battle: day, front line or reserve, the engine's ratio, how far the defence is broken, losses. The odds at the spearhead on the map (a tag on the province: 3.6×, coloured; "open" when undefended) and in the panel. | `TrackBattle`, the report when the battle ends (waits for the march in), `Against` (the engine's notes that told against us), `Estimate`. | A "Today / n days ago" line per division; the odds tag; the Spearhead field. | The reports and the odds = `Military.Preview` for the divisions facing the spearhead. |
| **2. Encirclement warning** | Divisions cut off (no supply line reaches them) or in a salient (enemy on three sides, one road back) are warned of, at once. | `Dangers` from `Supply.Levels`, every plan step. | Red warning list; red cross-hatching on the map. | Laichow flagged the moment its division is assigned (engine level 0). |
| **4. Logistics** | A supply map mode (Shift+7): our supply level everywhere, red to green, strong at any zoom, with a legend. The supply forecast along the plan's axis (as if taken, its railways not yet converted). Railways change hands damaged: 5 days' repair on the taker's own land, 10 days' conversion after foreign conquest; meanwhile no trains and no rail haulage. No readiness while out of supply. | `supplyMap` bridge call; `Supply.Forecast` (`Compute` with extra provinces); `Province.RailReady`, `Roads.Mode`, `Supply.HaulDays`; readiness counts only supplied divisions. | Map mode button and legend; "Supply ahead" in the panel; "Out of use: n d" on the province's railway. | Forecast = `Supply.Forecast`; rail: converted on capture, repaired on recapture, trains again after the days; readiness 0 for an out-of-supply plan. |
| Chinese | Every new string and engine reason has a translation. | — | `i18n/zh/plans.ts` | Browser: the plan panel in Chinese has no English left. |

### Engine fixes found on the way (affect everything, not just plans)

- A division ready to attack still carried yesterday's "Recovering" task when the line counted who was coming: it was
  counted twice ("1 of 6 divisions ready" with 5). Fixed in `Coordinate`.
- A blocked plan attack or landing was never retried; now every 3 days.
- A battle report was written before the winners had marched in ("Left the battle" instead of "Took"); it now waits.
- Falling back was overridden when the objective fell meanwhile.
- A withdrawn attack read "the attack on X was ran out of steam"; fixed in `Military.EndBattle`.

### History

Rail conversion first made the Second Revolution fail in seed 5 (Yuan's army could not use the lines it retook from
the KMT). Fix: repair, not conversion, on the taker's own core land (a civil war on one country's lines), and shorter
delays (5 / 10 days). It also raised Japan's war exhaustion in China; Japan collapsed in October 1942 in seed 1912.
Fix in event data: the Marco Polo Bridge event now gives Japan "National Spiritual Mobilisation" (the Konoe cabinet's
movement of September 1937): +15 war support for 96 months. All 10 seeds (1900 7 42 3 5 11 77 99 2024 1912) again pass
every milestone: Second Revolution (Jul 1913), the Beiyang government's fall (Jun 1928; Apr 1928 in seed 42), Marco
Polo Bridge (Jul 1937), no Chinese surrender, the Jewel Voice broadcast (Aug 1945), the PRC (Oct 1949). Japan's war
exhaustion in January 1942 now ranges 17–100 across the seeds (before: 20–59); the margin is the mobilisation modifier.

### Verification (all run on 2026-10-08)

| Check | Result |
|---|---|
| `IronFront.Sim.dll plantest` (milestone 1's run plus `PlanTest2.cs`) | 158 passed, 0 failed |
| `armytest` | 40 passed, 0 failed |
| `combattest` | all expectations met |
| `webtest` (every bridge call) | all ok |
| 10-seed history (`sim 1953`) | all milestones in all 10 seeds |
| WebAssembly engine (`npm run engine`), web build (`npm run build`), `tsc` | built, 0 errors |
| Browser, 1280×720 (Playwright, `plans2.mjs`) | 25 passed, 0 failed |
| Browser, milestone 1's scenario (`planui.mjs`) | 22 of 23: every functional check passed, through "the objective is taken"; the last screenshot timed out under load (other tests ran alongside), so the final no-page-errors check did not run. A clean rerun alone was in progress at commit time. |
| Browser, the 3D pilot (`stands.mjs`, on the GPU) | 9 passed, 0 failed |

The browser tests now run against a dev server without hot reload (`NO_HMR=1`, the `iron-front-test` launch entry on
port 5174): with hot reload, a slow socket made Vite reload the page in the middle of a run.

### Files changed in milestone 2

- **Engine:** `Core/Sim/BattlePlans.cs` (most of it), `Military.cs` (rail repair/conversion, the defence bonus, the
  withdrawal wording), `Roads.cs` and `Supply.cs` (railways out of use; `Supply.Forecast`), `Types.cs`
  (`Province.RailReady`), `AI.cs` (`AiReview`; plan divisions left alone), `Data/EventsHistorical.cs` (National Spiritual
  Mobilisation).
- **Bridge:** `tools/Web/WebGameMore.cs` (plan shapes, `planCheck` legs, plan rows, `supplyMap`), `WebGame.cs` (rail
  days), `WebFixtures.cs` (`planwar-ai`).
- **Tests:** `tools/Sim/PlanTest2.cs` (new), `PlanTest.cs`; `tools/browser-tests/plans2.mjs`, `stands.mjs` (new),
  `planui.mjs`.
- **Interface:** `ui/PlanPanel.tsx`, `app/controller.ts`, `app/store.ts`, `types.ts`, `render/terrain.ts` (danger and
  fallback overlays), `render/MapRenderer.ts` (strong fills for the supply mode), `ui/Command.tsx`, `ui/Hud.tsx`,
  `ui/ProvincePanel.tsx`, `ui/Menu.tsx` (Field Manual, both languages), `hoi.css`, `i18n/zh/plans.ts`,
  `i18n/zh/catalog.ts`.
- **3D pilot:** `tools/blender/mh_soldier.py`, `beiyang_soldier.py`, `infantry_stand.py`;
  `iron-front/public/models/infantry_stand.glb`, `infantry_stand_lod0.glb`; `render/stands.ts`, `render/standview.ts`,
  `render/units.ts`, `app/bench.ts`.
- **Tooling:** `iron-front/vite.config.ts` (`NO_HMR`), `.claude/launch.json` (`iron-front-test`).

### The 3D pilot

See section 8 (replaced): a stand of four Beiyang infantrymen on real human bodies, built from code in Blender.

---


This milestone adds battle plans to Iron Front's war command, after the design principles of Hearts of Iron IV. The
artwork, names and interface are Iron Front's own.

- **The flow.** A player selects a corps or an army, presses **K** and draws a front along the enemy border. They pick
  an objective and confirm.
- **Preparation.** The divisions take up their places along the line, and readiness builds an attack bonus.
- **Execution.** On execution, the C# engine gives every division ordinary orders each day through the existing order
  framework. It updates the front as it moves.
- **Reasons.** The engine writes, for every division, the reason the plan panel shows.

The plan's state is saved with the game.

Status as of 2026-10-08: implemented and verified. Tests and screenshots are listed below. Nothing has been committed,
pushed or deployed.

---

## 1. Research (primary sources)

| Source | What we took from it |
|---|---|
| Paradox, *Hearts of Iron IV — 45th Development Diary* (19 Feb 2016), forum.paradoxplaza.com/forum/threads/909353 | See the list below. |
| Paradox, *HOI4 Dev Diary — Supply and Mulberry Harbors* (2021), forum.paradoxplaza.com/forum/developer-diary/1481424 | See the list below. |
| hoi4.paradoxwikis.com, *Land battle* / *Land organisation* (Paradox-hosted, community-edited: secondary) | Combat width, attack against defence or breakthrough, organisation as the breaking point, no organisation recovery in battle. This is already in the engine from the previous combat milestone. |

**From the 45th development diary:**
- Plans are drawn per army. A front line is assigned along the border with a nation, or a part of it. Offensive lines
  with an axis of attack run from that front.
- Manual override is always possible. The system is "not allowed to be clever": it warns that an attack is too risky
  but makes it anyway.
- A planning bonus builds with preparation, up to a cap, and slowly goes away as the plan progresses.
- Fallback lines and garrison areas exist.
- The player's job is high-level plans, plus watching for opportunities and emergencies.

**From the supply and Mulberry harbors diary:**
- Supply flows from hubs connected to the capital and is lost with distance, terrain and rivers.
- Captured railways need converting before they carry supply.
- The supply map mode shows the spread and the divisions in trouble.

Nothing was copied: no assets, icons or interface layouts. The plan panel, the map overlays and the line styles reuse
Iron Front's existing plate, ribbon and tint systems.

---

## 2. How Iron Front works today (data flow, file paths)

Two kinds of behaviour are distinguished below:
- **Simulation:** the behaviour changes game state.
- **UI-only:** the behaviour only affects what is shown.

| Area | Where | Kind |
|---|---|---|
| Orders (Move, Attack, Hunt …), carried on daily, halted with a reason | `IronFront/Assets/IronFront/Core/Sim/Orders.cs` (`Issue`, `Day`, `Carry`, `Halt`) | Simulation |
| March, attack entry, hourly battles, retreat | `Sim/Military.cs` (`MoveUnits`, `Advance`, `Engage`, `FightBattles`) | Simulation |
| Supply per province; a division is out of supply below 30% | `Sim/Supply.cs` (`Levels`, `Day`; `Unit.Oos`) | Simulation |
| Paths, and who may enter where | `Sim/Roads.cs` (`FindPath`), `Sim/Common.cs` (`Q.CanEnter`) | Simulation |
| Order of a day | `Sim/Turns.cs` `AdvanceDay` | Simulation |
| Save/load: reflection JSON of public fields; missing fields keep their defaults | `Util/Serializer.cs`, `Sim/SaveGame.cs` | Simulation |
| Bridge: JSON calls; per-tick view (`Lite`) | `tools/Web/WebGame.cs`, `WebGameMore.cs` | Bridge |
| Selection, right-click orders, route preview | `iron-front/src/app/controller.ts` | UI-only (it calls the engine) |
| Map overlays: province flags and second overlay, ribbon lines, battle markers | `src/render/terrain.ts`, `network.ts`, `lines.ts`, `units.ts` | UI-only |

---

## 3. Gap matrix

The status of each row is marked in the last column, and the proofs are the checks of
`tools/Sim/PlanTest.cs` (`plantest`).

| Feature | Before this milestone | What the player should get | Engine change | UI change | Proof |
|---|---|---|---|---|---|
| Front line | No concept. Each order went to one province. | Draw a front along a hostile border, one contiguous stretch. | `BattlePlans.Candidates`, `CheckFront` (hostile, borders our land over a land link, contiguous). | Drawing mode (K or the army panel's target button): candidates lit amber; click or shift-drag; the engine's verdict shown live. | Refusals for neutral Tsingtao and Weihaiwei, our own Tsinan, two-piece fronts (Tsingchow+Port Arthur, Tsingchow+Uiju), no divisions; screenshot 02. **Done.** |
| Objective and axis | None | Right-click a province to take; an arrow shows the axis. | `AxisPath`: BFS over land links through our or enemy ground, never a neutral's. | Gold objective tint; the arrow drawn through the axis provinces. | The axis Kiaochow → Chefoo avoids Tsingtao and Weihaiwei; screenshot 03. **Done.** |
| Assign divisions | None | One plan per division; add or remove later. | `Assign` / `Release`; `Unit.Plan`; `Validate` after load and daily. | "Assign selected", "×", "Select all". | One-plan checks straight after each command; screenshot 04. **Done.** |
| Plan in game state and saves | — | It survives save and reload, and old saves load. | `GameState.Plans`, `NextPlanId`, `Order.Plan`, `Unit.Plan` (defaults on old saves). | Plans are sent in every view. | The save/reload check compares status, front, objective, assignments, manual flags, readiness, places, failures and order state; no order is reissued after load. A save with the plan fields stripped loads. Browser: Cmd+S, reload, Continue (screenshot 08). **Done.** |
| Preparation and readiness | None | Divisions move to their places. Readiness builds an attack bonus that wears off. | Readiness changes at most once a game day. +20% attack at full readiness, in `Military.Make` and in the battle estimate notes. | Readiness bar with the bonus; a "Preparing" status. | Readiness 1.00 after the march; "Planning bonus +20%" in the engine's estimate. **Done.** |
| Execution: legal orders | The player ordered each move by hand. | Each division attacks the province in front of it. Empty ground is walked into. The front moves on. | `Step` → `Decide` → `Coordinate` → `Attack`, issuing ordinary `Orders.Issue(..., plan)` + `Military.MoveUnits`. `UpdateFront` follows captures and pushbacks. | Lines coloured by state: amber preparing, red executing, blue paused, green done. | Tsingchow and Kiaochow taken, the front moves to Chefoo, Chefoo taken, plan Completed (fixture: day 82; browser: 1 June 1912); screenshots 05, 06, 09. **Done.** |
| Pause / cancel / edit | — | Control at any time. | `Pause` (no new attacks; joined battles are fought out). `Cancel`/`Release` hand orders back; blocked orders end. `Edit` redraws the front or objective. | Pause/Resume, Edit (redraws in the drawing mode), Cancel plan. | No attacks while paused, and each division says what the pause means. After cancel, the blocked order ends and the division stays put 3 days. **Done.** |
| Manual override | — | Take one division over without upsetting the rest. | Any order given outside the plan (move, stop, hunt …) or a change of posture marks it Manual (`TakeOver`). `ReturnToPlan` gives it back. | A Stop button per row, plus Return; a chip in the army panel. | Stop, moveEx and stance each mark Manual; the other divisions' targets and orders are unchanged; the plan leaves them alone; Return works; screenshot 07. **Done.** |
| Explain every division | The order line only | Why each division does what it does. | Per-division `Task` and `Reason`, written by the code that decides, in the evening after supply and organisation are updated. | The plan panel lists each division's task, reason and target. | See the reason list below. **Done.** |
| No duplicates | — | — | One plan per division (`Assign` moves it). | — | Checked after each command, and daily. **Done.** |
| No abandoned segments | — | — | `Distribute`: every stretch of front keeps at least one division while divisions are spare (the province nearest the objective takes a double share). | — | Checked daily: 0 violations. **Done.** |
| No oscillation | — | — | An assignment is kept while its stretch exists. A move between stretches only happens after 3 days in place. Orders are reissued only when the target changes. | — | 0 flips within 7 days; at most 1 order in any 5 days per division; 25 plan orders for 8 divisions in 82 days. **Done.** |
| No neutral ground | — | — | Candidates, objective and axis are all hostile-only; plan moves keep to our own ground; no strait crossings. | — | No division of a plan ever in or routed through Tsingtao or Weihaiwei, nor at sea. **Done.** |
| No impassable routes | — | — | A plan move uses `MoveUnits(through:false)`. A failure is Blocked, retried every 3 days and reported once; no sea fallback for plan orders. | — | Blocked case (Tsinan → cut-off Laichow): reason matches the engine's `FindPath`, and the division does not wander. **Done.** |
| No endless attacks by exhausted divisions | — | — | No attack below 50% organisation or out of supply. A waiting attack is called off if organisation drops. A division stops after 3 failed risky attacks. | Recovering / Out of supply / Attack stalled rows. | No attack ordered under 50% organisation (checked daily); the stalled scenario makes no attack for 15 days. **Done.** |
| Risky attacks | — | Warn, then attack (HOI4 principle). | Below 0.8× the engine's estimate (`Military.Preview`) → risky. | "— risky" label and the engine's figure. | The displayed odds equal `Military.Preview` (0.3806). **Done.** |
| Coordinated attacks | Not applicable | The line attacks together. | `Coordinate`: ready divisions wait for those moving up or recovering if they would attack alone at under 1×; then all go in from every side. | "Ready, waiting" with "n of m". | Coordination scenario: 1 of 2 waits and both attack on the same day with one order; n of m is checked daily. **Done.** |
| Supply map / logistics UI | Supply bar per division only | — | Not this milestone | Not this milestone | See section 7. **Not done.** |

**Reasons the panel shows.** Each comes from the engine:
- moving up to a place (with the march days), in position, advancing, attacking (with the engine's odds), in battle
  (day N, front line or reserve), defending;
- recovering organisation (with %), out of supply (with %), blocked (with the cause), waiting for the line (n of m and
  the odds), attack stalled (failures), falling back or turning back;
- no target, manual orders, holding (paused or done).

**Engine fixes found on the way.** These affect manual orders too, not just plans:
- The march step grouped a fresh attacker with a division walking back from a failed attack on the same road, pulling
  it back. The group key now includes "walking back" (`Military.MarchDay`).
- A division waiting at the start of a road to attack (organisation below 30%) was treated as marching and lost
  organisation forever. It was stuck. It now rests: there is a `Waiting` flag in `Advance`, and `Supply.Day` counts
  movement only when the unit has actually set off.

**History check.** The second fix made Japan's 1938 AI offensive much more effective, and China surrendered in 2 of 10
seeds. I compensated in event data only: China Quagmire's "Defence of the Interior" now adds +25 war support for 84
months. All 10 seeds again give Japan's surrender in August 1945 and the PRC in October 1949, with no Chinese
surrender.

---

## 4. Files changed

**Engine (shared C#: Unity and the browser's WebAssembly)**
- `IronFront/Assets/IronFront/Core/Sim/BattlePlans.cs` — new: plan types and the plan controller.
- `Sim/Types.cs` — `GameState.Plans`, `NextPlanId`, `Unit.Plan`, `Unit.Waiting` (not saved).
- `Sim/Orders.cs` — `Order.Plan`. `Issue(…, plan)` and `Stop(…, manual)` hand divisions over to manual control. Plan
  orders get no sea fallback and move through our own ground only. Blocked plan orders are retried by the plan.
- `Sim/Turns.cs` — the plan step runs in the evening after upkeep; `BattlePlans.Validate` runs daily.
- `Sim/SaveGame.cs` — `BattlePlans.Validate` runs on load.
- `Sim/Military.cs` — planning bonus in `Make` and in the estimate notes; `MarchDay` group key; `Waiting`.
- `Sim/Supply.cs` — a held or waiting division rests.
- `Data/EventsHistorical.cs` — "Defence of the Interior" +25 war support for 84 months (the history calibration).

**Bridge and tests**
- `tools/Web/WebGameMore.cs` — `planCandidates`, `planCheck`, `planCreate`, `planEdit`, `planCmd`, `planReturn`,
  `fixture`; `PlanRow`; plans added to every view.
- `tools/Web/WebGame.cs` — a posture change hands the division over to manual control; `UnitRow.plan`.
- `tools/Web/WebFixtures.cs` — new: the deterministic "planwar" fixture.
- `tools/Sim/PlanTest.cs` — new: 86 checks.
- `tools/Sim/Program.cs` — the `plantest` command.
- `tools/Sim/IronFront.Sim.csproj` — links `WebFixtures.cs`.
- `tools/browser-tests/planui.mjs` — new: the Playwright scenario.
- `tools/browser-tests/.gitignore` — new: keeps Playwright's local install out of git.

**Interface**
- `iron-front/src/ui/PlanPanel.tsx` — new: the drawing bar and the plan panel.
- `src/app/controller.ts` — drawing mode, plan commands, map lines, overlays, K key, `?fixture=` (dev builds only).
  Also dev-only test hooks (`__prov`, `__provScreen`), and Enter/Space no longer press a focused button in the game.
- `src/app/store.ts` — `planDraft`, `planOpen`, the `plans` outliner section.
- `src/types.ts` — `PlanView`, `PlanUnitView`, `UnitView.plan`.
- `src/render/terrain.ts` — overlay bits for border candidates, the front and the objective.
- `src/ui/ArmyPanel.tsx` — the target button and the plan chip.
- `src/ui/Command.tsx` — the "Battle plans" outliner section.
- `src/ui/App.tsx` — mounts the plan bar and panel.
- `src/ui/Menu.tsx` — a Field Manual section (EN and 中文).
- `src/hoi.css` — styles.
- `src/i18n/zh/plans.ts` — new: Chinese for all new strings and every engine reason.
- `src/i18n/zh/index.ts` — registers `plans.ts`.

**Docs**
- `docs/battle-plans/README.md` — this file.
- `docs/battle-plans/screens/*.jpg` — screenshots.

---

## 5. Verification

| Check | Result |
|---|---|
| `IronFront.Sim.dll plantest` | **86 passed, 0 failed.** It covers: the fixture; drawing refusals; assign, front and objective; blocked and cancel; prepare; execute; capture; manual stop, move and posture; pause; save, reload and resume; completion; whole-run invariants; old save; risky and stalled; coordination. |
| `armytest` | 40 passed, 0 failed |
| `combattest` | all expectations met |
| `webtest` | all calls ok (exit 0) |
| 10 historical seeds (`sim 1953`) | All: Second Revolution 1913, Beiyang falls, Marco Polo Bridge, no Chinese surrender, Japan surrenders August 1945, PRC October 1949 |
| `npm run engine` (WebAssembly) | built |
| `npm run build` (`tsc --noEmit` + Vite) | built (one existing warning about `bench.ts`) |
| Browser, 1280×720, in the Claude desktop app's built-in browser | See the list below. No console errors. |
| Playwright, headless Chromium, 1280×720: `tools/browser-tests/planui.mjs` | **23 passed, 0 failed**, no page errors. See the notes below. |

**Browser run, step by step:**
1. Fixture → select the corps → K → click Tsingchow and Kiaochow. A misclick on Weihaiwei was refused by the engine.
2. Right-click Chefoo → Enter → plan Preparing.
3. Assign the Laichow division → two months → all 8 in position, readiness 100%.
4. Execute: the Laichow row shows "Out of supply (22%)" while the unit's own data says supply 0.22, out of supply.
5. Run: Tsingchow and Kiaochow taken, a Japanese counter-attack, a coordinated wait.
6. Stop the 28th Division → Cmd+S → reload → Continue → plan intact → Return → Pause / Resume.
7. Run → "Battle of Chefoo (4 days): Chinese victory", "Offensive on Chefoo: the objective, Chefoo, is taken." → plan
   Completed.
8. Chinese: the bar and panel are fully translated, and the localizer reports no untranslated plan text.

**Playwright run.** It plays the same sequence with real input: clicks on province interiors, K, right-click, Enter,
Cmd+S, the menu's Continue, and the panel buttons. Its screenshots are in `screens/playwright/`. Notes:
- Playwright and its Chromium were installed with your approval.
- Three world events unrelated to the plan were answered through the engine's own `resolve` call, as the log shows:
  a corruption scandal, a coal trade offer and Tibet. In headless software rendering their window would not answer a
  click. The window itself is outside this milestone.
- The run found a real interface bug, now fixed. After a panel button was clicked, Enter (skip a month) also pressed
  that focused button, so "Execute", by then turned into "Pause", paused the plan. Space had the same problem. In the
  game screen, Enter and Space are now only the clock's keys, except inside dialogs (`controller.ts`, `hotkeyOnButton`).

**Screenshots** (`docs/battle-plans/screens/`):

| # | File | What it shows |
|---|---|---|
| before | `before-live-army-panel.jpg` | The live site's army panel (no plans) |
| 01 | `01-fixture-start.jpg` | The fixture |
| 02 | `02-draw-front-neutral-objective-refused.jpg` | Neutral Weihaiwei refused as the objective |
| 03 | `03-draw-front-and-objective.jpg` | Front, axis and objective drawn |
| 04 | `04-prepared-all-in-position.jpg` | Readiness 100% |
| 05 | `05-executing-out-of-supply-reason.jpg` | Executing, with the out-of-supply reason |
| 06 | `06-advance-and-fight.jpg` | Advance and fighting |
| 07 | `07-manual-stop-one-division.jpg` | One division stopped by hand |
| 08 | `08-after-save-and-reload.jpg` | After save and reload |
| 09 | `09-objective-taken.jpg` | Objective taken |
| 10 | `10-chinese-plan-panel.jpg` | The plan panel in Chinese |

---

## 6. Known limitations of this milestone

*(Milestone 2 fixed the first, third, fourth and fifth items, the art item and the pushback item: see section 0.)*

- **One objective per plan.** There are no chained offensive lines, fallback lines, garrison areas or spearhead
  sub-plans. The province nearest the objective gets a double share instead.
- **The front is a set of enemy provinces.** It is drawn along their borders with our ground. It can grow two
  provinces wider than drawn and reshapes after captures and pushbacks. It is not a free-hand line.
- **Plans move only over land.** Naval invasions and paradrops are not part of plans.
- **No AI plans yet.** The AI does not use plans; the API is ready for it (section 7).
- **The planning bonus is attack-only and flat (+20%).** There is no doctrine or general-trait modifier.
- **No new 3D or art.**
- **The fixture is development-only.** The `fixture` call exists in the WebAssembly build too, but the client only
  calls it in dev builds (`?fixture=planwar`).
- **The local test save replaced an older save.** The browser test saved over the local dev browser's earlier test save
  ("Empire of Japan, 1 March 1912") on localhost:5173. The live site's saves are untouched (another origin).
- **Japan stays on the defensive in the fixture.** Its `hold:CHI` flag keeps it from attacking Chinese land, so
  counter-offensives and pushbacks are only exercised when the AI reinforces or counter-attacks (seen once in the
  browser run). A pushed-back front is handled in code (`UpdateFront`) but has no dedicated test.

---

## 7. Next steps (prioritised)

1. **Combat feedback.** These are cheap and have high value; they use data the engine already has.
   - A battle card per plan division: frontage used, reserves waiting, the day's losses, and the modifiers that applied
     (from `Battle.Notes`).
   - The engine's odds on the arrow, coloured by risk.
   - A "why did it fail" line after a lost attack (organisation ran out, the defenders' entrenchment, river or
     terrain).
   - Battle markers on the plan's front line.
2. **Dynamic fronts.**
   - Fronts as edge lists: pairs of (our province, their province) instead of province sets, so a front can be painted
     exactly and split or merged as it moves.
   - Fallback lines, and holding orders that keep divisions on our side.
   - Chained offensive lines.
   - The front following a whole border with one nation automatically (HOI4's "assign to the entire front").
   - An encirclement warning when a salient forms.
3. **AI on the same plan API.**
   - `AI.Attack` would create and maintain plans per front (`BattlePlans.Create/Edit/Execute`) instead of issuing moves.
   - The existing `hold:` and `sitzkrieg` flags would become plan pauses.
   - Its divisions would get the same reasons, which helps debugging.
   - It needs a per-nation plan budget and a test that the 10 historical seeds still pass.
4. **Logistics.**
   - A supply map mode: per-province `Supply.Levels`, with divisions in trouble highlighted (as in the supply diary).
   - Supply forecast on the plan's axis: supply in the provinces the plan will take, using the same Dijkstra from
     depots.
   - Railway conversion delay for captured lines.
   - Plan readiness should not build while divisions are out of supply.

---

## 8. 3D: the one-asset pilot (done in milestone 2)

*(Milestone 1 left a brief here, since Blender was not reachable. The pilot was built in milestone 2, at the user's
request with "extremely detailed" figures, "like an actual humanoid", researched first.)*

**The asset.** A stand of four Beiyang infantrymen of February 1912 on a base of trodden winter ground: one advancing
with the rifle at the port, one kneeling to aim with the bayonet fixed, the colour bearer with the five-colour flag of
1912 (his rifle slung), and one at the order. Renders: `screens/3d/blender-stand-lod0.png` … `lod3.png`; in the game's
renderer: `screens/3d/01-view-lod0.png` … `05-view-closeup.png`; on the map: `screens/3d/06-map-stands.png`.

**Research behind it.**
- *The body.* An adult man about 7½ heads tall, shoulders about two heads wide, hips about one and a half
  (the artists' canon: [Body proportions](https://en.wikipedia.org/wiki/Body_proportions),
  [Comparative proportions](https://pxstudio.us/blog/?p=16404)). For the bodies themselves the pilot uses MakeHuman's
  base mesh through MPFB ([MPFB](https://extensions.blender.org/add-ons/mpfb/)), whose core assets are CC0: "you do not
  need to pay anything, include any copyright notices nor give attribution"
  ([licence](https://static.makehumancommunity.org/about/license.html)). Each man is 25, East Asian, lean and fit, about
  1.68 m; the four differ a little in height and build.
- *The uniform.* Beiyang everyday dress was dark blue in winter and earth-yellow in summer (the 1905 regulations;
  [Legends](https://legends.com.tw/?p=28225)); the Republican army kept red piping on the cap's crown and band, used
  the five-colour emblem (red, yellow, blue, white, black: the five peoples), and gave enlisted men tunics without side
  pockets or coloured piping ([pygmywars](https://pygmywars.com/rcw/kolchakiya/uniformology/chinese-eng.html), on the
  army of 1918–1920); early Republican infantry wore peaked caps and long puttees
  ([Pendraken forum](https://www.pendrakenforum.co.uk/index.php?msg=18872): a secondary source). The campaign opens on
  13 February 1912: winter dress. Uniforms varied widely between units in these years, so this is a representative
  soldier, not a regulation plate.
- *The rifle.* The Hanyang 88: 1,250 mm long, a 740 mm barrel without the Gewehr 88's jacket, a longer bayonet
  ([Hanyang 88](https://en.wikipedia.org/wiki/Hanyang_88), [Te Papa specimen](https://collections.tepapa.govt.nz/object/58119)).

**How it is built** (all from code; `tools/blender/`):
- `mh_soldier.py` makes each man with MPFB (`create_human`, the default 163-bone rig), poses him — spine, neck and
  legs by direction; the arms by two-bone IK, so that each hand closes on its grip (the rifle or the pole runs through
  the actual centres of the curled hands) — and bakes him. The body is then dressed: every vertex is classed by the bone
  that moves it (tunic, sleeves, trousers, puttees, boots, skin, scalp, lips, eyes); cloth is eased out from the skin
  (the tunic's skirt flaring to its hem, the trousers full in the thigh), smoothed so it hides the muscles, and creased
  with noise folds at the elbows, knees and waist. The puttees are painted on as spiral bands and, close up, wound as a
  ribbon. The kit is fitted to measured cross-sections and ray casts on the body: the peaked cap (a closed loft: band,
  flared crown, red piping, visor, chin strap, cockade), stand collar, five brass buttons, shoulder straps, cuffs, belt
  and buckle, six cartridge pouches, bayonet frog and scabbard, water bottle, bread bag, the blanket roll lying on the
  body, ankle boots lofted round the measured foot (welted sole, heel, laces).
- `beiyang_soldier.py` holds the rifle (stock in sections, receiver, bolt, protruding magazine, trigger guard, barrel,
  bands, sights, cleaning rod, sling, bayonet), the flag (crisp stripes per face) and the colours.
- `infantry_stand.py` places the four on the base and makes the levels of detail **part by part** (decimating the
  joined stand stalled at 25,000 triangles: a thousand loose grass blades cannot collapse): bodies and big kit decimated
  on their own, small parts left out further away, the flag remade as a coarse grid aligned with its stripes.

| Level | Triangles | Used when the stand is on screen | File |
|---|---|---|---|
| LOD0 | 190,824 | ≥ 260 px tall (the viewer; never at the map's closest zoom) | `infantry_stand_lod0.glb`, 962 KB, fetched on first need |
| LOD1 | 32,607 | 120–260 px | `infantry_stand.glb`, 357 KB (all three) |
| LOD2 | 8,587 | 60–120 px | 〃 |
| LOD3 | 1,100 | < 60 px (the map at its closest zoom: about 45 px) | 〃 |

Both files are meshopt-compressed with gltfpack 1.3 (`-cc -kn -vpf`: from 2.7 MB and 8.9 MB). Each level is one mesh
with vertex colours, drawn as one `InstancedMesh`: at most 3 more draw calls (4 once LOD0 is loaded) however many
stands. Built in Blender 5.2.2 both through the Blender MCP (live session) and headless
(`Blender --background --python tools/blender/infantry_stand.py -- <out.glb> [previews]`, same triangle counts).

**In the game** (development builds and behind URL parameters, so nothing changes for players):
- `?stands=1`: standing Chinese infantry are drawn as the stand instead of their procedural figure (`render/stands.ts`,
  `UnitLayer.useStands`). Verified: the Shantung Corps at Tsinan drawn as a stand (`screens/3d/06-map-stands.png`).
- `?stands=view`: the stand on a turntable as three.js draws it, with the four levels to switch between and the cost
  (`render/standview.ts`).
- `?bench=stands`: the frame-time benchmark below. The pilot's code is its own chunk (73 KB + 23 KB), loaded only with
  these parameters; the main bundle does not grow.

**Measured** (`tools/browser-tests/stands.mjs`, Playwright, Chromium on the GPU: ANGLE Metal, Apple M3; 1280×720; a
warm-up flight first, not counted; the camera flies low over Shantung at the closest zooms):

| Stands on the map | Frame time p50 | p95 | GPU time (timer query) | Levels drawn (0/1/2/3) |
|---|---|---|---|---|
| 0 | 17.0 ms | 25.5 ms | 8.2 ms | — |
| 60 | 17.4 ms | 32.4 ms | 11.4 ms | 0/0/0/60 |
| 300 | 16.8 ms | 24.7 ms | 10.6 ms | 0/0/0/300 |

The frame times sit at the 60 Hz refresh (vsync), so they cannot show the difference; the GPU timer puts the cost at
about +2.4 to +3.2 ms a frame. That is fine on this machine but above the brief's +1 ms target, and the low-end target
(an integrated GPU) was not measured. A first attempt that drew 8,600-triangle LOD2 stands at the closest zoom cost
+6 ms (p50 23.7 ms at 300): hence the thresholds above. In the viewer, the full LOD0 stand alone (190,632 triangles)
renders at the refresh rate on the M3.

**Not done yet / decisions for you.**
- Replace the procedural infantry figure for Chinese armies by default? On this evidence: yes on mid-range GPUs; for
  low-end ones measure first (or keep LOD3 only).
- The map's closest zoom shows the stand at about 45 px, so its detail is seen only in the viewer. A closer
  "inspect" zoom, or the stand in the division card, would show it in play.
- One stand, one army: other nations, arms (cavalry, artillery) and seasons (the khaki summer dress) would follow the
  same pipeline.
- Small flaws visible close up: the blanket roll's tube shows a seam; a visor's underside can look heavy from below.
