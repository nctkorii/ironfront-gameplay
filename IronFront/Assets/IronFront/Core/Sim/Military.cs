using System;
using System.Collections.Generic;
using System.Linq;
using IronFront.Core.Data;

namespace IronFront.Core.Sim
{
    public sealed class CombatPreview
    {
        public double Atk, Def, Ratio, Terrain;
        /// <summary>Hours the first line to give way should hold.</summary>
        public double Hours;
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

        // ---- combat (Hearts of Iron IV's land battle) ---------------------------------------------------------------------
        //
        // A battle is fought hour by hour. Each division in the front line spends its attacks (soft attack against soft
        // targets, hard attack against armour) on an enemy in the front line; every attack the target can absorb (its
        // defense when it defends, its breakthrough when it attacks) hits one time in ten, every attack beyond that four
        // times in ten. A hit costs organisation (d4 × 0.053) and strength (d2 × 0.06 HP), halved against armour the
        // attacker cannot pierce. A division whose organisation is gone breaks: a defender retreats to a friendly
        // province next door, or is destroyed if there is none; an attacker gives up the attack. The battle is won when
        // no defender is left standing. Terrain, rivers, forts, the weather and the air fight on the defender's side by
        // blunting the attacks; entrenchment by sparing the defenders. Organisation only comes back out of battle.

        /// <summary>Organisation and HP lost per hit (HOI4: a d4 × 0.053 and a d2 × 0.06).</summary>
        public const double OrgPerHit = 2.5 * 0.053, HpPerHit = 1.5 * 0.06;
        /// <summary>Chance that an attack hits while the target still has defense (or breakthrough) to absorb it, and after.</summary>
        public const double HitAbsorbed = 0.1, HitOpen = 0.4;
        /// <summary>Organisation (%) a division needs before it can open an attack.</summary>
        public const double MinAttackOrg = 30;
        /// <summary>Days before captured railways carry trains and supply for their new holder (taken back by the owner: repaired sooner).</summary>
        public const int RailConvertDays = 10, RailRepairDays = 5;
        /// <summary>Chance an hour that a division waiting in reserve joins the front line where there is room.</summary>
        public const double ReserveJoin = 0.2;

        /// <summary>A great city: street fighting favours the defender and swallows armour.</summary>
        public static bool Urban(Province p) => p.Pop >= 1.2e6 && p.Dev >= 6 || p.Vp >= 15;

        /// <summary>A division that can still fight (has organisation left, and is on land).</summary>
        public static bool Able(Unit u) => u.Org >= 1 && u.Transit == null && u.Str > 0;

        /// <summary>What a posture costs or gives in attack: scouting and fast marches leave the troops ill-prepared to assault.</summary>
        public static double StanceAttack(Stance s) => s == Stance.Recon ? 0.8 : s == Stance.ForcedMarch ? 0.9 : s == Stance.Redeploy ? 0.7 : 1;

        /// <summary>... and in defence: strung out on a forced march, or caught aboard trains, troops defend badly.</summary>
        public static double StanceDefence(Stance s) => s == Stance.ForcedMarch ? 0.85 : s == Stance.Recon ? 0.9 : s == Stance.Redeploy ? 0.75 : 1;

        /// <summary>Postures in which a force is on the move (an order to march keeps them).</summary>
        public static bool Moving(Stance s) => s == Stance.March || s == Stance.ForcedMarch || s == Stance.Redeploy || s == Stance.Recon;

        /// <summary>The ground a battle is fought over, for the day.</summary>
        sealed class Field
        {
            public Province P;
            public List<string> AtkTags, DefTags;
            public double Air, CasA, CasD, NavA, NavD, Width;
            public int Directions, EntrenchLevels;
            public bool Encircled;
        }

        /// <summary>One division's fighting values in a battle, for the day (strength scales them hour by hour).</summary>
        sealed class Fighter
        {
            public Unit U;
            public LandUnitDef D;
            public bool Attacking;
            public double Soft, Hard, Def, Bt, Taken = 1;
            public double Str => Math.Max(0, U.Str) / 100;
            /// <summary>Attacks an hour against a target (soft attack against its soft part, hard against its armour).</summary>
            public double AttacksOn(Fighter t) => (Soft * (1 - t.D.Hardness) + Hard * t.D.Hardness) * Str;
            /// <summary>Attacks it can absorb in an hour: defense when defending, breakthrough when attacking.</summary>
            public double Absorbs => (Attacking ? Bt : Def) * Str;
        }

        static Field Ground(GameState g, List<Unit> attackers, List<Unit> defenders, int target)
        {
            var p = g.Provinces[target];
            string tag = attackers[0].Owner;
            var f = new Field
            {
                P = p,
                AtkTags = attackers.Select(u => u.Owner).Distinct().ToList(),
                DefTags = defenders.Select(u => u.Owner).Distinct().ToList(),
            };
            // attacking from several sides widens the front (by half again for each extra direction, up to double)
            f.Directions = attackers.Where(u => u.Transit == null).Select(u => u.Prov).Distinct().Count() + (attackers.Any(u => u.Transit != null) ? 1 : 0);
            double w = UnitData.CombatWidth.TryGetValue(p.Terrain, out var cw) ? cw : 80;
            if (Urban(p)) w = 96;
            f.Width = w * (1 + 0.5 * Math.Min(2, Math.Max(0, f.Directions - 1)));
            var mA = ModsCalc.Get(g, tag);
            double breakthrough = mA.Breakthrough + (attackers.Any(u => u.Type == UnitType.Tank) ? 1 : 0);
            f.EntrenchLevels = Math.Max(0, (int)(3 - breakthrough));
            f.Air = Air.Superiority(g, target, f.AtkTags, f.DefTags);
            f.CasA = Air.Support(g, target, f.AtkTags, f.Air);
            f.CasD = Air.Support(g, target, f.DefTags, -f.Air);
            f.NavA = Naval.Bombardment(g, target, f.AtkTags);
            f.NavD = Naval.Bombardment(g, target, f.DefTags);
            // nowhere to fall back to: the defenders fight on encircled (and will be destroyed if they break)
            f.Encircled = defenders.Count > 0 && f.DefTags.All(t => FindRetreat(g, t, target, tag) < 0);
            return f;
        }

        static Fighter Make(GameState g, Unit u, Field f, bool attacking)
        {
            var d = UnitData.Land[u.Type];
            var m = ModsCalc.Get(g, u.Owner);
            var p = f.P;
            // experience (green to veteran), supply and the general's skill weigh on everything a division does
            double common = (0.85 + 0.5 * u.Exp) * (0.5 + 0.5 * Math.Max(0, Math.Min(1, u.Supply))) * (1 + Formations.CommandBonus(g, u, attacking));
            if (d.Motor && g.Nations[u.Owner].GetFlag("oilShortage") > 0) common *= 0.5;
            double atk = (1 + m.Atk + m.AtkOf(u.Type)) * common * Weather.Attack((Wx)p.Wx);
            double def = (1 + m.Def + m.DefOf(u.Type)) * common;
            var enemyTags = attacking ? f.DefTags : f.AtkTags;
            if (u.Type == UnitType.Cav && enemyTags.Any(t => g.Nations.TryGetValue(t, out var en) && en.HasTech("machine_guns"))) atk *= 0.7;
            if (d.Motor && (p.Terrain == 'M' || p.Terrain == 'J' || p.Terrain == 'S')) atk *= 0.6;
            if (d.Motor && Urban(p)) atk *= 0.7;
            var x = new Fighter { U = u, D = d, Attacking = attacking };
            if (attacking)
            {
                atk *= StanceAttack(u.Stance);
                // a prepared battle plan (its readiness, worn away as the offensive advances)
                atk *= 1 + BattlePlans.AttackBonus(g, u);
                // the ground fights for the defender: rough terrain, the forts (a level fewer for each extra direction of
                // attack, but never the last), street fighting
                atk /= UnitData.TerrainDef[p.Terrain];
                int fort = p.Fort > 0 ? Math.Max(1, p.Fort - Math.Max(0, f.Directions - 1)) : 0;
                atk *= Math.Max(0.25, 1 - 0.15 * fort);
                if (u.Type == UnitType.Art) atk *= 1 + p.Fort * 0.1;
                if (Urban(p)) atk *= 0.8;
                // across a river, a strait, or from the sea
                if (u.Transit != null) atk *= Math.Min(0.9, 0.5 * (1 + m.Amphibious)) * (p.Port >= 2 ? 0.85 : 1);
                else
                {
                    var e = Roads.Edge(g, u.Prov, p.Id);
                    if (e != null && e.Ferry) atk *= 0.6;
                    else if (e != null && e.River) atk *= g.Nations[u.Owner].HasTech("assault_engineers") ? 0.85 : 0.7;
                }
                atk *= (1 + 0.25 * f.Air) * (1 + f.CasA) * (1 + f.NavA);
                def *= StanceDefence(u.Stance);
            }
            else
            {
                atk *= (1 - 0.25 * f.Air) * (1 + f.CasD) * (1 + f.NavD * 0.5);
                // caught in column on the march, surprised in camp, or dug in and waiting
                if (u.Stance == Stance.March && u.Path.Count > 0) def *= 0.8;
                else if (u.Stance == Stance.Encamp) def *= 0.9;
                else if (u.Stance == Stance.Entrench) def *= 1.1;
                else def *= StanceDefence(u.Stance);
                if (u.InCity) def *= 1.1 + p.Fort * 0.05;
                if (f.Encircled) { atk *= 0.7; def *= 0.7; }
                // a prepared battle plan holds its line better too (half its planning bonus; all of it under a defensive general)
                def *= 1 + BattlePlans.DefenceBonus(g, u);
                // entrenchment spares the defenders (what the attackers' breakthrough has not undone)
                int ent = Math.Max(0, Math.Min(u.Entrench, f.EntrenchLevels));
                x.Taken = Math.Max(0.5, 1 - ent * (0.1 + m.Entrench * 0.3));
            }
            x.Soft = d.SoftAtk * atk;
            x.Hard = d.HardAtk * atk;
            x.Def = d.Defense * def;
            x.Bt = d.Breakthrough * def * (1 + m.Breakthrough * 0.5);
            return x;
        }

        /// <summary>Guns need a screen: artillery with no infantry, cavalry or armour beside it fights at a fraction of its power.</summary>
        static void Screen(List<Fighter> side)
        {
            if (side.Count == 0 || side.Any(x => x.U.Type != UnitType.Art)) return;
            foreach (var x in side) { x.Soft *= 0.35; x.Hard *= 0.35; x.Def *= 0.6; x.Bt *= 0.6; }
        }

        /// <summary>Fill one side's front line up to the frontage: those already fighting stay, reserves come up.</summary>
        static void Front(GameState g, List<Fighter> side, List<int> front, double width, bool opening)
        {
            front.RemoveAll(id => !side.Any(x => x.U.Id == id));
            double used = side.Where(x => front.Contains(x.U.Id)).Sum(x => x.D.Width);
            foreach (var x in side.Where(x => !front.Contains(x.U.Id)).OrderByDescending(x => x.U.Org * x.Str))
            {
                if (used + x.D.Width > width && front.Count > 0) continue;
                if (!opening && Rand.Next(g) > ReserveJoin) continue;
                front.Add(x.U.Id);
                used += x.D.Width;
            }
        }

        /// <summary>An hour of fire: each side's front line spends its attacks on the other's.</summary>
        static void Exchange(GameState g, List<Fighter> shooters, List<Fighter> targets, Dictionary<Fighter, double[]> dmg)
        {
            if (shooters.Count == 0 || targets.Count == 0) return;
            var incoming = new Dictionary<Fighter, List<(Fighter src, double n)>>();
            foreach (var s in shooters)
            {
                // a target among the enemy's front line, the disorganised a little more often
                double tot = 0;
                foreach (var t in targets) tot += 1 - 0.25 * Math.Min(100, t.U.Org) / 100;
                double r = Rand.Next(g) * tot;
                var pick = targets[targets.Count - 1];
                foreach (var t in targets) { r -= 1 - 0.25 * Math.Min(100, t.U.Org) / 100; if (r <= 0) { pick = t; break; } }
                if (!incoming.TryGetValue(pick, out var l)) incoming[pick] = l = new List<(Fighter, double)>();
                l.Add((s, s.AttacksOn(pick)));
            }
            foreach (var kv in incoming)
            {
                var t = kv.Key;
                double all = kv.Value.Sum(v => v.n);
                if (all <= 0) continue;
                double absorb = t.Absorbs;
                double hits = (HitAbsorbed * Math.Min(all, absorb) + HitOpen * Math.Max(0, all - absorb)) * Rand.Range(g, 0.8, 1.2);
                if (!dmg.TryGetValue(t, out var d)) dmg[t] = d = new double[2];
                foreach (var (src, n) in kv.Value)
                {
                    double h = hits * n / all;
                    // armour the shells cannot pierce halves the damage; armour the defenders cannot pierce shocks them
                    double pierce = t.D.Armor > src.D.Piercing ? 0.5 : 1;
                    double shock = src.D.Armor > t.D.Piercing ? 1.4 : 1;
                    d[0] += h * OrgPerHit * pierce * shock;
                    d[1] += h * HpPerHit * pierce;
                }
            }
        }

        /// <summary>Expected organisation lost an hour by each side's front line (for the odds), and the front lines.</summary>
        static (double toDef, double toAtk) Rates(List<Fighter> a, List<Fighter> d)
        {
            double Rate(List<Fighter> shooters, List<Fighter> targets)
            {
                if (shooters.Count == 0 || targets.Count == 0) return 0;
                double total = 0;
                foreach (var t in targets)
                {
                    // spread evenly over the targets
                    double n = shooters.Sum(s => s.AttacksOn(t)) / targets.Count;
                    double absorb = t.Absorbs;
                    double hits = HitAbsorbed * Math.Min(n, absorb) + HitOpen * Math.Max(0, n - absorb);
                    double pierce = shooters.Average(s => t.D.Armor > s.D.Piercing ? 0.5 : 1);
                    double shock = shooters.Average(s => s.D.Armor > t.D.Piercing ? 1.4 : 1);
                    total += hits * OrgPerHit * pierce * shock * t.Taken / t.D.Org * 100;
                }
                return total;
            }
            return (Rate(a, d), Rate(d, a));
        }

        /// <summary>The front lines a battle would open with (by frontage, the strongest first).</summary>
        static List<Fighter> Opening(List<Fighter> side, double width)
        {
            var l = new List<Fighter>();
            double used = 0;
            foreach (var x in side.OrderByDescending(x => x.U.Org * x.Str))
            {
                if (used + x.D.Width > width && l.Count > 0) continue;
                l.Add(x);
                used += x.D.Width;
            }
            return l;
        }

        /// <summary>
        /// Hours each side should hold: its front line's cohesion over the cohesion it loses an hour, stretched by the
        /// reserves waiting to take its place.
        /// </summary>
        static (double atk, double def) Endurance(List<Fighter> A, List<Fighter> D, double width)
        {
            var fa = Opening(A, width);
            var fd = Opening(D, width);
            var (toDef, toAtk) = Rates(fa, fd);
            double orgA = fa.Sum(x => Math.Max(0, x.U.Org)), orgD = fd.Sum(x => Math.Max(0, x.U.Org));
            double hoursD = toDef > 0 ? orgD / toDef * D.Count / Math.Max(1, fd.Count) : 999;
            double hoursA = toAtk > 0 ? orgA / toAtk * A.Count / Math.Max(1, fa.Count) : 999;
            return (hoursA, hoursD);
        }

        /// <summary>
        /// The odds of an attack: how long each side's front line would hold. <see cref="CombatPreview.Ratio"/> above 1 means
        /// the defenders should break before the attackers do.
        /// </summary>
        public static CombatPreview Preview(GameState g, List<Unit> attackers, int target)
        {
            var p = g.Provinces[target];
            string tag = attackers[0].Owner;
            var defenders = Q.HostileUnitsIn(g, tag, target).Where(Able).ToList();
            var f = Ground(g, attackers, defenders, target);
            var A = attackers.Where(u => u.Str > 0).Select(u => Make(g, u, f, true)).ToList();
            var D = defenders.Select(u => Make(g, u, f, false)).ToList();
            Screen(A);
            Screen(D);
            var (hoursA, hoursD) = Endurance(A, D, f.Width);
            var fa = Opening(A, f.Width);
            var fd = Opening(D, f.Width);
            var pv = new CombatPreview
            {
                Atk = fa.Sum(a => fd.Count > 0 ? fd.Average(t => a.AttacksOn(t)) : a.Soft * a.Str),
                Def = fd.Sum(t => t.Absorbs),
                Ratio = D.Count == 0 ? 99 : Math.Max(0.01, Math.Min(99, hoursA / Math.Max(0.01, hoursD))),
                Terrain = UnitData.TerrainDef[p.Terrain], Fort = p.Fort,
                Hours = D.Count == 0 ? 0 : Math.Min(hoursA, hoursD),
            };
            Notes(g, f, attackers, defenders, pv);
            return pv;
        }

        static void Notes(GameState g, Field f, List<Unit> attackers, List<Unit> defenders, CombatPreview pv)
        {
            var p = f.P;
            string tag = attackers[0].Owner;
            var mA = ModsCalc.Get(g, tag);
            if (f.Air > 0.1) pv.Notes.Add($"Air superiority +{Math.Round(f.Air * 25)}%");
            if (f.Air < -0.1) pv.Notes.Add($"Enemy air superiority −{Math.Round(-f.Air * 25)}%");
            if (f.CasA > 0.01) pv.Notes.Add($"Close air support +{Math.Round(f.CasA * 100)}%");
            if (f.CasD > 0.01) pv.Notes.Add($"Enemy close air support +{Math.Round(f.CasD * 100)}%");
            if (f.NavA > 0.01) pv.Notes.Add($"Naval bombardment +{Math.Round(f.NavA * 100)}%");
            if (attackers.Any(u => u.Transit != null)) pv.Notes.Add($"Amphibious assault −{Math.Round((1 - Math.Min(0.9, 0.5 * (1 + mA.Amphibious))) * 100)}%");
            var e = attackers.Select(u => u.Transit == null ? Roads.Edge(g, u.Prov, p.Id) : null).FirstOrDefault(x => x != null);
            if (e != null && e.Ferry) pv.Notes.Add("Strait crossing −40%");
            else if (e != null && e.River) pv.Notes.Add(g.Nations[tag].HasTech("assault_engineers") ? "River crossing −15%" : "River crossing −30%");
            if (Urban(p)) pv.Notes.Add("Street fighting: attack −20%, armour −30%");
            var wx = (Wx)p.Wx;
            if (Weather.Attack(wx) < 1) pv.Notes.Add($"{Weather.Names[(int)wx]} −{Math.Round((1 - Weather.Attack(wx)) * 100)}%");
            if (p.Fort > 0) pv.Notes.Add($"Fort level {p.Fort}: attack −{Math.Round((1 - Math.Max(0.25, 1 - 0.15 * Math.Max(1, p.Fort - Math.Max(0, f.Directions - 1)))) * 100)}%");
            if (p.Terrain != 'P') pv.Notes.Add($"{ProvinceData.TerrainNames[p.Terrain]}: attack −{Math.Round((1 - 1 / UnitData.TerrainDef[p.Terrain]) * 100)}%");
            int maxEnt = defenders.Count > 0 ? defenders.Max(u => u.Entrench) : 0;
            pv.Entrench = Math.Min(maxEnt, f.EntrenchLevels);
            if (pv.Entrench > 0) pv.Notes.Add($"Entrenched ×{pv.Entrench}");
            if (f.Directions > 1) pv.Notes.Add($"Attacking from {f.Directions} directions: frontage {Math.Round(f.Width)}");
            if (f.Encircled) pv.Notes.Add("Defenders encircled: −30%");
            double plan = attackers.Average(u => BattlePlans.AttackBonus(g, u));
            if (plan >= 0.005) pv.Notes.Add($"Planning bonus +{Math.Round(plan * 100)}%");
            double sup = attackers.Average(u => u.Supply), org = attackers.Average(u => u.Org);
            if (sup < 0.8) pv.Notes.Add($"Our supply {Math.Round(sup * 100)}%");
            if (org < 70) pv.Notes.Add($"Our organisation {Math.Round(org)}%");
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
                if (Q.HostileUnitsIn(g, tag, nb).Any(Able)) continue;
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
            // the railways change hands damaged: repaired where the land is the taker's own (taken back, or a civil war on
            // one country's lines), converted to the taker's stock and timetable where it is foreign conquest
            if (g.RoadsOf != null && g.RoadsOf[prov].Any(ei => g.Roads[ei].Rail > 0))
                p.RailReady = g.Day + (p.Controller == p.Owner || p.Cores.Contains(p.Controller) ? RailRepairDays : RailConvertDays);
            p.Devastation = Math.Min(0.6, p.Devastation + 0.08);
            if (g.Nations.TryGetValue(p.Owner, out var n) && p.Id == n.Capital && p.Controller != p.Owner)
            {
                n.Stability -= 8;
                n.WarSupport -= 5;
                GameLog.Add(g, $"{n.Name}'s capital {p.Name} has fallen!", LogKind.War, prov, p.Owner, conqueror);
            }
        }

        static double Men(IEnumerable<Unit> units) => units.Sum(u => UnitData.Land[u.Type].Men * Math.Max(0, u.Str) / 100);

        // ---- battles fought hour by hour -----------------------------------------------------------------------------------

        /// <summary>Divisions committed to an attack in a battle.</summary>
        public static List<Unit> Attackers(GameState g, Battle b) =>
            g.Units.Values.Where(u => u.Battle == b.Id && (u.Transit != null ? u.Transit.To == b.Prov : u.Path.Count > 0 && u.Path[0] == b.Prov)).ToList();

        /// <summary>Divisions defending the province fought over (those still able to fight).</summary>
        public static List<Unit> Defenders(GameState g, Battle b) => Q.HostileUnitsIn(g, b.Attacker, b.Prov).Where(Able).ToList();

        /// <summary>Commit a group to the battle for a province next to it (joining one under way). It fights from where it stands.</summary>
        public static Battle Engage(GameState g, List<Unit> group, int prov)
        {
            string tag = group[0].Owner;
            var b = g.Battles.FirstOrDefault(x => x.Prov == prov && (x.Attacker == tag || Q.WarAllies(g, tag).Contains(x.Attacker)));
            if (b == null)
            {
                b = new Battle { Id = g.NextBattleId++, Prov = prov, Started = g.Day, Attacker = tag };
                var edge = group[0].Transit == null ? Roads.Edge(g, group[0].Prov, prov) : null;
                b.River = edge != null && edge.River && !edge.Ferry;
                b.Amphibious = group.Any(u => u.Transit != null);
                g.Battles.Add(b);
                var p = g.Provinces[prov];
                bool involvesPlayer = g.Player != null && (tag == g.Player || Q.HostileUnitsIn(g, tag, prov).Any(u => u.Owner == g.Player));
                if (involvesPlayer) GameLog.Add(g, $"Battle of {p.Name} begins: {g.Nations[tag].Adj} troops attack.", LogKind.War, prov, tag, p.Controller);
            }
            foreach (var u in group)
            {
                if (u.Battle != b.Id) u.HoldKm = u.Back ? u.EdgeKm : u.EdgeKm;
                u.Battle = b.Id;
                u.Back = false;
                if (!Moving(u.Stance)) u.Stance = Stance.March;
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

        /// <summary>A day of every battle, fought hour by hour.</summary>
        public static void FightBattles(GameState g)
        {
            foreach (var u in g.Units.Values) u.Defending = 0;
            foreach (var b in g.Battles.ToList())
            {
                var p = g.Provinces[b.Prov];
                var attackers = Attackers(g, b);
                var defenders = Defenders(g, b);
                foreach (var d in defenders) if (!b.DefenderTags.Contains(d.Owner)) b.DefenderTags.Add(d.Owner);
                // divisions that have lost their cohesion cannot go on attacking
                foreach (var a in attackers.Where(a => a.Org < 1).ToList()) { Withdraw(g, a, $"the attack on {p.Name} ran out of steam"); attackers.Remove(a); }
                if (attackers.Count == 0) { EndBattle(g, b, false, "called off"); continue; }
                if (defenders.Count == 0) { EndBattle(g, b, true, "the defenders withdrew"); continue; }
                // a ceasefire or armistice stops the guns
                if (b.AttackerTags.Any(a => b.DefenderTags.Any(d => Negotiation.Truce(g, a, d)))) { EndBattle(g, b, false, "halted by the ceasefire"); continue; }
                var f = Ground(g, attackers, defenders, b.Prov);
                var A = attackers.Select(u => Make(g, u, f, true)).ToList();
                var D = defenders.Select(u => Make(g, u, f, false)).ToList();
                Screen(A);
                Screen(D);
                var pv = new CombatPreview();
                Notes(g, f, attackers, defenders, pv);
                b.Notes = pv.Notes;
                {
                    var (hoursA, hoursD) = Endurance(A, D, f.Width);
                    b.Ratio = Math.Max(0.01, Math.Min(99, hoursA / Math.Max(0.01, hoursD)));
                }
                bool opening = b.Days == 0;
                b.Days++;
                double atkBefore = Men(attackers), defBefore = Men(defenders);
                bool? outcome = null;
                string how = null;
                for (int hour = 0; hour < 24 && outcome == null; hour++)
                {
                    Front(g, A, b.FrontA, f.Width, opening && hour == 0);
                    Front(g, D, b.FrontD, f.Width, opening && hour == 0);
                    var fa = A.Where(x => b.FrontA.Contains(x.U.Id)).ToList();
                    var fd = D.Where(x => b.FrontD.Contains(x.U.Id)).ToList();
                    var dmg = new Dictionary<Fighter, double[]>();
                    Exchange(g, fa, fd, dmg);
                    Exchange(g, fd, fa, dmg);
                    foreach (var kv in dmg)
                    {
                        var x = kv.Key;
                        x.U.Org = Math.Max(0, x.U.Org - kv.Value[0] * x.Taken / x.D.Org * 100);
                        x.U.Str = Math.Max(0, x.U.Str - kv.Value[1] * x.Taken / x.D.Hp * 100);
                    }
                    // the broken: defenders fall back (or are destroyed, if there is nowhere to go), attackers give up
                    foreach (var x in D.Where(x => x.U.Org < 1 || x.U.Str <= 0).ToList())
                    {
                        D.Remove(x);
                        b.FrontD.Remove(x.U.Id);
                        Break(g, b, x.U, p);
                    }
                    foreach (var x in A.Where(x => x.U.Org < 1 || x.U.Str <= 0).ToList())
                    {
                        A.Remove(x);
                        b.FrontA.Remove(x.U.Id);
                        if (x.U.Str <= 0) Destroy(g, x.U);
                        else Withdraw(g, x.U, $"the attack on {p.Name} ran out of steam");
                    }
                    if (D.Count == 0) { outcome = true; how = "the defenders broke"; }
                    else if (A.Count == 0) { outcome = false; how = "ran out of steam"; }
                }
                foreach (var x in D) x.U.Defending = b.Id;
                double atkLoss = atkBefore - Men(attackers.Where(u => g.Units.ContainsKey(u.Id))), defLoss = defBefore - Men(defenders.Where(u => g.Units.ContainsKey(u.Id)));
                b.AtkLoss += Math.Max(0, atkLoss);
                b.DefLoss += Math.Max(0, defLoss);
                Bookkeep(g, b.AttackerTags, b.DefenderTags, Math.Max(0, atkLoss), Math.Max(0, defLoss), 0);
                // the defence's remaining cohesion is the measure of how far the attack has broken in
                double orgLeft = D.Sum(x => x.U.Org), orgMax = Math.Max(1, D.Count * 100.0);
                b.Progress = Math.Max(0, Math.Min(100, 100 - orgLeft / orgMax * 100));
                if (Rand.Next(g) < 0.01) Roads.Damage(g, b.Prov, 0.08);
                p.Devastation = Math.Min(0.7, p.Devastation + 0.003);
                Cache.TouchUnits(g);
                if (outcome != null) EndBattle(g, b, outcome.Value, how);
            }
        }

        /// <summary>A defender whose line has broken: it falls back to a friendly province next door, or is destroyed.</summary>
        static void Break(GameState g, Battle b, Unit u, Province p)
        {
            if (u.Str <= 0) { Destroy(g, u); return; }
            int r = FindRetreat(g, u.Owner, b.Prov, b.Attacker);
            if (r < 0)
            {
                Destroy(g, u);
                if (u.Owner == g.Player || b.AttackerTags.Contains(g.Player))
                    GameLog.Add(g, $"{u.Name} is destroyed at {p.Name}: encircled, with nowhere to fall back.", u.Owner == g.Player ? LogKind.Bad : LogKind.Good, p.Id, u.Owner);
                return;
            }
            Orders.Halt(g, new[] { u }, OrderStatus.Failed, $"forced to fall back from {p.Name}");
            u.Prov = r;
            u.Org = 0;
            u.Entrench = 0;
            u.Stance = Stance.Idle;
            u.Prep = 1;
            u.Path.Clear();
            u.EdgeKm = 0;
            u.Back = false;
            u.Battle = 0;
            u.InCity = false;
            u.SpotProv = 0;
            u.GoalProv = 0;
            u.RetreatDays = 2;
            u.Defending = 0;
            Cache.TouchUnits(g);
        }

        static void Destroy(GameState g, Unit u)
        {
            int f = u.Formation;
            g.Units.Remove(u.Id);
            Formations.Prune(g, f);
            Cache.TouchUnits(g);
        }

        /// <summary>An attacker gives up the attack: it stays in (or walks back to) the province it attacked from.</summary>
        static void Withdraw(GameState g, Unit u, string why)
        {
            u.Battle = 0;
            u.Stance = Stance.Idle;
            if (u.Transit == null)
            {
                Orders.Halt(g, new[] { u }, OrderStatus.Failed, why);
                // back from where it was seen standing (the attack's progress is lost, as in HOI4)
                if (u.HoldKm > 0.01 && u.Path.Count > 0) { u.EdgeKm = u.HoldKm; u.Back = true; }
                else { u.Path.Clear(); u.EdgeKm = 0; }
            }
            u.HoldKm = 0;
            Cache.TouchUnits(g);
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
                if (won) u.HoldKm = 0;
            }
            // ("the attack on X ran out of steam", "… was called off")
            string why = how.StartsWith("ran ") ? $"the attack on {p.Name} {how}" : $"the attack on {p.Name} was {how}";
            if (!won) foreach (var u in attackers.Where(u => u.Transit == null)) Withdraw(g, u, why);
            // assaults from the sea: ashore, or back to the ships
            var landed = attackers.Where(u => u.Transit != null).ToList();
            if (landed.Count > 0)
            {
                if (won) Naval.Ashore(g, landed, b.Prov);
                else Naval.Repulsed(g, landed);
            }
            int retreatedTo = -1, destroyed = 0;
            // a breakthrough: armour and lorried infantry pour through the gap and keep their cohesion
            int mobile = attackers.Count(u => UnitData.Land[u.Type].Motor);
            bool rout = won && b.Ratio >= 1.3 && mobile > 0 && mobile * 5 >= attackers.Count;
            if (rout) foreach (var u in attackers) if (UnitData.Land[u.Type].Motor) u.Org = Math.Min(100, u.Org + 20);
            if (won)
            {
                // anyone left who could not fight (broken, retreating) is caught as the attackers march in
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

        /// <summary>
        /// The attack's progress up the road while the battle is fought (at the march's pace, up to three-quarters of the
        /// way): the troops stay where they stood, and once the province is won they have less ground to cover.
        /// </summary>
        static void Push(GameState g, List<Unit> group, RoadEdge e, char mode)
        {
            foreach (var u in group)
            {
                double sp = Math.Max(1, Roads.Speed(g, u, e, mode == 'r' || mode == 'f' ? 'd' : mode));
                u.EdgeKm = Math.Min(e.Km * 0.75, Math.Max(u.EdgeKm, u.HoldKm) + 2 * sp * Math.Max(0, u.Days));
                u.Days = 0;
            }
        }

        /// <summary>Divisions caught in a province the enemy enters, unable to fight (broken, retreating): overrun and destroyed.</summary>
        static void Overrun(GameState g, string tag, int prov)
        {
            foreach (var u in Q.HostileUnitsIn(g, tag, prov).Where(u => u.Transit == null && !Able(u)).ToList())
            {
                Destroy(g, u);
                if (u.Owner == g.Player || tag == g.Player)
                    GameLog.Add(g, $"{u.Name} is overrun at {g.Provinces[prov].Name}.", u.Owner == g.Player ? LogKind.Bad : LogKind.Good, prov, u.Owner, tag);
            }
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
                u.Back = false;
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
            // falling back along the road after a failed attack, to the province attacked from
            if (group.Any(u => u.Back))
            {
                foreach (var u in group)
                {
                    var eb = u.Path.Count > 0 ? Roads.Edge(g, u.Prov, u.Path[0]) : null;
                    double sp = eb != null ? Math.Max(1, Roads.Speed(g, u, eb, eb.Road > 0 ? 'd' : 'o')) : 20;
                    u.EdgeKm = Math.Max(0, u.EdgeKm - sp * Math.Max(0, u.Days));
                    u.Days = 0;
                    if (u.EdgeKm <= 0.01) { u.EdgeKm = 0; u.Path.Clear(); u.Back = false; if (Moving(u.Stance)) u.Stance = Stance.Idle; }
                }
                Cache.TouchUnits(g);
                res.Moved = true;
                return res;
            }
            while (group.Count > 0 && group[0].Path.Count > 0)
            {
                var e0 = Roads.Edge(g, group[0].Prov, group[0].Path[0]);
                char m0 = e0 == null ? 'd' : e0.Road > 0 ? 'd' : 'o';
                if (group.Any(u => u.Battle != 0))
                {
                    // engaged: the battle decides; the attack's progress builds meanwhile
                    if (e0 != null) Push(g, group.Where(u => u.Battle != 0).ToList(), e0, m0);
                    break;
                }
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
                bool defended = Q.HostileUnitsIn(g, tag, next).Any(Able);
                if (defended && group[0].Path.Count > 1)
                {
                    var o = group[0].Order;
                    if (o != null && o.Live && o.Type != OrderType.Attack && o.Type != OrderType.Reinforce && o.Type != OrderType.Hunt)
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
                // a defended province is attacked from where the troops stand (as in HOI4: they enter only once it is won); the
                // attack's progress up the road builds meanwhile, so the winners are soon in
                if (defended)
                {
                    // (as in HOI4, a division whose organisation is spent cannot attack until it has recovered a good part
                    // of it: the order waits)
                    if (group.All(u => u.Org < MinAttackOrg))
                    {
                        foreach (var u in group) { u.Days = 0; u.Waiting = true; }
                        res.Reason = "Recovering organisation before attacking";
                        break;
                    }
                    var fit = group.Where(u => u.Org >= MinAttackOrg).ToList();
                    Engage(g, fit, next);
                    Push(g, fit, e, mode);
                    foreach (var u in group) u.Days = 0;
                    res.Moved = true;
                    break;
                }
                double target = e.Km;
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
                foreach (var u in group)
                {
                    u.Prov = next;
                    u.EdgeKm = 0;
                    u.Path.RemoveAt(0);
                }
                res.Steps.Add(next);
                res.Moved = true;
                Cache.TouchUnits(g);
                Overrun(g, tag, next);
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
                u.Waiting = false;
                if (u.Transit != null || (u.Path.Count == 0 && u.Prep <= 0)) continue;
                if (u.Path.Count == 0) { u.Prep = Math.Max(0, u.Prep - 1); continue; }
                // (divisions walking back from a failed attack march apart from fresh ones starting up the same road)
                string key = u.Owner + ":" + u.Prov + ":" + string.Join(",", u.Path) + (u.Back ? ":back" : "");
                if (!groups.TryGetValue(key, out var l)) groups[key] = l = new List<Unit>();
                l.Add(u);
            }
            foreach (var grp in groups.Values) Advance(g, grp);
            foreach (var grp in groups.Values)
                foreach (var u in grp)
                    if (u.Stance == Stance.ForcedMarch && u.Transit == null && u.Battle == 0) u.Org = Math.Max(15, u.Org - 4);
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
