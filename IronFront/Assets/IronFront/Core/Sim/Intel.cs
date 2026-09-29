using System;
using System.Collections.Generic;
using System.Linq;

namespace IronFront.Core.Sim
{
    public enum IntelLevel { Hidden, Estimated, Exact }

    /// <summary>
    /// Fog of war. A nation sees its own divisions, any foreign troops standing on its own soil, and — at war — the
    /// enemy troops in contact with its armies or its borders. Allies see each other's divisions only where they have
    /// agreed, through diplomacy, to share their dispositions. Spy networks never reveal troop positions; they give
    /// estimates of a country's strength (and exact figures when well established).
    /// </summary>
    public static class Intel
    {
        public const double EstimateThreshold = 30, ExactThreshold = 80;

        public static readonly (string label, double shareOfGdp)[] BudgetLevels =
        {
            ("None", 0), ("Modest", 0.00005), ("Substantial", 0.00015), ("Lavish", 0.0004),
        };

        public static double BudgetFor(GameState g, Nation n, int level) => Math.Max(20_000 * Economy.Cpi(g), n.Last.Gdp * BudgetLevels[Math.Max(0, Math.Min(3, level))].shareOfGdp) * (level > 0 ? 1 : 0);

        public static int BudgetLevel(GameState g, Nation n, string target)
        {
            if (!n.IntelBudget.TryGetValue(target, out double b) || b <= 0) return 0;
            for (int l = 3; l >= 1; l--) if (b >= BudgetFor(g, n, l) * 0.99) return l;
            return 1;
        }

        public static void SetBudget(GameState g, string tag, string target, int level)
        {
            var n = g.Nations[tag];
            if (level <= 0) n.IntelBudget.Remove(target);
            else n.IntelBudget[target] = BudgetFor(g, n, level);
        }

        static double CounterIntel(Nation target) => target.Law(LawCategory.Society) switch
        {
            "repression" => 1.6,
            "propaganda" => 0.9,
            "traditional" => 0.6,
            _ => 0.35,
        };

        /// <summary>Monthly spending and network growth. Returns the money spent.</summary>
        public static double Monthly(GameState g, Nation n)
        {
            double spent = 0;
            double F = Economy.Cpi(g);
            foreach (var kv in n.IntelBudget.ToList())
            {
                if (!g.Nations.TryGetValue(kv.Key, out var target) || !target.Alive) { n.IntelBudget.Remove(kv.Key); continue; }
                // keep budgets pegged to the current economy
                int level = BudgetLevel(g, n, kv.Key);
                double budget = BudgetFor(g, n, level);
                n.IntelBudget[kv.Key] = budget;
                spent += budget;
                n.Intel.TryGetValue(kv.Key, out double net);
                double growth = 3.2 * Math.Sqrt(budget / (60_000 * F)) - CounterIntel(target);
                n.Intel[kv.Key] = Math.Max(0, Math.Min(100, net + growth));
            }
            foreach (var k in n.Intel.Keys.ToList())
                if (!n.IntelBudget.ContainsKey(k)) n.Intel[k] = Math.Max(0, n.Intel[k] - 1.5);
            return spent;
        }

        public static double Network(GameState g, string viewer, string target) =>
            g.Nations.TryGetValue(viewer, out var n) && n.Intel.TryGetValue(target, out var v) ? v : 0;

        /// <summary>Does <paramref name="owner"/> share its troop dispositions with <paramref name="viewer"/> (an ally that agreed to)?</summary>
        public static bool SharesWith(GameState g, string owner, string viewer) =>
            g.Nations.TryGetValue(owner, out var n) && n.IntelShare.Contains(viewer) && (Q.SameFaction(g, owner, viewer) || Q.WarAllies(g, owner).Contains(viewer));

        /// <summary>Provinces the viewer watches: its own soil, and at war the ground in contact with its divisions and borders.</summary>
        public static HashSet<int> Visible(GameState g, string viewer)
        {
            var c = Cache.Of(g);
            if (c.VisibleTurn != c.UnitsVersion + g.Day * 100000) { c.Visible.Clear(); c.VisibleTurn = c.UnitsVersion + g.Day * 100000; }
            if (c.Visible.TryGetValue(viewer, out var cached)) return cached;
            var vis = new HashSet<int>();
            bool war = Q.IsAtWar(g, viewer);
            var sharing = g.Nations.Values.Where(n => n.Alive && n.Tag != viewer && SharesWith(g, n.Tag, viewer)).Select(n => n.Tag).ToHashSet();
            for (int i = 1; i < g.Provinces.Length; i++)
            {
                var p = g.Provinces[i];
                if (p.Controller != viewer && p.Owner != viewer && !sharing.Contains(p.Controller)) continue;
                vis.Add(i);
                if (!war) continue;
                foreach (int nb in p.Neighbors) vis.Add(nb);
                foreach (int nb in p.Straits) vis.Add(nb);
            }
            foreach (var u in g.Units.Values)
            {
                if (u.Transit != null || (u.Owner != viewer && !sharing.Contains(u.Owner))) continue;
                vis.Add(u.Prov);
                if (!war) continue;
                foreach (int nb in g.Provinces[u.Prov].Neighbors) vis.Add(nb);
            }
            foreach (var b in g.Battles) if (b.AttackerTags.Contains(viewer) || b.DefenderTags.Contains(viewer)) vis.Add(b.Prov);
            c.Visible[viewer] = vis;
            return vis;
        }

        public static IntelLevel LevelAt(GameState g, string viewer, int prov)
        {
            if (Visible(g, viewer).Contains(prov)) return IntelLevel.Exact;
            var p = g.Provinces[prov];
            double net = Math.Max(Network(g, viewer, p.Controller), Network(g, viewer, p.Owner));
            if (net >= EstimateThreshold) return IntelLevel.Estimated;
            return IntelLevel.Hidden;
        }

        /// <summary>A stable, fuzzy estimate of how many divisions stand in a province.</summary>
        public static int Estimate(GameState g, string viewer, int prov, int actual)
        {
            var p = g.Provinces[prov];
            double net = Math.Max(Network(g, viewer, p.Controller), Network(g, viewer, p.Owner));
            double err = Math.Max(0.1, 0.6 - net / 150);
            double r = Util.Rng.Hash(prov, g.Turn, viewer[0] * 961 + viewer[1] * 31 + viewer[2]) * 2 - 1;
            return Math.Max(actual > 0 ? 1 : 0, (int)Math.Round(actual * (1 + r * err)));
        }

        /// <summary>Should the viewer's map show this division at all?</summary>
        public static bool CanSee(GameState g, string viewer, Unit u)
        {
            if (u.Owner == viewer || SharesWith(g, u.Owner, viewer)) return true;
            if (u.Transit != null) return false;
            var p = g.Provinces[u.Prov];
            // foreign troops on our own soil
            if (p.Controller == viewer || p.Owner == viewer) return true;
            // at war: the enemy in contact with our divisions or our borders, and every battle we fight
            if (!Q.AtWar(g, viewer, u.Owner)) return false;
            if (u.Battle != 0 && g.Battles.Any(b => b.Id == u.Battle && b.DefenderTags.Contains(viewer))) return true;
            return Visible(g, viewer).Contains(u.Prov);
        }
    }
}
