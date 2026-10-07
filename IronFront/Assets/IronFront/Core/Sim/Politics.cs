using System;
using System.Collections.Generic;
using System.Linq;
using IronFront.Core.Data;

namespace IronFront.Core.Sim
{
    /// <summary>Stability, war support, ideology drift, revolutions and laws.</summary>
    public static class Politics
    {
        public static double GovBaseStability(GameState g, Gov gov)
        {
            int y = g.Date.Y;
            switch (gov)
            {
                case Gov.AbsoluteMonarchy: return 58 - Math.Max(0, Math.Min(28, (y - 1905) * 0.7));
                case Gov.ConstitutionalMonarchy: return 62;
                case Gov.Republic: return 60;
                case Gov.Communist: return 52;
                default: return 56;
            }
        }

        public static double OccupiedCoreShare(GameState g, string tag)
        {
            double total = 0, lost = 0;
            for (int i = 1; i < g.Provinces.Length; i++)
            {
                var p = g.Provinces[i];
                if (p.Owner != tag || !p.Cores.Contains(tag)) continue;
                double w = p.Vp + 1;
                total += w;
                if (p.Controller != tag) lost += w;
            }
            return total > 0 ? lost / total : 0;
        }

        public static bool HasLostCores(GameState g, string tag)
        {
            for (int i = 1; i < g.Provinces.Length; i++)
            {
                var p = g.Provinces[i];
                if (p.Owner != tag && p.Cores.Contains(tag) && p.Vp >= 1) return true;
            }
            return false;
        }

        public static (List<(string, double)> stability, List<(string, double)> warSupport) Breakdown(GameState g, string tag)
        {
            var n = g.Nations[tag];
            var m = ModsCalc.Get(g, tag);
            var ruling = Names.GovIdeology(n.Gov);
            double occ = OccupiedCoreShare(g, tag);
            var wars = Q.WarsOf(g, tag).ToList();
            bool defensive = wars.Any(w => w.Defenders.Contains(tag));
            var stab = new List<(string, double)>
            {
                (Names.GovNames[n.Gov], GovBaseStability(g, n.Gov)),
                ("Laws, technology & modifiers", m.Stability),
                ($"{Names.IdeologyNames[(int)ruling]} support", (n.Pop[(int)ruling] - 45) * 0.2),
            };
            if (n.WarExhaustion > 0.5) stab.Add(("War exhaustion", -n.WarExhaustion * 0.5));
            if (occ > 0) stab.Add(("Occupied homeland", -occ * 40));
            if (n.Treasury <= 0 && n.GetFlag("printing") > 0) stab.Add(("Printing money", -10));
            if (n.PriceLevel > 1.5) stab.Add(("Inflation", -Math.Min(30, Math.Log(n.PriceLevel, 2) * 6)));
            if (n.Reparations.Count > 0) stab.Add(("Paying reparations", -8));
            if (n.Defaulted) stab.Add(("Sovereign default", -10));
            var ws = new List<(string, double)>
            {
                ("Base", 20),
                ("Nationalist support", n.Pop[(int)Ideology.Nat] * 0.35),
                ("Laws, government & modifiers", m.WarSupport),
            };
            if (wars.Count > 0) ws.Add((defensive ? "Defending the homeland" : "At war", defensive ? 25 : 12));
            if (n.WarExhaustion > 0.5) ws.Add(("War exhaustion", -n.WarExhaustion * 0.7));
            if (HasLostCores(g, tag)) ws.Add(("Lost territories", 10));
            if (wars.Count > 0 && n.GetFlag("resolve") > 0) ws.Add(("A people in arms", n.GetFlag("resolve")));
            // occupation hardens resolve at first, then wears it down month after month
            double occWar = wars.Count > 0 ? Negotiation.OccupiedShare(g, tag) : 0;
            if (occWar > 0.25) ws.Add(("Enemy occupation", -occWar * Math.Min(60, 8 + 1.5 * n.GetFlag("occupied_months"))));
            return (stab, ws);
        }

        public static void Monthly(GameState g, string tag)
        {
            var n = g.Nations[tag];
            var (stab, ws) = Breakdown(g, tag);
            double st = Math.Max(0, Math.Min(100, stab.Sum(x => x.Item2)));
            double wt = Math.Max(0, Math.Min(100, ws.Sum(x => x.Item2)));
            n.Last.StabilityTarget = st;
            n.Last.WarSupportTarget = wt;
            n.Stability = Clamp(n.Stability + (st - n.Stability) * 0.1);
            n.WarSupport = Clamp(n.WarSupport + (wt - n.WarSupport) * 0.12);
            if (Q.IsAtWar(g, tag)) n.WarExhaustion = Math.Min(100, n.WarExhaustion + 0.2);
            else n.WarExhaustion *= 0.9;
            // months spent with half the country under enemy occupation (the guerrilla war's slow attrition of will)
            if (Q.IsAtWar(g, tag) && Negotiation.OccupiedShare(g, tag) >= 0.5) n.Flags["occupied_months"] = n.GetFlag("occupied_months") + 1;
            else if (!Q.IsAtWar(g, tag)) n.Flags.Remove("occupied_months");
            DriftIdeology(g, n);
            if (n.Stability < 22 && n.GetFlag("revolution_cooldown") <= 0 && g.Date.Y >= 1905)
            {
                var ruling = Names.GovIdeology(n.Gov);
                int best = -1;
                for (int k = 0; k < 4; k++)
                {
                    if (k == (int)ruling) continue;
                    if (n.Pop[k] >= 40 && (best < 0 || n.Pop[k] > n.Pop[best])) best = k;
                }
                if (best >= 0 && Rand.Next(g) < 0.2) Revolution(g, tag, (Ideology)best);
            }
            if (n.GetFlag("revolution_cooldown") > 0) n.Flags["revolution_cooldown"] = n.GetFlag("revolution_cooldown") - 1;
        }

        static double Clamp(double v) => Math.Max(0, Math.Min(100, v));

        static void DriftIdeology(GameState g, Nation n)
        {
            int y = g.Date.Y;
            var d = new double[4];
            double industrial = Math.Min(1, n.Last.MilitaryCapacity / Math.Max(1, Economy.Cpi(g)) / 350_000 / (Q.CorePop(g, n.Tag) / 1e6 * 0.6 + 5));
            double infl = n.PriceLevel > 1.5 ? Math.Min(0.3, Math.Log(n.PriceLevel, 2) * 0.05) : 0;
            d[(int)Ideology.Soc] += (0.02 + (n.Stability < 40 ? (40 - n.Stability) * 0.01 : 0) + (n.WarExhaustion > 25 ? 0.1 : 0) + (g.GetFlag("depression") > 0 ? 0.12 : 0) + infl) * (0.15 + industrial);
            d[(int)Ideology.Nat] += (n.Reparations.Count > 0 ? 0.25 : 0) + (HasLostCores(g, n.Tag) ? 0.05 : 0) + (g.GetFlag("depression") > 0 ? 0.1 : 0) + (y >= 1919 ? 0.02 : 0) + infl;
            if ((n.Gov == Gov.Republic || n.Gov == Gov.ConstitutionalMonarchy) && n.Stability > 55) d[(int)Ideology.Lib] += 0.07;
            if (n.Gov == Gov.AbsoluteMonarchy) d[(int)Ideology.Con] += 0.03;
            if (y > 1910) d[(int)Ideology.Con] -= 0.04;
            d[(int)Names.GovIdeology(n.Gov)] += 0.06 * (n.Stability / 50);
            for (int k = 0; k < 4; k++) n.Pop[k] = Math.Max(1, n.Pop[k] + d[k]);
            Normalize(n);
        }

        public static void Normalize(Nation n)
        {
            double s = n.Pop.Sum();
            for (int k = 0; k < 4; k++) n.Pop[k] = n.Pop[k] / s * 100;
        }

        public static void AddPopularity(Nation n, Ideology ide, double amount)
        {
            n.Pop[(int)ide] = Math.Max(1, n.Pop[(int)ide] + amount);
            Normalize(n);
        }

        static readonly Dictionary<string, Dictionary<Gov, string>> SpecialNames = new Dictionary<string, Dictionary<Gov, string>>
        {
            ["RUS"] = new Dictionary<Gov, string> { [Gov.Communist] = "Soviet Union", [Gov.Republic] = "Russian Republic" },
            ["GER"] = new Dictionary<Gov, string> { [Gov.Fascist] = "German Reich", [Gov.Republic] = "Weimar Republic", [Gov.Communist] = "German Soviet Republic" },
            ["CHI"] = new Dictionary<Gov, string> { [Gov.Republic] = "Republic of China", [Gov.Communist] = "People's Republic of China" },
            ["ITA"] = new Dictionary<Gov, string> { [Gov.Fascist] = "Kingdom of Italy", [Gov.Republic] = "Italian Republic", [Gov.Communist] = "Italian Soviet Republic" },
            ["AUH"] = new Dictionary<Gov, string> { [Gov.Republic] = "Danubian Republic" },
            ["OTT"] = new Dictionary<Gov, string> { [Gov.Republic] = "Turkey" },
            ["JAP"] = new Dictionary<Gov, string> { [Gov.Fascist] = "Empire of Japan" },
            ["KMT"] = new Dictionary<Gov, string> { [Gov.Communist] = "Chinese People's Republic" },
            ["HUN"] = new Dictionary<Gov, string> { [Gov.Communist] = "Hungarian Soviet Republic" },
            ["SPA"] = new Dictionary<Gov, string> { [Gov.Republic] = "Spanish Republic", [Gov.Fascist] = "Spanish State" },
        };

        static readonly Dictionary<string, string> CommunistColors = new Dictionary<string, string> { ["RUS"] = "#a11f24", ["CHI"] = "#b8322a" };

        public static void SetGovernment(GameState g, string tag, Gov gov, bool rename = true, bool silent = false)
        {
            if (!g.Nations.TryGetValue(tag, out var n) || n.Gov == gov) return;
            var old = n.Gov;
            n.Gov = gov;
            var ide = Names.GovIdeology(gov);
            if (n.Pop[(int)ide] < 35) AddPopularity(n, ide, 35 - n.Pop[(int)ide]);
            if (gov == Gov.Communist)
            {
                n.Laws[LawCategory.Society] = "repression";
                n.Laws[LawCategory.Trade] = "autarky";
                n.Laws[LawCategory.Economy] = "partial_mob";
            }
            else if (gov == Gov.Fascist)
            {
                n.Laws[LawCategory.Society] = "propaganda";
                if (n.Law(LawCategory.Economy) == "laissez_faire") n.Laws[LawCategory.Economy] = "mixed";
            }
            else if (gov == Gov.Republic && (n.Law(LawCategory.Society) == "repression" || n.Law(LawCategory.Society) == "propaganda"))
                n.Laws[LawCategory.Society] = "liberal";
            if (n.Law(LawCategory.Society) == "repression" && (gov == Gov.Republic || gov == Gov.ConstitutionalMonarchy)) n.Laws[LawCategory.Society] = "traditional";
            if (n.Law(LawCategory.Trade) == "autarky" && gov != Gov.Communist && gov != Gov.Fascist) n.Laws[LawCategory.Trade] = "protectionism";
            if (rename)
            {
                if (SpecialNames.TryGetValue(tag, out var names) && names.TryGetValue(gov, out var special)) n.Name = special;
                if (gov == Gov.Communist && CommunistColors.TryGetValue(tag, out var c)) n.Color = c;
            }
            if (n.Faction != null)
            {
                var f = g.Factions.FirstOrDefault(x => x.Id == n.Faction);
                if (f != null && f.Leader != tag)
                {
                    var leader = g.Nations[f.Leader];
                    bool clash = (gov == Gov.Communist) != (leader.Gov == Gov.Communist) || (gov == Gov.Fascist) != (leader.Gov == Gov.Fascist);
                    if (clash)
                    {
                        f.Members.Remove(tag);
                        n.Faction = null;
                        GameLog.Add(g, $"{n.Name} leaves the {f.Name} after its change of government.", LogKind.Diplo, 0, tag);
                    }
                }
            }
            Cache.TouchMods(g);
            g.Flags["mapDirty"] = 1;
            if (!silent) GameLog.Add(g, $"{n.Name}: the {Names.GovNames[old]} gives way to {Names.A(Names.GovNames[gov])} {Names.GovNames[gov]}.", LogKind.Event, 0, tag);
        }

        public static void Revolution(GameState g, string tag, Ideology ide)
        {
            var n = g.Nations[tag];
            int y = g.Date.Y;
            Gov gov = ide == Ideology.Soc ? Gov.Communist
                : ide == Ideology.Nat ? (y >= 1920 ? Gov.Fascist : n.Gov == Gov.AbsoluteMonarchy ? Gov.ConstitutionalMonarchy : Gov.Republic)
                : ide == Ideology.Lib ? Gov.Republic
                : n.Gov == Gov.Republic ? Gov.ConstitutionalMonarchy : Gov.AbsoluteMonarchy;
            if (ide == Ideology.Con && n.Gov == Gov.Republic)
            {
                // in a republic the right seizes power as a military junta, not a king
                AddPopularity(n, Ideology.Con, 15);
                n.Stability = 45;
                n.Flags["revolution_cooldown"] = 36;
                GameLog.Add(g, $"Military coup in {n.Name}! A conservative junta takes power.", LogKind.Event, 0, tag);
                return;
            }
            if (gov == n.Gov) { AddPopularity(n, Names.GovIdeology(gov), 10); return; }
            string oldName = n.Name;
            SetGovernment(g, tag, gov, silent: true);
            AddPopularity(n, ide, 15);
            n.Stability = 45;
            n.WarSupport = Math.Max(20, n.WarSupport - 15);
            n.Flags["revolution_cooldown"] = 36;
            GameLog.Add(g, $"Revolution in {oldName}! {(Names.A(Names.GovNames[gov]) == "an" ? "An" : "A")} {Names.GovNames[gov]} seizes power.", LogKind.Event, 0, tag);
            if (tag == g.Player)
                g.Pending.Add(new Pending
                {
                    Id = g.NextPendingId++, Kind = PendingKind.Notice, Title = "Revolution!", Pic = "revolution",
                    Desc = $"Years of instability have boiled over. The old order has fallen and a {Names.GovNames[gov]} now rules {n.Name}. Laws have been rewritten to suit the new regime.",
                    Options = { new PendingOption { Label = "A new era begins" } },
                });
        }

        // ---- laws ---------------------------------------------------------------------------------

        public static string CanChangeLaw(GameState g, string tag, string lawId)
        {
            var n = g.Nations[tag];
            if (!LawData.ById.TryGetValue(lawId, out var l)) return "Unknown law";
            if (n.Law(l.Cat) == lawId) return "Already in force";
            var reason = l.Req?.Invoke(n, Q.IsAtWar(g, tag));
            if (reason != null) return reason;
            double cost = LawCost(g, n, l);
            if (n.Pp < cost) return $"Needs {cost:0} political power";
            return null;
        }

        /// <summary>What a law costs to pass: in wartime, parliaments vote conscription through with little debate.</summary>
        public static double LawCost(GameState g, Nation n, LawDef l) => l.Cat == LawCategory.Conscription && Q.IsAtWar(g, n.Tag) ? l.Cost * 0.5 : l.Cost;

        public static bool ChangeLaw(GameState g, string tag, string lawId)
        {
            if (CanChangeLaw(g, tag, lawId) != null) return false;
            var n = g.Nations[tag];
            var l = LawData.ById[lawId];
            n.Pp -= LawCost(g, n, l);
            n.Laws[l.Cat] = lawId;
            Cache.TouchMods(g);
            if (tag == g.Player) GameLog.Add(g, $"New law enacted: {l.Name}.", LogKind.Info, 0, tag);
            return true;
        }

        public static void ValidateLaws(GameState g, string tag)
        {
            var n = g.Nations[tag];
            bool atWar = Q.IsAtWar(g, tag);
            var fallback = new Dictionary<LawCategory, string>
            {
                [LawCategory.Conscription] = "limited", [LawCategory.Economy] = "mixed", [LawCategory.Trade] = "export_focus", [LawCategory.Society] = "traditional",
            };
            foreach (var cat in n.Laws.Keys.ToList())
            {
                if (!LawData.ById.TryGetValue(n.Laws[cat], out var l) || l.Req == null) continue;
                var reason = l.Req(n, atWar);
                if (reason != null && !(!atWar && n.WarSupport >= 50 && cat == LawCategory.Conscription))
                {
                    n.Laws[cat] = fallback[cat];
                    Cache.TouchMods(g);
                    if (tag == g.Player) GameLog.Add(g, $"{l.Name} is no longer sustainable and has been repealed.", LogKind.Bad, 0, tag);
                }
            }
        }
    }
}
