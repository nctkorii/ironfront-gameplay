using System;
using System.Collections.Generic;
using System.Linq;
using IronFront.Core.Data;

namespace IronFront.Core.Sim
{
    /// <summary>
    /// Occupation, resistance and collaboration. Control is not ownership: a province held by an occupier keeps its
    /// lawful owner until a treaty says otherwise. The occupier chooses how each occupied country is ruled — a military
    /// administration, a civil administration working with local officials, harsh exploitation, or a lenient regime for
    /// liberated kinsmen — and pays for it in resistance: sabotage of railways and depots, ambushes of garrisons,
    /// and in the end open uprising. Occupied land yields some of its wealth and, if it complies, men.
    /// </summary>
    public static class Occupation
    {
        public static readonly Dictionary<OccupationPolicy, (string name, string desc, double extract, double resist, double comply)> Policies =
            new Dictionary<OccupationPolicy, (string, string, double, double, double)>
            {
                [OccupationPolicy.Military] = ("Military administration", "Army rule: requisitions, curfews, hostages. A fifth of the wealth; resistance grows steadily.", 0.2, 1.0, 0.8),
                [OccupationPolicy.Civil] = ("Civil administration", "Local officials keep their posts under our supervision. Less extracted, far less resistance; compliant regions supply recruits.", 0.14, 0.6, 1.5),
                [OccupationPolicy.Harsh] = ("Exploitation", "Forced labour and wholesale requisitioning. A third of the wealth — and fierce resistance, devastation, and the world's condemnation.", 0.35, 1.9, 0.3),
                [OccupationPolicy.Lenient] = ("Liberation regime", "Treat the population as friends to be freed. Little extracted, little resisted.", 0.05, 0.35, 1.3),
            };

        public static OccupationPolicy PolicyOf(GameState g, string occupier, string owner) =>
            g.Nations.TryGetValue(occupier, out var n) && n.OccPolicy.TryGetValue(owner, out var p) ? p : OccupationPolicy.Military;

        public static void SetPolicy(GameState g, string occupier, string owner, OccupationPolicy p)
        {
            var n = g.Nations[occupier];
            n.OccPolicy[owner] = p;
        }

        public static bool Occupied(Province p) => p.Controller != null && p.Owner != null && p.Controller != p.Owner;

        /// <summary>Share of an occupied province's output the occupier extracts.</summary>
        public static double Extraction(GameState g, Province p)
        {
            var pol = Policies[PolicyOf(g, p.Controller, p.Owner)];
            return pol.extract * Math.Max(0, 1 - p.Resistance / 120) * (0.7 + p.Compliance / 330);
        }

        public static void Monthly(GameState g)
        {
            var harsh = new Dictionary<(string, string), int>();
            for (int i = 1; i < g.Provinces.Length; i++)
            {
                var p = g.Provinces[i];
                if (!Occupied(p))
                {
                    if (p.Resistance > 0 || p.Compliance > 0) { p.Resistance = Math.Max(0, p.Resistance - 10); p.Compliance = Math.Max(0, p.Compliance - 10); }
                    continue;
                }
                // allies holding each other's land in wartime are not occupiers
                if (Q.Friendly(g, p.Controller, p.Owner) && !Q.AtWar(g, p.Controller, p.Owner)) continue;
                var polKind = PolicyOf(g, p.Controller, p.Owner);
                var pol = Policies[polKind];
                bool ownerAlive = g.Nations.TryGetValue(p.Owner, out var owner) && owner.Alive;
                bool coreOwner = p.Cores.Contains(p.Owner);
                bool coreOcc = p.Cores.Contains(p.Controller);
                int garrison = Q.UnitsIn(g, i).Count(u => u.Owner == p.Controller || Q.WarAllies(g, p.Controller).Contains(u.Owner));
                double support = ownerAlive ? ModsCalc.Get(g, p.Owner).Resistance : 0;
                double grow = 1.3 * pol.resist * (ownerAlive ? 1.25 : 0.8) * (coreOwner ? 1 : 0.4) * (coreOcc ? 0.25 : 1) * (1 + support) * (1 + p.Devastation)
                              * (0.6 + Math.Min(1, p.Pop / 2e6) * 0.6);
                double suppress = garrison * (polKind == OccupationPolicy.Harsh ? 1.2 : 0.8) + p.Compliance / 50;
                p.Resistance = Math.Max(0, Math.Min(100, p.Resistance + grow - suppress * 0.6));
                if (p.Resistance < 30) p.Compliance = Math.Min(100, p.Compliance + 1.2 * pol.comply);
                else if (p.Resistance > 60) p.Compliance = Math.Max(0, p.Compliance - 0.8);
                if (polKind == OccupationPolicy.Harsh)
                {
                    p.Devastation = Math.Min(0.6, p.Devastation + 0.01);
                    harsh.TryGetValue((p.Controller, p.Owner), out int c);
                    harsh[(p.Controller, p.Owner)] = c + 1;
                }
                var occ = g.Nations[p.Controller];
                // compliant provinces under civil or lenient rule give recruits
                if ((polKind == OccupationPolicy.Civil || polKind == OccupationPolicy.Lenient) && p.Compliance > 60) occ.Manpower += p.Pop * 0.0015;
                // resistance: sabotage and ambushes
                if (p.Resistance > 40)
                {
                    if (Rand.Next(g) < (p.Resistance - 40) / 100) Roads.Damage(g, i, 0.05);
                    foreach (var u in Q.UnitsIn(g, i).Where(u => u.Owner == p.Controller)) { u.Str -= p.Resistance / 60; u.Org = Math.Max(0, u.Org - p.Resistance / 10); }
                    if (p.Controller == g.Player && p.Resistance > 70 && g.Now % 3 == 0) GameLog.Add(g, $"Partisans are active in {p.Name} (resistance {Math.Round(p.Resistance)}%).", LogKind.Bad, i, p.Controller);
                }
                if (p.Resistance >= 92) Uprising(g, p);
            }
            foreach (var kv in harsh)
            {
                Relations.Add(g, kv.Key.Item1, kv.Key.Item2, -1);
                g.Nations[kv.Key.Item1].Infamy = Math.Min(100, g.Nations[kv.Key.Item1].Infamy + 0.15 * Math.Min(10, kv.Value));
            }
        }

        static void Uprising(GameState g, Province p)
        {
            string owner = p.Owner, occ = p.Controller;
            p.Resistance = 55;
            bool ownerAlive = g.Nations.TryGetValue(owner, out var on) && on.Alive;
            if (ownerAlive && Q.AtWar(g, owner, occ))
            {
                int k = 1 + (p.Pop > 2e6 ? 1 : 0);
                for (int i = 0; i < k; i++)
                {
                    int id = g.NextUnitId++;
                    var u = new Unit { Id = id, Owner = owner, Type = UnitType.Inf, Prov = p.Id, Str = 45, Org = 60, Name = $"{p.Name} Partisans" };
                    u.Brigades = Formations.Template(UnitType.Inf, g.Date.Y);
                    g.Units[id] = u;
                }
                // the rebels seize the province if the garrison is thin
                if (Q.UnitsIn(g, p.Id).Count(u => u.Owner == occ) == 0) { p.Controller = owner; g.Flags["mapDirty"] = 1; }
                Cache.TouchUnits(g);
                GameLog.Add(g, $"Uprising in {p.Name}! Partisans rise against the {Names.Nation(g, occ)} occupation.", occ == g.Player ? LogKind.Bad : owner == g.Player ? LogKind.Good : LogKind.War, p.Id, owner, occ);
            }
            else
            {
                p.Devastation = Math.Min(0.6, p.Devastation + 0.08);
                GameLog.Add(g, $"Riots and strikes in occupied {p.Name}.", occ == g.Player ? LogKind.Bad : LogKind.Info, p.Id, occ);
            }
        }

        /// <summary>The computer rules its conquests by its character: exploitation for the brutal, civil rule for the rest.</summary>
        public static void AiMonthly(GameState g, Nation n)
        {
            var owners = new HashSet<string>();
            for (int i = 1; i < g.Provinces.Length; i++) { var p = g.Provinces[i]; if (p.Controller == n.Tag && p.Owner != n.Tag) owners.Add(p.Owner); }
            foreach (var o in owners)
            {
                if (n.OccPolicy.ContainsKey(o)) continue;
                bool kin = g.Provinces.Any(p => p != null && p.Id > 0 && p.Controller == n.Tag && p.Owner == o && p.Cores.Contains(n.Tag));
                var pol = kin ? OccupationPolicy.Lenient : n.Gov == Gov.Fascist || n.Gov == Gov.Communist && n.Aggression > 0.5 ? OccupationPolicy.Harsh : n.Aggression > 0.55 ? OccupationPolicy.Military : OccupationPolicy.Civil;
                n.OccPolicy[o] = pol;
            }
        }
    }
}
