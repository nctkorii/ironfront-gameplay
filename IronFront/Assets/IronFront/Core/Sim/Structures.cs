using System;
using System.Collections.Generic;
using System.Linq;
using IronFront.Core.Data;
using IronFront.Core.Util;

namespace IronFront.Core.Sim
{
    /// <summary>What a placed building does once it stands.</summary>
    public enum StructureEffect { Factory, HeavyWorks, Develop, Fort, Port, Airfield, Camp, Depot, Power, Refinery, Radar, RailYard, Warehouse, Battery }

    public sealed class StructureDef
    {
        public string Id, Name, Category, Desc;
        public StructureEffect Effect;
        /// <summary>1900 dollars for the structures without a level (the others follow the level's construction cost).</summary>
        public double BaseCost;
        public int Months;
        /// <summary>Built by clicking the town itself (it enlarges the town) rather than placed in the countryside.</summary>
        public bool City;
        /// <summary>Must stand on the shore.</summary>
        public bool Coast;
        /// <summary>Needs flat ground (runways).</summary>
        public bool Flat;
        public string Tech;
        public int Year;
        public Resource[] Needs;
    }

    /// <summary>
    /// Build mode: buildings placed where the player wants them within a province. Those that raise a level (factories,
    /// forts, harbours, airfields, the town's own development) cost what that level costs and add to it when finished,
    /// so the economy, the AI and the city card see them like any other construction; the others (camps, depots, power
    /// stations, refineries, radar, rail yards) bring their own effect. Placement on the map (inside the province, off the
    /// water, off steep mountainsides) is checked by the client against the rasters; the engine checks everything else.
    /// </summary>
    public static class Structures
    {
        static StructureDef D(string id, string name, string cat, StructureEffect fx, double cost, int months, string desc, bool city = false, bool coast = false, bool flat = false, string tech = null, int year = 1900, Resource[] needs = null)
            => new StructureDef { Id = id, Name = name, Category = cat, Effect = fx, BaseCost = cost, Months = months, Desc = desc, City = city, Coast = coast, Flat = flat, Tech = tech, Year = year, Needs = needs };

        public static readonly List<StructureDef> All = new List<StructureDef>
        {
            D("district", "Urban district", "City", StructureEffect.Develop, 0, BuildCosts.DevelopMonths, "Streets, tramways, schools and drains: +1 development. The town grows.", city: true),
            D("harbour", "Harbour works", "City", StructureEffect.Port, 0, BuildCosts.PortMonths, "Quays, cranes and dry docks at the town: +1 harbour level.", city: true, coast: true),
            D("light_factory", "Light industry", "Industry", StructureEffect.Factory, 0, BuildCosts.FactoryMonths, "Textile mills, workshops and assembly halls: +1 factory level."),
            D("heavy_works", "Heavy works", "Industry", StructureEffect.HeavyWorks, 0, 24, "Forges, rolling mills and engine shops: +2 factory levels. Needs development 5."),
            D("coal_mine", "Coal mine", "Industry", StructureEffect.Factory, 0, 10, "Pithead, winding gear and coke ovens: +1 factory level, cheaper where coal is found.", needs: new[] { Resource.Coal }),
            D("steel_mill", "Steel mill", "Industry", StructureEffect.Factory, 0, 18, "Blast furnaces and a Bessemer shop: +1 factory level, from local coal or iron ore.", needs: new[] { Resource.Coal, Resource.Iron }),
            D("refinery", "Oil refinery", "Industry", StructureEffect.Refinery, 9_000_000, 16, "Cracking towers and tank farms: +15,000 barrels of fuel a month.", year: 1905),
            D("power_station", "Power station", "Industry", StructureEffect.Power, 7_000_000, 14, "Turbine hall and cooling stacks: +8% output in the province (up to two).", year: 1900),
            D("camp", "Army camp", "Military", StructureEffect.Camp, 1_500_000, 6, "Huts, parade ground and ranges: +3 divisions of room, and replacements come faster."),
            D("depot", "Supply depot", "Military", StructureEffect.Depot, 1_200_000, 5, "Sheds, sidings and fuel dumps: the province becomes a source of supply."),
            D("bunker", "Bunker line", "Military", StructureEffect.Fort, 0, BuildCosts.FortMonths, "Concrete pillboxes, wire and trenches: +1 fortification level."),
            D("airfield", "Airfield", "Military", StructureEffect.Airfield, 0, BuildCosts.AirfieldMonths, "Runway, hangars and workshops: +1 airfield level. Needs level ground.", flat: true),
            D("radar", "Radar station", "Military", StructureEffect.Radar, 4_000_000, 8, "Aerial masts and a plotting room: sees ships and aircraft 400 km out.", tech: "radar"),
            D("shipyard", "Shipyard", "Naval", StructureEffect.Port, 0, 20, "Slipways and a gantry crane on the shore: +1 harbour level (level 2 builds battleships).", coast: true),
            D("battery", "Coastal battery", "Naval", StructureEffect.Battery, 2_500_000, 8, "Casemated guns covering the approaches: +1 fortification level on a coastal province.", coast: true),
            D("railyard", "Rail yard", "Infrastructure", StructureEffect.RailYard, 2_000_000, 8, "Marshalling sidings and engine sheds: +5 supply throughput and a railhead."),
            D("warehouse", "Warehouses", "Infrastructure", StructureEffect.Warehouse, 800_000, 4, "Bonded stores by the road and rail: +3 supply throughput."),
        };
        public static readonly Dictionary<string, StructureDef> ById = All.ToDictionary(d => d.Id);

        static ConstructionKind? LevelKind(StructureEffect fx) => fx switch
        {
            StructureEffect.Factory => ConstructionKind.Factory,
            StructureEffect.HeavyWorks => ConstructionKind.Factory,
            StructureEffect.Develop => ConstructionKind.Develop,
            StructureEffect.Fort => ConstructionKind.Fort,
            StructureEffect.Battery => ConstructionKind.Fort,
            StructureEffect.Port => ConstructionKind.Port,
            StructureEffect.Airfield => ConstructionKind.Airfield,
            _ => null,
        };

        public static double Cost(GameState g, string tag, int prov, StructureDef d)
        {
            var p = g.Provinces[prov];
            var lk = LevelKind(d.Effect);
            if (lk != null)
            {
                double c = Economy.ConstructionCost(g, tag, prov, lk.Value);
                return d.Id switch
                {
                    "heavy_works" => c * 2.2,
                    "coal_mine" => c * (p.Res == Resource.Coal ? 0.7 : 1),
                    "steel_mill" => c * 1.3,
                    "battery" => c * 0.8,
                    "shipyard" => c * 1.1,
                    _ => c,
                };
            }
            return d.BaseCost * Economy.Cpi(g) * (p.Cores.Contains(tag) ? 1 : 1.3);
        }

        public static int CountStanding(GameState g, int prov, string owner, StructureEffect fx)
        {
            int n = 0;
            foreach (var s in g.Structures) if (s.Prov == prov && s.Months <= 0 && s.Owner == owner && ById.TryGetValue(s.Kind, out var d) && d.Effect == fx) n++;
            return n;
        }

        public static bool Busy(GameState g, string tag) => g.Nations[tag].Constructions.Count + g.Structures.Count(s => s.Owner == tag && s.Months > 0) >= Economy.ConstructionSlots(g, tag);

        /// <summary>Why this building cannot go up in this province now (map placement aside), or null.</summary>
        public static string CanBuild(GameState g, string tag, int prov, string kind)
        {
            if (!ById.TryGetValue(kind, out var d)) return "Unknown building";
            var n = g.Nations[tag];
            var p = g.Provinces[prov];
            if (p.Owner != tag || p.Controller != tag) return "Not under your control";
            if (g.Date.Y < d.Year) return $"Not before {d.Year}";
            if (d.Tech != null && !n.HasTech(d.Tech)) return $"Requires {TechData.ById[d.Tech].Name}";
            if (d.Needs != null && !d.Needs.Contains(p.Res)) return $"Needs {string.Join(" or ", d.Needs.Select(r => r.ToString().ToLower()))} in the province";
            if (d.Coast && !p.Coastal) return "Only on the coast";
            if (Busy(g, tag)) return "All construction slots busy";
            int queuedInd = g.Structures.Where(s => s.Prov == prov && s.Months > 0 && ById[s.Kind].Effect is StructureEffect.Factory or StructureEffect.HeavyWorks).Sum(s => ById[s.Kind].Effect == StructureEffect.HeavyWorks ? 2 : 1);
            switch (d.Effect)
            {
                case StructureEffect.Factory: if (p.Ind + queuedInd + 1 > Economy.MaxFactories(p)) return $"The province can hold no more industry ({p.Ind}/{Economy.MaxFactories(p)})"; break;
                case StructureEffect.HeavyWorks:
                    if (p.Dev < 5) return "Needs development 5";
                    if (p.Ind + queuedInd + 2 > Economy.MaxFactories(p)) return $"The province can hold no more industry ({p.Ind}/{Economy.MaxFactories(p)})";
                    break;
                case StructureEffect.Develop: if (p.Dev >= 10) return "The town is fully developed"; break;
                case StructureEffect.Fort:
                case StructureEffect.Battery: if (p.Fort >= 3) return "Fortifications at their highest"; if (p.Dmz > g.Now) return "Demilitarised by treaty"; break;
                case StructureEffect.Port: if (p.Port >= Economy.MaxPort(n)) return p.Port >= 3 ? "Harbour at its largest" : "Level 3 needs Harbour Engineering"; break;
                case StructureEffect.Airfield:
                    if (Economy.MaxAirfield(n) == 0) return "Requires Powered Flight";
                    if (p.Airfield >= Economy.MaxAirfield(n)) return "Airfield at its largest for our engineers";
                    break;
                case StructureEffect.Power: if (CountStanding(g, prov, tag, StructureEffect.Power) + g.Structures.Count(s => s.Prov == prov && s.Months > 0 && s.Kind == kind) >= 2) return "Two power stations at most"; break;
                case StructureEffect.Camp: if (g.Structures.Count(s => s.Prov == prov && s.Kind == kind) >= 3) return "Three camps at most"; break;
            }
            // a level can be raised by one project at a time
            var lk = LevelKind(d.Effect);
            if (lk != null && (n.Constructions.Any(c => c.Prov == prov && c.Kind == lk) || g.Structures.Any(s => s.Prov == prov && s.Months > 0 && LevelKind(ById[s.Kind].Effect) == lk))) return "Already under construction here";
            if (n.Treasury + Economy.WarCredit(g, n) < Cost(g, tag, prov, d)) return "Needs " + Fmt.Money(Cost(g, tag, prov, d));
            return null;
        }

        public static string Place(GameState g, string tag, int prov, string kind, float x, float y, float rot)
        {
            var err = CanBuild(g, tag, prov, kind);
            if (err != null) return err;
            var d = ById[kind];
            var n = g.Nations[tag];
            // one building to a plot
            if (!d.City && g.Structures.Any(s => s.Prov == prov && Math.Abs(s.X - x) < 1.4f && Math.Abs(s.Y - y) < 1.4f)) return "Too close to another building";
            double cost = Cost(g, tag, prov, d);
            n.Treasury -= cost;
            int months = d.Months;
            var p = g.Provinces[prov];
            if (d.City) { x = p.X; y = p.Y; }
            g.Structures.Add(new Structure { Id = g.NextStructureId++, Kind = kind, Owner = tag, Prov = prov, X = x, Y = y, Rot = rot, Months = months, Total = months });
            g.Flags["mapDirty"] = 1;
            if (tag == g.Player) GameLog.Add(g, $"{d.Name} under way in {p.Name} ({Fmt.Money(cost)}, {months} months).", LogKind.Econ, prov, tag);
            return null;
        }

        /// <summary>Pull a building down: an unfinished one is abandoned (half its cost back), a standing one takes its level with it.</summary>
        public static string Demolish(GameState g, string tag, int id)
        {
            var s = g.Structures.FirstOrDefault(x => x.Id == id);
            if (s == null || s.Owner != tag) return "No such building";
            var d = ById[s.Kind];
            var p = g.Provinces[s.Prov];
            if (p.Controller != tag) return "Not under your control";
            if (s.Months > 0) g.Nations[tag].Treasury += Cost(g, tag, s.Prov, d) * 0.5 * (s.Months / Math.Max(1, s.Total));
            else
            {
                var lk = LevelKind(d.Effect);
                if (lk != null)
                {
                    for (int k = 0; k < (d.Effect == StructureEffect.HeavyWorks ? 2 : 1); k++)
                        if (Economy.CanDemolish(g, tag, s.Prov, lk.Value) == null) Economy.Demolish(g, tag, s.Prov, lk.Value);
                }
            }
            g.Structures.Remove(s);
            g.Flags["mapDirty"] = 1;
            Cache.TouchMods(g);
            return null;
        }

        /// <summary>A month's work on every building going up; those finished take effect.</summary>
        public static void Monthly(GameState g, string tag)
        {
            var m = ModsCalc.Get(g, tag);
            foreach (var s in g.Structures)
            {
                if (s.Owner != tag || s.Months <= 0) continue;
                if (g.Provinces[s.Prov].Controller != tag) continue; // work stops under occupation
                s.Months -= 1 + m.Construction;
                if (s.Months > 0) continue;
                s.Months = 0;
                var d = ById[s.Kind];
                var p = g.Provinces[s.Prov];
                switch (d.Effect)
                {
                    case StructureEffect.Factory: p.Ind++; break;
                    case StructureEffect.HeavyWorks: p.Ind += 2; break;
                    case StructureEffect.Develop: p.Dev = Math.Min(10, p.Dev + 1); break;
                    case StructureEffect.Fort:
                    case StructureEffect.Battery: p.Fort = Math.Min(3, p.Fort + 1); break;
                    case StructureEffect.Port: p.Port = Math.Min(3, p.Port + 1); break;
                    case StructureEffect.Airfield: p.Airfield = Math.Min(3, p.Airfield + 1); break;
                }
                g.Flags["mapDirty"] = 1;
                Supply.Invalidate(g);
                if (tag == g.Player) GameLog.Add(g, $"{d.Name} completed in {p.Name}.", LogKind.Econ, s.Prov, tag);
            }
            // buildings in provinces lost for good go with them
            g.Structures.RemoveAll(s => s.Owner == tag && g.Provinces[s.Prov].Owner != tag);
        }

        // ---- the effects the rest of the simulation asks for --------------------------------------------------------

        /// <summary>Extra divisions a province can feed: army camps.</summary>
        public static int StackBonus(GameState g, Province p) => g.Structures.Count == 0 ? 0 : 3 * CountStanding(g, p.Id, p.Controller, StructureEffect.Camp);

        /// <summary>Supply throughput added by rail yards and warehouses.</summary>
        public static double CapacityBonus(GameState g, Province p) => g.Structures.Count == 0 ? 0 : 5 * CountStanding(g, p.Id, p.Controller, StructureEffect.RailYard) + 3 * CountStanding(g, p.Id, p.Controller, StructureEffect.Warehouse);

        /// <summary>Does a depot (or a rail yard, which is a railhead) make this province a supply source?</summary>
        public static bool IsDepot(GameState g, Province p) => g.Structures.Count > 0 && CountStanding(g, p.Id, p.Controller, StructureEffect.Depot) > 0;
        public static bool IsRailhead(GameState g, Province p) => g.Structures.Count > 0 && CountStanding(g, p.Id, p.Controller, StructureEffect.RailYard) > 0;

        /// <summary>Output multiplier from power stations.</summary>
        public static double PowerFactor(GameState g, Province p) => g.Structures.Count == 0 ? 1 : 1 + 0.08 * Math.Min(2, CountStanding(g, p.Id, p.Owner, StructureEffect.Power));

        /// <summary>Fuel refined a month (barrels).</summary>
        public static double RefineryOil(GameState g, Province p) => g.Structures.Count == 0 ? 0 : 15_000 * CountStanding(g, p.Id, p.Owner, StructureEffect.Refinery);

        /// <summary>Faster replacements for troops resting at a camp.</summary>
        public static bool HasCamp(GameState g, Province p) => g.Structures.Count > 0 && CountStanding(g, p.Id, p.Controller, StructureEffect.Camp) > 0;

        public static bool HasRadar(GameState g, Province p, string tag) => g.Structures.Count > 0 && CountStanding(g, p.Id, tag, StructureEffect.Radar) > 0;
    }
}
