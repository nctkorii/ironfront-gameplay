using System;
using System.Collections.Generic;
using System.Linq;
using IronFront.Core.Sim;
using IronFront.Core.Util;
using static IronFront.Core.Sim.Fx;

namespace IronFront.Core.Data
{
    /// <summary>Recurring random events (majors and the player) plus a few economic milestones. Natural disasters live in Sim/Disasters.</summary>
    public static class EventsRandom
    {
        static EventOption O(string label, string tip, Action<GameState, string> fx, double ai = double.NaN) => new EventOption { Label = label, Tooltip = tip, Effect = fx, Ai = ai };

        static IEnumerable<string> MajorsAndPlayer(GameState g) =>
            g.Nations.Values.Where(n => n.Alive && (n.Major || n.Tag == g.Player)).Select(n => n.Tag);

        static EventDef R(string id, string title, string pic, int cooldown, double chance)
            => new EventDef { Id = id, Title = title, Pic = pic, AiRandom = true, Scope = EventScope.Repeat, Cooldown = cooldown, Chance = chance, WhoFn = MajorsAndPlayer };

        static double GdpYear(GameState g, string t) => g.Nations[t].Last.Gdp;
        static void Cash(GameState g, string t, double v) => g.Nations[t].Treasury += v;

        public static List<EventDef> Build()
        {
            var L = new List<EventDef>();

            var strike = R("r_strike", "General Strike", "revolution", 36, 0.004);
            strike.FromY = 1900; strike.FromM = 6;
            strike.Trigger = (g, t) => g.Nations[t].Pop[(int)Ideology.Soc] > 12 && g.Nations[t].Gov != Gov.Communist;
            strike.Desc = "Dockers, miners and railwaymen have walked out together. Nothing moves in the ports or on the railways.";
            strike.Options.Add(O("Meet their demands", "Wage settlement costs about 0.3 months of revenue; +5 stability", (g, t) => { MoneyMonths(g, t, -0.3); Stability(g, t, 5); Pop(g, t, Ideology.Soc, 2); }));
            strike.Options.Add(O("Send in the troops", "−8 stability, socialists grow; output down 3% for three months", (g, t) => { Stability(g, t, -8); Pop(g, t, Ideology.Soc, 5); AddModifier(g, t, "strike", "General Strike", 3, new Mods { Gdp = -0.03 }); }));
            L.Add(strike);

            var harvest = R("r_harvest", "Bumper Harvest", "economy", 36, 0.004);
            harvest.Desc = "Granaries overflow and bread is cheap. The countryside is content and the railways are busy carrying grain to the ports.";
            harvest.Options.Add(O("Excellent", "+2% GDP for a year, +3 stability", (g, t) => { AddModifier(g, t, "harvest", "Bumper Harvest", 12, new Mods { Gdp = 0.02 }); Stability(g, t, 3); }));
            L.Add(harvest);

            var accident = R("r_accident", "Mine Disaster", "disaster", 48, 0.003);
            accident.Trigger = (g, t) => g.Provinces.Any(p => p != null && p.Owner == t && (p.Res == Resource.Coal || p.Ind > 0));
            accident.DescFn = (g, t) => "Firedamp has exploded deep in one of our largest coal mines. Hundreds of miners are entombed and the pit is burning. The miners' union blames the owners' neglect of safety.";
            accident.Options.Add(O("Fund a safety inspectorate", "Costs 0.15 months of revenue; +2 stability", (g, t) => { MoneyMonths(g, t, -0.15); Stability(g, t, 2); }));
            accident.Options.Add(O("Let the owners pay", "−3 stability; coal output down 5% for six months", (g, t) => { Stability(g, t, -3); Pop(g, t, Ideology.Soc, 2); AddModifier(g, t, "pit", "Pit Closures", 6, new Mods { Industry = -0.05 }); }));
            L.Add(accident);

            var brk = R("r_breakthrough", "Scientific Breakthrough", "science", 48, 0.003);
            brk.Trigger = (g, t) => g.Nations[t].Research != null;
            brk.Desc = "Our universities report a remarkable discovery that promises to transform an entire field.";
            brk.Options.Add(O("Fund the research", "A quarter of the current research project is done", (g, t) => { var n = g.Nations[t]; n.ResearchProgress += Economy.TechCost(g, n, n.Research) * 0.25; }));
            L.Add(brk);

            var anarchist = R("r_anarchist", "Anarchist Outrage", "revolution", 60, 0.002);
            anarchist.UntilY = 1925;
            anarchist.Desc = "A bomb has been thrown at a minister's carriage. The press demands a crackdown on radicals.";
            anarchist.Options.Add(O("Crack down", "+5 stability, liberals lose ground", (g, t) => { Stability(g, t, 5); Pop(g, t, Ideology.Lib, -3); }));
            anarchist.Options.Add(O("Uphold civil liberties", "−3 stability, liberals gain", (g, t) => { Stability(g, t, -3); Pop(g, t, Ideology.Lib, 3); }));
            L.Add(anarchist);

            var boom = R("r_boom", "Economic Boom", "economy", 60, 0.003);
            boom.Trigger = (g, t) => g.GetFlag("depression") == 0;
            boom.Desc = "Share prices are soaring, factories are hiring and tax receipts have never been better.";
            boom.Options.Add(O("Prosperity!", "+4% GDP for a year", (g, t) => AddModifier(g, t, "boom", "Economic Boom", 12, new Mods { Gdp = 0.04 })));
            L.Add(boom);

            var panic = R("r_panic", "Financial Panic", "economy", 72, 0.002);
            panic.DescFn = (g, t) => "A great trust company has failed and depositors are queuing around the block at every other bank. Only the state — or the great financiers — can stop the run.";
            panic.Options.Add(O("Bail out the banks", "Costs 1% of GDP", (g, t) => Cash(g, t, -GdpYear(g, t) * 0.01)));
            panic.Options.Add(O("Let them fail", "GDP −6% for 18 months, −5 stability", (g, t) => { AddModifier(g, t, "panic", "Financial Panic", 18, new Mods { Gdp = -0.06 }); Stability(g, t, -5); }));
            L.Add(panic);

            var rally = R("r_rally", "Patriotic Rally", "politics", 48, 0.003);
            rally.Desc = "Tens of thousands march behind the flag, singing of past glories and future greatness.";
            rally.Options.Add(O("Encourage them", "+8 war support, nationalists gain", (g, t) => { WarSupport(g, t, 8); Pop(g, t, Ideology.Nat, 3); }));
            rally.Options.Add(O("Discourage jingoism", "+3 stability", (g, t) => Stability(g, t, 3)));
            L.Add(rally);

            var scandal = R("r_scandal", "Corruption Scandal", "politics", 60, 0.003);
            scandal.Desc = "A newspaper has revealed that ministers took bribes from armaments contractors.";
            scandal.Options.Add(O("Sack the ministers", "−30 political power", (g, t) => Pp(g, t, -30)));
            scandal.Options.Add(O("Deny everything", "−6 stability", (g, t) => Stability(g, t, -6)));
            L.Add(scandal);

            var emig = R("r_emigration", "Wave of Emigration", "economy", 60, 0.003);
            emig.UntilY = 1925;
            emig.Trigger = (g, t) => g.Nations[t].Stability < 60 && t != "USA";
            emig.DescFn = (g, t) => $"Ships leave every week crowded with families bound for America. Some {Util.Fmt.People(Q.CorePop(g, t) * 0.004)} of our people will emigrate this year.";
            emig.Options.Add(O("Let them go", "Population −0.4% (they settle in the Americas), +3 stability", (g, t) => { Emigrate(g, t, 0.004); Stability(g, t, 3); }));
            emig.Options.Add(O("Restrict emigration", "−4 stability", (g, t) => Stability(g, t, -4)));
            L.Add(emig);

            var reform = R("r_army_reform", "Army Reform", "war", 72, 0.002);
            reform.Desc = "A reforming general proposes to modernise training, drill and staff work across the army.";
            reform.Options.Add(O("Approve the reforms", "Costs 0.5 months of revenue; all divisions gain experience", (g, t) => { MoneyMonths(g, t, -0.5); foreach (var u in g.Units.Values) if (u.Owner == t) u.Exp = Math.Min(1, u.Exp + 0.2); }));
            reform.Options.Add(O("Tradition is good enough", "+20 political power", (g, t) => Pp(g, t, 20)));
            L.Add(reform);

            var gold = new EventDef { Id = "r_gold", Title = "Gold Strike!", Pic = "economy", Scope = EventScope.Nation, Chance = 0.002, WhoFn = MajorsAndPlayer, AiRandom = true };
            gold.Trigger = (g, t) => GoldSite(g, t) != null;
            gold.DescFn = (g, t) => $"Prospectors have struck a rich vein of gold near {GoldSite(g, t)?.Name}. Thousands are already on the road.";
            gold.Options.Add(O("Stake our claim", "The province becomes a gold field (about $2 million a year)", (g, t) => { var p = GoldSite(g, t); if (p != null) { p.Res = Resource.Gold; p.ResYear = g.Date.Y; p.Pop += 30_000; } }));
            L.Add(gold);

            // ---- economic milestones
            L.Add(new EventDef
            {
                Id = "panic_1907", Title = "The Panic of 1907", Pic = "economy", Who = new[] { "USA" }, FromY = 1907, FromM = 10, UntilY = 1908,
                Desc = "The Knickerbocker Trust has collapsed and the stock market has fallen by half. With no central bank, J. P. Morgan locks the bankers in his library until they agree to rescue the system.",
                Options =
                {
                    O("Morgan saves the day", "GDP −5% for a year; the call for a central bank grows", (g, t) => { AddModifier(g, t, "panic", "Panic of 1907", 12, new Mods { Gdp = -0.05 }); Flag(g, "panic_1907"); }, 10),
                },
            });
            L.Add(new EventDef
            {
                Id = "federal_reserve", Title = "The Federal Reserve", Pic = "economy", Who = new[] { "USA" }, FromY = 1913, FromM = 12,
                Trigger = (g, t) => g.GetFlag("panic_1907") > 0,
                Desc = "Congress creates a Federal Reserve System to be the lender of last resort, so that no single banker need save the nation again.",
                Options = { O("Sign the Federal Reserve Act", "Interest rates on government debt fall", (g, t) => AddModifier(g, t, "fed", "Federal Reserve", -1, new Mods { Tax = 0.02 }), 10) },
            });
            L.Add(new EventDef
            {
                Id = "five_year_plan", Title = "The First Five-Year Plan", Pic = "economy", Who = new[] { "RUS" }, FromY = 1928, FromM = 10, UntilY = 1935,
                Trigger = (g, t) => g.Nations[t].Gov == Gov.Communist,
                Desc = "Stalin declares that the Soviet Union is fifty to a hundred years behind the advanced countries and must make good the distance in ten years. The peasants are to be herded into collective farms to feed the new factories.",
                Options =
                {
                    O("Forced collectivisation and industrialisation", "+60% industry for 10 years; the countryside will pay the price", (g, t) =>
                    {
                        AddModifier(g, t, "five_year_plan", "Five-Year Plans", 120, new Mods { Industry = 0.6, Construction = 0.3, Stability = -5 });
                        Flag(g, "collectivised");
                        foreach (var p in g.Provinces) if (p != null && p.Owner == t && p.Cores.Contains(t) && p.Dev >= 3 && p.Pop > 2e6) p.Ind += 1;
                        Cache.TouchMods(g);
                    }, 10),
                    O("Keep the New Economic Policy", "+10% industry; +5 stability", (g, t) => { AddModifier(g, t, "nep", "New Economic Policy", 120, new Mods { Industry = 0.1 }); Stability(g, t, 5); }, 1),
                },
            });
            L.Add(new EventDef
            {
                Id = "new_deal", Title = "The New Deal", Pic = "economy", Who = new[] { "USA" }, FromY = 1933, FromM = 3, UntilY = 1936,
                Trigger = (g, t) => g.GetFlag("depression") > 0,
                Desc = "\"The only thing we have to fear is fear itself.\" The new President proposes relief for the unemployed, public works across the country and the reform of the banks.",
                Options =
                {
                    O("A New Deal for the American people", "Costs about 2% of GDP a year for four years; the Depression eases faster; +10 stability", (g, t) =>
                    {
                        var n = g.Nations[t];
                        n.Debt += n.Last.Gdp * 0.02;
                        AddModifier(g, t, "new_deal", "The New Deal", 48, new Mods { Gdp = 0.08, Stability = 10, Construction = 0.2 });
                    }, 10),
                    O("Balance the budget", "−10 stability", (g, t) => Stability(g, t, -10), 1),
                },
            });
            L.Add(new EventDef
            {
                Id = "gold_standard", Title = "Off the Gold Standard", Pic = "economy", WhoFn = MajorsAndPlayer, Scope = EventScope.Nation, FromY = 1931, FromM = 9, UntilY = 1936,
                Trigger = (g, t) => g.GetFlag("depression") > 0 && g.Nations[t].Gov != Gov.Communist,
                Desc = "Gold is draining from the central bank as speculators bet against the currency. We can defend the parity with high interest rates — or cut the link to gold and let the currency fall.",
                Options =
                {
                    O("Leave the gold standard", "The currency falls 25%; exports and recovery improve", (g, t) => { Inflation(g, t, 1.08); AddModifier(g, t, "off_gold", "Devaluation", 36, new Mods { Gdp = 0.05 }); }, 8),
                    O("Defend the parity", "Deflation deepens: −4% GDP for three years, +5 stability", (g, t) => { AddModifier(g, t, "gold_bloc", "Gold Bloc", 36, new Mods { Gdp = -0.04 }); Stability(g, t, 5); }, 2),
                },
            });
            return L;
        }

        static Province GoldSite(GameState g, string t) =>
            g.Provinces.Where(p => p != null && p.Owner == t && p.Res == Resource.None && (p.Terrain == 'M' || p.Terrain == 'H' || p.Terrain == 'D' || p.Terrain == 'T'))
                .OrderBy(p => Rng.Hash(p.Id, g.Now / 12, 77)).FirstOrDefault();

        static void Emigrate(GameState g, string from, double share)
        {
            var dest = new[] { "USA", "ARG", "BRA", "GBR" }.Select(t => t).Where(t => t != from && Exists(g, t)).ToList();
            double moved = 0;
            foreach (var p in g.Provinces)
                if (p != null && p.Owner == from && p.Cores.Contains(from)) { double m = p.Pop * share; p.Pop -= m; moved += m; }
            if (moved <= 0 || dest.Count == 0) return;
            string to = dest[0];
            var ports = g.Provinces.Where(p => p != null && p.Owner == to && p.Coastal && p.Cores.Contains(to)).OrderByDescending(p => p.Pop).Take(3).ToList();
            foreach (var p in ports) p.Pop += moved / ports.Count;
        }
    }
}
