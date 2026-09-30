using System;
using System.Collections.Generic;
using System.Linq;
using IronFront.Core.Data;
using IronFront.Core.Util;

namespace IronFront.Core.Sim
{
    /// <summary>
    /// National accounts in current US dollars. Provinces produce real GDP (1900 dollars) from population,
    /// development, factories, mines and oilfields; the world price level (US CPI) converts that to nominal
    /// dollars. Governments tax a share of GDP, collect tariffs and royalties, pay for administration, armies,
    /// fleets and interest, and borrow when they run short.
    /// </summary>
    public static class Economy
    {
        public static double Cpi(GameState g) => History.CpiAt(g.Date.YearFrac);
        public static double OilPrice(GameState g) => History.OilPriceAt(g.Date.YearFrac);

        public static double PerCapita(int dev) => History.PerCapita[Math.Max(0, Math.Min(10, dev))];

        public static bool ResourceActive(Province p, int year) => p.Res != Resource.None && year >= p.ResYear;

        /// <summary>Barrels per month.</summary>
        public static double OilOutput(GameState g, Province p)
        {
            double refined = Structures.RefineryOil(g, p) * (1 - p.Devastation);
            if (p.Res != Resource.Oil || g.Date.Y < p.ResYear) return refined;
            double v = History.OilFields.TryGetValue(p.Name, out var curve) ? History.Curve(curve, g.Date.YearFrac) : 60_000 * p.Dev;
            return v * (1 - p.Devastation) + refined;
        }

        /// <summary>1900 dollars per year.</summary>
        public static double GoldOutput(GameState g, Province p)
        {
            if (p.Res != Resource.Gold || g.Date.Y < p.ResYear) return 0;
            double v = History.GoldFields.TryGetValue(p.Name, out var curve) ? History.Curve(curve, g.Date.YearFrac) : 2_000_000;
            return v * (1 - p.Devastation);
        }

        /// <summary>Real GDP of a province in 1900 dollars per year.</summary>
        public static double ProvinceGdpReal(GameState g, Province p, Mods ownerMods)
        {
            double pc = PerCapita(p.Dev) * (1 + ownerMods.Gdp);
            double conn = Roads.Connectivity(g, p);
            double gdp = p.Pop * pc * conn * p.Prod + p.Ind * History.FactoryOutput * (1 + ownerMods.Gdp * 0.5);
            gdp += GoldOutput(g, p);
            gdp += OilOutput(g, p) * 12 * OilPrice(g) / Math.Max(0.5, Cpi(g));
            return gdp * Structures.PowerFactor(g, p) * (1 - p.Devastation);
        }

        public static double InterestRate(GameState g, Nation n, double gdpYear)
        {
            double ratio = gdpYear > 0 ? n.Debt / gdpYear : 5;
            double r = 0.03 + Math.Max(0, ratio - 0.6) * 0.04 + (n.Stability < 30 ? 0.02 : 0) + (Q.IsAtWar(g, n.Tag) ? 0.01 : 0) + (n.Major ? 0 : 0.01) + (n.Defaulted ? 0.05 : 0);
            return Math.Max(0.025, Math.Min(0.15, r));
        }

        public static double CreditLimit(Nation n) => 1.2 + n.Admin * 0.8; // debt-to-GDP ratio lenders will still finance

        public static double MilitaryUpkeepFactor(GameState g, Nation n) =>
            (n.Law(LawCategory.Conscription) == "volunteer" ? 1.5 : 1) * WarCost(g, n.Tag);

        /// <summary>
        /// In war an army burns through shells and matériel and feeds huge rear services. A colonial or regional war
        /// roughly doubles its cost; a total war (1914–18: ~$1 billion a month for Germany at the peak) costs five times as much.
        /// </summary>
        public static double WarCost(GameState g, string tag)
        {
            double f = 1;
            foreach (var w in g.Wars)
                if (w.Attackers.Contains(tag) || w.Defenders.Contains(tag)) f = Math.Max(f, w.Total ? 5 : 2);
            return f;
        }

        /// <summary>Everything about a nation's monthly finances, without changing state.</summary>
        public static Accounts Compute(GameState g, string tag)
        {
            var n = g.Nations[tag];
            var m = ModsCalc.Get(g, tag);
            double F = Cpi(g);
            var a = new Accounts();
            bool atWar = Q.IsAtWar(g, tag);
            double coreGdp = 0, colGdp = 0, nonCoreGdp = 0, occGdp = 0, occExtract = 0, gold = 0, factories = 0, oil = 0, devSum = 0;
            int coal = 0, iron = 0;
            double corePop = 0, colPop = 0;
            for (int i = 1; i < g.Provinces.Length; i++)
            {
                var p = g.Provinces[i];
                if (p.Controller != tag) continue;
                var ownerMods = p.Owner == tag ? m : ModsCalc.Get(g, p.Owner);
                double gdp = ProvinceGdpReal(g, p, ownerMods);
                p.GdpReal = gdp;
                if (p.Owner != tag) { occGdp += gdp; occExtract += gdp * Occupation.Extraction(g, p); continue; }
                bool core = p.Cores.Contains(tag);
                if (core) coreGdp += gdp; else if (p.Colony) colGdp += gdp; else nonCoreGdp += gdp;
                factories += p.Ind * (core ? 1 : 0.6) * (1 - p.Devastation);
                gold += GoldOutput(g, p);
                oil += OilOutput(g, p);
                if (ResourceActive(p, g.Date.Y))
                {
                    if (p.Res == Resource.Coal) coal++;
                    else if (p.Res == Resource.Iron) iron++;
                }
                if (core) { corePop += p.Pop; devSum += Math.Pow(p.Dev, 1.3); }
                else colPop += p.Pop;
            }
            double gdpReal = coreGdp + colGdp + nonCoreGdp;
            a.Gdp = gdpReal * F;
            a.Blockaded = Q.IsBlockaded(g, tag);

            // taxes (colonial revenue is mostly spent locally; only a remittance reaches the treasury)
            double taxRate = n.TaxShare * History.FiscalTrend(g.Date.YearFrac) * Math.Max(0.2, 1 + m.Tax) * (0.75 + 0.5 * n.Stability / 100) / (1 + Math.Log(Math.Max(1, n.PriceLevel)) * 0.3);
            a.Tax = (coreGdp + nonCoreGdp * 0.6 + colGdp * 0.12) * taxRate * F / 12 + occExtract * F / 12;

            // trade & tariffs
            var trade = LawData.ById.TryGetValue(n.Law(LawCategory.Trade) ?? "export_focus", out var tl) ? tl : LawData.ById["export_focus"];
            double openness = trade.Openness * (a.Blockaded ? 0.25 : 1) * (atWar ? 0.8 : 1) * (1 - n.GetFlag("raided"));
            a.Exports = a.Gdp * openness * 0.5 / 12;
            a.Tariffs = a.Exports * trade.Tariff;

            // contracted trade: coal and iron shipments make good missing raw materials
            coal += (int)Math.Round(Trade.In(g, tag, Good.Coal));
            iron += (int)Math.Round(Trade.In(g, tag, Good.Iron));
            a.TradeIn = Trade.Received(g, tag);
            a.TradeOut = Trade.Paid(g, tag);

            // oil
            a.OilProd = oil + (m.Oil > 0 ? factories * m.Oil * 25_000 : 0) + Trade.In(g, tag, Good.Oil) - Trade.Out(g, tag, Good.Oil);
            double oilUse = 0;
            foreach (var u in g.Units.Values)
            {
                if (u.Owner != tag) continue;
                var d = UnitData.Land[u.Type];
                oilUse += atWar ? d.OilWar : d.OilPeace;
            }
            bool oilFired = g.Date.Y >= 1912 || n.HasTech("super_dreadnought");
            foreach (var d in UnitData.Ships.Values)
            {
                double use = (atWar ? d.OilWar : d.OilPeace) * n.Navy[(int)d.Type];
                if (d.Type == ShipType.BB || d.Type == ShipType.CR) use *= oilFired ? 1 : 0.1; // coal-fired before 1912
                oilUse += use;
            }
            foreach (var d in UnitData.Air.Values) oilUse += (atWar ? d.OilWar : d.OilPeace) * n.Air[(int)d.Type];
            oilUse += factories * 1_500 * Math.Max(0, Math.Min(1.5, (g.Date.YearFrac - 1910) / 20)); // industrial fuel
            a.OilUse = oilUse;
            double price = OilPrice(g);
            double balance = a.OilProd - oilUse;
            bool imports = !a.Blockaded && n.Law(LawCategory.Trade) != "autarky";
            if (balance >= 0) a.OilIncome = balance * price * (a.Blockaded ? 0.2 : 1) * 0.25;
            else if (imports) a.OilImports = -balance * price * 1.15;
            else a.OilShortage = true;

            a.GoldIncome = gold * F * 0.15 / 12;
            a.Revenue = a.Tax + a.Tariffs + a.OilIncome + a.GoldIncome + a.TradeIn;

            // spending
            var econ = LawData.ById.TryGetValue(n.Law(LawCategory.Economy) ?? "mixed", out var el) ? el : LawData.ById["mixed"];
            double civilShare = Math.Min(0.9, n.CivilBase * CivilLawFactor(n, econ));
            a.Civil = (a.Revenue - a.TradeIn) * civilShare;
            double upkeepF = F * MilitaryUpkeepFactor(g, n);
            foreach (var u in g.Units.Values) if (u.Owner == tag) a.Army += UnitData.Land[u.Type].Upkeep * upkeepF * (0.3 + 0.7 * u.Str / 100);
            foreach (var d in UnitData.Ships.Values) a.Navy += n.Navy[(int)d.Type] * d.Upkeep * F * (atWar ? 1.5 : 1) * (1 + (d.Type == ShipType.BB ? m.NavalBB * 0.5 : 0));
            foreach (var d in UnitData.Air.Values) a.Air += n.Air[(int)d.Type] * d.Upkeep * F * (1 + (d.Type == AirType.FTR ? m.AirFtr : m.AirBmb));
            a.Interest = n.Debt * InterestRate(g, n, a.Gdp) / 12;
            a.ReparationsOut = n.Reparations.Sum(r => r.Share) * Math.Max(0, a.Revenue);
            a.Intel = Espionage.Upkeep(g, n);
            a.Net = a.Revenue - a.Civil - a.Army - a.Navy - a.Air - a.Interest - a.ReparationsOut - a.OilImports - a.Intel - a.TradeOut;

            // industry: military production capacity in dollars per month
            double resF = 1 + Math.Min(0.2, (coal + iron) * 0.02);
            if (factories > 10 && (coal == 0 || iron == 0))
            {
                int miss = (coal == 0 ? 1 : 0) + (iron == 0 ? 1 : 0);
                double pen = (imports ? 0.03 : 0.12) * miss;
                resF -= pen;
                a.ResourceNote = $"Missing {(coal == 0 ? "coal" : "")}{(miss == 2 ? " & " : "")}{(iron == 0 ? "iron ore" : "")} (−{Math.Round(pen * 100)}% industry{(imports ? ", imported" : "")})";
            }
            a.MilitaryCapacity = factories * 350_000 * F * Math.Max(0.2, 1 + m.Industry) * resF * (0.8 + 0.4 * n.Stability / 100);
            // imported manufactures add to what the arsenals can turn out; exporting them takes a share away
            a.MilitaryCapacity = Math.Max(0, a.MilitaryCapacity + (Trade.In(g, tag, Good.Goods) * 0.8 - Trade.Out(g, tag, Good.Goods) * 0.5) * F);

            var law = LawData.ById.TryGetValue(n.Law(LawCategory.Conscription) ?? "limited", out var cl) ? cl : LawData.ById["limited"];
            double rate = law.Conscription * (1 + m.Manpower);
            a.ManpowerMax = corePop * rate + colPop * rate * 0.1;
            a.ManpowerRegen = a.ManpowerMax * 0.02;
            a.Research = (1 + devSum / 60) * Math.Max(0.2, 1 + m.Research) * (0.5 + n.Admin * 0.5);
            a.Pp = 1.5 + m.Pp + (n.Stability - 50) / 100;
            return a;
        }

        static double CivilLawFactor(Nation n, LawDef econ) =>
            (double.IsNaN(econ.CivilShare) ? 1 : econ.CivilShare / 0.4) + (n.Law(LawCategory.Society) == "liberal" ? 0.1 : 0) + (n.Gov == Gov.Communist ? 0.25 : 0);

        /// <summary>
        /// Match 1900 national accounts: provincial productivity so GDP per head matches history, the tax take to
        /// historical revenue, and civil spending so each budget roughly balances with its historical armed forces.
        /// </summary>
        public static void Calibrate(GameState g)
        {
            var groups = new Dictionary<string, (double target, double pop, double popTerm, double other, List<Province> provs)>();
            for (int i = 1; i < g.Provinces.Length; i++)
            {
                var p = g.Provinces[i];
                if (!g.Nations.TryGetValue(p.Owner, out var owner)) continue;
                double t = History.RegionPerCapita1900(p.Lat, p.Lon, p.Colony);
                if (double.IsNaN(t) && !History.PerCapita1900.TryGetValue(p.Owner, out t)) continue;
                string key = p.Owner + "|" + t;
                var mods = ModsCalc.Get(g, p.Owner);
                p.Prod = 1;
                double total = ProvinceGdpReal(g, p, mods);
                double popTerm = p.Pop * PerCapita(p.Dev) * (1 + mods.Gdp) * Roads.Connectivity(g, p);
                groups.TryGetValue(key, out var gr);
                gr.provs ??= new List<Province>();
                gr.target = t; gr.pop += p.Pop; gr.popTerm += popTerm; gr.other += total - popTerm;
                gr.provs.Add(p);
                groups[key] = gr;
            }
            foreach (var gr in groups.Values)
            {
                if (gr.popTerm <= 0) continue;
                double prod = Math.Max(0.35, Math.Min(2.5, (gr.target * gr.pop - gr.other) / gr.popTerm));
                foreach (var p in gr.provs) p.Prod = prod;
            }
            foreach (var n in g.Nations.Values)
                n.TaxShare = (History.RevenueShare1900.TryGetValue(n.Tag, out double share) ? share : 0.02 + 0.07 * n.Admin) * 0.85;
            foreach (var n in Q.Alive(g).ToList())
            {
                n.CivilBase = 0.4;
                var a = Compute(g, n.Tag);
                bool atWar = Q.IsAtWar(g, n.Tag);
                double committed = a.Army / WarCost(g, n.Tag) + a.Navy / (atWar ? 1.5 : 1) + a.Air + a.Interest + a.ReparationsOut + a.OilImports + a.Intel;
                var econ = LawData.ById.TryGetValue(n.Law(LawCategory.Economy) ?? "mixed", out var el) ? el : LawData.ById["mixed"];
                double residual = a.Revenue > 0 ? (a.Revenue * 0.97 - committed) / a.Revenue : 0.4;
                n.CivilBase = Math.Max(0.15, Math.Min(0.8, residual / CivilLawFactor(n, econ)));
            }
        }

        public static void InitEconomy(GameState g)
        {
            foreach (var n in Q.Alive(g).ToList())
            {
                var a = Compute(g, n.Tag);
                n.Last = a;
                n.Treasury = Math.Max(1_000_000, a.Revenue * 3);
                double inService = Q.MenUnderArms(g, n.Tag);
                n.Manpower = Math.Max(0, a.ManpowerMax - inService) * 0.5;
            }
        }

        // ---- monthly tick ------------------------------------------------------------------

        public static void Monthly(GameState g, string tag)
        {
            var n = g.Nations[tag];
            var a = Compute(g, tag);
            double inflationBefore = n.PriceLevel;

            // reparations flow
            foreach (var r in n.Reparations)
            {
                double pay = r.Share * Math.Max(0, a.Revenue);
                if (g.Nations.TryGetValue(r.To, out var to) && to.Alive)
                {
                    to.Treasury += pay;
                    to.Last.ReparationsIn += pay;
                }
                r.Months--;
            }
            int before = n.Reparations.Count;
            n.Reparations.RemoveAll(r => r.Months <= 0);
            if (before > 0 && n.Reparations.Count == 0) GameLog.Add(g, $"{n.Name} has finished paying reparations.", LogKind.Econ, 0, tag);
            a.ReparationsIn = n.Last.ReparationsIn;

            n.Treasury += a.Net;
            if (n.Treasury < 0) CoverDeficit(g, n, -n.Treasury, a.Gdp);
            // inflation slowly cools once the presses stop
            if (n.PriceLevel > 1 && n.PriceLevel == inflationBefore) n.PriceLevel = Math.Max(1, n.PriceLevel * 0.985);
            // a year of hyperinflation forces a currency reform: a new money, one note for a thousand of the old
            if (n.PriceLevel <= 1000) n.Flags.Remove("hyperMonths");
            else if ((n.Flags["hyperMonths"] = n.GetFlag("hyperMonths") + 1) >= 12)
            {
                n.PriceLevel = 1;
                n.Flags.Remove("hyperMonths");
                n.Stability = Math.Min(100, n.Stability + 5);
                GameLog.Add(g, $"{n.Name} introduces a new currency: the hyperinflation is over.", LogKind.Econ, 0, tag);
            }
            a.Inflation = n.PriceLevel / inflationBefore - 1;

            n.Pp = Math.Min(999, n.Pp + a.Pp);
            bool wasShort = n.GetFlag("oilShortage") > 0;
            n.Flags["oilShortage"] = a.OilShortage ? 1 : 0;
            if (a.OilShortage && !wasShort && tag == g.Player)
                GameLog.Add(g, "Oil shortage! Armour, aircraft and oil-fired fleets fight at reduced strength.", LogKind.Bad, 0, tag);

            // manpower
            double inService = Q.MenUnderArms(g, tag);
            double cap = Math.Max(0, a.ManpowerMax - inService);
            n.Manpower = n.Manpower < cap ? Math.Min(cap, n.Manpower + a.ManpowerRegen) : Math.Max(cap, n.Manpower - a.ManpowerRegen * 2);

            // (replacements reach the divisions day by day through the supply lines: see Supply.Day)

            // research
            if (n.Research != null)
            {
                n.ResearchProgress += a.Research;
                double cost = TechCost(g, n, n.Research);
                if (n.ResearchProgress >= cost)
                {
                    string done = n.Research;
                    n.Techs.Add(done);
                    n.ResearchProgress -= cost;
                    n.Research = null;
                    Cache.TouchMods(g);
                    var def = TechData.ById[done];
                    if (tag == g.Player) GameLog.Add(g, $"Research complete: {def.Name}.", LogKind.Good, 0, tag);
                    else if (n.Major && def.Year >= 1905) GameLog.Add(g, $"{n.Name} has developed {def.Name}.", LogKind.Info, 0, tag);
                }
            }
            else n.ResearchProgress = Math.Min(n.ResearchProgress + a.Research, 60);

            // construction
            var m = ModsCalc.Get(g, tag);
            foreach (var c in n.Constructions) c.Months -= 1 + m.Construction;
            var finished = n.Constructions.Where(c => c.Months <= 0).ToList();
            n.Constructions.RemoveAll(c => c.Months <= 0);
            foreach (var c in finished) CompleteConstruction(g, tag, c.Prov, c.Kind);
            Structures.Monthly(g, tag);

            // warships, aircraft and armour are throttled by industrial capacity (the work itself goes on day by day);
            // divisions of foot and horse assemble from the reserves in days
            double demand = n.Production.Where(it => Industrial(it.Kind)).Sum(it => ItemMonthlyCost(g, tag, it));
            double speed = demand <= 0 ? 1 : Math.Min(1, a.MilitaryCapacity / demand);
            a.Production = Math.Min(demand, a.MilitaryCapacity);
            a.ProdSpeed = speed;

            // road & railway projects, spy networks
            Roads.MonthlyProjects(g, n, m);
            Intel.Monthly(g, n);

            // modifiers
            bool changed = false;
            foreach (var mod in n.Modifiers)
                if (mod.Months > 0) { mod.Months--; if (mod.Months == 0) changed = true; }
            if (changed)
            {
                n.Modifiers.RemoveAll(x => x.Months == 0);
                Cache.TouchMods(g);
            }

            // provinces heal and grow
            for (int i = 1; i < g.Provinces.Length; i++)
            {
                var p = g.Provinces[i];
                if (p.Owner != tag) continue;
                if (p.Devastation > 0) p.Devastation = Math.Max(0, p.Devastation - (p.Controller == tag ? 0.02 : 0.005));
                if (p.Controller == tag) p.Pop *= 1 + History.PopGrowth(p.Lat, p.Lon) / 12;
            }

            a.ReparationsIn = n.Last.ReparationsIn;
            n.Last = a;
        }

        /// <summary>
        /// In wartime the arsenals are paid on credit: a government at war may overdraw its treasury by some 4% of a year's
        /// output. The month's accounts then cover the overdraft with war loans, and failing those with the printing press.
        /// </summary>
        public static double WarCredit(GameState g, Nation n) => Q.IsAtWar(g, n.Tag) ? Math.Max(0, n.Last.Gdp) * 0.04 : 0;

        /// <summary>Borrow if lenders allow it, otherwise print money (inflation, instability).</summary>
        static void CoverDeficit(GameState g, Nation n, double deficit, double gdpYear)
        {
            double limit = CreditLimit(n) * Math.Max(1, gdpYear);
            double room = Math.Max(0, limit - n.Debt);
            double borrow = Math.Min(deficit, n.Defaulted ? 0 : room);
            n.Debt += borrow;
            n.Treasury += borrow;
            double printed = deficit - borrow;
            if (printed > 0)
            {
                n.Treasury += printed;
                double monthlyGdp = Math.Max(1, gdpYear / 12);
                double rise = 1 + printed / monthlyGdp * 0.8;
                n.PriceLevel *= rise;
                // debt owed in the national currency melts away with it (Weimar's war loans were repaid in worthless marks)
                n.Debt /= rise;
                n.Stability -= Math.Min(3, printed / monthlyGdp * 10);
                if (n.GetFlag("printing") == 0 && n.Tag == g.Player)
                    GameLog.Add(g, "Lenders refuse further credit — the treasury is printing money. Inflation is rising.", LogKind.Bad, 0, n.Tag);
                n.Flags["printing"] = 1;
            }
            else n.Flags["printing"] = 0;
        }

        // ---- costs ------------------------------------------------------------------------------

        static int TechCount(Nation n, TechCategory cat) => n.Techs.Count(t => TechData.ById.TryGetValue(t, out var d) && d.Cat == cat);

        /// <summary>Nominal purchase price of a division, ship or air wing today.</summary>
        public static double BuildCost(GameState g, string tag, string kind)
        {
            var n = g.Nations[tag];
            var m = ModsCalc.Get(g, tag);
            double F = Cpi(g);
            var land = UnitData.LandById(kind);
            if (land != null)
            {
                var cat = land.Type == UnitType.Art ? TechCategory.Artillery : land.Type == UnitType.Tank || land.Type == UnitType.Mot ? TechCategory.Armor : TechCategory.Infantry;
                return land.Cost * F * (1 + 0.12 * TechCount(n, cat));
            }
            var ship = UnitData.ShipById(kind);
            if (ship != null) return ship.Cost * F * (ship.Type == ShipType.BB ? Math.Pow(1 + m.NavalBB, 1.3) : 1 + m.Naval);
            var air = UnitData.AirById(kind);
            if (air != null) return air.Cost * F * (1 + (air.Type == AirType.FTR ? m.AirFtr : m.AirBmb) * 3 + Math.Max(0, g.Date.YearFrac - 1925) * 0.08);
            return 0;
        }

        /// <summary>Days from order to delivery: a division assembles from its reservists in days; a battleship takes two years.</summary>
        public static int BuildDays(string kind)
        {
            var land = UnitData.LandById(kind);
            if (land != null) return land.Days;
            var ship = UnitData.ShipById(kind);
            if (ship != null) return ship.Months * 30;
            return (UnitData.AirById(kind)?.Months ?? 3) * 30;
        }

        /// <summary>Items made in factories (and so limited by industrial capacity).</summary>
        public static bool Industrial(string kind)
        {
            var land = UnitData.LandById(kind);
            return land == null || land.Motor;
        }

        /// <summary>A day of work on every order in every nation.</summary>
        public static void ProductionDay(GameState g)
        {
            foreach (var n in g.Nations.Values)
            {
                if (!n.Alive || n.Production.Count == 0) continue;
                double speed = n.Last != null && n.Last.ProdSpeed > 0 ? n.Last.ProdSpeed : 1;
                foreach (var it in n.Production) it.Days -= Industrial(it.Kind) ? speed : 1;
                if (!n.Production.Any(i => i.Days <= 0)) continue;
                var built = n.Production.Where(i => i.Days <= 0).ToList();
                n.Production.RemoveAll(i => i.Days <= 0);
                foreach (var b in built) Deliver(g, n.Tag, b.Kind, b.Prov);
            }
        }

        public static double BuildMen(string kind)
        {
            var land = UnitData.LandById(kind);
            if (land != null) return land.Men;
            var ship = UnitData.ShipById(kind);
            if (ship != null) return ship.Crew;
            return UnitData.AirById(kind)?.Crew ?? 0;
        }

        public static string BuildName(string kind) =>
            UnitData.LandById(kind)?.Name ?? UnitData.ShipById(kind)?.Name ?? UnitData.AirById(kind)?.Name ?? kind;

        public static string BuildTech(string kind) =>
            UnitData.LandById(kind)?.Tech ?? UnitData.ShipById(kind)?.Tech ?? UnitData.AirById(kind)?.Tech;

        /// <summary>Money flowing into an item each month of production (its cost spread over its build time).</summary>
        static double ItemMonthlyCost(GameState g, string tag, ProductionItem it) => BuildCost(g, tag, it.Kind) / Math.Max(1, it.TotalDays / 30);

        public static string CanBuild(GameState g, string tag, string kind)
        {
            var n = g.Nations[tag];
            string tech = BuildTech(kind);
            if (tech != null && !n.HasTech(tech)) return "Requires " + (TechData.ById.TryGetValue(tech, out var t) ? t.Name : tech);
            var shipDef = UnitData.ShipById(kind);
            if (shipDef != null && !Q.Owned(g, tag).Any(p => p.Controller == tag && p.Port >= shipDef.Yard))
                return shipDef.Yard >= 3 ? "Needs a major naval base (harbour level 3)" : shipDef.Yard == 2 ? "Needs a naval base (harbour level 2)" : "Needs a harbour";
            if (UnitData.IsAir(kind) && Air.BestAirfield(g, tag) == 0) return "Needs an airfield";
            double cost = BuildCost(g, tag, kind);
            if (n.Treasury + WarCredit(g, n) < cost) return "Needs " + Fmt.Money(cost);
            double men = BuildMen(kind);
            if (n.Manpower < men) return "Needs " + Fmt.People(men) + " men";
            return null;
        }

        public static bool QueueBuild(GameState g, string tag, string kind, int prov = -1)
        {
            if (CanBuild(g, tag, kind) != null) return false;
            var n = g.Nations[tag];
            n.Treasury -= BuildCost(g, tag, kind);
            n.Manpower -= BuildMen(kind);
            int days = BuildDays(kind);
            var ship = UnitData.ShipById(kind);
            if (ship != null && (prov <= 0 || g.Provinces[prov].Port < ship.Yard || g.Provinces[prov].Controller != tag))
                prov = Q.Owned(g, tag).Where(p => p.Controller == tag && p.Port >= ship.Yard).OrderByDescending(p => p.Port * 10 + p.Ind).Select(p => p.Id).FirstOrDefault();
            if (UnitData.IsAir(kind) && (prov <= 0 || g.Provinces[prov].Airfield <= 0)) prov = Air.BestAirfield(g, tag, prov > 0 ? prov : 0);
            n.Production.Add(new ProductionItem { Kind = kind, Prov = prov, Days = days, TotalDays = days });
            return true;
        }

        static void Deliver(GameState g, string tag, string kind, int prov)
        {
            var n = g.Nations[tag];
            var land = UnitData.LandById(kind);
            if (land != null)
            {
                int target = prov;
                if (target <= 0 || target >= g.Provinces.Length || g.Provinces[target].Controller != tag)
                    target = n.Capital > 0 && g.Provinces[n.Capital].Controller == tag ? n.Capital : 0;
                if (target == 0)
                {
                    var any = Q.Owned(g, tag).FirstOrDefault(p => p.Controller == tag);
                    if (any == null) return;
                    target = any.Id;
                }
                int id = g.NextUnitId++;
                var nu = new Unit { Id = id, Owner = tag, Type = land.Type, Prov = target, Name = DivisionNames.Next(g, tag, land.Type), Days = 1, Org = 70 };
                g.Units[id] = nu;
                Formations.AssignNew(g, nu);
                Cache.TouchUnits(g);
                if (tag == g.Player) GameLog.Add(g, $"The {g.Units[id].Name} has assembled in {g.Provinces[target].Name}.", LogKind.Good, target, tag);
                return;
            }
            var ship = UnitData.ShipById(kind);
            if (ship != null)
            {
                Naval.AddShip(g, tag, ship.Type, prov);
                if (tag == g.Player) GameLog.Add(g, ship.Type == ShipType.TR ? "A new troopship flotilla is ready." : $"A new {ship.Name} joins the fleet{(prov > 0 ? " at " + g.Provinces[prov].Name : "")}.", LogKind.Good, prov, tag);
                return;
            }
            var air = UnitData.AirById(kind);
            if (air != null)
            {
                var w = Air.AddWing(g, tag, air.Type, prov);
                if (tag == g.Player && w != null) GameLog.Add(g, $"The {w.Name} is operational at {g.Provinces[w.Base].Name}.", LogKind.Good, w.Base, tag);
            }
        }

        // ---- construction -----------------------------------------------------------------------

        public static readonly Dictionary<ConstructionKind, (string name, string desc)> ConstructionInfo = new Dictionary<ConstructionKind, (string, string)>
        {
            [ConstructionKind.Factory] = ("Factory complex", "+1 factory: more GDP and more military production capacity."),
            [ConstructionKind.Develop] = ("Urban development", "+1 development: higher output per head, taxes and research."),
            [ConstructionKind.Fort] = ("Fortifications", "+1 fort level: +15% defence per level."),
            [ConstructionKind.Port] = ("Harbour works", "+1 harbour level: quays for shipping (faster embarkation, supply by sea), naval bases for building and basing warships."),
            [ConstructionKind.Airfield] = ("Airfield", "+1 airfield level: base and build air wings here (three wings per level)."),
        };

        /// <summary>The highest harbour and airfield levels a nation's engineers can build.</summary>
        public static int MaxPort(Nation n) => n.HasTech("harbour_engineering") ? 3 : 2;
        public static int MaxAirfield(Nation n) => !n.HasTech("aviation") ? 0 : n.HasTech("airfield_construction") ? 3 : 1;

        public static double ConstructionCost(GameState g, string tag, int prov, ConstructionKind kind)
        {
            var p = g.Provinces[prov];
            double F = Cpi(g);
            double colonial = p.Cores.Contains(tag) ? 1 : 1.3;
            double baseCost;
            switch (kind)
            {
                case ConstructionKind.Factory: baseCost = BuildCosts.FactoryBase + BuildCosts.FactoryPerLevel * p.Ind; break;
                case ConstructionKind.Fort: baseCost = BuildCosts.FortPerLevel * (p.Fort + 1); break;
                case ConstructionKind.Port: baseCost = BuildCosts.PortPerLevel * (p.Port + 1); break;
                case ConstructionKind.Airfield: baseCost = BuildCosts.AirfieldPerLevel * (p.Airfield + 1); break;
                default:
                    double dpc = PerCapita(p.Dev + 1) - PerCapita(p.Dev);
                    // about two and a half years of the extra output: schools, drains and tramways pay back slowly
                    baseCost = BuildCosts.DevelopBase + p.Pop * dpc * 2.5;
                    break;
            }
            return baseCost * F * colonial;
        }

        /// <summary>
        /// The most factory levels a province can support: set by its development, its population and whether it
        /// mines coal or iron (Manchester or the Ruhr can grow to 11; a rural district only to 3 or 4).
        /// </summary>
        public static int MaxFactories(Province p)
        {
            double pop = Math.Sqrt(Math.Max(0, p.Pop) / 1e6);
            int cap = (int)Math.Round(p.Dev * 0.8 + pop * 1.2 + (p.Res == Resource.Coal || p.Res == Resource.Iron ? 1 : 0));
            return Math.Max(Math.Max(1, p.Ind), Math.Min(12, cap));
        }

        public static readonly string[] FactoryLevelNames =
        {
            "No industry", "Workshops", "Mill town", "Manufacturing town", "Industrial town", "Factory district",
            "Industrial city", "Industrial centre", "Industrial region", "Heavy-industry region", "Industrial heartland", "Arsenal of the nation", "Arsenal of the nation",
        };

        public static int ConstructionMonths(ConstructionKind k) => k switch
        {
            ConstructionKind.Factory => BuildCosts.FactoryMonths,
            ConstructionKind.Fort => BuildCosts.FortMonths,
            ConstructionKind.Port => BuildCosts.PortMonths,
            ConstructionKind.Airfield => BuildCosts.AirfieldMonths,
            _ => BuildCosts.DevelopMonths,
        };

        public static int ConstructionSlots(GameState g, string tag)
        {
            var n = g.Nations[tag];
            return 2 + (int)(n.Last.Gdp / 1.5e9);
        }

        public static string CanConstruct(GameState g, string tag, int prov, ConstructionKind kind)
        {
            var n = g.Nations[tag];
            var p = g.Provinces[prov];
            if (p.Owner != tag || p.Controller != tag) return "Not under your control";
            if (Structures.Busy(g, tag)) return "All construction slots busy";
            if (n.Constructions.Any(c => c.Prov == prov && c.Kind == kind)) return "Already under construction";
            if (kind == ConstructionKind.Factory && p.Ind >= MaxFactories(p)) return $"Factory level {p.Ind}/{MaxFactories(p)} — the province can hold no more industry (raise its development)";
            if (kind == ConstructionKind.Fort && p.Fort >= 3) return "Maximum reached";
            if (kind == ConstructionKind.Fort && p.Dmz > g.Now) return "Demilitarised by treaty";
            if (kind == ConstructionKind.Port)
            {
                if (!p.Coastal || (SeaLanes.Ready && p.SeaCell < 0)) return "Harbours can only be built on the coast";
                if (p.Port >= MaxPort(n)) return p.Port >= 3 ? "Maximum reached" : "Level 3 needs Harbour Engineering";
            }
            if (kind == ConstructionKind.Airfield)
            {
                int max = MaxAirfield(n);
                if (max == 0) return "Requires Powered Flight";
                if (p.Airfield >= max) return p.Airfield >= 3 ? "Maximum reached" : "Higher levels need Airfield Construction";
            }
            if (kind == ConstructionKind.Develop && p.Dev >= 10) return "Maximum reached";
            double cost = ConstructionCost(g, tag, prov, kind);
            if (n.Treasury + WarCredit(g, n) < cost) return "Needs " + Fmt.Money(cost);
            return null;
        }

        /// <summary>
        /// Pull down one level of a building: the site is cleared at once and a fifth of what that level would cost now
        /// comes back as salvage. A harbour or airfield in use by our fleets or air wings cannot be demolished under them.
        /// </summary>
        public static string CanDemolish(GameState g, string tag, int prov, ConstructionKind kind)
        {
            var p = g.Provinces[prov];
            if (p.Owner != tag || p.Controller != tag) return "Not under your control";
            if (g.Nations[tag].Constructions.Any(c => c.Prov == prov && c.Kind == kind)) return "Under construction";
            int level = kind switch { ConstructionKind.Factory => p.Ind, ConstructionKind.Fort => p.Fort, ConstructionKind.Port => p.Port, ConstructionKind.Airfield => p.Airfield, _ => p.Dev };
            if (level <= (kind == ConstructionKind.Develop ? 1 : 0)) return "Nothing to demolish";
            if (kind == ConstructionKind.Port && level == 1 && g.Fleets.Values.Any(f => f.Owner == tag && f.Base == prov)) return "Our fleets are based here";
            if (kind == ConstructionKind.Airfield && g.Wings.Values.Count(w => w.Owner == tag && w.Base == prov) > (level - 1) * 3) return "Our air wings are based here";
            return null;
        }

        public static string Demolish(GameState g, string tag, int prov, ConstructionKind kind)
        {
            var err = CanDemolish(g, tag, prov, kind);
            if (err != null) return err;
            var p = g.Provinces[prov];
            switch (kind)
            {
                case ConstructionKind.Factory: p.Ind--; break;
                case ConstructionKind.Fort: p.Fort--; break;
                case ConstructionKind.Port: p.Port--; break;
                case ConstructionKind.Airfield: p.Airfield--; break;
                default: p.Dev--; break;
            }
            double salvage = ConstructionCost(g, tag, prov, kind) * 0.2;
            g.Nations[tag].Treasury += salvage;
            g.Flags["mapDirty"] = 1;
            if (tag == g.Player) GameLog.Add(g, $"{ConstructionInfo[kind].name} demolished in {p.Name} ({Fmt.Money(salvage)} salvaged).", LogKind.Econ, prov, tag);
            return null;
        }

        public static bool QueueConstruction(GameState g, string tag, int prov, ConstructionKind kind)
        {
            if (CanConstruct(g, tag, prov, kind) != null) return false;
            var n = g.Nations[tag];
            n.Treasury -= ConstructionCost(g, tag, prov, kind);
            int months = ConstructionMonths(kind);
            n.Constructions.Add(new Construction { Prov = prov, Kind = kind, Months = months, Total = months });
            return true;
        }

        static void CompleteConstruction(GameState g, string tag, int prov, ConstructionKind kind)
        {
            var p = g.Provinces[prov];
            if (p.Owner != tag) return;
            if (kind == ConstructionKind.Factory) p.Ind++;
            else if (kind == ConstructionKind.Fort) p.Fort = Math.Min(3, p.Fort + 1);
            else if (kind == ConstructionKind.Port) p.Port = Math.Min(3, p.Port + 1);
            else if (kind == ConstructionKind.Airfield) p.Airfield = Math.Min(3, p.Airfield + 1);
            else p.Dev = Math.Min(10, p.Dev + 1);
            if (tag == g.Player) GameLog.Add(g, $"{ConstructionInfo[kind].name} completed in {p.Name}.", LogKind.Econ, prov, tag);
            g.Flags["mapDirty"] = 1;
        }

        // ---- debt ---------------------------------------------------------------------------------

        public static double BondIssueSize(Nation n) => Math.Max(5_000_000, n.Last.Gdp * 0.05);

        public static string CanIssueBonds(GameState g, Nation n)
        {
            if (n.Defaulted) return "No one will lend to a defaulter";
            if (n.Debt + BondIssueSize(n) > CreditLimit(n) * Math.Max(1, n.Last.Gdp)) return "Lenders will not finance more debt";
            return null;
        }

        public static bool IssueBonds(GameState g, Nation n)
        {
            if (CanIssueBonds(g, n) != null) return false;
            double v = BondIssueSize(n);
            n.Debt += v;
            n.Treasury += v;
            GameLog.Add(g, $"{n.Name} floats a bond issue of {Fmt.Money(v)}.", LogKind.Econ, 0, n.Tag);
            return true;
        }

        public static bool RepayDebt(GameState g, Nation n)
        {
            double v = Math.Min(n.Debt, Math.Min(n.Treasury, BondIssueSize(n)));
            if (v <= 0) return false;
            n.Debt -= v;
            n.Treasury -= v;
            return true;
        }

        // ---- research -----------------------------------------------------------------------------

        public static double TechCost(GameState g, Nation n, string id)
        {
            var t = TechData.ById[id];
            double baseCost = 40 + Math.Max(0, t.Year - 1900) * 2.5;
            double diff = t.Year - g.Date.Y;
            double f = diff > 0 ? 1 + 0.4 * diff : Math.Max(0.4, 1 + 0.08 * diff);
            return Math.Round(baseCost * f);
        }

        public static bool CanResearch(Nation n, string id) =>
            TechData.ById.TryGetValue(id, out var t) && !n.Techs.Contains(id) && t.Req.All(r => n.Techs.Contains(r));

        public static List<TechDef> AvailableTechs(Nation n) => TechData.All.Where(t => CanResearch(n, t.Id)).ToList();

        public static void SetResearch(GameState g, string tag, string id)
        {
            var n = g.Nations[tag];
            if (id != null && !CanResearch(n, id)) return;
            if (n.Research != null && n.Research != id) n.ResearchProgress *= 0.5;
            n.Research = id;
            if (id != null && n.Flags.TryGetValue("stolen:" + id, out double stolen)) { n.ResearchProgress += stolen; n.Flags.Remove("stolen:" + id); }
        }
    }
}
