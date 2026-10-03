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
            return 6 + best * 2 + (rail ? 4 : 0) + Structures.StackBonus(g, p);
        }

        public static int MaxEntrench(GameState g, string tag)
        {
            var n = g.Nations[tag];
            return 1 + (n.HasTech("machine_guns") ? 1 : 0) + (n.HasTech("trench_warfare") ? 1 : 0);
        }

        // ---- combat ------------------------------------------------------------------------------

        /// <summary>A great city: street fighting favours the defender and swallows armour.</summary>
        public static bool Urban(Province p) => p.Pop >= 1.2e6 && p.Dev >= 6 || p.Vp >= 15;

        /// <summary>Cohesion and supply scale what a division can do in battle.</summary>
        static double Readiness(Unit u) => (0.35 + 0.65 * Math.Max(0, u.Org) / 100) * (0.55 + 0.45 * Math.Max(0, Math.Min(1, u.Supply)));

        static double UnitAttack(GameState g, Unit u, Province target, bool amphibious, bool strait, bool river, List<string> defTags)
        {
            var d = UnitData.Land[u.Type];
            var m = ModsCalc.Get(g, u.Owner);
            double v = d.Atk * (u.Str / 100) * (1 + m.Atk + m.AtkOf(u.Type)) * (1 + 0.25 * u.Exp) * Readiness(u);
            if (d.Motor && g.Nations[u.Owner].GetFlag("oilShortage") > 0) v *= 0.5;
            if (u.Type == UnitType.Cav && defTags.Any(t => g.Nations[t].HasTech("machine_guns"))) v *= 0.55;
            if (u.Type == UnitType.Art) v *= 1 + target.Fort * 0.1;
            if (d.Motor && (target.Terrain == 'M' || target.Terrain == 'J' || target.Terrain == 'S')) v *= 0.6;
            if (d.Motor && Urban(target)) v *= 0.7;
            if (amphibious) v *= Math.Min(0.9, 0.5 * (1 + m.Amphibious)) * (target.Port >= 2 ? 0.85 : 1);
            else if (strait) v *= 0.75;
            else if (river) v *= g.Nations[u.Owner].HasTech("assault_engineers") ? 0.88 : 0.75;
            v *= Weather.Attack((Wx)target.Wx);
            v *= 1 + Formations.CommandBonus(g, u, true);
            v *= StanceAttack(u.Stance);
            return v;
        }

        static double UnitDefense(GameState g, Unit u, Province p, int entrenchLevels)
        {
            var d = UnitData.Land[u.Type];
            var m = ModsCalc.Get(g, u.Owner);
            double v = d.Def * (u.Str / 100) * (1 + m.Def + m.DefOf(u.Type)) * (1 + 0.25 * u.Exp) * Readiness(u);
            if (d.Motor && g.Nations[u.Owner].GetFlag("oilShortage") > 0) v *= 0.5;
            v *= UnitData.TerrainDef[p.Terrain];
            v *= 1 + p.Fort * 0.15;
            if (Urban(p)) v *= 1.25;
            if (u.InCity) v *= 1.1 + p.Fort * 0.05;
            int ent = Math.Max(0, Math.Min(u.Entrench, entrenchLevels));
            v *= 1 + ent * (0.15 + m.Entrench);
            // caught in column on the march, surprised in camp, or dug in and waiting
            if (u.Stance == Stance.March && u.Path.Count > 0) v *= 0.8;
            else if (u.Stance == Stance.Encamp) v *= 0.9;
            else if (u.Stance == Stance.Entrench) v *= 1.1;
            else v *= StanceDefence(u.Stance);
            v *= 1 + Formations.CommandBonus(g, u, false);
            return v;
        }

        /// <summary>What a posture costs or gives in attack: scouting and fast marches leave the troops ill-prepared to assault.</summary>
        public static double StanceAttack(Stance s) => s == Stance.Recon ? 0.8 : s == Stance.ForcedMarch ? 0.9 : s == Stance.Redeploy ? 0.7 : 1;

        /// <summary>... and in defence: strung out on a forced march, or caught aboard trains, troops defend badly.</summary>
        public static double StanceDefence(Stance s) => s == Stance.ForcedMarch ? 0.85 : s == Stance.Recon ? 0.9 : s == Stance.Redeploy ? 0.75 : 1;

        /// <summary>Postures in which a force is on the move (an order to march keeps them).</summary>
        public static bool Moving(Stance s) => s == Stance.March || s == Stance.ForcedMarch || s == Stance.Redeploy || s == Stance.Recon;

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
            bool river = e != null && e.River && !strait;
            var mA = ModsCalc.Get(g, tag);
            double breakthrough = mA.Breakthrough + (attackers.Any(u => u.Type == UnitType.Tank) ? 1 : 0);
            int entrenchLevels = (int)(3 - breakthrough);
            double atk = WidthSum(attackers.Select(u => UnitAttack(g, u, p, amphibious, strait, river, defTags)).ToList());
            double def = WidthSum(defenders.Select(u => UnitDefense(g, u, p, entrenchLevels)).ToList());
            // the air over the battlefield, close support, and the fleet's guns off the coast
            double air = Air.Superiority(g, target, atkTags, defTags);
            double casA = Air.Support(g, target, atkTags, air), casD = Air.Support(g, target, defTags, -air);
            double navA = Naval.Bombardment(g, target, atkTags), navD = Naval.Bombardment(g, target, defTags);
            atk *= (1 + 0.25 * air) * (1 + casA) * (1 + navA);
            def *= (1 - 0.25 * air) * (1 + casD) * (1 + navD * 0.5);
            // forces standing in the provinces next door lend the defence their fire and their reserves
            double support = 0;
            if (defenders.Count > 0)
            {
                foreach (int nb in p.Neighbors)
                    foreach (var su in Q.UnitsIn(g, nb))
                        if (su.Battle == 0 && su.Path.Count == 0 && su.Transit == null && su.Stance != Stance.Encamp && defTags.Any(t => t == su.Owner || Q.WarAllies(g, t).Contains(su.Owner)))
                            support += UnitDefense(g, su, g.Provinces[nb], 0) * (su.Stance == Stance.Reserve ? 0.3 : 0.15);
                support = Math.Min(support, def * 0.4);
                def += support;
            }
            var pv = new CombatPreview { Atk = atk, Def = def, Ratio = def > 0 ? atk / def : 99, Terrain = UnitData.TerrainDef[p.Terrain], Fort = p.Fort };
            if (support > 0.01 && def > 0) pv.Notes.Add($"Defenders supported from neighbouring provinces +{Math.Round(support / (def - support) * 100)}%");
            if (air > 0.1) pv.Notes.Add($"Air superiority +{Math.Round(air * 25)}%");
            if (air < -0.1) pv.Notes.Add($"Enemy air superiority −{Math.Round(-air * 25)}%");
            if (casA > 0.01) pv.Notes.Add($"Close air support +{Math.Round(casA * 100)}%");
            if (casD > 0.01) pv.Notes.Add($"Enemy close air support +{Math.Round(casD * 100)}%");
            if (navA > 0.01) pv.Notes.Add($"Naval bombardment +{Math.Round(navA * 100)}%");
            if (amphibious) pv.Notes.Add($"Amphibious assault −{Math.Round((1 - Math.Min(0.9, 0.5 * (1 + mA.Amphibious))) * 100)}%");
            if (strait) pv.Notes.Add("Strait crossing −25%");
            if (river) pv.Notes.Add(g.Nations[tag].HasTech("assault_engineers") ? "River crossing −12%" : "River crossing −25%");
            if (Urban(p)) pv.Notes.Add("Street fighting: defence +25%, armour −30%");
            var wx = (Wx)p.Wx;
            if (Weather.Attack(wx) < 1) pv.Notes.Add($"{Weather.Names[(int)wx]} −{Math.Round((1 - Weather.Attack(wx)) * 100)}%");
            if (p.Fort > 0) pv.Notes.Add($"Fort level {p.Fort}");
            int maxEnt = defenders.Count > 0 ? defenders.Max(u => u.Entrench) : 0;
            pv.Entrench = Math.Min(maxEnt, Math.Max(0, entrenchLevels));
            if (pv.Entrench > 0) pv.Notes.Add($"Entrenched ×{pv.Entrench}");
            if (p.Terrain != 'P') pv.Notes.Add($"{ProvinceData.TerrainNames[p.Terrain]} ×{pv.Terrain}");
            double sup = attackers.Average(u => u.Supply), org = attackers.Average(u => u.Org);
            if (sup < 0.8) pv.Notes.Add($"Our supply {Math.Round(sup * 100)}%");
            if (org < 70) pv.Notes.Add($"Our organisation {Math.Round(org)}%");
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
                            u.InCity = false;
                            u.RetreatDays = 2;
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
            g.Units.Values.Where(u => u.Battle == b.Id && (u.Transit != null ? u.Transit.To == b.Prov : u.Path.Count > 0 && u.Path[0] == b.Prov)).ToList();

        public static List<Unit> Defenders(GameState g, Battle b) => Q.HostileUnitsIn(g, b.Attacker, b.Prov);

        /// <summary>Commit a group that has reached the enemy line to the battle for that province (joining one under way).</summary>
        public static Battle Engage(GameState g, List<Unit> group, int prov)
        {
            string tag = group[0].Owner;
            var b = g.Battles.FirstOrDefault(x => x.Prov == prov && (x.Attacker == tag || Q.WarAllies(g, tag).Contains(x.Attacker)));
            if (b == null)
            {
                b = new Battle { Id = g.NextBattleId++, Prov = prov, Started = g.Day, Attacker = tag };
                var edge = group[0].Transit == null ? Roads.Edge(g, group[0].Prov, prov) : null;
                b.River = edge != null && edge.River && !edge.Ferry;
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
                // a ceasefire or armistice stops the guns
                if (b.AttackerTags.Any(a => b.DefenderTags.Any(d => Negotiation.Truce(g, a, d)))) { EndBattle(g, b, false, "halted by the ceasefire"); continue; }
                var pv = Preview(g, attackers, b.Prov);
                b.Notes = pv.Notes;
                double R = Math.Max(0.05, Math.Min(20, pv.Ratio * Rand.Range(g, 0.9, 1.1)));
                b.Ratio = R;
                b.Days++;
                // cohesion drains in battle: the losing side's faster
                foreach (var a in attackers) a.Org = Math.Max(0, a.Org - (2.5 + 4 / Math.Max(0.4, R)) * (b.Amphibious ? 1.3 : 1));
                foreach (var d in defenders) d.Org = Math.Max(0, d.Org - (2.5 + 4 * Math.Min(2.5, R)) * (d.Entrench > 0 ? 0.7 : 1));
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
                double orgDef = defenders.Count > 0 ? defenders.Average(u => u.Org) : 0;
                double orgAtk = attackers.Count > 0 ? attackers.Average(u => u.Org) : 0;
                if (defenders.Count == 0 || b.Progress >= 100 || avgDef < 30) EndBattle(g, b, true, "the line broke");
                else if (orgDef < 8) EndBattle(g, b, true, "the defenders' cohesion collapsed");
                else if (attackers.Count == 0 || avgAtk < 30 || (R < 0.6 && b.Days > 4)) EndBattle(g, b, false, "repulsed");
                else if (orgAtk < 8) EndBattle(g, b, false, "ran out of steam");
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
            if (!won) Orders.Halt(g, attackers.Where(u => u.Transit == null), OrderStatus.Failed, $"the attack on {p.Name} was {how}");
            // assaults from the sea: ashore, or back to the ships
            var landed = attackers.Where(u => u.Transit != null).ToList();
            if (landed.Count > 0)
            {
                if (won) Naval.Ashore(g, landed, b.Prov);
                else Naval.Repulsed(g, landed);
            }
            int retreatedTo = -1, destroyed = 0;
            // a breakthrough: armour and lorried infantry pour through the gap, the beaten defenders are routed, not withdrawn
            int mobile = attackers.Count(u => UnitData.Land[u.Type].Motor);
            bool rout = won && b.Ratio >= 1.3 && mobile > 0 && mobile * 5 >= attackers.Count;
            if (rout) foreach (var u in attackers) if (UnitData.Land[u.Type].Motor) u.Org = Math.Min(100, u.Org + 20);
            if (won)
            {
                var defenders = Q.HostileUnitsIn(g, b.Attacker, b.Prov);
                foreach (var t in defenders.Select(u => u.Owner).Distinct().ToList())
                {
                    int r = FindRetreat(g, t, b.Prov, b.Attacker);
                    foreach (var u in defenders.Where(u => u.Owner == t))
                    {
                        if (r < 0) { g.Units.Remove(u.Id); destroyed++; continue; }
                        u.Str = Math.Max(1, u.Str - (rout ? 14 : 6));
                        if (rout) u.Org = Math.Min(u.Org, 5);
                        Orders.Halt(g, new[] { u }, OrderStatus.Failed, $"forced to fall back from {p.Name}");
                        u.Prov = r;
                        u.Entrench = 0;
                        u.Stance = Stance.Idle;
                        u.Prep = 1;
                        u.Path.Clear();
                        u.EdgeKm = 0;
                        u.Battle = 0;
                        u.InCity = false;
                        u.SpotProv = 0;
                        u.GoalProv = 0;
                        u.RetreatDays = 2;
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
            GameLog.Add(g, $"Battle of {p.Name} ({b.Days} days): {atkAdj} {(won ? "victory — " + how + (rout ? ", a breakthrough" : "") : "attack " + how)} (casualties {Util.Fmt.People(b.AtkLoss)} vs {Util.Fmt.People(b.DefLoss)}).",
                involvesPlayer ? (won == b.AttackerTags.Contains(g.Player) ? LogKind.Good : LogKind.Bad) : LogKind.Battle, b.Prov, b.AttackerTags.Concat(b.DefenderTags).ToArray());
        }

        // ---- orders ---------------------------------------------------------------------------------

        /// <summary>Days needed to get moving from a stance: forming columns, or climbing out of the trenches.</summary>
        public static double PrepDays(Stance s) => s == Stance.Entrench || s == Stance.Encamp ? 1 : s == Stance.Idle ? 0.5 : 0;

        /// <summary>Order a group in one province to march to a target along the fastest route (the march itself happens day by day).</summary>
        public static MoveResult MoveUnits(GameState g, List<Unit> units, int to, int join = 0, byte joinMode = 0, bool intoCity = false, bool through = false, bool keepOrder = false)
        {
            if (units.Count == 0) return new MoveResult { Reason = "No units" };
            int from = units[0].Prov;
            var group = units.Where(u => u.Prov == from && u.Transit == null).ToList();
            if (group.Count == 0) return new MoveResult();
            var falling = group.FirstOrDefault(u => Orders.CanOrder(u) != null);
            if (falling != null) return new MoveResult { Reason = $"{falling.Name}: {Orders.CanOrder(falling).ToLower()}" };
            string tag = group[0].Owner;
            var dest = g.Provinces[to];
            if (Q.AtWar(g, tag, dest.Controller) && Negotiation.Truce(g, tag, dest.Controller))
                return new MoveResult { Reason = $"A ceasefire is in force with {Names.Nation(g, dest.Controller)}: our troops may not advance" };
            if (dest.Dmz > g.Now && dest.Owner == tag) return new MoveResult { Reason = $"{dest.Name} is a demilitarised zone: our troops may not enter it" };
            if (intoCity)
            {
                string gerr = CanGarrison(g, group, to);
                if (gerr != null) return new MoveResult { Reason = gerr };
            }
            bool redeploy = group.All(u => u.Stance == Stance.Redeploy);
            if (redeploy)
            {
                if (Q.CanEnter(g, tag, dest) != 'm') return new MoveResult { Reason = "Strategic redeployment moves only through friendly territory" };
                if (Roads.WarZone(g, tag, from)) return new MoveResult { Reason = "Cannot strategically redeploy from the front line" };
                if (group.Any(u => u.Supply < 0.5)) return new MoveResult { Reason = "Cannot strategically redeploy while cut off from supply" };
            }
            if (from == to)
            {
                // already there: into (or out of) the town, or join a corps
                foreach (var u in group)
                {
                    u.InCity = intoCity;
                    if (intoCity) { u.SpotProv = 0; u.GoalProv = 0; }
                    if (join > 0 && joinMode == 1) u.Formation = join;
                    if (!keepOrder && u.Order != null && u.Order.Live) u.Order = null;
                }
                if (join > 0 && joinMode == 1) Formations.Merge(g, group, join);
                if (join > 0 && joinMode == 2) g.TransferReady.Add(new[] { group[0].Formation, join, to });
                Cache.TouchUnits(g);
                return new MoveResult { Moved = true };
            }
            bool assault = through && Q.CanEnter(g, tag, dest) == 'a';
            var path = Roads.FindPath(g, group, from, to, out double days, through, assault);
            if (path == null || path.Count == 0)
            {
                char ce = Q.CanEnter(g, tag, dest);
                string why = ce == '\0' ? $"Military access required to enter {dest.Name}" : through ? $"No way through to {dest.Name} (enemy troops or closed roads bar every route)" : "No route — divisions march only along roads and railways";
                return new MoveResult { Reason = why };
            }
            double prep = 0;
            foreach (var u in group)
            {
                u.Join = join;
                u.JoinMode = joinMode;
                u.InCity = false;
                u.After = null;
                // leaving its spot in the field for the road (a new destination point, if any, is set by the caller)
                u.SpotProv = 0;
                u.GoalProv = 0;
                if (intoCity) u.JoinMode = (byte)(joinMode | 4);
                // keep progress if continuing along the same first link
                if (u.Path.Count == 0 || u.Path[0] != path[0]) u.EdgeKm = 0;
                if (u.Battle != 0 && (u.Path.Count == 0 || u.Path[0] != path[0] || path.Count > 1)) u.Battle = 0;
                if (!Moving(u.Stance)) u.Prep = Math.Max(u.Prep, PrepDays(u.Stance));
                if (u.Stance == Stance.Entrench) u.Entrench = 0;
                // marching orders keep a moving posture (forced march, redeployment, reconnaissance); any other becomes march
                if (!Moving(u.Stance)) u.Stance = Stance.March;
                u.Dig = 0;
                u.Path = new List<int>(path);
                prep = Math.Max(prep, u.Prep);
            }
            if (!keepOrder)
            {
                var type = redeploy ? OrderType.Redeploy : intoCity ? OrderType.Garrison : Q.CanEnter(g, tag, dest) == 'a' ? OrderType.Attack : OrderType.Move;
                Orders.Issue(g, group, type, new[] { new Waypoint { Prov = to, City = intoCity } });
            }
            Cache.TouchUnits(g);
            return new MoveResult { Moved = true, Days = days + prep, Steps = new List<int>(path) };
        }

        /// <summary>How many divisions a town can quarter: more behind forts and in large towns.</summary>
        public static int GarrisonCapacity(Province p) => 2 + p.Fort + p.Dev / 3 + (p.Vp >= 10 ? 2 : 0);

        /// <summary>Why a group cannot enter a town as its garrison, or null.</summary>
        public static string CanGarrison(GameState g, List<Unit> group, int prov)
        {
            var p = g.Provinces[prov];
            string tag = group[0].Owner;
            if (!Q.Friendly(g, tag, p.Controller)) return Q.AtWar(g, tag, p.Controller) ? $"Cannot enter: {p.Name} is held by the enemy — take the province first" : $"Cannot enter: {p.Name} belongs to another nation";
            int there = g.Units.Values.Count(u => u.Owner == tag && u.Prov == prov && u.InCity && !group.Contains(u));
            int cap = GarrisonCapacity(p);
            if (there + group.Count > cap) return $"The town of {p.Name} can quarter only {cap} divisions ({there} there already)";
            return null;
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
                    case Stance.Redeploy:
                        if (u.Battle != 0) { err = "In battle — cannot redeploy"; continue; }
                        if (Roads.WarZone(g, u.Owner, u.Prov)) { err = "Cannot strategically redeploy from the front line"; continue; }
                        if (u.Supply < 0.5) { err = "Cannot strategically redeploy while cut off from supply"; continue; }
                        u.Prep = Math.Max(u.Prep, PrepDays(u.Stance));
                        u.Entrench = 0;
                        u.Dig = 0;
                        break;
                    case Stance.ForcedMarch:
                    case Stance.Recon:
                        // the march (if any) carries on, faster or scouting ahead
                        if (u.Stance == Stance.Entrench || u.Stance == Stance.Encamp) u.Prep = Math.Max(u.Prep, PrepDays(u.Stance));
                        u.Entrench = Math.Min(u.Entrench, s == Stance.Recon ? 1 : 0);
                        u.Dig = 0;
                        break;
                    case Stance.Reserve:
                        // halt and stand ready to move up to any battle close by
                        if (u.Battle != 0) { err = "In battle — cannot go into reserve"; continue; }
                        u.Path.Clear();
                        u.EdgeKm = 0;
                        u.After = null;
                        u.Dig = 0;
                        if (u.Order != null && u.Order.Live) { u.Order.Status = OrderStatus.Cancelled; u.Order.Reason = "Placed in reserve"; }
                        break;
                    case Stance.Entrench:
                        if (u.Battle != 0) { err = "Attacking — cannot dig in"; continue; }
                        u.Path.Clear();
                        u.EdgeKm = 0;
                        u.Dig = 0;
                        u.Prep = 0;
                        if (u.Order != null && u.Order.Live) { u.Order.Status = OrderStatus.Cancelled; u.Order.Reason = "Digging in"; }
                        break;
                    case Stance.Idle:
                    case Stance.Encamp:
                        // halt (or make camp): a march stops where it is; an attack is called off and the division falls back
                        u.Battle = 0;
                        u.Path.Clear();
                        u.EdgeKm = 0;
                        u.Prep = 0;
                        u.After = null;
                        if (s == Stance.Encamp) { u.Entrench = Math.Min(u.Entrench, 1); u.Dig = 0; }
                        if (u.Order != null && u.Order.Live) { u.Order.Status = OrderStatus.Cancelled; u.Order.Reason = s == Stance.Idle ? "Halted" : "Making camp"; }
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
                if (mode == '\0')
                {
                    foreach (var u in group) { u.Path.Clear(); u.EdgeKm = 0; if (u.Stance == Stance.March) u.Stance = Stance.Idle; }
                    res.Reason = "Route blocked";
                    string why = Q.CanEnter(g, tag, q) == '\0' ? $"no access to {q.Name}" : $"the way to {q.Name} is closed";
                    Orders.Halt(g, group, OrderStatus.Blocked, why);
                    break;
                }
                bool hostile = Q.CanEnter(g, tag, q) == 'a';
                bool defended = Q.HostileUnitsIn(g, tag, next).Count > 0;
                if (defended && group[0].Path.Count > 1)
                {
                    var o = group[0].Order;
                    if (o != null && o.Live && o.Type != OrderType.Attack && o.Type != OrderType.Reinforce)
                    {
                        // a march under orders does not blunder into a battle on the way: it halts and waits for a way round
                        foreach (var u in group) { u.Path.Clear(); u.EdgeKm = 0; }
                        Orders.Halt(g, group, OrderStatus.Blocked, $"route blocked by hostile troops at {q.Name}");
                        res.Reason = "Enemy troops bar the way";
                        break;
                    }
                    foreach (var u in group) { u.Path.RemoveRange(1, u.Path.Count - 1); }
                    res.Reason = "Enemy troops bar the way";
                }
                double target = defended ? ContactKm(e) : e.Km;
                // boarding a train or a ferry takes time: once, when the division steps onto the link
                double load = LoadDays(mode) * (group.All(u => u.Stance == Stance.Redeploy) ? 0.5 : 1) + Roads.RiverDays(e, mode);
                if (load > 0 && group.Any(u => u.EdgeKm <= 0))
                {
                    foreach (var u in group) if (u.EdgeKm <= 0) { u.EdgeKm = 0.01; u.Prep += load; u.Rail = mode == 'r'; }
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
            foreach (var u in group)
            {
                if (u.Path.Count > 0 || u.Battle != 0 || u.Prep > 0) continue;
                if (u.Stance == Stance.March || u.Stance == Stance.ForcedMarch) u.Stance = Stance.Idle;
                else if (u.Stance == Stance.Redeploy && (u.Order == null || u.Order.Route.Count <= 1))
                {
                    // the trains have arrived: the division must sort itself out before it is fit to fight
                    u.Stance = Stance.Idle;
                    u.Org = Math.Min(u.Org, 45);
                    u.Prep = Math.Max(u.Prep, 1.5);
                }
            }
            if (group.Count > 0 && group[0].Path.Count == 0 && group[0].Battle == 0) Arrive(g, group);
            return res;
        }

        static double LoadDays(char mode) => mode == 'r' ? Roads.RailLoadDays : mode == 'f' ? Roads.FerryLoadDays : 0;

        /// <summary>At the end of the march: join a corps, open a transfer, enter the town, or embark for a voyage.</summary>
        static void Arrive(GameState g, List<Unit> group)
        {
            var join = group.Where(u => u.Join > 0).ToList();
            if (join.Count > 0)
            {
                int target = join[0].Join;
                byte mode = (byte)(join[0].JoinMode & 3);
                if (mode == 1) Formations.Merge(g, join, target);
                else if (mode == 2 && join[0].Owner == g.Player) g.TransferReady.Add(new[] { join[0].Formation, target, join[0].Prov });
                foreach (var u in join) { u.Join = 0; }
            }
            foreach (var u in group)
            {
                if ((u.JoinMode & 4) != 0) u.InCity = true;
                u.JoinMode = 0;
            }
            var sea = group.Where(u => u.After != null).ToList();
            if (sea.Count > 0)
            {
                var o = sea[0].After;
                foreach (var u in sea) u.After = null;
                string err = Naval.Sail(g, sea, o.DestProv, o.DestCell);
                if (err != null) Orders.Halt(g, sea, OrderStatus.Failed, $"cannot embark at {g.Provinces[sea[0].Prov].Name}: {err.ToLower()}");
            }
            Orders.Arrived(g, group.Where(u => u.Transit == null));
            Cache.TouchUnits(g);
        }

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
            foreach (var grp in groups.Values)
                foreach (var u in grp)
                    if (u.Stance == Stance.ForcedMarch && u.Transit == null) u.Org = Math.Max(15, u.Org - 1.5);
            FieldDay(g);
        }

        /// <summary>Kilometres to a map pixel at a province's latitude.</summary>
        public static double KmPerPx(Province p) => 9.784 * Math.Max(0.05, Math.Cos(p.Lat * Math.PI / 180));

        /// <summary>Where a division stands on the map (map px): its spot in the field, else its town.</summary>
        public static (float x, float y) FieldPos(GameState g, Unit u)
        {
            var p = g.Provinces[u.Prov];
            return u.SpotProv == u.Prov ? (u.SpotX, u.SpotY) : (p.X, p.Y);
        }

        /// <summary>
        /// Send divisions to a point within a province (map px) once they are there: the last stretch is marched
        /// across country from the town, off the roads. A point at the town itself simply clears the order.
        /// </summary>
        public static void SetFieldGoal(GameState g, IEnumerable<Unit> units, int prov, float x, float y)
        {
            var p = g.Provinces[prov];
            bool atTown = Math.Abs(x - p.X) < 0.6f && Math.Abs(y - p.Y) < 0.6f;
            foreach (var u in units)
            {
                if (atTown) { u.GoalProv = 0; if (u.Prov == prov && u.Path.Count == 0) u.SpotProv = 0; continue; }
                u.GoalProv = prov;
                u.GoalX = x;
                u.GoalY = y;
            }
            Cache.TouchUnits(g);
        }

        /// <summary>
        /// One day of the cross-country march to the point a division was sent to, once its road or rail journey is
        /// over: at its off-road pace for the terrain and weather, not while fighting or getting under way.
        /// </summary>
        public static void FieldDay(GameState g)
        {
            bool touched = false;
            foreach (var u in g.Units.Values)
            {
                if (u.GoalProv == 0) continue;
                if (u.Transit != null || u.Path.Count > 0 || u.Battle != 0 || u.Prep > 0) continue;
                if (u.GoalProv != u.Prov) { u.GoalProv = 0; continue; }
                var p = g.Provinces[u.Prov];
                var (x, y) = FieldPos(g, u);
                double dx = u.GoalX - x, dy = u.GoalY - y, dist = Math.Sqrt(dx * dx + dy * dy);
                var d = UnitData.Land[u.Type];
                double s = d.Speed * (1 + ModsCalc.Get(g, u.Owner).Speed);
                double rough = UnitData.TerrainRough.TryGetValue(p.Terrain, out var r) ? r : 1;
                double kmDay = s * (d.Motor ? 0.35 : 0.5) / Math.Max(0.5, rough) * Weather.Move((Wx)p.Wx, false) * (0.75 + 0.25 * Math.Max(0, Math.Min(1, u.Supply)));
                double stepPx = Math.Max(0.05, kmDay / KmPerPx(p));
                u.SpotProv = u.Prov;
                if (stepPx >= dist) { u.SpotX = u.GoalX; u.SpotY = u.GoalY; u.GoalProv = 0; Orders.Arrived(g, new[] { u }); }
                else { u.SpotX = (float)(x + dx / dist * stepPx); u.SpotY = (float)(y + dy / dist * stepPx); }
                if (u.Stance == Stance.March && u.GoalProv == 0) u.Stance = Stance.Idle;
                touched = true;
            }
            if (touched) Cache.TouchUnits(g);
        }

        /// <summary>Kept for the tools' turn loop: carry on marches for one nation.</summary>
        public static void ContinuePaths(GameState g, string tag) { }

        // ---- supply ----------------------------------------------------------------------------------

        public static HashSet<int> ComputeSupply(GameState g, string tag)
        {
            var lv = Supply.Levels(g, tag);
            var set = new HashSet<int>();
            for (int i = 1; i < lv.Length; i++) if (lv[i] >= 0.3) set.Add(i);
            return set;
        }

        // ---- sea transport (see Naval) ---------------------------------------------------------------------

        public const double ConvoyKmPerDay = Naval.ConvoyKmPerDay;

        /// <summary>Sailing distance between two coastal provinces along the sea lanes (km), or -1 without a passage.</summary>
        public static double SeaKm(GameState g, int from, int to, string tag = null)
        {
            var a = g.Provinces[from];
            var b = g.Provinces[to];
            if (!SeaLanes.Ready || a.SeaCell < 0 || b.SeaCell < 0) return Map.Projection.Haversine(a.Lat, a.Lon, b.Lat, b.Lon) * 1.3 + 60;
            var c = SeaLanes.Course(g, tag, a.SeaCell, b.SeaCell);
            return c == null ? -1 : SeaLanes.Length(c) + 40;
        }

        /// <summary>Days at sea, including embarkation.</summary>
        public static int TransportDays(GameState g, int from, int to, string tag = null)
        {
            double km = SeaKm(g, from, to, tag);
            return km < 0 ? -1 : (int)Math.Ceiling(Naval.EmbarkDays(g.Provinces[from]) + km / ConvoyKmPerDay);
        }

        public static string CanTransport(GameState g, string tag, int from, int to, int count = 1) =>
            Naval.CanSail(g, tag, from, to, -1, count, out _, out _);

        public static string OrderTransport(GameState g, List<Unit> units, int to) => Naval.Sail(g, units, to, -1);

        public static void SailDay(GameState g) => Naval.SailDay(g);

        // ---- daily upkeep ---------------------------------------------------------------------------------

        /// <summary>Days of digging per entrenchment level.</summary>
        public const double DigDaysPerLevel = 6;

        /// <summary>A day of supply, over-stacking attrition and digging in.</summary>
        public static void UpkeepDay(GameState g)
        {
            Supply.Day(g);
            foreach (var u in g.Units.Values)
            {
                if (u.Transit != null) continue;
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
                bool dmz = p.Dmz > g.Now && p.Owner == u.Owner;
                if (!dmz && (Q.Friendly(g, u.Owner, p.Controller) || Q.AtWar(g, u.Owner, p.Controller))) continue;
                var n = g.Nations[u.Owner];
                int home = n.Capital > 0 && g.Provinces[n.Capital].Controller == u.Owner ? n.Capital : 0;
                if (home == 0) home = Q.Owned(g, u.Owner).FirstOrDefault(q => q.Controller == u.Owner)?.Id ?? 0;
                if (home == 0 || home == u.Prov) { if (home == 0) g.Units.Remove(u.Id); }
                else { u.Prov = home; u.Path.Clear(); u.EdgeKm = 0; u.Battle = 0; u.Stance = Stance.Idle; u.InCity = false; }
            }
            Cache.TouchUnits(g);
        }
    }
}
