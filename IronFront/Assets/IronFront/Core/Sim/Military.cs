using System;
using System.Collections.Generic;
using System.Linq;
using IronFront.Core.Data;

namespace IronFront.Core.Sim
{
    public sealed class CombatPreview
    {
        public double Atk, Def, Ratio, Terrain;
        public int Fort, Entrench;
        public List<string> Notes = new List<string>();
    }

    public sealed class MoveResult
    {
        public bool Moved;
        public BattleReport Battle;
        public List<int> Steps = new List<int>();
        public string Reason;
        public double Days;
    }

    /// <summary>Movement along roads and railways, battles, supply and sea transport.</summary>
    public static class Military
    {
        public const int CombatWidth = 6;

        public static double DaysPerTurn(GameState g) => 1;

        /// <summary>Divisions a province can feed before over-stacking attrition sets in (better roads, more).</summary>
        public static int StackLimit(GameState g, Province p)
        {
            int best = 0;
            bool rail = false;
            foreach (int ei in g.RoadsOf[p.Id]) { var e = g.Roads[ei]; best = Math.Max(best, (int)e.Road); rail |= e.Rail > 0; }
            return 6 + best * 2 + (rail ? 4 : 0);
        }

        public static int MaxEntrench(GameState g, string tag)
        {
            var n = g.Nations[tag];
            return 1 + (n.HasTech("machine_guns") ? 1 : 0) + (n.HasTech("trench_warfare") ? 1 : 0);
        }

        // ---- combat ------------------------------------------------------------------------------

        static double AirAdvantage(GameState g, IEnumerable<string> a, IEnumerable<string> d)
        {
            double A = a.Sum(t => Q.AirPower(g, t)), D = d.Sum(t => Q.AirPower(g, t));
            if (A + D < 1) return 0;
            return (A - D) / (A + D + 5);
        }

        static double UnitAttack(GameState g, Unit u, Province target, bool amphibious, bool strait, List<string> defTags)
        {
            var d = UnitData.Land[u.Type];
            var m = ModsCalc.Get(g, u.Owner);
            double v = d.Atk * (u.Str / 100) * (1 + m.Atk + m.AtkOf(u.Type)) * (1 + 0.25 * u.Exp);
            if (u.Oos) v *= 0.6;
            if (d.Motor && g.Nations[u.Owner].GetFlag("oilShortage") > 0) v *= 0.5;
            if (u.Type == UnitType.Cav && defTags.Any(t => g.Nations[t].HasTech("machine_guns"))) v *= 0.55;
            if (u.Type == UnitType.Art) v *= 1 + target.Fort * 0.1;
            if (d.Motor && (target.Terrain == 'M' || target.Terrain == 'J' || target.Terrain == 'S')) v *= 0.6;
            if (amphibious) v *= 0.5;
            else if (strait) v *= 0.75;
            v *= 1 + Leaders.CommandBonus(g, u, true);
            return v;
        }

        static double UnitDefense(GameState g, Unit u, Province p, int entrenchLevels)
        {
            var d = UnitData.Land[u.Type];
            var m = ModsCalc.Get(g, u.Owner);
            double v = d.Def * (u.Str / 100) * (1 + m.Def + m.DefOf(u.Type)) * (1 + 0.25 * u.Exp);
            if (u.Oos) v *= 0.6;
            if (d.Motor && g.Nations[u.Owner].GetFlag("oilShortage") > 0) v *= 0.5;
            v *= UnitData.TerrainDef[p.Terrain];
            v *= 1 + p.Fort * 0.15;
            int ent = Math.Max(0, Math.Min(u.Entrench, entrenchLevels));
            v *= 1 + ent * (0.15 + m.Entrench);
            // caught in column on the march, or dug in and waiting
            if (u.Stance == Stance.March && u.Path.Count > 0) v *= 0.8;
            else if (u.Stance == Stance.Entrench) v *= 1.1;
            v *= 1 + Leaders.CommandBonus(g, u, false);
            return v;
        }

        static double WidthSum(List<double> vals)
        {
            vals.Sort((a, b) => b.CompareTo(a));
            double s = 0;
            for (int i = 0; i < vals.Count; i++) s += i < CombatWidth ? vals[i] : vals[i] * 0.4;
            return s;
        }

        public static CombatPreview Preview(GameState g, List<Unit> attackers, int target)
        {
            var p = g.Provinces[target];
            string tag = attackers[0].Owner;
            var defenders = Q.HostileUnitsIn(g, tag, target);
            var defTags = defenders.Select(u => u.Owner).Distinct().ToList();
            var atkTags = attackers.Select(u => u.Owner).Distinct().ToList();
            bool amphibious = attackers.Any(u => u.Transit != null);
            var e = amphibious ? null : Roads.Edge(g, attackers[0].Prov, target);
            bool strait = e != null && e.Ferry;
            var mA = ModsCalc.Get(g, tag);
            double breakthrough = mA.Breakthrough + (attackers.Any(u => u.Type == UnitType.Tank) ? 1 : 0);
            int entrenchLevels = (int)(3 - breakthrough);
            double atk = WidthSum(attackers.Select(u => UnitAttack(g, u, p, amphibious, strait, defTags)).ToList());
            double def = WidthSum(defenders.Select(u => UnitDefense(g, u, p, entrenchLevels)).ToList());
            double air = AirAdvantage(g, atkTags, defTags);
            atk *= 1 + 0.25 * air;
            def *= 1 - 0.25 * air;
            var pv = new CombatPreview { Atk = atk, Def = def, Ratio = def > 0 ? atk / def : 99, Terrain = UnitData.TerrainDef[p.Terrain], Fort = p.Fort };
            if (air > 0.1) pv.Notes.Add("Air superiority");
            if (air < -0.1) pv.Notes.Add("Enemy air superiority");
            if (amphibious) pv.Notes.Add("Amphibious landing −50%");
            if (strait) pv.Notes.Add("Strait crossing −25%");
            if (p.Fort > 0) pv.Notes.Add($"Fort level {p.Fort}");
            int maxEnt = defenders.Count > 0 ? defenders.Max(u => u.Entrench) : 0;
            pv.Entrench = Math.Min(maxEnt, Math.Max(0, entrenchLevels));
            if (pv.Entrench > 0) pv.Notes.Add($"Entrenched ×{pv.Entrench}");
            if (p.Terrain != 'P') pv.Notes.Add($"{ProvinceData.TerrainNames[p.Terrain]} ×{pv.Terrain}");
            return pv;
        }

        static int FindRetreat(GameState g, string tag, int from, string attacker)
        {
            var p = g.Provinces[from];
            int best = -1;
            double bestScore = double.MinValue;
            foreach (int nb in p.Neighbors)
            {
                var q = g.Provinces[nb];
                if (!Q.Friendly(g, tag, q.Controller)) continue;
                if (Q.HostileUnitsIn(g, tag, nb).Count > 0) continue;
                double score = (q.Owner == tag ? 3 : 0) + q.Dev * 0.1 - (Q.UnitsIn(g, nb).Count > 8 ? 2 : 0);
                if (q.Neighbors.Any(x => g.Provinces[x].Controller == attacker)) score -= 1;
                if (score > bestScore) { bestScore = score; best = nb; }
            }
            return best;
        }

        public static void SetControl(GameState g, int prov, string conqueror)
        {
            var p = g.Provinces[prov];
            string before = p.Controller;
            if (p.Owner != conqueror && Q.Friendly(g, conqueror, p.Owner) && !Q.AtWar(g, conqueror, p.Owner)) p.Controller = p.Owner;
            else p.Controller = conqueror;
            if (before == p.Controller) return;
            g.Flags["mapDirty"] = 1;
            p.Devastation = Math.Min(0.6, p.Devastation + 0.08);
            if (g.Nations.TryGetValue(p.Owner, out var n) && p.Id == n.Capital && p.Controller != p.Owner)
            {
                n.Stability -= 8;
                n.WarSupport -= 5;
                GameLog.Add(g, $"{n.Name}'s capital {p.Name} has fallen!", LogKind.War, prov, p.Owner, conqueror);
            }
        }

        static double _lossRng = 0.5;
        static double Jitter()
        {
            _lossRng = (_lossRng * 9301 + 49297) % 233280;
            return 0.8 + _lossRng / 233280 * 0.4;
        }

        static void ApplyLosses(List<Unit> units, double each)
        {
            var sorted = units.OrderByDescending(u => u.Str).ToList();
            for (int i = 0; i < sorted.Count; i++) sorted[i].Str -= each * Jitter() * (i < CombatWidth ? 1 : 0.5);
        }

        static double Men(IEnumerable<Unit> units) => units.Sum(u => UnitData.Land[u.Type].Men * Math.Max(0, u.Str) / 100);

        public static BattleReport ResolveBattle(GameState g, List<Unit> attackers, int target)
        {
            var p = g.Provinces[target];
            string tag = attackers[0].Owner;
            var defenders = Q.HostileUnitsIn(g, tag, target);
            var prev = Preview(g, attackers, target);
            double roll = Rand.Range(g, 0.85, 1.15);
            double R = Math.Max(0.05, Math.Min(20, prev.Ratio * roll));
            double defLossEach = 10 * Math.Pow(Math.Max(0.3, Math.Min(3.5, R)), 0.9) * Rand.Range(g, 0.85, 1.15);
            double atkLossEach = 10 * Math.Pow(Math.Max(0.3, Math.Min(3.5, 1 / R)), 0.9) * Rand.Range(g, 0.85, 1.15);
            _lossRng = Rand.Next(g) * 233280;

            double atkMenBefore = Men(attackers), defMenBefore = Men(defenders);
            ApplyLosses(attackers, atkLossEach);
            ApplyLosses(defenders, defLossEach);
            var defLeft = defenders.Where(u => u.Str > 0).ToList();
            double avgDef = defLeft.Count > 0 ? defLeft.Average(u => u.Str) : 0;
            bool won = R > 1 && (R > 1.4 || avgDef < 50 || defLeft.Count == 0);
            var atkTags = attackers.Select(u => u.Owner).Distinct().ToList();
            var defTags = defenders.Select(u => u.Owner).Distinct().ToList();
            int retreatedTo = -1;
            if (won)
            {
                foreach (var t in defTags)
                {
                    int r = FindRetreat(g, t, target, tag);
                    foreach (var u in defenders.Where(u => u.Owner == t && u.Str > 0))
                    {
                        if (r < 0) u.Str = 0;
                        else
                        {
                            u.Str = Math.Max(1, u.Str - 8);
                            u.Prov = r;
                            u.Entrench = 0;
                            u.Days = 0;
                            u.Path.Clear();
                            u.EdgeKm = 0;
                            retreatedTo = r;
                        }
                    }
                }
            }
            double atkMenAfter = Men(attackers.Where(u => u.Str > 0)), defMenAfter = Men(defenders.Where(u => u.Str > 0));
            int destroyed = defenders.Count(u => u.Str <= 0);
            foreach (var u in attackers.Concat(defenders)) if (u.Str <= 0) g.Units.Remove(u.Id);
            var survivors = attackers.Where(u => u.Str > 0).ToList();
            foreach (var u in survivors)
            {
                u.Days = 0;
                u.Entrench = 0;
                u.Path.Clear();
                u.EdgeKm = 0;
                u.Exp = Math.Min(1, u.Exp + 0.05);
                u.Transit = null;
            }
            if (won)
            {
                foreach (var u in survivors) u.Prov = target;
                SetControl(g, target, tag);
            }
            foreach (var u in defenders) if (u.Str > 0) u.Exp = Math.Min(1, u.Exp + 0.03);
            Roads.Damage(g, target, 0.08);
            p.Devastation = Math.Min(0.7, p.Devastation + 0.04);
            Cache.TouchUnits(g);

            double atkLoss = atkMenBefore - atkMenAfter, defLoss = defMenBefore - defMenAfter;
            foreach (var w in g.Wars)
            {
                char sa = Q.SideOf(w, tag);
                if (sa == '\0') continue;
                var opp = sa == 'A' ? w.Defenders : w.Attackers;
                if (!defTags.Any(opp.Contains)) continue;
                double swing = Math.Max(-3, Math.Min(3, (defLoss - atkLoss) / 6000.0)) + (won ? 1 : -0.5);
                w.BattleScore = Math.Max(-30, Math.Min(30, w.BattleScore + (sa == 'A' ? swing : -swing)));
                foreach (var t in atkTags) { w.Casualties.TryGetValue(t, out var c); w.Casualties[t] = c + atkLoss / atkTags.Count; }
                foreach (var t in defTags) { w.Casualties.TryGetValue(t, out var c); w.Casualties[t] = c + defLoss / Math.Max(1, defTags.Count); }
            }
            foreach (var t in atkTags) g.Nations[t].WarExhaustion += atkLoss / 15000.0 * 0.6 / atkTags.Count;
            foreach (var t in defTags) g.Nations[t].WarExhaustion += defLoss / 15000.0 * 0.6 / Math.Max(1, defTags.Count);
            // the dead are also lost to the population
            foreach (var t in atkTags.Concat(defTags))
            {
                var cap = g.Nations[t].Capital;
                if (cap > 0) g.Provinces[cap].Pop = Math.Max(1000, g.Provinces[cap].Pop - (t == tag ? atkLoss : defLoss) * 0.3);
            }
            var report = new BattleReport
            {
                Prov = target, Attackers = atkTags, Defenders = defTags, AtkPower = prev.Atk, DefPower = prev.Def,
                AtkLoss = atkLoss, DefLoss = defLoss, Won = won, Destroyed = destroyed, RetreatedTo = retreatedTo,
            };
            bool involvesPlayer = atkTags.Contains(g.Player) || defTags.Contains(g.Player);
            GameLog.Add(g, $"Battle of {p.Name}: {g.Nations[tag].Adj} {(won ? "victory" : "attack repulsed")} (casualties {Util.Fmt.People(atkLoss)} vs {Util.Fmt.People(defLoss)}).",
                involvesPlayer ? (won == atkTags.Contains(g.Player) ? LogKind.Good : LogKind.Bad) : LogKind.Battle, target, atkTags.Concat(defTags).ToArray());
            g.LastBattles.Add(report);
            return report;
        }

        // ---- battles fought day by day -----------------------------------------------------------------

        /// <summary>How far along a link attackers stand when they make contact with the defenders.</summary>
        public static double ContactKm(RoadEdge e) => Math.Max(0, Math.Min(e.Km * 0.42, e.Km - 0.5));

        /// <summary>Divisions of <paramref name="tag"/> committed to a battle.</summary>
        public static List<Unit> Attackers(GameState g, Battle b) =>
            g.Units.Values.Where(u => u.Battle == b.Id && u.Transit == null && u.Path.Count > 0 && u.Path[0] == b.Prov).ToList();

        public static List<Unit> Defenders(GameState g, Battle b) => Q.HostileUnitsIn(g, b.Attacker, b.Prov);

        /// <summary>Commit a group that has reached the enemy line to the battle for that province (joining one under way).</summary>
        public static Battle Engage(GameState g, List<Unit> group, int prov)
        {
            string tag = group[0].Owner;
            var b = g.Battles.FirstOrDefault(x => x.Prov == prov && (x.Attacker == tag || Q.WarAllies(g, tag).Contains(x.Attacker)));
            if (b == null)
            {
                b = new Battle { Id = g.NextBattleId++, Prov = prov, Started = g.Day, Attacker = tag };
                g.Battles.Add(b);
                var p = g.Provinces[prov];
                bool involvesPlayer = g.Player != null && (tag == g.Player || Q.HostileUnitsIn(g, tag, prov).Any(u => u.Owner == g.Player));
                if (involvesPlayer) GameLog.Add(g, $"Battle of {p.Name} begins: {g.Nations[tag].Adj} troops attack.", LogKind.War, prov, tag, p.Controller);
            }
            foreach (var u in group)
            {
                u.Battle = b.Id;
                u.Stance = Stance.March;
                u.Entrench = 0;
                if (!b.AttackerTags.Contains(u.Owner)) b.AttackerTags.Add(u.Owner);
            }
            foreach (var d in Defenders(g, b)) if (!b.DefenderTags.Contains(d.Owner)) b.DefenderTags.Add(d.Owner);
            Cache.TouchUnits(g);
            return b;
        }

        static void Bookkeep(GameState g, List<string> atkTags, List<string> defTags, double atkLoss, double defLoss, double swingBonus)
        {
            if (atkTags.Count == 0 || defTags.Count == 0) return;
            string tag = atkTags[0];
            foreach (var w in g.Wars)
            {
                char sa = Q.SideOf(w, tag);
                if (sa == '\0') continue;
                var opp = sa == 'A' ? w.Defenders : w.Attackers;
                if (!defTags.Any(opp.Contains)) continue;
                double swing = Math.Max(-3, Math.Min(3, (defLoss - atkLoss) / 6000.0)) + swingBonus;
                w.BattleScore = Math.Max(-30, Math.Min(30, w.BattleScore + (sa == 'A' ? swing : -swing)));
                foreach (var t in atkTags) { w.Casualties.TryGetValue(t, out var c); w.Casualties[t] = c + atkLoss / atkTags.Count; }
                foreach (var t in defTags) { w.Casualties.TryGetValue(t, out var c); w.Casualties[t] = c + defLoss / defTags.Count; }
            }
            foreach (var t in atkTags) g.Nations[t].WarExhaustion += atkLoss / 15000.0 * 0.6 / atkTags.Count;
            foreach (var t in defTags) g.Nations[t].WarExhaustion += defLoss / 15000.0 * 0.6 / defTags.Count;
            foreach (var t in atkTags.Concat(defTags))
            {
                var cap = g.Nations[t].Capital;
                if (cap > 0) g.Provinces[cap].Pop = Math.Max(1000, g.Provinces[cap].Pop - (atkTags.Contains(t) ? atkLoss / atkTags.Count : defLoss / defTags.Count) * 0.3);
            }
        }

        /// <summary>One day of fighting in every battle: losses by the odds, the attack gaining or losing ground, and the outcome.</summary>
        public static void FightBattles(GameState g)
        {
            foreach (var b in g.Battles.ToList())
            {
                var p = g.Provinces[b.Prov];
                var attackers = Attackers(g, b);
                var defenders = Defenders(g, b);
                foreach (var d in defenders) if (!b.DefenderTags.Contains(d.Owner)) b.DefenderTags.Add(d.Owner);
                if (attackers.Count == 0) { EndBattle(g, b, false, "called off"); continue; }
                if (defenders.Count == 0) { EndBattle(g, b, true, "the defenders withdrew"); continue; }
                var pv = Preview(g, attackers, b.Prov);
                double R = Math.Max(0.05, Math.Min(20, pv.Ratio * Rand.Range(g, 0.9, 1.1)));
                b.Ratio = R;
                b.Days++;
                double atkBefore = Men(attackers), defBefore = Men(defenders);
                _lossRng = Rand.Next(g) * 233280;
                ApplyLosses(defenders, 1.7 * Math.Pow(Math.Max(0.3, Math.Min(3.5, R)), 0.9));
                ApplyLosses(attackers, 1.7 * Math.Pow(Math.Max(0.3, Math.Min(3.5, 1 / R)), 0.9));
                double atkLoss = atkBefore - Men(attackers.Where(u => u.Str > 0)), defLoss = defBefore - Men(defenders.Where(u => u.Str > 0));
                b.AtkLoss += atkLoss;
                b.DefLoss += defLoss;
                Bookkeep(g, b.AttackerTags, b.DefenderTags, atkLoss, defLoss, 0);
                foreach (var u in attackers.Concat(defenders)) if (u.Str <= 0) g.Units.Remove(u.Id);
                attackers = attackers.Where(u => u.Str > 0).ToList();
                defenders = defenders.Where(u => u.Str > 0).ToList();
                // trenches crumble under a sustained attack
                if (R > 1.2) foreach (var d in defenders) if (Rand.Next(g) < 0.08 * R) d.Entrench = Math.Max(0, d.Entrench - 1);
                b.Progress = Math.Max(0, Math.Min(100, b.Progress + (R - 1) * 9 + 2.5));
                if (Rand.Next(g) < 0.01) Roads.Damage(g, b.Prov, 0.08);
                p.Devastation = Math.Min(0.7, p.Devastation + 0.003);
                Cache.TouchUnits(g);
                double avgDef = defenders.Count > 0 ? defenders.Average(u => u.Str) : 0;
                double avgAtk = attackers.Count > 0 ? attackers.Average(u => u.Str) : 0;
                if (defenders.Count == 0 || b.Progress >= 100 || avgDef < 30) EndBattle(g, b, true, "the line broke");
                else if (attackers.Count == 0 || avgAtk < 30 || (R < 0.6 && b.Days > 4)) EndBattle(g, b, false, "repulsed");
            }
        }

        static void EndBattle(GameState g, Battle b, bool won, string how)
        {
            g.Battles.Remove(b);
            var p = g.Provinces[b.Prov];
            var attackers = g.Units.Values.Where(u => u.Battle == b.Id).ToList();
            foreach (var u in attackers)
            {
                u.Battle = 0;
                u.Exp = Math.Min(1, u.Exp + 0.05);
                if (!won) { u.Path.Clear(); u.EdgeKm = 0; u.Stance = Stance.Idle; u.Prep = 1; }
            }
            int retreatedTo = -1, destroyed = 0;
            if (won)
            {
                var defenders = Q.HostileUnitsIn(g, b.Attacker, b.Prov);
                foreach (var t in defenders.Select(u => u.Owner).Distinct().ToList())
                {
                    int r = FindRetreat(g, t, b.Prov, b.Attacker);
                    foreach (var u in defenders.Where(u => u.Owner == t))
                    {
                        if (r < 0) { g.Units.Remove(u.Id); destroyed++; continue; }
                        u.Str = Math.Max(1, u.Str - 6);
                        u.Prov = r;
                        u.Entrench = 0;
                        u.Stance = Stance.Idle;
                        u.Prep = 1;
                        u.Path.Clear();
                        u.EdgeKm = 0;
                        u.Battle = 0;
                        retreatedTo = r;
                    }
                }
                Bookkeep(g, b.AttackerTags, b.DefenderTags, 0, 0, 1);
            }
            else Bookkeep(g, b.AttackerTags, b.DefenderTags, 0, 0, -0.5);
            foreach (var u in Q.UnitsIn(g, b.Prov)) if (b.DefenderTags.Contains(u.Owner)) u.Exp = Math.Min(1, u.Exp + 0.03);
            Cache.TouchUnits(g);
            var report = new BattleReport
            {
                Prov = b.Prov, Attackers = b.AttackerTags, Defenders = b.DefenderTags, AtkPower = b.Ratio, DefPower = 1,
                AtkLoss = b.AtkLoss, DefLoss = b.DefLoss, Won = won, Destroyed = destroyed, RetreatedTo = retreatedTo,
            };
            g.LastBattles.Add(report);
            bool involvesPlayer = b.AttackerTags.Contains(g.Player) || b.DefenderTags.Contains(g.Player);
            string atkAdj = g.Nations.TryGetValue(b.Attacker, out var an) ? an.Adj : b.Attacker;
            GameLog.Add(g, $"Battle of {p.Name} ({b.Days} days): {atkAdj} {(won ? "victory — " + how : "attack " + how)} (casualties {Util.Fmt.People(b.AtkLoss)} vs {Util.Fmt.People(b.DefLoss)}).",
                involvesPlayer ? (won == b.AttackerTags.Contains(g.Player) ? LogKind.Good : LogKind.Bad) : LogKind.Battle, b.Prov, b.AttackerTags.Concat(b.DefenderTags).ToArray());
        }

        // ---- orders ---------------------------------------------------------------------------------

        /// <summary>Days needed to get moving from a stance: forming columns, or climbing out of the trenches.</summary>
        public static double PrepDays(Stance s) => s == Stance.Entrench ? 1 : s == Stance.Idle ? 0.5 : 0;

        /// <summary>Order a group in one province to march to a target along the fastest route (the march itself happens day by day).</summary>
        public static MoveResult MoveUnits(GameState g, List<Unit> units, int to)
        {
            if (units.Count == 0) return new MoveResult { Reason = "No units" };
            int from = units[0].Prov;
            var group = units.Where(u => u.Prov == from && u.Transit == null).ToList();
            if (group.Count == 0) return new MoveResult();
            var path = Roads.FindPath(g, group, from, to, out double days);
            if (path == null || path.Count == 0) return new MoveResult { Reason = "No route — divisions march only along roads and railways" };
            double prep = 0;
            foreach (var u in group)
            {
                // keep progress if continuing along the same first link
                if (u.Path.Count == 0 || u.Path[0] != path[0]) u.EdgeKm = 0;
                if (u.Battle != 0 && (u.Path.Count == 0 || u.Path[0] != path[0] || path.Count > 1)) u.Battle = 0;
                if (u.Stance != Stance.March) u.Prep = Math.Max(u.Prep, PrepDays(u.Stance));
                if (u.Stance == Stance.Entrench) u.Entrench = 0;
                u.Stance = Stance.March;
                u.Dig = 0;
                u.Path = new List<int>(path);
                prep = Math.Max(prep, u.Prep);
            }
            Cache.TouchUnits(g);
            return new MoveResult { Moved = true, Days = days + prep, Steps = new List<int>(path) };
        }

        /// <summary>Change what a group is doing. Entrenching halts a march; marching order forms the columns (ready to move off at once).</summary>
        public static string SetStance(GameState g, List<Unit> units, Stance s)
        {
            string err = null;
            foreach (var u in units)
            {
                if (u.Transit != null) { err = "At sea"; continue; }
                if (u.Stance == s && !(s == Stance.Idle && (u.Battle != 0 || u.Path.Count > 0))) continue;
                switch (s)
                {
                    case Stance.Entrench:
                        if (u.Battle != 0) { err = "Attacking — cannot dig in"; continue; }
                        u.Path.Clear();
                        u.EdgeKm = 0;
                        u.Dig = 0;
                        u.Prep = 0;
                        break;
                    case Stance.Idle:
                        // halt: a march stops where it is; an attack is called off and the division falls back
                        u.Battle = 0;
                        u.Path.Clear();
                        u.EdgeKm = 0;
                        u.Prep = 0;
                        break;
                    case Stance.March:
                        u.Prep = Math.Max(u.Prep, PrepDays(u.Stance));
                        u.Entrench = 0;
                        u.Dig = 0;
                        break;
                }
                u.Stance = s;
            }
            Cache.TouchUnits(g);
            return err;
        }

        /// <summary>Walk a group along its path until the day's march is spent; stops at the enemy line to give battle.</summary>
        public static MoveResult Advance(GameState g, List<Unit> group)
        {
            var res = new MoveResult();
            string tag = group[0].Owner;
            // getting under way: forming columns, leaving trenches
            foreach (var u in group)
            {
                if (u.Prep <= 0) continue;
                double use = Math.Min(u.Prep, u.Days);
                u.Prep -= use;
                u.Days -= use;
            }
            if (group.Any(u => u.Prep > 1e-6)) return res;
            while (group.Count > 0 && group[0].Path.Count > 0)
            {
                if (group.Any(u => u.Battle != 0)) break; // engaged: the battle decides
                int cur = group[0].Prov, next = group[0].Path[0];
                var q = g.Provinces[next];
                var e = Roads.Edge(g, cur, next);
                char mode = e == null ? '\0' : Roads.Mode(g, tag, e, cur, next);
                if (mode == '\0') { foreach (var u in group) { u.Path.Clear(); u.EdgeKm = 0; u.Stance = Stance.Idle; } res.Reason = "Route blocked"; break; }
                bool hostile = Q.CanEnter(g, tag, q) == 'a';
                bool defended = Q.HostileUnitsIn(g, tag, next).Count > 0;
                if (defended && group[0].Path.Count > 1)
                {
                    foreach (var u in group) { u.Path.RemoveRange(1, u.Path.Count - 1); }
                    res.Reason = "Enemy troops bar the way";
                }
                double target = defended ? ContactKm(e) : e.Km;
                // boarding a train or a ferry takes time: once, when the division steps onto the link
                if (LoadDays(mode) > 0 && group.Any(u => u.EdgeKm <= 0))
                {
                    foreach (var u in group) if (u.EdgeKm <= 0) { u.EdgeKm = 0.01; u.Prep += LoadDays(mode); u.Rail = mode == 'r'; }
                    foreach (var u in group)
                    {
                        double use = Math.Min(u.Prep, u.Days);
                        u.Prep -= use;
                        u.Days -= use;
                    }
                    if (group.Any(u => u.Prep > 1e-6)) { res.Moved = true; break; }
                }
                double have = group.Min(u => u.Days);
                // days to cover the rest of the link (or the distance to the enemy line)
                double need = group.Max(u => Math.Max(0, target - u.EdgeKm) / Math.Max(1, Roads.Speed(g, u, e, mode)));
                if (have < need - 1e-6)
                {
                    foreach (var u in group)
                    {
                        double speed = Roads.Speed(g, u, e, mode);
                        u.EdgeKm = Math.Min(target - 0.01, u.EdgeKm + Math.Max(0, have) * speed);
                        u.Days = 0;
                        u.Rail = mode == 'r';
                        u.Entrench = 0;
                    }
                    res.Moved = true;
                    break;
                }
                foreach (var u in group) { u.Days -= need; u.Rail = mode == 'r'; u.Entrench = 0; }
                if (defended)
                {
                    foreach (var u in group) u.EdgeKm = target;
                    Engage(g, group, next);
                    res.Moved = true;
                    break;
                }
                foreach (var u in group)
                {
                    u.Prov = next;
                    u.EdgeKm = 0;
                    u.Path.RemoveAt(0);
                }
                res.Steps.Add(next);
                res.Moved = true;
                Cache.TouchUnits(g);
                if (hostile)
                {
                    SetControl(g, next, tag);
                    foreach (var u in group) { u.Path.Clear(); u.Days = 0; }
                }
            }
            foreach (var u in group) if (u.Path.Count == 0 && u.Battle == 0 && u.Stance == Stance.March && u.Prep <= 0) u.Stance = Stance.Idle;
            return res;
        }

        static double LoadDays(char mode) => mode == 'r' ? Roads.RailLoadDays : mode == 'f' ? Roads.FerryLoadDays : 0;

        /// <summary>One day of marching for every division on the move (stacks sharing a route move together).</summary>
        public static void MarchDay(GameState g)
        {
            var groups = new Dictionary<string, List<Unit>>();
            foreach (var u in g.Units.Values)
            {
                u.Days = 1;
                if (u.Transit != null || (u.Path.Count == 0 && u.Prep <= 0)) continue;
                if (u.Path.Count == 0) { u.Prep = Math.Max(0, u.Prep - 1); continue; }
                string key = u.Owner + ":" + u.Prov + ":" + string.Join(",", u.Path);
                if (!groups.TryGetValue(key, out var l)) groups[key] = l = new List<Unit>();
                l.Add(u);
            }
            foreach (var grp in groups.Values) Advance(g, grp);
        }

        /// <summary>Kept for the tools' turn loop: carry on marches for one nation.</summary>
        public static void ContinuePaths(GameState g, string tag) { }

        // ---- supply ----------------------------------------------------------------------------------

        public static HashSet<int> ComputeSupply(GameState g, string tag)
        {
            var supplied = new HashSet<int>();
            var stack = new Stack<int>();
            for (int i = 1; i < g.Provinces.Length; i++)
            {
                var p = g.Provinces[i];
                if (p.Owner == tag && p.Controller == tag) { supplied.Add(i); stack.Push(i); }
            }
            if (!Q.IsBlockaded(g, tag))
                for (int i = 1; i < g.Provinces.Length; i++)
                {
                    var p = g.Provinces[i];
                    if (p.Coastal && Q.Friendly(g, tag, p.Controller) && supplied.Add(i)) stack.Push(i);
                }
            while (stack.Count > 0)
            {
                int id = stack.Pop();
                foreach (int ei in g.RoadsOf[id])
                {
                    var e = g.Roads[ei];
                    if (e.Ferry) continue;
                    int nb = e.Other(id);
                    if (supplied.Contains(nb) || !Q.Friendly(g, tag, g.Provinces[nb].Controller)) continue;
                    supplied.Add(nb);
                    stack.Push(nb);
                }
            }
            return supplied;
        }

        // ---- sea transport ------------------------------------------------------------------------------

        /// <summary>Convoy speed: about 9 knots, the pace of the wartime Atlantic convoys (13–17 days to cross).</summary>
        public const double ConvoyKmPerDay = 400, EmbarkDays = 2;

        /// <summary>Sailing distance between two coastal provinces (great circle plus routing around coasts).</summary>
        public static double SeaKm(GameState g, int from, int to)
        {
            var a = g.Provinces[from];
            var b = g.Provinces[to];
            return Map.Projection.Haversine(a.Lat, a.Lon, b.Lat, b.Lon) * 1.3 + 60;
        }

        /// <summary>Days at sea, including embarkation.</summary>
        public static int TransportDays(GameState g, int from, int to) => (int)Math.Ceiling(EmbarkDays + SeaKm(g, from, to) / ConvoyKmPerDay);

        public static string CanTransport(GameState g, string tag, int from, int to)
        {
            var a = g.Provinces[from];
            var b = g.Provinces[to];
            if (!a.Coastal || !b.Coastal) return "Both provinces must be coastal";
            if (!a.WaterBodies.Any(w => b.WaterBodies.Contains(w))) return "No sea route";
            if (from == to) return "Same province";
            var n = g.Nations[tag];
            if (n.Navy[0] + n.Navy[1] + n.Navy[3] <= 0 && Q.WarAllies(g, tag).Count == 0) return "You need a navy to transport troops";
            if (Q.CanEnter(g, tag, b) == '\0') return "Not at war with or allowed into the destination";
            var enemies = Q.EnemiesOf(g, tag);
            if (enemies.Count > 0 && Q.EnemyNavalPower(g, tag, enemies) > (Q.NavalPower(g, tag) + 1) * 3) return "Enemy fleets control the seas";
            return null;
        }

        public static string OrderTransport(GameState g, List<Unit> units, int to)
        {
            if (units.Count == 0) return "No units";
            string tag = units[0].Owner;
            int from = units[0].Prov;
            var err = CanTransport(g, tag, from, to);
            if (err != null) return err;
            double km = SeaKm(g, from, to);
            foreach (var u in units.Where(u => u.Prov == from))
            {
                u.Transit = new SeaTransit { From = from, To = to, Km = km, Wait = EmbarkDays + PrepDays(u.Stance) };
                u.Days = 0;
                u.Path.Clear();
                u.EdgeKm = 0;
                u.Entrench = 0;
                u.Battle = 0;
                u.Stance = Stance.March;
            }
            Cache.TouchUnits(g);
            return null;
        }

        /// <summary>One day at sea for every convoy: embarking, steaming, the risk of interception, and landing.</summary>
        public static void SailDay(GameState g)
        {
            var byDest = new Dictionary<string, List<Unit>>();
            foreach (var u in g.Units.Values)
            {
                var t = u.Transit;
                if (t == null) continue;
                if (t.Wait > 0) { t.Wait -= 1; continue; }
                double before = t.Done;
                t.Done = Math.Min(t.Km, t.Done + ConvoyKmPerDay);
                if (!t.Intercepted && before < t.Km * 0.5 && t.Done >= t.Km * 0.5)
                {
                    t.Intercepted = true;
                    var enemies = Q.EnemiesOf(g, u.Owner);
                    if (enemies.Count > 0)
                    {
                        double theirs = Q.SideNavalPower(g, enemies), mine = Q.NavalPower(g, u.Owner) + 1;
                        if (theirs > mine * 1.5 && Rand.Next(g) < 0.35)
                        {
                            u.Str -= 30;
                            if (u.Owner == g.Player) GameLog.Add(g, $"Enemy warships intercept the convoy carrying {u.Name ?? "a division"}!", LogKind.Bad, t.To, u.Owner);
                        }
                    }
                }
                if (t.Done < t.Km) continue;
                string key = u.Owner + ":" + t.To;
                if (!byDest.TryGetValue(key, out var l)) byDest[key] = l = new List<Unit>();
                l.Add(u);
            }
            foreach (var group in byDest.Values) Land(g, group);
        }

        static void Land(GameState g, List<Unit> group)
        {
            string tag = group[0].Owner;
            int to = group[0].Transit.To, from = group[0].Transit.From;
            foreach (var u in group) if (u.Str <= 0) g.Units.Remove(u.Id);
            var alive = group.Where(u => u.Str > 0).ToList();
            if (alive.Count == 0) return;
            var q = g.Provinces[to];
            char mode = Q.CanEnter(g, tag, q);
            if (mode == 'm') foreach (var u in alive) { u.Prov = to; u.Transit = null; u.Stance = Stance.Idle; u.Prep = 1; }
            else if (mode == 'a')
            {
                if (Q.HostileUnitsIn(g, tag, to).Count > 0)
                {
                    // an opposed landing is decided on the beaches
                    var rep = ResolveBattle(g, alive, to);
                    foreach (var u in alive)
                    {
                        if (!g.Units.ContainsKey(u.Id)) continue;
                        if (!rep.Won) { u.Prov = from; u.Str = Math.Max(1, u.Str - 10); }
                        u.Transit = null;
                        u.Stance = Stance.Idle;
                        u.Prep = 1;
                    }
                }
                else
                {
                    foreach (var u in alive) { u.Prov = to; u.Transit = null; u.Days = 0; u.Stance = Stance.Idle; u.Prep = 1; }
                    SetControl(g, to, tag);
                }
            }
            else foreach (var u in alive) { u.Prov = from; u.Transit = null; u.Stance = Stance.Idle; }
            Cache.TouchUnits(g);
        }

        /// <summary>Kept for the tools' turn loop.</summary>
        public static void ProcessTransports(GameState g) { }

        // ---- daily upkeep ---------------------------------------------------------------------------------

        /// <summary>Days of digging per entrenchment level.</summary>
        public const double DigDaysPerLevel = 6;

        /// <summary>A day of supply, over-stacking attrition and digging in.</summary>
        public static void UpkeepDay(GameState g)
        {
            if (g.Day % 7 == 0) g.Supply.Clear();
            var atWar = new Dictionary<string, bool>();
            var count = new Dictionary<int, int>();
            foreach (var u in g.Units.Values) if (u.Transit == null) { count.TryGetValue(u.Prov, out int c); count[u.Prov] = c + 1; }
            foreach (var u in g.Units.Values.ToList())
            {
                if (u.Transit != null) continue;
                var p = g.Provinces[u.Prov];
                int lim = StackLimit(g, p);
                if (count[u.Prov] > lim) u.Str -= Math.Min(15, 4 * ((double)count[u.Prov] / lim - 1) * 10) / 30;
                // supply lines only matter at war (in peace every division is fed from home)
                if (!atWar.TryGetValue(u.Owner, out bool war)) atWar[u.Owner] = war = Q.IsAtWar(g, u.Owner);
                if (war)
                {
                    if (!g.Supply.TryGetValue(u.Owner, out var s)) g.Supply[u.Owner] = s = ComputeSupply(g, u.Owner);
                    u.Oos = !s.Contains(u.Prov);
                }
                else u.Oos = false;
                if (u.Oos) u.Str -= 0.2;
                if (u.Str <= 0)
                {
                    g.Units.Remove(u.Id);
                    Cache.TouchUnits(g);
                    if (u.Owner == g.Player) GameLog.Add(g, $"{u.Name ?? "A division"} disintegrated in {p.Name} (out of supply).", LogKind.Bad, u.Prov, u.Owner);
                    continue;
                }
                bool still = u.Path.Count == 0 && u.EdgeKm <= 0 && u.Battle == 0;
                if (!still) { u.Rail = u.Path.Count > 0 && u.Rail; continue; }
                u.Rail = false;
                int max = MaxEntrench(g, u.Owner);
                if (u.Stance == Stance.Entrench && u.Entrench < max)
                {
                    u.Dig += 1;
                    if (u.Dig >= DigDaysPerLevel) { u.Dig = 0; u.Entrench++; }
                }
                else if (u.Stance == Stance.Idle && u.Entrench < 1)
                {
                    // troops left in place scrape out foxholes, slowly
                    u.Dig += 0.5;
                    if (u.Dig >= DigDaysPerLevel) { u.Dig = 0; u.Entrench = 1; }
                }
            }
        }

        /// <summary>Kept for the tools' turn loop.</summary>
        public static void TurnUnitUpkeep(GameState g, int months) { }

        public static void ResetDays(GameState g)
        {
            foreach (var u in g.Units.Values) u.Days = 1;
        }

        /// <summary>Units standing where they no longer may (e.g. after peace) go home.</summary>
        public static void EvictUnits(GameState g)
        {
            foreach (var u in g.Units.Values.ToList())
            {
                if (u.Transit != null) continue;
                var p = g.Provinces[u.Prov];
                if (Q.Friendly(g, u.Owner, p.Controller) || Q.AtWar(g, u.Owner, p.Controller)) continue;
                var n = g.Nations[u.Owner];
                int home = n.Capital > 0 && g.Provinces[n.Capital].Controller == u.Owner ? n.Capital : 0;
                if (home == 0) home = Q.Owned(g, u.Owner).FirstOrDefault(q => q.Controller == u.Owner)?.Id ?? 0;
                if (home == 0) g.Units.Remove(u.Id);
                else { u.Prov = home; u.Path.Clear(); u.EdgeKm = 0; u.Battle = 0; u.Stance = Stance.Idle; }
            }
            Cache.TouchUnits(g);
        }
    }
}
