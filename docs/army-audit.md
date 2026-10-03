# Army system audit (army overhaul, phase 1)

Iron Front runs in **continuous time**: the engine advances one day at a time (`Turns.Day`), so wherever the
overhaul brief says "turn" this means *a day of game time*, and "this turn's movement range" means *what a force can
reach in the next few days*. There is no per-turn movement allowance to reset; marches carry on day after day until
the route is finished.

Status legend: **OK** functional · **PART** partially functional · **BUG** bugged · **DUP** duplicated ·
**CONFLICT** conflicting · **UNUSED** unused · **STUB** placeholder.

## Engine (C#, `IronFront/Assets/IronFront/Core/Sim`)

| Area | Where | Status | Notes |
|---|---|---|---|
| Division record | `Types.cs` `Unit` | PART | One authoritative object per division, keyed by `Id` in `g.Units`. State is spread over loose fields (`Path`, `EdgeKm`, `Battle`, `Transit`, `InCity`, `Stance`, `Prep`, `After`, `Join`/`JoinMode`, `SpotProv`/`GoalProv`). Nothing prevents contradictions (e.g. `InCity` while `Transit` is set). |
| Formation hierarchy | `Entities.cs` `Formation`, `Formations.cs` | OK | Army group → army → corps → division; division → brigade → battalion → company (procedural). Merge, detach, attach, raise, prune, rename all work. Country-specific naming. |
| Commanders | `Formations.cs` staff (3 generals, first commands) | OK | `StaffOf` guarantees one staff per general. Bonuses down the chain (full, ½, ¼). Legacy `Unit.General` still read for old saves. |
| Order of a move | `Military.MoveUnits` | PART | Sets a route; the only "order" is the route itself. No order object, no status, no reason kept. |
| Pathfinding | `Roads.FindPath` (Dijkstra in days) | PART | Roads, rail, ferries, weather, unit type, access (`Q.CanEnter`). **Cannot pass through hostile provinces**, so any offensive deeper than one province must be re-ordered by hand. No zones of control. Computed only on order (good). |
| March execution | `Military.Advance` / `MarchDay` | BUG | Entering a hostile province **clears the rest of the route**; "enemy troops bar the way" **truncates** the route; "route blocked" **clears** it. All three happen silently: the player is never told why the army stopped. |
| Cross-country leg | `Military.FieldDay` | OK | Final off-road walk to the clicked point (added in the previous milestone). Goal silently dropped if the army ends somewhere else. |
| Battles | `Engage`/`FightBattles`/`EndBattle` | OK | Day-by-day battles; losers retreat or are destroyed. A failed attack clears the route (no notice). |
| Retreat | `FindRetreat` | PART | Moves the division but leaves stale `GoalProv` (cleaned up a day later). |
| Garrison | `Unit.InCity`, `MoveUnits(intoCity)` | PART | Works, but no capacity limit and no explicit "leave city" order (only by moving off). |
| Stances | `Stance { Idle, March, Entrench, Encamp }` | PART | Four stances with real effects (defence, digging, recovery). No forced march, reconnaissance, reserve or strategic redeployment. |
| Stacking | provinces hold any number of divisions | OK | Divisions of different corps share a province without merging. `StackLimit` gives over-stacking attrition. |
| Merging | `Formations.Merge`, `Arrive` (join modes) | OK | Only on explicit order (merge/transfer). Never automatic for the player. |
| Sea transport | `Naval.Sail/Redirect/SailDay/Land` | OK | Embark (port-dependent time), sea lanes, interception by fleets and patrol aircraft, holding at sea, landing, amphibious assault as a battle, repulse back to the ships. |
| Inland → overseas | `WebGameMore.SeaMove` + `Unit.After` | PART | Right-click on the **sea** marches inland troops to a harbour then embarks. Right-click on an **overseas province** from inland does not (the plain move order only embarks from a coastal province). |
| Disband / recall | `Formations.Recall` | OK | 95% of men back to reserves, 50% of equipment value refunded, own soil only. |
| | `WebGame "disband"` | **BUG / DUP** | Deletes divisions outright: no refund, no manpower, empty corps never pruned. Duplicates `recall` with the wrong rules. |
| Visibility | `Intel.Visible/CanSee` | PART | Foreign divisions are shown only where we have contact; ghosts estimate the rest. But visible enemy divisions send exact strength, organisation, supply and experience to the client. |
| Army AI | `AI.cs` | OK | Uses the same `MoveUnits`/`SetStance` as the player (one movement system). |
| Save/load | `SaveGame` (reflection JSON) | OK | Every public field persists; enums by name (new values can be appended safely). `Formations.Validate` and `Naval.Validate` repair references after loading. No validation of division state. |
| Creation | `Economy` (production), `Events`, `Diplomacy`, `Occupation`, `Setup` | OK | All allocate ids from `NextUnitId`. |
| Destruction | battle, sea, attrition, peace (`EvictUnits`) | OK | Each removes the one entity. Formations pruned in most places (battle deaths leave empty corps until the next `Validate`). |
| Day order | `Turns.Day` | OK | march → sail → battle → upkeep; monthly `Formations.Validate` + `EvictUnits`. |
| Debug logging | — | UNUSED | No record of state changes. |

## Client (TypeScript, `iron-front/src`)

| Area | Where | Status | Notes |
|---|---|---|---|
| Selection state | `store.ui.selectedUnits` + `controller.select*` | PART | One list of division ids, pruned when divisions vanish. Enemy counters select the province instead (good: never controllable). |
| Click priority | `bindInput` pointerup | PART | Army 3D figures (`units.pickModel`, sized to the drawn figure) → town (`towns.pick`) → province. HTML counters catch their own clicks first. Fleets and wings have their own markers. |
| Multi-select | shift-click on counters only | PART | No ctrl-click toggle, no drag box. |
| Deselect cleanup | `ArmyPanel` close | **BUG** | Closing the panel clears the selection but leaves the movement-reach overlay painted on the map until the next refresh. |
| Right-click | `bindInput` → `orderTo`/`seaMoveTo`/fleet/air menus | PART | Land = move (point), town = garrison, sea = embark, own counter = merge/transfer menu. Invalid orders are mostly reported, but not before clicking. |
| Cursor feedback | — | UNUSED | Cursor never changes. |
| Hover | `updateHoverPreview` | PART | Only with troops selected (days to a province, battle odds). No tooltip for armies, provinces or towns otherwise. |
| Reach overlay | engine `reach` → `syncMap` flags | PART | One band (30 days) plus attack targets. |
| Route preview | — | UNUSED | Planned routes are drawn only after the order. |
| Waypoints, stop/cancel | — | UNUSED / STUB | Halting is only possible through the "halt" stance. |
| Unit rendering | `render/units.ts` | OK | One figure per corps at a fixed physical size (models dropped when tiny), HTML counters at fixed screen size, compact from afar, overlapping counters merged with a ×N badge. |
| Interpolation | `units.plan/advance` | OK | Visual position animated along roads, sea lanes and the cross-country leg; the engine position is never written back. |
| Army panel | `ui/ArmyPanel.tsx` | PART | Staff portraits, stances, detach, appoint, recall, hierarchy one level down. No active order, no stop/cancel. |

## Fix and build plan

1. **Engine state and orders** — derive one `ArmyState` per division from its fields; add a persistent `Order`
   (type, status, destination, waypoints, target, issued day, reason); a daily order step re-plans routes, advances
   waypoints and reports halts; a validation pass repairs contradictory state; a development transition log.
2. **Persistent offensives** — routes may run through hostile ground; the order carries the army on after each
   province taken; halts are reported to the player.
3. **Selection** — ctrl-click toggle, drag box, stack chooser, overlays cleared on every deselection.
4. **Contextual right-click** — one resolver for selection + target used by both the cursor and the click; original
   cursor icons; route preview with days, supply, access and terrain on hover.
5. **Reach** in two bands, **zones of control**, **reinforcement range**.
6. **Stances** with effects: normal, forced march, entrenched, encamped, reconnaissance, reserve, strategic
   redeployment. **Garrison** capacity and leave-city.
7. **Formation menu** (follow, support, merge, transfer, attach, raise) and **group moves** (group, spacing,
   concentrate).
8. **Intel**: estimated values for foreign divisions; the `disband` call routed through `recall`.
9. **Tests**: an engine scenario runner (`Sim armytest`) and browser scenarios.

## Outcome

| Definition of done | Where it stands |
|---|---|
| Unit, province and city selection | Army figures/counters, towns and land picked separately; tested in `tools/browser-tests/armyui.mjs`. |
| Contextual right-click | One resolver (selection + target) drives the cursor, the hover preview and the order. |
| No random merges, duplicates or disappearances | Merges only on an explicit, confirmed order; one record per division; `armytest` checks counts across save/load and that every division has a map representation. |
| Never permanently stuck | Explicit derived state; daily validation repairs contradictions; halted orders report why and blocked ones retry. |
| Multi-day movement, waypoints, cancel | Standing orders carry on day after day; shift+right-click waypoints; Z / Stop / Clear route. |
| Several formations together | Ctrl-click, shift-drag box, stack chooser; group, spacing and concentrate moves; formations stay separate. |
| Formation interaction | Follow, support, merge, exchange divisions, attach to army, form an army. |
| Cities vs provinces | Right-click a town to garrison it (capacity), the land to deploy; Leave the town. |
| Commanders | One staff per general (tested); command bonuses down the chain; kept across save/load. |
| Stances | Eight postures with movement, combat, vision and readiness effects. |
| Ocean movement | Inland troops march to a harbour, embark, sail and land (tested end to end); amphibious assaults on enemy coasts. |
| Save/load | Orders, routes, states and commanders survive a save mid-march (tested). |
| AI | Uses the same `MoveUnits`/order framework (tested: AI divisions carry standing orders). |
| Zoom | Counters keep a fixed screen size; compact from afar; overlapping counters merge; corps gather under armies, then army groups. |
| Invalid actions | Every refused order says why (access, war, town full, route, retreat). |
| Performance | ~20–30 ms per day of war with ~400 divisions (engine); routes are computed only on orders, hover and replanning. |

Known limits: the game runs in continuous days, so "turn" ranges are shown as a week's and a month's march; recall
is the disband path (95% of the men, half the equipment's value); the front-line system is not built yet, but orders,
follow/support and the formation hierarchy are the pieces it will rest on.
