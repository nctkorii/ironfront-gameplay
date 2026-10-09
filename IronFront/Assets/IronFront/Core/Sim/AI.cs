using System;
using System.Collections.Generic;
using System.Linq;
using IronFront.Core.Data;

namespace IronFront.Core.Sim
{
    /// <summary>Computer-controlled nations: research, laws, budget, construction, railways, spies, diplomacy, peace and war.</summary>
    public static class AI
    {
        // ------------------------------------------------------------------ entry point

        public static void Turn(GameState g, string tag)
        {
            if (!g.Nations.TryGetValue(tag, out var n) || !n.Alive || tag == g.Player) return;
            var a = Economy.Compute(g, tag);
            n.Last = a;
            Research(g, n);
            Laws(g, n, a);
            Budget(g, n, a);
            Surplus(g, n, a);
            int threat = Q.Owned(g, tag).SelectMany(p => p.Neighbors.Select(x => g.Provinces[x].Owner)).Distinct().Count(t => t != tag && Relations.Get(g, tag, t) < -30);
            Demobilise(g, n, threat);
            bool war = Q.IsAtWar(g, tag);
            double spending = a.Civil + a.Army + a.Navy + a.Air + a.Interest + a.ReparationsOut + a.OilImports + a.Intel;
            double reserve = Math.Max(spending * (war ? 1 : 4), 1_000_000);
            if (a.Net > -a.Revenue * 0.05 || war) Production(g, n, a);
            if (!war && n.Treasury > reserve) Construction(g, n, reserve);
            if (!war && n.Treasury > reserve && g.Turn % 4 == Math.Abs(Turns.TagSeed(tag)) % 4) Railways(g, n, reserve);
            Espionage.AiMonthly(g, n);
            Diplomacy_(g, n);
            Negotiation.AiMonthly(g, n);
            Trade.AiMonthly(g, n);
            Leaders.AiMonthly(g, n);
            Formations.Organise(g, tag, n.Major && Q.DivisionCount(g, tag) >= 12);
            Naval.AiMonthly(g, n);
            Air.AiMonthly(g, n);
            Occupation.AiMonthly(g, n);
            if (!war && n.Treasury > reserve) Bases(g, n, reserve);
        }

        /// <summary>Harbours and airfields: the navy needs a naval base, the air force airfields near the borders.</summary>
        static void Bases(GameState g, Nation n, double reserve)
        {
            if (n.Constructions.Count >= Economy.ConstructionSlots(g, n.Tag)) return;
            if (Economy.MaxAirfield(n) > 0)
            {
                int fields = Q.Owned(g, n.Tag).Count(p => p.Airfield > 0);
                int want = Math.Min(6, 1 + Q.DivisionCount(g, n.Tag) / 15);
                if (fields < want)
                {
                    var threat = Q.Owned(g, n.Tag).Where(p => p.Controller == n.Tag && p.Airfield == 0 && p.Cores.Contains(n.Tag))
                        .OrderByDescending(p => (p.Id == n.Capital ? 3 : 0) + p.Neighbors.Count(x => g.Provinces[x].Owner != n.Tag) + p.Dev * 0.3).FirstOrDefault();
                    if (threat != null && Economy.CanConstruct(g, n.Tag, threat.Id, ConstructionKind.Airfield) == null) { Economy.QueueConstruction(g, n.Tag, threat.Id, ConstructionKind.Airfield); return; }
                }
            }
            if (n.Major && n.Navy[(int)ShipType.BB] > 4)
            {
                var yard = Q.Owned(g, n.Tag).Where(p => p.Controller == n.Tag && p.Port > 0 && p.Cores.Contains(n.Tag)).OrderByDescending(p => p.Port * 10 + p.Ind).FirstOrDefault();
                if (yard != null && yard.Port < Economy.MaxPort(n) && Rand.Next(g) < 0.1 && Economy.CanConstruct(g, n.Tag, yard.Id, ConstructionKind.Port) == null)
                    Economy.QueueConstruction(g, n.Tag, yard.Id, ConstructionKind.Port);
            }
        }

        // ------------------------------------------------------------------ economy

        static readonly Dictionary<TechCategory, double> CatWeight = new Dictionary<TechCategory, double>
        {
            [TechCategory.Industry] = 1.3, [TechCategory.Infantry] = 1.1, [TechCategory.Artillery] = 0.9, [TechCategory.Armor] = 0.8,
            [TechCategory.Air] = 0.7, [TechCategory.Naval] = 0.6, [TechCategory.Doctrine] = 0.9,
            [TechCategory.Logistics] = 0.85, [TechCategory.Communications] = 0.8, [TechCategory.Intelligence] = 0.55,
        };

        static void Research(GameState g, Nation n)
        {
            if (n.Research != null) return;
            var opts = Economy.AvailableTechs(n);
            if (opts.Count == 0) return;
            TechDef best = null;
            double bestScore = double.NegativeInfinity;
            foreach (var t in opts)
            {
                double w = CatWeight[t.Cat];
                if (t.Cat == TechCategory.Naval && !n.Major) w *= 0.3;
                if (t.Cat == TechCategory.Armor && g.Date.Y >= 1914) w *= 1.4;
                if (t.Cat == TechCategory.Air && g.Date.Y >= 1914) w *= 1.3;
                double score = w * 100 - Economy.TechCost(g, n, t.Id) + Rand.Next(g) * 10;
                if (score > bestScore) { bestScore = score; best = t; }
            }
            Economy.SetResearch(g, n.Tag, best.Id);
        }

        static bool TryLaw(GameState g, Nation n, string id) => Politics.CanChangeLaw(g, n.Tag, id) == null && Politics.ChangeLaw(g, n.Tag, id);

        static void Laws(GameState g, Nation n, Accounts a)
        {
            bool war = Q.IsAtWar(g, n.Tag);
            string econ = n.Law(LawCategory.Economy), consc = n.Law(LawCategory.Conscription);
            double mpShare = a.ManpowerMax > 0 ? n.Manpower / a.ManpowerMax : 1;
            if (war)
            {
                if (econ == "laissez_faire" || econ == "mixed") { if (!TryLaw(g, n, "war_economy")) TryLaw(g, n, "partial_mob"); }
                else if (econ == "partial_mob") TryLaw(g, n, "war_economy");
                if (mpShare < 0.25 && (consc == "volunteer" || consc == "limited")) TryLaw(g, n, "extensive");
                else if (mpShare < 0.15 && consc == "extensive") TryLaw(g, n, "service");
                else if (mpShare < 0.06 && consc == "service" && Q.WarsOf(g, n.Tag).Any(w => w.Total)) TryLaw(g, n, "total_mob");
            }
            else if (n.Pp > 150)
            {
                if (econ == "war_economy" || econ == "total_war") TryLaw(g, n, "mixed");
                if (n.Law(LawCategory.Trade) == "autarky" && n.Gov != Gov.Communist) TryLaw(g, n, "export_focus");
            }
        }

        /// <summary>Money the nation can devote to its army each month without running a deficit.</summary>
        static double ArmyBudget(Accounts a, bool war) =>
            Math.Max(0, a.Revenue - a.Civil - a.Interest - a.ReparationsOut - a.Navy - a.Air - a.OilImports - a.Intel) * (war ? 1.8 : 0.95);

        /// <summary>Keep the books roughly balanced in peacetime: demobilise and lay up ships when running deficits.</summary>
        static void Budget(GameState g, Nation n, Accounts a)
        {
            if (Q.IsAtWar(g, n.Tag)) return;
            double spending = a.Revenue - a.Net;
            if (a.Net >= 0 || n.Treasury > spending * 6) return;
            if (n.Law(LawCategory.Economy) != "laissez_faire" && n.Law(LawCategory.Economy) != "mixed") TryLaw(g, n, "mixed");
            double deficit = -a.Net;
            // austerity first: trim civil budgets
            if (n.CivilBase > 0.25)
            {
                double cut = Math.Min(0.03, n.CivilBase - 0.25);
                n.CivilBase -= cut;
                deficit -= a.Civil * cut / Math.Max(0.01, n.CivilBase + cut);
                if (deficit <= 0) return;
            }
            double F = Economy.Cpi(g) * Economy.MilitaryUpkeepFactor(g, n);
            var units = Q.UnitsOf(g, n.Tag).Where(u => u.Transit == null).OrderBy(u => u.Str).ToList();
            int minUnits = Math.Max(1, (int)Math.Round(BaseArmy(n) * 0.5));
            int i = 0;
            while (deficit > 0 && units.Count - i > minUnits)
            {
                var u = units[i++];
                g.Units.Remove(u.Id);
                n.Manpower += UnitData.Land[u.Type].Men * u.Str / 100 * 0.8;
                deficit -= UnitData.Land[u.Type].Upkeep * F;
            }
            Cache.TouchUnits(g);
            var cpi = Economy.Cpi(g);
            while (deficit > 0 && n.Navy[(int)ShipType.CR] > 2) { Naval.RemoveShips(g, n.Tag, ShipType.CR, 1); deficit -= UnitData.Ships[ShipType.CR].Upkeep * cpi; }
            while (deficit > 0 && n.Navy[(int)ShipType.BB] > 2 && !n.Major) { Naval.RemoveShips(g, n.Tag, ShipType.BB, 1); deficit -= UnitData.Ships[ShipType.BB].Upkeep * cpi; }
            if (deficit > 0) n.Production.RemoveAll(p => p.Kind == "bb" && p.Days > 180);
            // pay down debt when flush
        }

        static int BaseArmy(Nation n) => Setup.ArmySize(n.Tag);

        /// <summary>Flush treasuries pay down debt; with no debt left, governments find new things to spend on.</summary>
        static void Surplus(GameState g, Nation n, Accounts a)
        {
            if (Q.IsAtWar(g, n.Tag)) return;
            double spending = Math.Max(1, a.Revenue - a.Net);
            if (n.Treasury > spending * 18 && n.Debt > 0)
            {
                double pay = Math.Min(n.Debt, n.Treasury - spending * 12);
                n.Debt -= pay;
                n.Treasury -= pay;
            }
            // persistent surpluses become schools, pensions and public works (Wagner's law)
            if (a.Net > a.Revenue * 0.05 && n.Treasury > spending * 6) n.CivilBase = Math.Min(0.85, n.CivilBase + (a.Net > a.Revenue * 0.2 ? 0.04 : 0.02));
        }

        /// <summary>Nations whose troops stand next to ours (the fronts that matter).</summary>
        static HashSet<string> Neighbouring(GameState g, string tag)
        {
            var s = new HashSet<string>();
            for (int i = 1; i < g.Provinces.Length; i++)
            {
                if (g.Provinces[i].Controller != tag) continue;
                foreach (int ei in g.RoadsOf[i]) s.Add(g.Provinces[g.Roads[ei].Other(i)].Controller);
            }
            return s;
        }

        static bool Radical(Nation n) => n.Gov == Gov.Fascist || n.Gov == Gov.Communist;

        /// <summary>Peacetime establishment: the 1900 army, growing slowly; dictatorships rearm.</summary>
        static double PeaceTarget(GameState g, Nation n, int threat)
        {
            double years = Math.Max(0, g.Date.YearFrac - 1900);
            double t = BaseArmy(n) * Math.Min(1.3, 1 + 0.01 * years) * (Radical(n) ? 1.8 : 1) * (1 + Math.Min(3, threat) * 0.05);
            if (n.Tag == "GER" && g.GetFlag("versailles") > 0 && n.Gov != Gov.Fascist) t = Math.Min(t, 7); // the Reichswehr: 100,000 men
            return Math.Max(1, t);
        }

        /// <summary>Divisions wanted: peacetime establishment, or enough to outmatch the enemy in war.</summary>
        static double ArmyTarget(GameState g, Nation n, Accounts a, int have, int threat)
        {
            double peace = PeaceTarget(g, n, threat);
            var enemies = Q.EnemiesOf(g, n.Tag);
            if (enemies.Count == 0)
            {
                double F = Economy.Cpi(g) * Economy.MilitaryUpkeepFactor(g, n);
                double affordable = ArmyBudget(a, false) / Math.Max(1, UnitData.Land[UnitType.Inf].Upkeep * F * 0.85);
                return Math.Min(peace, Math.Max(peace * 0.6, affordable));
            }
            bool total = Q.WarsOf(g, n.Tag).Any(w => w.Total);
            // enemies facing us directly count fully; those facing our allies count by how far away that front is
            var near = Neighbouring(g, n.Tag);
            var allies = Q.WarAllies(g, n.Tag).Select(t => (t, Neighbouring(g, t), Q.TheatreWeight(g, t, n.Tag))).ToList();
            double Exposure(string e)
            {
                if (near.Contains(e)) return 1;
                double w = 0.1;
                foreach (var (t, nb, weight) in allies) if (nb.Contains(e)) w = Math.Max(w, weight * 0.8);
                return w;
            }
            // an enemy splits its army between the fronts it actually shares with its enemies
            int Fronts(string e) { var nb = Neighbouring(g, e); return Math.Max(1, Q.EnemiesOf(g, e).Count(x => nb.Contains(x))); }
            double enemy = enemies.Sum(t => Q.ArmyStrength(g, t) / Fronts(t) * Exposure(t));
            double own = Math.Max(1, Q.ArmyStrength(g, n.Tag));
            double want = have * Math.Max(1, Math.Min(1.5, 1.3 * enemy / own));
            // in a total war every great power mobilises its reserves, near the front or not
            if (total && n.Major) want = Math.Max(want, Math.Min(peace * 3, have * 1.25 + 2));
            return Math.Max(peace, Math.Min(want, peace * (total ? 5 : 2.5)));
        }

        /// <summary>After a war, send the reservists home.</summary>
        static void Demobilise(GameState g, Nation n, int threat)
        {
            if (Q.IsAtWar(g, n.Tag)) return;
            var units = Q.UnitsOf(g, n.Tag).Where(u => u.Transit == null).OrderBy(u => u.Str).ThenBy(u => u.Exp).ToList();
            double peace = PeaceTarget(g, n, threat);
            int excess = units.Count - (int)Math.Ceiling(peace * 1.15);
            if (excess <= 0) return;
            int cut = Math.Max(1, (int)Math.Ceiling(excess * 0.35));
            foreach (var u in units.Take(cut))
            {
                g.Units.Remove(u.Id);
                n.Manpower += UnitData.Land[u.Type].Men * u.Str / 100 * 0.9;
            }
            n.Production.RemoveAll(p => UnitData.LandById(p.Kind) != null);
            Cache.TouchUnits(g);
        }

        static UnitType PickUnitType(GameState g, Nation n, List<Unit> units)
        {
            int Count(UnitType t) => units.Count(u => u.Type == t) + n.Production.Count(p => p.Kind == UnitData.Land[t].Id);
            int total = units.Count + n.Production.Count + 1;
            bool oilShort = n.GetFlag("oilShortage") > 0;
            if (n.HasTech("tanks") && !oilShort && Count(UnitType.Tank) < total / 5 && n.Last.MilitaryCapacity > 40e6) return UnitType.Tank;
            if (n.HasTech("motorization") && !oilShort && Count(UnitType.Mot) < total / 6) return UnitType.Mot;
            if (Count(UnitType.Art) < total / 4) return UnitType.Art;
            if (g.Date.Y < 1915 && Count(UnitType.Cav) < total / 9) return UnitType.Cav;
            return UnitType.Inf;
        }

        static int FrontProvince(GameState g, Nation n)
        {
            var enemies = Q.EnemiesOf(g, n.Tag);
            if (enemies.Count > 0)
                for (int i = 1; i < g.Provinces.Length; i++)
                {
                    var p = g.Provinces[i];
                    if (p.Controller != n.Tag) continue;
                    if (g.RoadsOf[i].Any(ei => enemies.Contains(g.Provinces[g.Roads[ei].Other(i)].Controller))) return i;
                }
            return n.Capital;
        }

        static void Production(GameState g, Nation n, Accounts a)
        {
            bool war = Q.IsAtWar(g, n.Tag);
            var units = Q.UnitsOf(g, n.Tag);
            double F = Economy.Cpi(g) * Economy.MilitaryUpkeepFactor(g, n);
            int threat = Q.Owned(g, n.Tag).SelectMany(p => p.Neighbors.Select(x => g.Provinces[x].Owner)).Distinct()
                .Count(t => t != n.Tag && Relations.Get(g, n.Tag, t) < -30);
            double target = ArmyTarget(g, n, a, units.Count, threat);
            int queuedLand = n.Production.Count(p => UnitData.LandById(p.Kind) != null);
            int guard = 0;
            while (units.Count + queuedLand < target && guard++ < (war ? 10 : 4))
            {
                var type = PickUnitType(g, n, units);
                string kind = UnitData.Land[type].Id;
                int front = FrontProvince(g, n);
                if (Economy.QueueBuild(g, n.Tag, kind, front)) { queuedLand++; continue; }
                if (type != UnitType.Inf && Economy.QueueBuild(g, n.Tag, "inf", front)) { queuedLand++; continue; }
                break;
            }

            // navy
            var def = NationData.ByTag.TryGetValue(n.Tag, out var d) ? d : null;
            if (n.Major && Q.Owned(g, n.Tag).Any(p => p.Coastal))
            {
                int bbQueued = n.Production.Count(p => p.Kind == "bb");
                double bbTarget = (def?.Battleships ?? 0) * (1 + (g.Date.Y - 1900) * 0.02);
                // (Britain's two-power standard was kept in home waters; its Asian squadrons did not race the Japanese)
                if (n.Tag == "GER" && g.GetFlag("naval_race") > 0) bbTarget = Math.Max(bbTarget, g.Nations["GBR"].Navy[(int)ShipType.BB] * 0.6);
                double bbCost = Economy.BuildCost(g, n.Tag, "bb");
                bool flush = n.Treasury > bbCost * 3 && a.Net > 0;
                if (n.Navy[(int)ShipType.BB] + bbQueued < bbTarget && (flush || war) && bbQueued < 3) Economy.QueueBuild(g, n.Tag, "bb");
                if (n.Navy[(int)ShipType.CR] < n.Navy[(int)ShipType.BB] * 1.5 && n.Treasury > Economy.BuildCost(g, n.Tag, "cr") * 4 && !n.Production.Any(p => p.Kind == "cr"))
                    Economy.QueueBuild(g, n.Tag, "cr");
                if (war && n.HasTech("submarines") && Q.SideNavalPower(g, Q.EnemiesOf(g, n.Tag)) > Q.NavalPower(g, n.Tag) && n.Navy[(int)ShipType.SUB] < 120)
                    for (int k = 0; k < 3; k++) Economy.QueueBuild(g, n.Tag, "sub");
            }
            // air
            int divs = units.Count;
            int Wings(AirType t, string k) => n.Air[(int)t] + n.Production.Count(p => p.Kind == k);
            if (n.HasTech("fighters") && Wings(AirType.FTR, "ftr") < divs * 0.3) Economy.QueueBuild(g, n.Tag, "ftr");
            if (n.HasTech("bombers") && Wings(AirType.BMB, "bmb") < divs * 0.12) Economy.QueueBuild(g, n.Tag, "bmb");
            if (n.HasTech("aerial_recon") && Wings(AirType.RCN, "rcn") < Math.Max(1, divs / 25)) Economy.QueueBuild(g, n.Tag, "rcn");
            if (n.HasTech("seaplanes") && n.Major && n.Navy[(int)ShipType.BB] > 3 && Wings(AirType.NAV, "nav") < 2) Economy.QueueBuild(g, n.Tag, "nav");
            if (n.HasTech("air_transport") && war && Wings(AirType.TRN, "trn") < 1) Economy.QueueBuild(g, n.Tag, "trn");
            // troopships for an empire or an island power
            bool overseas = Q.Owned(g, n.Tag).Any(p => p.Controller == n.Tag && !p.Cores.Contains(n.Tag)) || g.Provinces[Math.Max(1, n.Capital)].Coastal;
            int tr = n.Navy[(int)ShipType.TR] + n.Production.Count(p => p.Kind == "tr");
            if (overseas && n.Major && tr < Math.Min(30, 4 + divs / 6) && n.Treasury > Economy.BuildCost(g, n.Tag, "tr") * 5) Economy.QueueBuild(g, n.Tag, "tr");
        }

        static void Construction(GameState g, Nation n, double reserve)
        {
            var owned = Q.Owned(g, n.Tag).Where(p => p.Controller == n.Tag).ToList();
            bool rich = n.Last.MilitaryCapacity > 30e6 * Economy.Cpi(g);
            int guard = 0;
            while (n.Treasury > reserve && guard++ < 4)
            {
                double r = Rand.Next(g);
                var kind = rich ? (r < 0.6 ? ConstructionKind.Factory : ConstructionKind.Develop) : (r < 0.75 ? ConstructionKind.Develop : ConstructionKind.Factory);
                // best value: development where many people live at low productivity; factories where development is high
                var cands = owned.Where(p => p.Cores.Contains(n.Tag) && Economy.CanConstruct(g, n.Tag, p.Id, kind) == null)
                    .OrderByDescending(p => (kind == ConstructionKind.Develop ? p.Pop / 1e6 * (11 - p.Dev) : p.Dev * 2 + p.Pop / 2e6) + Rand.Next(g) * 2)
                    .ToList();
                var pick = cands.FirstOrDefault();
                if (pick == null) break;
                if (Economy.ConstructionCost(g, n.Tag, pick.Id, kind) > (n.Treasury - reserve)) break;
                if (!Economy.QueueConstruction(g, n.Tag, pick.Id, kind)) break;
            }
        }

        /// <summary>Lay railways from the capital to the most valuable unconnected provinces, and upgrade busy roads.</summary>
        static void Railways(GameState g, Nation n, double reserve)
        {
            if (n.RoadProjects.Count > 6 || n.Capital <= 0 || g.Provinces[n.Capital].Controller != n.Tag) return;
            double budget = (n.Treasury - reserve) * 0.5;
            if (budget <= 0) return;
            bool HasRail(Province p) => g.RoadsOf[p.Id].Any(ei => g.Roads[ei].Rail > 0);
            var cands = Q.Owned(g, n.Tag).Where(p => p.Controller == n.Tag && p.Id != n.Capital && p.Cores.Contains(n.Tag) && p.Dev >= 3 && !HasRail(p))
                .OrderByDescending(p => p.Pop * p.Dev + p.Ind * 2e6).Take(3).ToList();
            foreach (var p in cands)
            {
                // connect to the nearest province that already has rail (or to the capital)
                var hub = Q.Owned(g, n.Tag).Where(q => q.Controller == n.Tag && (HasRail(q) || q.Id == n.Capital) && q.Id != p.Id)
                    .OrderBy(q => Q.WrapDist(p, q)).FirstOrDefault();
                if (hub == null) continue;
                var quote = Roads.Quote(g, n.Tag, hub.Id, p.Id, 1, true);
                if (quote.Error != null || quote.Cost > budget) continue;
                Roads.Build(g, n.Tag, hub.Id, p.Id, 1, true);
                budget -= quote.Cost;
            }
            // roads: every developed province should have a proper road to the network
            foreach (var p in Q.Owned(g, n.Tag).Where(p => p.Controller == n.Tag && p.Dev >= 5 && p.Cores.Contains(n.Tag)).OrderByDescending(p => p.Pop).Take(4))
            {
                int best = g.RoadsOf[p.Id].Select(ei => (int)g.Roads[ei].Road).DefaultIfEmpty(0).Max();
                if (best >= 2 || budget <= 0) continue;
                int nb = g.RoadsOf[p.Id].Select(ei => g.Roads[ei].Other(p.Id)).Where(x => g.Provinces[x].Owner == n.Tag && g.Provinces[x].Controller == n.Tag)
                    .OrderByDescending(x => g.Provinces[x].Pop).FirstOrDefault();
                if (nb == 0) continue;
                var quote = Roads.Quote(g, n.Tag, p.Id, nb, 2, false);
                if (quote.Error != null || quote.Cost > budget) continue;
                Roads.Build(g, n.Tag, p.Id, nb, 2, false);
                budget -= quote.Cost;
            }
        }

        // ------------------------------------------------------------------ diplomacy

        static double StrengthOfSide(GameState g, IEnumerable<string> tags) =>
            tags.Sum(t => Q.ArmyStrength(g, t) + g.Nations[t].Last.MilitaryCapacity / (350_000 * Economy.Cpi(g)) * 0.5);

        static HashSet<string> DefendersOf(GameState g, string target)
        {
            var s = new HashSet<string> { target };
            var f = Q.FactionOf(g, target);
            if (f != null) foreach (var m in f.Members) s.Add(m);
            foreach (var o in g.Nations.Values) if (o.Alive && o.Guarantees.Contains(target)) s.Add(o.Tag);
            return s;
        }

        static HashSet<string> NeighboursOf(GameState g, string tag)
        {
            var s = new HashSet<string>();
            foreach (var p in Q.Owned(g, tag))
                foreach (int ei in g.RoadsOf[p.Id])
                {
                    string o = g.Provinces[g.Roads[ei].Other(p.Id)].Owner;
                    if (o != tag) s.Add(o);
                }
            return s;
        }

        static void Diplomacy_(GameState g, Nation n)
        {
            bool war = Q.IsAtWar(g, n.Tag);
            if (war || Negotiation.DirectsForeignPolicy(n)) return;
            int y = g.Date.Y;
            bool radical = n.Gov == Gov.Fascist || n.Gov == Gov.Communist;
            if (y < 1901 || n.WarSupport < 40) return;
            if (g.HistoricalAI && y < 1920 && !radical) return;
            if (g.HistoricalAI && n.Major) return; // the great powers follow the historical script
            if (n.JustifyTarget != null) return;
            var targets = NeighboursOf(g, n.Tag).Where(t => g.Nations.TryGetValue(t, out var tn) && tn.Alive && t != g.Player).ToList();
            foreach (var t in Rand.Shuffle(g, targets))
            {
                var tn = g.Nations[t];
                if (Q.AtWar(g, n.Tag, t) || Q.IsAtWar(g, t)) continue;
                if (n.Faction != null && n.Faction == tn.Faction) continue;
                var defs = DefendersOf(g, t);
                if (defs.Contains(n.Tag)) continue;
                double ratio = StrengthOfSide(g, new[] { n.Tag }) / Math.Max(1, StrengthOfSide(g, defs));
                bool historicalLock = g.HistoricalAI && (tn.Major || defs.Any(x => g.Nations[x].Major)) && !radical;
                if (historicalLock) continue;
                bool claims = Diplomacy.HasClaimOn(g, n.Tag, t);
                if (Diplomacy.Check(g, n.Tag, t, DiploAction.War) != null && Diplomacy.IsJustified(g, n.Tag, t)) continue;
                if (g.HistoricalAI && !claims && !radical && !n.Wargoals.Contains(t)) continue;
                double appetite = n.Aggression * (n.Gov == Gov.Fascist ? 1.6 : 1) * (claims ? 1.5 : 0.6);
                if (ratio > 2.2 && Rand.Next(g) < appetite * 0.05)
                {
                    if (Diplomacy.IsJustified(g, n.Tag, t)) { if (Diplomacy.Check(g, n.Tag, t, DiploAction.War) == null) Diplomacy.DeclareWar(g, n.Tag, t); }
                    else if (Diplomacy.Check(g, n.Tag, t, DiploAction.Justify) == null) Diplomacy.Do(g, n.Tag, t, DiploAction.Justify);
                    break;
                }
            }
        }

        // ------------------------------------------------------------------ peace

        /// <summary>
        /// Computer-only wars end on the historical pattern (a clear winner dictates terms; a stalemate ends in a white
        /// peace), signed as treaties. Wars involving the player end only through proposals (see Negotiation).
        /// </summary>
        public static void Peace(GameState g)
        {
            int now = g.Now;
            foreach (var war in g.Wars.ToList())
            {
                if (!g.Wars.Contains(war)) continue;
                if (Q.SideOf(war, g.Player) != '\0') continue;
                if (war.Total) continue;
                if (war.Goal != null && war.Goal.EventOnWin != null && war.Goal.Provinces.All(p => war.Attackers.Contains(g.Provinces[p].Controller))) continue;
                int months = now - war.Started;
                if (months < 10) continue;
                double score = Diplomacy.WarScore(g, war);
                // a scripted war the attackers are winning ends in its own settlement (or the powers' mediation)
                if (war.Goal != null && war.Goal.EventOnWin != null && !war.Goal.Fired && score > 0 && (war.Goal.MediateAfter == 0 || months < war.Goal.MediateAfter + 6)) continue;
                string aLead = Diplomacy.SideLeader(g, war, 'A'), dLead = Diplomacy.SideLeader(g, war, 'D');
                string loserLead = score > 0 ? dLead : aLead, winnerLead = score > 0 ? aLead : dLead;
                double loserWe = g.Nations.TryGetValue(loserLead, out var ln) ? ln.WarExhaustion : 0;
                if (Math.Abs(score) >= 45 || (months >= 18 && Math.Abs(score) >= 25 && loserWe >= 15))
                {
                    var items = new List<DealItem> { new DealItem { Kind = DealKind.WhitePeace, Giver = loserLead, Receiver = winnerLead } };
                    items.AddRange(Negotiation.Demands(g, war, loserLead, winnerLead, harsh: false));
                    var p = new Proposal { From = loserLead, To = winnerLead, Type = ProposalType.Peace, Items = items };
                    p.Items = p.Items.Where(i => Negotiation.CheckItem(g, p, i) == null).ToList();
                    if (Negotiation.Evaluate(g, p, loserLead).Accept || months > 36 || loserWe >= 25) Negotiation.Sign(g, p);
                }
                else if ((months >= 24 && Math.Abs(score) < 25) || months >= 48)
                    Negotiation.Sign(g, new Proposal { From = dLead, To = aLead, Type = ProposalType.Peace, Items = { new DealItem { Kind = DealKind.WhitePeace, Giver = dLead, Receiver = aLead } } });
            }
        }

        // ------------------------------------------------------------------ military

        static Dictionary<int, List<Unit>> StacksByProvince(IEnumerable<Unit> units)
        {
            var m = new Dictionary<int, List<Unit>>();
            foreach (var u in units)
            {
                if (u.Transit != null) continue;
                if (!m.TryGetValue(u.Prov, out var l)) m[u.Prov] = l = new List<Unit>();
                l.Add(u);
            }
            return m;
        }

        static IEnumerable<int> Links(GameState g, int prov) => g.RoadsOf[prov].Select(ei => g.Roads[ei]).Where(e => !e.Ferry).Select(e => e.Other(prov));

        /// <summary>Days to reach `to` from `from` along one link, or infinity if impassable.</summary>
        static double StepDays(GameState g, Unit u, int from, int to)
        {
            var e = Roads.Edge(g, from, to);
            if (e == null) return double.PositiveInfinity;
            char mode = Roads.Mode(g, u.Owner, e, from, to);
            return mode == '\0' ? double.PositiveInfinity : Roads.EdgeDays(g, u, e, mode, u.EdgeKm);
        }

        /// <summary>Multi-source travel time field (days) from a set of provinces, walking roads backwards.</summary>
        static Dictionary<int, (double days, int src)> DaysField(GameState g, string tag, IEnumerable<int> sources, double maxDays)
        {
            var probe = new Unit { Owner = tag, Type = UnitType.Inf };
            var dist = new Dictionary<int, (double, int)>();
            var pq = new SortedSet<(double, int)>();
            foreach (int s in sources) { dist[s] = (0, s); pq.Add((0, s)); }
            while (pq.Count > 0)
            {
                var (d, id) = pq.Min;
                pq.Remove(pq.Min);
                if (d > dist[id].Item1 || d > maxDays) continue;
                foreach (int ei in g.RoadsOf[id])
                {
                    var e = g.Roads[ei];
                    int nb = e.Other(id);
                    if (Q.CanEnter(g, tag, g.Provinces[nb]) != 'm') continue;
                    char mode = Roads.Mode(g, tag, e, nb, id);
                    if (mode == '\0') continue;
                    double nd = d + Roads.EdgeDays(g, probe, e, mode);
                    if (dist.TryGetValue(nb, out var old) && old.Item1 <= nd) continue;
                    if (dist.ContainsKey(nb)) pq.Remove((old.Item1, nb));
                    dist[nb] = (nd, dist[id].Item2);
                    pq.Add((nd, nb));
                }
            }
            return dist;
        }

        /// <summary>The computer's generals: attack where the odds are good, reinforce threatened fronts, dig in, or deploy in peace.</summary>
        public static void Military(GameState g, Nation n)
        {
            string tag = n.Tag;
            var enemies = Q.EnemiesOf(g, tag);
            // at war with the player: the front against the player is run as a battle plan (the same plans the player
            // uses); its divisions are left to the plan by everything below
            BattlePlans.AiReview(g, n);
            var units = Q.UnitsOf(g, tag).Where(u => u.Transit == null && u.Plan == 0).ToList();
            if (units.Count == 0) return;

            if (enemies.Count > 0)
            {
                // re-plan marches between provinces (not divisions already committed to a battle)
                foreach (var u in units)
                    if (u.EdgeKm <= 0 && u.Battle == 0 && u.Path.Count > 0) { u.Path.Clear(); u.Stance = Stance.Idle; }
                Attack(g, n, enemies);
                // redeploying reserves is the costly part: every other review
                if ((g.Day / 3 + tag[0]) % 2 == 0) Reinforce(g, n, enemies);
                // divisions holding the line dig in
                foreach (var u in units)
                {
                    if (u.Path.Count > 0 || u.Battle != 0 || u.Stance == Stance.Entrench || !g.Units.ContainsKey(u.Id)) continue;
                    if (Links(g, u.Prov).Any(x => enemies.Contains(g.Provinces[x].Controller))) Sim.Military.SetStance(g, new List<Unit> { u }, Stance.Entrench);
                }
                return;
            }
            PeaceDeployment(g, n);
        }

        static void Attack(GameState g, Nation n, HashSet<string> enemies)
        {
            string tag = n.Tag;
            double threshold = 1.05 + (1 - n.Aggression) * 0.35;
            // the Phoney War: behind the Maginot Line the Allies wait, retaking only their own or their friends' ground
            bool sitzkrieg = n.GetFlag("sitzkrieg") > g.Now;
            var stacks = StacksByProvince(Q.UnitsOf(g, tag).Where(u => u.Plan == 0));
            var targets = new Dictionary<int, List<int>>();
            foreach (var kv in stacks)
                foreach (int nb in Links(g, kv.Key))
                {
                    var q = g.Provinces[nb];
                    bool hostileUnits = Q.HostileUnitsIn(g, tag, nb).Count > 0;
                    if (!Q.AtWar(g, tag, q.Controller) && !hostileUnits) continue;
                    if (sitzkrieg && !Q.Friendly(g, tag, q.Owner) && q.Owner != tag) continue;
                    // holding the line against one enemy only (Japan in China between Wuhan and Ichi-Go): no offensives into its land
                    if (n.GetFlag("hold:" + q.Owner) > g.Now) continue;
                    if (!targets.TryGetValue(nb, out var l)) targets[nb] = l = new List<int>();
                    l.Add(kv.Key);
                }
            foreach (int tgt in targets.Keys.OrderByDescending(t => g.Provinces[t].Vp + (Rand.Next(g) - 0.5) * 3).ToList())
            {
                var defenders = Q.HostileUnitsIn(g, tag, tgt);
                var avail = new List<Unit>();
                foreach (int f in targets[tgt])
                {
                    var here = Q.UnitsIn(g, f).Where(u => u.Owner == tag && u.Transit == null && u.Path.Count == 0 && u.Battle == 0 && !double.IsInfinity(StepDays(g, u, f, tgt))).ToList();
                    bool exposed = Links(g, f).Any(x => x != tgt && Q.HostileUnitsIn(g, tag, x).Count > 0);
                    if (exposed) here = here.OrderBy(u => u.Str).Skip(1).ToList();
                    // never strip the capital bare
                    if (f == n.Capital) here = here.OrderBy(u => u.Str).Skip(Math.Max(1, Q.UnitsIn(g, f).Count(u => u.Owner == tag) / 2)).ToList();
                    avail.AddRange(here);
                }
                if (avail.Count == 0) continue;
                if (defenders.Count == 0)
                {
                    if (!Q.AtWar(g, tag, g.Provinces[tgt].Controller)) continue;
                    var u = avail.OrderBy(x => x.Str).First();
                    Sim.Military.MoveUnits(g, new List<Unit> { u }, tgt);
                    continue;
                }
                avail = avail.OrderByDescending(u => u.Str * UnitData.Land[u.Type].Atk).ToList();
                int cap = Math.Min(Sim.Military.StackLimit(g, g.Provinces[tgt]), Math.Max(6, defenders.Count * 2 + 2));
                if (avail.Count > cap) avail = avail.Take(cap).ToList();
                // a battle already under way there: throw in what can reach it
                bool underway = g.Battles.Any(b => b.Prov == tgt && b.Attacker == tag);
                var prev = Sim.Military.Preview(g, avail, tgt);
                if (prev.Ratio >= threshold || (underway && prev.Ratio >= threshold * 0.7))
                    foreach (var grp in avail.GroupBy(u => u.Prov).ToList()) Sim.Military.MoveUnits(g, grp.ToList(), tgt);
            }
        }

        static void Reinforce(GameState g, Nation n, HashSet<string> enemies)
        {
            string tag = n.Tag;
            var units = Q.UnitsOf(g, tag).Where(u => u.Transit == null && u.Battle == 0 && u.Path.Count == 0 && u.Plan == 0).ToList();
            var desired = new Dictionary<int, int>();
            for (int i = 1; i < g.Provinces.Length; i++)
            {
                var p = g.Provinces[i];
                if (!Q.Friendly(g, tag, p.Controller) || enemies.Contains(p.Controller)) continue;
                if (p.Controller != tag && p.Owner != tag) continue;
                double threat = 0;
                foreach (int nb in Links(g, i))
                    if (enemies.Contains(g.Provinces[nb].Controller)) threat += 1 + 0.7 * Q.HostileUnitsIn(g, tag, nb).Count;
                if (threat > 0) desired[i] = Math.Max(1, Math.Min(Sim.Military.StackLimit(g, p), (int)Math.Round(1 + threat * 0.6)));
            }
            // no land front: perhaps a landing, and in any case no division left to starve in over-crowded billets
            if (desired.Count == 0) NavalLanding(g, n, enemies);
            Concentrate(g, tag, enemies, desired);

            // divisions already marching there count towards a front's garrison, those leaving it do not
            var bound = new Dictionary<int, int>();
            foreach (var x in Q.UnitsOf(g, tag))
                if (x.Transit == null) { int dest = x.Path.Count > 0 ? x.Path[x.Path.Count - 1] : x.Prov; bound.TryGetValue(dest, out int c); bound[dest] = c + 1; }
            int Mine(int prov) => bound.TryGetValue(prov, out int c) ? c : 0;
            var deficit = desired.ToDictionary(kv => kv.Key, kv => kv.Value - Mine(kv.Key));
            int capitalGuard = Math.Min(3, (int)Math.Ceiling(units.Count * 0.08));
            var movable = new List<Unit>();
            var kept = new Dictionary<int, int>();
            foreach (var u in units)
            {
                kept.TryGetValue(u.Prov, out int k);
                int keep = desired.TryGetValue(u.Prov, out int want) ? want : u.Prov == n.Capital ? capitalGuard : 0;
                if (k < keep) kept[u.Prov] = k + 1;
                else movable.Add(u);
            }
            if (movable.Count == 0) return;
            // assign in up to three rounds, each time only to fronts still short of troops
            for (int round = 0; round < 3 && movable.Count > 0; round++)
            {
                var open = deficit.Where(kv => kv.Value > 0).Select(kv => kv.Key).ToList();
                if (open.Count == 0) break;
                var field = DaysField(g, tag, open, 120);
                var next = new List<Unit>();
                foreach (var u in movable.OrderBy(u => field.TryGetValue(u.Prov, out var f) ? f.days : double.MaxValue))
                {
                    if (!field.TryGetValue(u.Prov, out var f)) continue;
                    int front = f.src;
                    if (deficit[front] <= 0) { next.Add(u); continue; }
                    if (front == u.Prov) continue;
                    var r = Sim.Military.MoveUnits(g, new List<Unit> { u }, front);
                    if (r.Reason == null || r.Moved) deficit[front]--;
                }
                movable = next;
            }
            // what is left over in an over-crowded province falls back to billets nearby rather than starve in the crush
            foreach (var grp in movable.GroupBy(u => u.Prov).ToList())
            {
                var p = g.Provinces[grp.Key];
                int over = Mine(grp.Key) - Sim.Military.StackLimit(g, p);
                if (over <= 0) continue;
                // the nearest billets behind the line, up to three marches back
                var rooms = new List<int>();
                var seen = new HashSet<int> { grp.Key };
                var ring = new List<int> { grp.Key };
                for (int depth = 0; depth < 3 && rooms.Count < 4; depth++)
                {
                    var nextRing = new List<int>();
                    foreach (int r in ring)
                        foreach (int x in Links(g, r))
                            if (seen.Add(x) && g.Provinces[x].Controller == tag) { nextRing.Add(x); if (!desired.ContainsKey(x)) rooms.Add(x); }
                    ring = nextRing;
                }
                foreach (var u in grp.Take(over))
                {
                    int room = rooms.Where(x => Mine(x) < Sim.Military.StackLimit(g, g.Provinces[x]) - 2).OrderBy(x => Mine(x)).FirstOrDefault();
                    if (room == 0) break;
                    if (Sim.Military.MoveUnits(g, new List<Unit> { u }, room).Moved) { bound[room] = Mine(room) + 1; bound[grp.Key]--; }
                }
            }
        }

        /// <summary>Mass troops opposite objectives worth a siege: war goals, capitals and fortresses.</summary>
        static void Concentrate(GameState g, string tag, HashSet<string> enemies, Dictionary<int, int> desired)
        {
            var goals = new HashSet<int>();
            foreach (var w in Q.WarsOf(g, tag)) if (w.Goal != null && Q.SideOf(w, tag) == 'A') foreach (int p in w.Goal.Provinces) goals.Add(p);
            foreach (var e in enemies) if (g.Nations.TryGetValue(e, out var en) && en.Capital > 0) goals.Add(en.Capital);
            // Schwerpunkt: an army that outnumbers the enemy along its front masses opposite his weakest sectors
            var weak = WeakPoints(g, tag, enemies);
            foreach (int w in weak) goals.Add(w);
            foreach (int tgt in goals)
            {
                var q = g.Provinces[tgt];
                if (!enemies.Contains(q.Controller) && Q.HostileUnitsIn(g, tag, tgt).Count == 0) continue;
                int stage = Links(g, tgt).Where(x => desired.ContainsKey(x) && g.Provinces[x].Controller == tag)
                    .OrderByDescending(x => Sim.Military.StackLimit(g, g.Provinces[x])).FirstOrDefault();
                if (stage == 0) continue;
                int defenders = Q.HostileUnitsIn(g, tag, tgt).Count;
                int need = weak.Contains(tgt) ? int.MaxValue : (int)Math.Ceiling(defenders * (1.6 + 0.3 * q.Fort)) + 1;
                desired[stage] = Math.Max(desired[stage], Math.Min(Sim.Military.StackLimit(g, g.Provinces[stage]), need));
            }
        }

        /// <summary>
        /// The enemy border provinces where an offensive has the best chance (few defenders, no forts, open ground), when
        /// our army along the front outnumbers his: one sector per sixty divisions, at most four.
        /// </summary>
        static HashSet<int> WeakPoints(GameState g, string tag, HashSet<string> enemies)
        {
            var result = new HashSet<int>();
            var n = g.Nations[tag];
            if (n.GetFlag("sitzkrieg") > g.Now) return result;
            var front = new Dictionary<int, double>();
            int ours = 0;
            for (int i = 1; i < g.Provinces.Length; i++)
            {
                if (g.Provinces[i].Controller != tag) continue;
                bool contact = false;
                foreach (int nb in Links(g, i))
                {
                    var q = g.Provinces[nb];
                    if (!enemies.Contains(q.Controller) || front.ContainsKey(nb)) { contact |= front.ContainsKey(nb); continue; }
                    contact = true;
                    int def = Q.HostileUnitsIn(g, tag, nb).Count;
                    front[nb] = (def + 1) * (1 + q.Fort * 0.3) * UnitData.TerrainDef[q.Terrain] * (Sim.Military.Urban(q) ? 1.25 : 1);
                }
                if (contact) ours += Q.UnitsIn(g, i).Count(u => u.Owner == tag);
            }
            int theirs = front.Keys.Sum(x => Q.HostileUnitsIn(g, tag, x).Count);
            if (front.Count == 0 || ours < theirs * 1.1) return result;
            int k = Math.Max(1, Math.Min(4, Q.UnitsOf(g, tag).Count() / 60));
            foreach (var kv in front.OrderBy(kv => kv.Value).Take(k)) result.Add(kv.Key);
            return result;
        }

        static void NavalLanding(GameState g, Nation n, HashSet<string> enemies)
        {
            string tag = n.Tag;
            if (n.GetFlag("sitzkrieg") > g.Now || Rand.Next(g) > 0.2 || Q.NavalPower(g, tag) < Q.SideNavalPower(g, enemies) * 1.2) return;
            var coastal = StacksByProvince(Q.UnitsOf(g, tag).Where(u => u.Transit == null && u.Path.Count == 0 && u.Plan == 0)).Where(kv => g.Provinces[kv.Key].Coastal).ToList();
            if (coastal.Count == 0) return;
            var (from, stack) = coastal.OrderByDescending(kv => kv.Value.Count).Select(kv => (kv.Key, kv.Value)).First();
            var cands = g.Provinces.Where(p => p != null && p.Id > 0 && p.Coastal && enemies.Contains(p.Controller) && Q.HostileUnitsIn(g, tag, p.Id).Count == 0 && Sim.Military.CanTransport(g, tag, from, p.Id) == null)
                .OrderBy(p => Q.HostileUnitsIn(g, tag, p.Id).Count - p.Vp * 0.1).ToList();
            if (cands.Count == 0) return;
            var send = stack.Take(Math.Min(6, Math.Max(1, stack.Count - 1))).ToList();
            if (stack.Count > 1 || from != n.Capital) Sim.Military.OrderTransport(g, send, cands[0].Id);
        }

        /// <summary>Peacetime: every few turns, spread the army along threatened borders (by road and rail).</summary>
        static void PeaceDeployment(GameState g, Nation n)
        {
            string tag = n.Tag;
            if (g.Turn % 3 != tag[0] % 3) return;
            var weights = new Dictionary<int, double>();
            foreach (var p in Q.Owned(g, tag))
            {
                if (p.Controller != tag) continue;
                double w = p.Id == n.Capital ? 1.5 : 0;
                foreach (int nb in Links(g, p.Id))
                {
                    string o = g.Provinces[nb].Owner;
                    if (o == tag) continue;
                    double rel = Relations.Get(g, tag, o);
                    bool major = g.Nations.TryGetValue(o, out var on) && on.Major;
                    w += (rel < -20 ? 1.5 : rel < 20 ? 0.5 : 0.1) * (major ? 1.5 : 0.7);
                }
                if (w > 0) weights[p.Id] = w;
            }
            if (weights.Count == 0) return;
            double total = weights.Values.Sum();
            var all = Q.UnitsOf(g, tag).Where(u => u.Transit == null && u.Plan == 0).ToList();
            var want = weights.ToDictionary(kv => kv.Key, kv => (int)Math.Floor(kv.Value / total * all.Count));
            var have = StacksByProvince(all);
            var surplus = new List<Unit>();
            foreach (var kv in have)
            {
                want.TryGetValue(kv.Key, out int w);
                if (kv.Value.Count > w + 1) surplus.AddRange(kv.Value.Where(u => u.Path.Count == 0).Skip(w));
            }
            int HaveAt(int p) => have.TryGetValue(p, out var l) ? l.Count : 0;
            foreach (var u in Rand.Shuffle(g, surplus).Take(8))
            {
                int target = want.Where(kv => HaveAt(kv.Key) < kv.Value).OrderBy(kv => Q.WrapDist(g.Provinces[u.Prov], g.Provinces[kv.Key])).Select(kv => kv.Key).FirstOrDefault();
                if (target == 0) break;
                var r = Sim.Military.MoveUnits(g, new List<Unit> { u }, target);
                if (!r.Moved && r.Reason != null) continue;
                if (!have.TryGetValue(target, out var l)) have[target] = l = new List<Unit>();
                l.Add(u);
            }
        }
    }
}
