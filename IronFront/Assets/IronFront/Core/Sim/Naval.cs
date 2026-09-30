using System;
using System.Collections.Generic;
using System.Linq;
using IronFront.Core.Data;

namespace IronFront.Core.Sim
{
    /// <summary>
    /// Navies at sea. Warships are organised in fleets based in ports and sent on missions — patrolling an area,
    /// hunting enemy squadrons, escorting convoys, raiding trade, bombarding a coast or blockading a port. Fleets steam
    /// along the sea lanes, wear out at sea and return home to refit. Fleets of nations at war that find each other
    /// fight; convoys met by enemy warships lose ships and men. Armies cross the sea in troopships: they embark at a
    /// harbour (quickly) or on a beach (slowly), steam along the sea lanes (the course can be changed while at sea),
    /// may hold at sea for a while, and land — on a hostile shore as an amphibious assault.
    /// </summary>
    public static class Naval
    {
        /// <summary>Convoy speed: about 9 knots, the pace of the wartime Atlantic convoys (13–17 days to cross).</summary>
        public const double ConvoyKmPerDay = 400;
        /// <summary>Days troops can stay aboard before the crowding, the water and the sickness tell.</summary>
        public const int SeaEndurance = 20;

        // ---- harbours ------------------------------------------------------------------------------------------------

        static readonly Dictionary<string, int> NavalBases = new Dictionary<string, int>
        {
            ["London"] = 3, ["Southampton"] = 3, ["Exeter"] = 3, ["Edinburgh"] = 2, ["Glasgow"] = 3, ["Newcastle"] = 3, ["Belfast"] = 2, ["Cork"] = 2,
            ["Alexandria"] = 2, ["Bombay"] = 2, ["Halifax"] = 2, ["Cape Town"] = 2, ["Sydney"] = 2, ["Singapore"] = 2, ["Calcutta"] = 1,
            ["Kiel"] = 3, ["Bremen"] = 3, ["Hamburg"] = 3, ["Danzig"] = 2, ["Stettin"] = 2, ["Tsingtao"] = 1,
            ["Rennes"] = 3, ["Marseille"] = 3, ["Rouen"] = 2, ["Bordeaux"] = 2, ["Nantes"] = 2, ["Algiers"] = 2, ["Tunis"] = 1,
            ["Trieste"] = 3, ["Genoa"] = 3, ["Naples"] = 3, ["Bari"] = 2, ["Venice"] = 2, ["Palermo"] = 1,
            ["St. Petersburg"] = 3, ["Crimea"] = 3, ["Odessa"] = 2, ["Riga"] = 1, ["Libau"] = 2, ["Vladivostok"] = 2, ["Port Arthur"] = 2,
            ["Tokyo"] = 3, ["Hiroshima"] = 3, ["Osaka"] = 2, ["Fukuoka"] = 2,
            ["New York"] = 3, ["Philadelphia"] = 3, ["Richmond"] = 3, ["Boston"] = 2, ["San Francisco"] = 3, ["Seattle"] = 2, ["New Orleans"] = 1, ["Hawaii"] = 1,
            ["Constantinople"] = 2, ["Smyrna"] = 1, ["Amsterdam"] = 2, ["Rotterdam"] = 2, ["Antwerp"] = 2, ["Copenhagen"] = 2, ["Stockholm"] = 2,
            ["Lisbon"] = 2, ["Buenos Aires"] = 2, ["Shanghai"] = 1,
        };

        /// <summary>Troopships and requisitioned liners at hand in 1900 (the merchant marines differed enormously).</summary>
        static readonly Dictionary<string, int> Troopships = new Dictionary<string, int>
        {
            ["GBR"] = 40, ["FRA"] = 14, ["GER"] = 14, ["USA"] = 12, ["JAP"] = 10, ["ITA"] = 8, ["RUS"] = 8, ["AUH"] = 4, ["OTT"] = 4, ["SPA"] = 6,
            ["HOL"] = 6, ["NOR"] = 4, ["SWE"] = 4, ["GRE"] = 3, ["DEN"] = 2, ["POR"] = 3, ["BRA"] = 2, ["ARG"] = 2, ["CHI"] = 2, ["BEL"] = 2,
        };

        /// <summary>Harbours of 1900: the great naval bases, the commercial ports of the industrial nations, and colonial roadsteads.</summary>
        public static void InitPorts(GameState g)
        {
            for (int i = 1; i < g.Provinces.Length; i++)
            {
                var p = g.Provinces[i];
                p.Port = 0;
                if (!p.Coastal || p.SeaCell < 0 && SeaLanes.Ready) continue;
                if (NavalBases.TryGetValue(p.Name, out int lv)) { p.Port = lv; continue; }
                // a town far from its province's shore (Berlin on the Stettin lagoon) is no port
                var (hx0, hy0) = SeaLanes.Harbour(g, i);
                if (SeaLanes.Ready && Math.Sqrt(Math.Pow(Map.Projection.WrapDx(p.X, hx0), 2) + Math.Pow(hy0 - p.Y, 2)) > 18) continue;
                NationData.ByTag.TryGetValue(p.Owner, out var def);
                int tier = def?.Tech ?? 1;
                double score = p.Dev + p.Vp * 0.3 + p.Ind * 0.5 + (tier >= 2 ? 1 : 0) + Math.Min(2, p.Pop / 2e6);
                if (g.Nations.TryGetValue(p.Owner, out var n) && n.Capital == i) score += 2;
                p.Port = score >= 8.5 ? 2 : score >= 4 ? 1 : 0;
            }
        }

        public static void InitNavies(GameState g)
        {
            foreach (var n in g.Nations.Values)
            {
                if (!n.Alive) continue;
                if (n.Navy.Length < 5) n.Navy = Resize(n.Navy, 5);
                if (n.Navy[(int)ShipType.TR] == 0)
                    n.Navy[(int)ShipType.TR] = Troopships.TryGetValue(n.Tag, out int t) ? t : Q.Owned(g, n.Tag).Any(p => p.Port > 0) ? 1 : 0;
                CreateFleetsFromCounts(g, n);
            }
        }

        /// <summary>Where a fleet lies at anchor off a harbour: the open water nearest its quays.</summary>
        public static (float x, float y) Anchorage(GameState g, int prov)
        {
            var p = g.Provinces[prov];
            if (SeaLanes.Ready && p.SeaCell >= 0) return (SeaLanes.Grid.Cx(p.SeaCell), SeaLanes.Grid.Cy(p.SeaCell));
            return SeaLanes.Harbour(g, prov);
        }

        public static int[] Resize(int[] a, int len)
        {
            var r = new int[len];
            Array.Copy(a, r, Math.Min(a.Length, len));
            return r;
        }

        /// <summary>Distribute a nation's warship counts into fleets at its main harbours (used at the start and for old saves).</summary>
        public static void CreateFleetsFromCounts(GameState g, Nation n)
        {
            if (g.Fleets.Values.Any(f => f.Owner == n.Tag)) return;
            int total = n.Navy[0] + n.Navy[1] + n.Navy[2] + n.Navy[3];
            if (total <= 0) return;
            // a fleet lies at a seaport: river ports far up an estuary the sea lanes do not reach (Montreal) cannot base one
            bool Seaport(Province p)
            {
                if (!SeaLanes.Ready) return true;
                var (ax, ay) = Anchorage(g, p.Id);
                var (hx, hy) = SeaLanes.Harbour(g, p.Id);
                return SeaLanes.Dist(ax, ay, hx, hy) < 120;
            }
            var ports = Q.Owned(g, n.Tag).Where(p => p.Port > 0 && p.SeaCell >= 0 && p.Controller == n.Tag && Seaport(p))
                .OrderByDescending(p => p.Port * 100 + (p.Cores.Contains(n.Tag) ? 20 : 0) + p.Ind + p.Vp * 0.1).ToList();
            if (ports.Count == 0)
            {
                // a navy always has a home: open a harbour at the best stretch of coast
                var coast = Q.Owned(g, n.Tag).Where(p => p.SeaCell >= 0 && p.Controller == n.Tag).OrderByDescending(p => p.Dev * 10 + p.Vp + (p.Cores.Contains(n.Tag) ? 20 : 0)).FirstOrDefault();
                if (coast == null) return;
                coast.Port = Math.Max(1, coast.Port);
                ports.Add(coast);
            }
            // stations far apart: home waters first, then distant stations
            var bases = new List<Province> { ports[0] };
            foreach (var p in ports.Skip(1))
            {
                if (bases.Count >= (total >= 40 ? 3 : total >= 12 ? 2 : 1)) break;
                if (bases.All(b => Q.WrapDist(b, p) > 250)) bases.Add(p);
            }
            double[] shares = bases.Count == 3 ? new[] { 0.6, 0.25, 0.15 } : bases.Count == 2 ? new[] { 0.7, 0.3 } : new[] { 1.0 };
            var left = (int[])n.Navy.Clone();
            for (int b = 0; b < bases.Count; b++)
            {
                var f = new Fleet
                {
                    Id = g.NextFleetId++, Owner = n.Tag, Base = bases[b].Id, Mission = FleetMission.Port,
                    Name = FleetName(g, n, b, bases[b]),
                };
                for (int t = 0; t < 4; t++)
                {
                    int k = b == bases.Count - 1 ? left[t] : (int)Math.Round(n.Navy[t] * shares[b]);
                    k = Math.Min(k, left[t]);
                    f.Ships[t] = k;
                    left[t] -= k;
                }
                if (f.Ships.Sum() == 0) continue;
                var (hx, hy) = Anchorage(g, f.Base);
                f.X = hx; f.Y = hy;
                f.TX = hx; f.TY = hy;
                g.Fleets[f.Id] = f;
            }
            Sync(g, n.Tag);
        }

        static string FleetName(GameState g, Nation n, int index, Province at)
        {
            // distant stations are named for the waters they keep, not the order they were formed in
            if (index > 0 && Station(n.Tag, at.Lat, at.Lon) is string station) return station;
            switch (n.Tag)
            {
                case "GBR": return index == 0 ? "Channel Fleet" : index == 1 ? "Mediterranean Fleet" : "China Station";
                case "GER": return index == 0 ? "Hochseeflotte" : "Ostasiengeschwader";
                case "FRA": return index == 0 ? "Escadre du Nord" : "Escadre de la Méditerranée";
                case "RUS": return index == 0 ? "Baltic Fleet" : index == 1 ? "Black Sea Fleet" : "Pacific Squadron";
                case "USA": return index == 0 ? "North Atlantic Squadron" : index == 1 ? "Pacific Squadron" : "Asiatic Squadron";
                case "JAP": return index == 0 ? "Combined Fleet" : "Standing Fleet";
                case "ITA": return index == 0 ? "Squadra del Mediterraneo" : "Squadra di Riserva";
                case "AUH": return "k.u.k. Kriegsmarine";
                case "OTT": return "Ottoman Fleet";
            }
            return index == 0 ? $"{n.Adj} Fleet" : $"{at.Name} Squadron";
        }

        /// <summary>The customary name of a navy's station in these waters, or null to use the national default.</summary>
        static string Station(string tag, double lat, double lon)
        {
            bool med = lat > 30 && lat < 46 && lon > -6 && lon < 36, black = lat > 40 && lat < 48 && lon >= 27 && lon < 42;
            bool baltic = lat > 53 && lat < 66 && lon > 10 && lon < 30, farEast = lon > 100 && lon < 150 && lat > 0, pacificUs = lon < -115;
            bool northAm = lon > -100 && lon < -50 && lat > 10 && lat < 60, indies = lon > 50 && lon < 100 && lat > -10 && lat < 30, aus = lat < -10 && lon > 110;
            switch (tag)
            {
                case "GBR":
                    return med ? "Mediterranean Fleet" : northAm ? "North America and West Indies Station" : farEast ? "China Station"
                        : indies ? "East Indies Station" : aus ? "Australia Station" : lat < 0 && lon > -20 && lon < 50 ? "Cape of Good Hope Station" : null;
                case "FRA": return med ? "Escadre de la Méditerranée" : farEast ? "Division navale d'Extrême-Orient" : null;
                case "RUS": return black ? "Black Sea Fleet" : farEast ? "Pacific Squadron" : baltic ? "Baltic Fleet" : null;
                case "USA": return pacificUs ? "Pacific Squadron" : farEast ? "Asiatic Squadron" : null;
                case "GER": return farEast ? "Ostasiengeschwader" : med ? "Mittelmeerdivision" : null;
                case "ITA": return null;
            }
            return null;
        }

        /// <summary>National warship totals follow the fleets (the economy and the old strength measures read them).</summary>
        public static void Sync(GameState g, string tag)
        {
            if (!g.Nations.TryGetValue(tag, out var n)) return;
            if (n.Navy.Length < 5) n.Navy = Resize(n.Navy, 5);
            for (int t = 0; t < 4; t++) n.Navy[t] = 0;
            foreach (var f in g.Fleets.Values) if (f.Owner == tag) for (int t = 0; t < 4; t++) n.Navy[t] += f.Ships[t];
        }

        public static int ShipCount(Fleet f) => f.Ships[0] + f.Ships[1] + f.Ships[2] + f.Ships[3];

        /// <summary>Fighting power of a fleet (condition, readiness, technology and oil).</summary>
        public static double Power(GameState g, Fleet f, bool vsConvoys = false)
        {
            var m = ModsCalc.Get(g, f.Owner);
            double p = 0;
            foreach (var d in UnitData.Ships.Values)
            {
                if (d.Type == ShipType.TR) continue;
                double v = f.Ships[(int)d.Type] * (vsConvoys ? d.Power * 0.4 + d.Raid * 2 : d.Power);
                if (d.Type == ShipType.BB) v *= 1 + m.NavalBB;
                p += v;
            }
            var n = g.Nations[f.Owner];
            return p * (1 + m.Naval) * (f.Str / 100) * (0.4 + 0.6 * f.Org / 100) * (n.GetFlag("oilShortage") > 0 ? 0.7 : 1) * (1 + AdmiralBonus(f));
        }

        static double AdmiralBonus(Fleet f)
        {
            var d = Leaders.Get(f.Admiral);
            if (d == null) return 0;
            return Math.Max(1, d.Skill) * 0.03 + (d.Trait == "sea_power" ? 0.05 : d.Trait == "carrier" && f.Ships[(int)ShipType.CV] > 0 ? 0.08 : 0);
        }

        public static double Speed(Fleet f)
        {
            double s = double.MaxValue;
            foreach (var d in UnitData.Ships.Values) if (d.Type != ShipType.TR && f.Ships[(int)d.Type] > 0) s = Math.Min(s, d.Speed);
            return s == double.MaxValue ? 600 : s;
        }

        // ---- orders ---------------------------------------------------------------------------------------------------

        /// <summary>Send a fleet on a mission: to an area of sea (x, y in map pixels) or against a province.</summary>
        public static string SetMission(GameState g, string tag, int fleetId, FleetMission mission, float x, float y, int prov)
        {
            if (!g.Fleets.TryGetValue(fleetId, out var f) || f.Owner != tag) return "No such fleet";
            if (!SeaLanes.Ready) return "No sea lanes";
            if (mission == FleetMission.Raid && f.Ships[(int)ShipType.SUB] + f.Ships[(int)ShipType.CR] == 0) return "Raiding needs cruisers or submarines";
            if (mission == FleetMission.Bombard && f.Ships[(int)ShipType.BB] + f.Ships[(int)ShipType.CR] == 0) return "Bombardment needs battleships or cruisers";
            if ((mission == FleetMission.Bombard || mission == FleetMission.Blockade) && prov > 0)
            {
                var p = g.Provinces[prov];
                if (!p.Coastal) return "Not on the coast";
                (x, y) = Anchorage(g, prov);
            }
            if (mission == FleetMission.Port)
            {
                var home = g.Provinces[f.Base];
                if (home.Controller != tag && !Q.Friendly(g, tag, home.Controller)) return "The home port is lost — choose a new base";
                (x, y) = Anchorage(g, f.Base);
            }
            int from = SeaLanes.Grid.NearestWater(f.X, f.Y, 12, true);
            // straits, canals and enclosed seas (the Baltic behind the Sound) count as sea here; whether this flag may
            // pass them is the route finder's business
            int to = SeaLanes.Grid.NearestWater(x, y, 14, true);
            if (to < 0) return "That is not open sea";
            var course = SeaLanes.Course(g, tag, from, to);
            if (course == null) return "No sea route there (a canal or strait is closed to us)";
            f.Mission = mission;
            f.Target = prov;
            f.TX = x; f.TY = y;
            f.Route = SeaLanes.WithEnds(course, f.X, f.Y, x, y);
            f.Km = SeaLanes.Length(f.Route);
            f.Done = 0;
            f.Returning = false;
            return null;
        }

        /// <summary>Move a fleet's home port to another friendly harbour.</summary>
        public static string Rebase(GameState g, string tag, int fleetId, int prov)
        {
            if (!g.Fleets.TryGetValue(fleetId, out var f) || f.Owner != tag) return "No such fleet";
            var p = g.Provinces[prov];
            if (p.Port <= 0) return "No harbour there";
            if (!Q.Friendly(g, tag, p.Controller)) return "Not a friendly port";
            f.Base = prov;
            return SetMission(g, tag, fleetId, FleetMission.Port, 0, 0, 0);
        }

        public static string Split(GameState g, string tag, int fleetId, int[] ships)
        {
            if (!g.Fleets.TryGetValue(fleetId, out var f) || f.Owner != tag) return "No such fleet";
            var nf = new Fleet { Id = g.NextFleetId++, Owner = tag, Base = f.Base, X = f.X, Y = f.Y, TX = f.TX, TY = f.TY, Mission = FleetMission.Port, Str = f.Str, Org = f.Org, Name = $"{g.Provinces[f.Base].Name} Squadron" };
            for (int t = 0; t < 4 && t < ships.Length; t++)
            {
                int k = Math.Max(0, Math.Min(f.Ships[t], ships[t]));
                f.Ships[t] -= k;
                nf.Ships[t] += k;
            }
            if (ShipCount(nf) == 0) return "Choose ships to detach";
            g.Fleets[nf.Id] = nf;
            if (ShipCount(f) == 0) g.Fleets.Remove(f.Id);
            SetMission(g, tag, nf.Id, FleetMission.Port, 0, 0, 0);
            return null;
        }

        public static string MergeFleets(GameState g, string tag, int into, int other)
        {
            if (!g.Fleets.TryGetValue(into, out var a) || a.Owner != tag || !g.Fleets.TryGetValue(other, out var b) || b.Owner != tag) return "No such fleet";
            if (SeaLanes.Dist(a.X, a.Y, b.X, b.Y) > 250) return "The fleets must meet first";
            int na = ShipCount(a), nb = ShipCount(b);
            for (int t = 0; t < 5; t++) a.Ships[t] += b.Ships[t];
            a.Str = (a.Str * na + b.Str * nb) / Math.Max(1, na + nb);
            a.Org = Math.Min(a.Org, b.Org);
            g.Fleets.Remove(other);
            return null;
        }

        // ---- ships built and lost ------------------------------------------------------------------------------------------

        public static void AddShip(GameState g, string tag, ShipType t, int prov)
        {
            var n = g.Nations[tag];
            if (t == ShipType.TR) { n.Navy[(int)ShipType.TR]++; return; }
            if (prov <= 0 || g.Provinces[prov].Port <= 0) prov = Q.Owned(g, tag).Where(p => p.Port > 0 && p.Controller == tag).OrderByDescending(p => p.Port).Select(p => p.Id).FirstOrDefault();
            if (prov <= 0) return;
            var f = g.Fleets.Values.Where(x => x.Owner == tag && x.Mission == FleetMission.Port && !x.Returning)
                .OrderBy(x => SeaLanes.Dist(x.X, x.Y, SeaLanes.Harbour(g, prov).x, SeaLanes.Harbour(g, prov).y)).FirstOrDefault();
            if (f == null || SeaLanes.Dist(f.X, f.Y, SeaLanes.Harbour(g, prov).x, SeaLanes.Harbour(g, prov).y) > 400)
            {
                var (hx, hy) = Anchorage(g, prov);
                f = new Fleet { Id = g.NextFleetId++, Owner = tag, Base = prov, X = hx, Y = hy, TX = hx, TY = hy, Mission = FleetMission.Port, Name = $"{g.Provinces[prov].Name} Squadron" };
                g.Fleets[f.Id] = f;
            }
            f.Ships[(int)t]++;
            Sync(g, tag);
        }

        /// <summary>Scrap or lose ships of a class (laid-up ships in harbour go first).</summary>
        public static void RemoveShips(GameState g, string tag, ShipType t, int count)
        {
            if (!g.Nations.TryGetValue(tag, out var n)) return;
            if (t == ShipType.TR) { n.Navy[(int)ShipType.TR] = Math.Max(0, n.Navy[(int)ShipType.TR] - count); return; }
            foreach (var f in g.Fleets.Values.Where(x => x.Owner == tag).OrderBy(x => x.Mission == FleetMission.Port ? 0 : 1).ToList())
            {
                if (count <= 0) break;
                int k = Math.Min(count, f.Ships[(int)t]);
                f.Ships[(int)t] -= k;
                count -= k;
                if (ShipCount(f) == 0) g.Fleets.Remove(f.Id);
            }
            Sync(g, tag);
        }

        public static void SetShips(GameState g, string tag, ShipType t, int count)
        {
            Sync(g, tag);
            var n = g.Nations[tag];
            int have = n.Navy[(int)t];
            if (count < have) RemoveShips(g, tag, t, have - count);
        }

        // ---- the daily round -----------------------------------------------------------------------------------------------

        public static void Day(GameState g)
        {
            g.Clashes.Clear();
            if (!SeaLanes.Ready) return;
            foreach (var f in g.Fleets.Values.ToList()) Steam(g, f);
            Engagements(g);
            _blockCacheDay = -1;
        }

        static void Steam(GameState g, Fleet f)
        {
            var home = g.Provinces[f.Base];
            // a lost base: fall back on the nearest friendly harbour
            if (!Q.Friendly(g, f.Owner, home.Controller) || home.Port <= 0)
            {
                var nb = Q.Owned(g, f.Owner).Where(p => p.Port > 0 && p.Controller == f.Owner).OrderBy(p => SeaLanes.Dist(f.X, f.Y, SeaLanes.Harbour(g, p.Id).x, SeaLanes.Harbour(g, p.Id).y)).FirstOrDefault();
                if (nb == null) { if (f.Mission == FleetMission.Port) f.Mission = FleetMission.Patrol; }
                else { f.Base = nb.Id; if (f.Mission == FleetMission.Port) SetMission(g, f.Owner, f.Id, FleetMission.Port, 0, 0, 0); }
            }
            bool underway = f.Route != null && f.Done < f.Km;
            if (underway)
            {
                double sp = Speed(f) * Weather.Sea(Weather.AtSea(g, f.X, f.Y)) * (f.Returning ? 1 : 1);
                f.Done = Math.Min(f.Km, f.Done + sp);
                var (x, y) = SeaLanes.At(f.Route, f.Done);
                f.X = x; f.Y = y;
            }
            var (hx, hy) = Anchorage(g, f.Base);
            bool inPort = SeaLanes.Dist(f.X, f.Y, hx, hy) < 60 && (f.Route == null || f.Done >= f.Km) && (f.Mission == FleetMission.Port || f.Returning);
            if (inPort)
            {
                f.DaysAtSea = 0;
                f.Org = Math.Min(100, f.Org + 4);
                f.Str = Math.Min(100, f.Str + 0.8 * Math.Max(1, home.Port));
                if (f.Returning && f.Org >= 90 && f.Str >= 85)
                {
                    f.Returning = false;
                    if (f.Mission != FleetMission.Port) SetMission(g, f.Owner, f.Id, f.Mission, f.TX, f.TY, f.Target);
                }
                return;
            }
            f.DaysAtSea++;
            f.Org = Math.Max(0, f.Org - (underway ? 0.5 : 0.7));
            if (!f.Returning && (f.Org < 25 || f.Str < 45) && f.Mission != FleetMission.Port)
            {
                var mission = f.Mission;
                float tx = f.TX, ty = f.TY;
                int tg = f.Target;
                if (SetMission(g, f.Owner, f.Id, FleetMission.Port, 0, 0, 0) == null)
                {
                    f.Mission = mission; f.TX = tx; f.TY = ty; f.Target = tg;
                    f.Returning = true;
                    if (f.Owner == g.Player) GameLog.Add(g, $"The {f.Name} returns to {home.Name} to refit.", LogKind.Info, f.Base, f.Owner);
                }
            }
        }

        /// <summary>How far a fleet on its mission looks for the enemy (km).</summary>
        static double Reach(Fleet f) => f.Returning ? 120 : f.Mission switch
        {
            FleetMission.Port => 40,
            FleetMission.Patrol => f.Radius,
            FleetMission.Intercept => f.Radius * 1.2,
            FleetMission.Escort => 250,
            FleetMission.Raid => f.Radius,
            FleetMission.Blockade => 300,
            _ => 150,
        };

        static double Detect(GameState g, string tag)
        {
            var m = ModsCalc.Get(g, tag);
            return 1 + m.Recon * 0.5 + (g.Nations[tag].HasTech("radar") ? 0.35 : 0);
        }

        static void Engagements(GameState g)
        {
            var fleets = g.Fleets.Values.Where(f => ShipCount(f) > 0).ToList();
            for (int i = 0; i < fleets.Count; i++)
                for (int j = i + 1; j < fleets.Count; j++)
                {
                    var a = fleets[i];
                    var b = fleets[j];
                    if (a.Owner == b.Owner || !Q.AtWar(g, a.Owner, b.Owner)) continue;
                    if (!g.Fleets.ContainsKey(a.Id) || !g.Fleets.ContainsKey(b.Id)) continue;
                    double d = SeaLanes.Dist(a.X, a.Y, b.X, b.Y);
                    double reach = Math.Max(Reach(a), Reach(b));
                    if (d > reach) continue;
                    // finding the enemy at sea is not certain: scouting, weather, radar
                    double p = 0.28 * Weather.Sea(Weather.AtSea(g, a.X, a.Y)) * Math.Max(Detect(g, a.Owner), Detect(g, b.Owner)) * (d < 80 ? 2 : 1);
                    if (a.Mission == FleetMission.Intercept || b.Mission == FleetMission.Intercept) p *= 1.4;
                    if (Rand.Next(g) > p) continue;
                    Battle(g, a, b);
                }
        }

        static void Battle(GameState g, Fleet a, Fleet b)
        {
            double pa = Power(g, a) + 0.5, pb = Power(g, b) + 0.5;
            double r = pa / pb;
            double dmgB = Math.Min(60, 10 * Math.Pow(r, 0.8) * Rand.Range(g, 0.7, 1.3));
            double dmgA = Math.Min(60, 10 * Math.Pow(1 / r, 0.8) * Rand.Range(g, 0.7, 1.3));
            int sunkA = Sink(g, a, dmgA), sunkB = Sink(g, b, dmgB);
            a.Str = Math.Max(5, a.Str - dmgA * 0.6);
            b.Str = Math.Max(5, b.Str - dmgB * 0.6);
            a.Org = Math.Max(0, a.Org - 25);
            b.Org = Math.Max(0, b.Org - 25);
            string where = NearestCoastName(g, a.X, a.Y);
            var winner = r >= 1 ? a : b;
            var loser = r >= 1 ? b : a;
            // the beaten fleet breaks off for home
            if (g.Fleets.ContainsKey(loser.Id) && loser.Mission != FleetMission.Port)
            {
                var mission = loser.Mission;
                float tx = loser.TX, ty = loser.TY;
                if (SetMission(g, loser.Owner, loser.Id, FleetMission.Port, 0, 0, 0) == null) { loser.Mission = mission; loser.TX = tx; loser.TY = ty; loser.Returning = true; }
            }
            foreach (var w in g.Wars)
            {
                char sa = Q.SideOf(w, a.Owner), sb = Q.SideOf(w, b.Owner);
                if (sa == '\0' || sb == '\0' || sa == sb) continue;
                double swing = Math.Max(-3, Math.Min(3, (sunkB - sunkA) * 0.8)) * (sa == 'A' ? 1 : -1);
                w.BattleScore = Math.Max(-30, Math.Min(30, w.BattleScore + swing));
            }
            g.Clashes.Add(((int)a.X, (int)a.Y, 1));
            bool player = a.Owner == g.Player || b.Owner == g.Player;
            string text = $"Naval battle {where}: the {Adj(g, a.Owner)} {a.Name} ({sunkA} lost) and the {Adj(g, b.Owner)} {b.Name} ({sunkB} lost) — {(winner.Owner == a.Owner ? Adj(g, a.Owner) : Adj(g, b.Owner))} victory.";
            GameLog.Add(g, text, player ? (winner.Owner == g.Player ? LogKind.Good : LogKind.Bad) : LogKind.Battle, 0, a.Owner, b.Owner);
            Sync(g, a.Owner);
            Sync(g, b.Owner);
        }

        static string Adj(GameState g, string tag) => g.Nations.TryGetValue(tag, out var n) ? n.Adj : tag;

        /// <summary>Ships sunk for a given share of damage (the big ships last longest).</summary>
        static int Sink(GameState g, Fleet f, double dmg)
        {
            int sunk = 0;
            double share = dmg / 100 * 0.55;
            foreach (int t in new[] { 2, 1, 0, 3 })
            {
                double exp = f.Ships[t] * share * (t == 0 || t == 3 ? 0.55 : t == 2 ? 1.2 : 1);
                int k = (int)Math.Floor(exp + Rand.Next(g));
                k = Math.Min(k, f.Ships[t]);
                f.Ships[t] -= k;
                sunk += k;
            }
            if (ShipCount(f) == 0)
            {
                g.Fleets.Remove(f.Id);
                if (f.Owner == g.Player) GameLog.Add(g, $"The {f.Name} has been destroyed.", LogKind.Bad, 0, f.Owner);
            }
            return sunk;
        }

        public static string NearestCoastName(GameState g, float x, float y)
        {
            Province best = null;
            double bd = double.MaxValue;
            for (int i = 1; i < g.Provinces.Length; i++)
            {
                var p = g.Provinces[i];
                if (!p.Coastal) continue;
                double d = Math.Pow(Map.Projection.WrapDx(x, p.X), 2) + Math.Pow(p.Y - y, 2);
                if (d < bd) { bd = d; best = p; }
            }
            return best == null ? "at sea" : Math.Sqrt(bd) > 60 ? $"off {best.Name}" : $"off {best.Name}";
        }

        // ---- blockades, raiding, bombardment -------------------------------------------------------------------------------------

        static int _blockCacheDay = -1;
        static readonly Dictionary<(string, int), bool> BlockCache = new Dictionary<(string, int), bool>();

        /// <summary>Is a harbour of this nation's side under close blockade by an enemy fleet?</summary>
        public static bool PortBlockaded(GameState g, string tag, int prov)
        {
            if (_blockCacheDay != g.Day) { BlockCache.Clear(); _blockCacheDay = g.Day; }
            if (BlockCache.TryGetValue((tag, prov), out bool v)) return v;
            v = false;
            var (hx, hy) = SeaLanes.Harbour(g, prov);
            foreach (var f in g.Fleets.Values)
            {
                if (f.Mission != FleetMission.Blockade || f.Returning || f.Str < 30 || !Q.AtWar(g, f.Owner, tag)) continue;
                if (SeaLanes.Dist(f.X, f.Y, hx, hy) > 420) continue;
                // the blockade holds unless our own warships in those waters are stronger
                double theirs = Power(g, f);
                double ours = g.Fleets.Values.Where(o => (o.Owner == tag || Q.WarAllies(g, tag).Contains(o.Owner)) && SeaLanes.Dist(o.X, o.Y, hx, hy) < 600).Sum(o => Power(g, o));
                if (theirs > ours * 0.9) { v = true; break; }
            }
            BlockCache[(tag, prov)] = v;
            return v;
        }

        /// <summary>A nation is blockaded when most of its harbours are shut by enemy fleets.</summary>
        public static bool NationBlockaded(GameState g, string tag)
        {
            var ports = Q.Owned(g, tag).Where(p => p.Port > 0 && p.Controller == tag).ToList();
            if (ports.Count == 0) return false;
            int shut = ports.Count(p => PortBlockaded(g, tag, p.Id));
            return shut * 2 >= ports.Count;
        }

        /// <summary>Monthly toll of commerce raiding: share of a nation's seaborne trade lost (0..0.6).</summary>
        public static void Monthly(GameState g)
        {
            foreach (var n in Q.Alive(g).ToList())
            {
                var enemies = Q.EnemiesOf(g, n.Tag);
                double raid = 0;
                if (enemies.Count > 0)
                {
                    var ports = Q.Owned(g, n.Tag).Where(p => p.Port > 0).ToList();
                    if (ports.Count > 0)
                    {
                        foreach (var f in g.Fleets.Values)
                        {
                            if (f.Mission != FleetMission.Raid || f.Returning || !enemies.Contains(f.Owner)) continue;
                            // raiders on the shipping lanes near this nation's harbours
                            double near = ports.Min(p => SeaLanes.Dist(f.X, f.Y, SeaLanes.Harbour(g, p.Id).x, SeaLanes.Harbour(g, p.Id).y));
                            if (near > 1800) continue;
                            raid += Power(g, f, true) * (near < 700 ? 1 : 0.5);
                        }
                        double escort = g.Fleets.Values.Where(f => (f.Owner == n.Tag || Q.WarAllies(g, n.Tag).Contains(f.Owner)) && f.Mission == FleetMission.Escort).Sum(f => Power(g, f)) * (1 + ModsCalc.Get(g, n.Tag).Convoy);
                        raid = Math.Max(0, raid - escort * 0.6);
                    }
                }
                double share = Math.Min(0.6, raid / 40);
                n.Flags["raided"] = Math.Round(share, 3);
                if (share > 0.1 && n.Tag == g.Player && g.Now % 3 == 0)
                    GameLog.Add(g, $"Enemy raiders are sinking our merchantmen: {Math.Round(share * 100)}% of seaborne trade lost. Escorts would help.", LogKind.Bad, 0, n.Tag);
            }
        }

        /// <summary>Fire support from warships bombarding a coastal province (attack bonus for the side).</summary>
        public static double Bombardment(GameState g, int prov, ICollection<string> side)
        {
            var p = g.Provinces[prov];
            if (!p.Coastal) return 0;
            var (hx, hy) = SeaLanes.Harbour(g, prov);
            double pw = 0;
            foreach (var f in g.Fleets.Values)
            {
                if (f.Mission != FleetMission.Bombard || f.Returning || !side.Contains(f.Owner)) continue;
                if (f.Target != prov && SeaLanes.Dist(f.X, f.Y, hx, hy) > 150) continue;
                if (SeaLanes.Dist(f.X, f.Y, hx, hy) > 200) continue;
                pw += (f.Ships[(int)ShipType.BB] * 10 + f.Ships[(int)ShipType.CR] * 3) * f.Str / 100;
            }
            return Math.Min(0.35, pw / 120);
        }

        // ---- armies at sea ----------------------------------------------------------------------------------------------------

        /// <summary>Troopships free for new embarkations.</summary>
        public static int FreeTransports(GameState g, string tag)
        {
            var n = g.Nations[tag];
            int used = g.Units.Values.Count(u => u.Owner == tag && u.Transit != null);
            return Math.Max(0, n.Navy[(int)ShipType.TR] - used);
        }

        /// <summary>Days to get a division aboard: quick at a proper quay, slow over an open beach.</summary>
        public static double EmbarkDays(Province p) => p.Port >= 3 ? 0.5 : p.Port == 2 ? 0.75 : p.Port == 1 ? 1 : 3;
        public static double LandDays(Province p, bool hostile) => (hostile ? 1 : 0) + (p.Port >= 2 ? 0.5 : p.Port == 1 ? 0.75 : 1.5);

        /// <summary>
        /// Check a voyage for a group standing in a coastal province (or on its way to one): returns the error, and the
        /// course and days on success.
        /// </summary>
        public static string CanSail(GameState g, string tag, int from, int destProv, int destCell, int count, out float[] route, out double days)
        {
            route = null;
            days = 0;
            if (!SeaLanes.Ready) return "No sea lanes";
            var a = g.Provinces[from];
            if (a.SeaCell < 0) return "The troops must embark in a coastal province";
            if (FreeTransports(g, tag) < count)
                return $"Not enough troopships: {FreeTransports(g, tag)} free for {count} division{(count == 1 ? "" : "s")} (build troopship flotillas)";
            int toCell = destCell;
            float ex, ey;
            if (destProv > 0)
            {
                var b = g.Provinces[destProv];
                if (b.SeaCell < 0) return "The destination has no coast";
                if (Q.CanEnter(g, tag, b) == '\0') return $"We are neither at war with nor allowed into {b.Name}";
                toCell = b.SeaCell;
                (ex, ey) = SeaLanes.Harbour(g, destProv);
            }
            else
            {
                if (toCell < 0) return "That is not open sea";
                ex = SeaLanes.Grid.Cx(toCell);
                ey = SeaLanes.Grid.Cy(toCell);
            }
            var course = SeaLanes.Course(g, tag, a.SeaCell, toCell);
            if (course == null) return "No sea route (a canal or strait is closed to us, or the waters do not connect)";
            var (sx, sy) = SeaLanes.Harbour(g, from);
            route = SeaLanes.WithEnds(course, sx, sy, ex, ey);
            double km = SeaLanes.Length(route);
            days = EmbarkDays(a) + km / ConvoyKmPerDay + (destProv > 0 ? LandDays(g.Provinces[destProv], Q.CanEnter(g, tag, g.Provinces[destProv]) == 'a') : 0);
            return null;
        }

        /// <summary>Embark a group for a province or a point at sea.</summary>
        public static string Sail(GameState g, List<Unit> units, int destProv, int destCell)
        {
            if (units.Count == 0) return "No units";
            string tag = units[0].Owner;
            int from = units[0].Prov;
            var group = units.Where(u => u.Prov == from && u.Transit == null && u.Battle == 0).ToList();
            var err = CanSail(g, tag, from, destProv, destCell, group.Count, out var route, out _);
            if (err != null) return err;
            double km = SeaLanes.Length(route);
            var a = g.Provinces[from];
            foreach (var u in group)
            {
                u.Transit = new SeaTransit
                {
                    From = from, To = destProv, DestCell = destProv > 0 ? g.Provinces[destProv].SeaCell : destCell, Route = route, Km = km,
                    Wait = EmbarkDays(a) + Military.PrepDays(u.Stance),
                };
                u.Days = 0;
                u.Path.Clear();
                u.EdgeKm = 0;
                u.Entrench = 0;
                u.Battle = 0;
                u.InCity = false;
                u.After = null;
                u.Stance = Stance.March;
            }
            Cache.TouchUnits(g);
            return null;
        }

        /// <summary>Where a convoy is now (map pixels).</summary>
        public static (float x, float y) Position(SeaTransit t) => t.Route == null ? (0, 0) : SeaLanes.At(t.Route, t.Done);

        /// <summary>Change course at sea: to another province or point.</summary>
        public static string Redirect(GameState g, List<Unit> units, int destProv, int destCell)
        {
            var at = units.Where(u => u.Transit != null && u.Battle == 0).ToList();
            if (at.Count == 0) return "Not at sea";
            string tag = at[0].Owner;
            var t0 = at[0].Transit;
            var (x, y) = Position(t0);
            int cur = t0.Wait > 0 ? g.Provinces[t0.From].SeaCell : SeaLanes.Grid.NearestWater(x, y, 12, true);
            int toCell = destProv > 0 ? g.Provinces[destProv].SeaCell : destCell;
            if (toCell < 0) return destProv > 0 ? "The destination has no coast" : "That is not open sea";
            if (destProv > 0 && Q.CanEnter(g, tag, g.Provinces[destProv]) == '\0') return $"We are neither at war with nor allowed into {g.Provinces[destProv].Name}";
            var course = SeaLanes.Course(g, tag, cur, toCell);
            if (course == null) return "No sea route there";
            float ex = destProv > 0 ? SeaLanes.Harbour(g, destProv).x : SeaLanes.Grid.Cx(toCell);
            float ey = destProv > 0 ? SeaLanes.Harbour(g, destProv).y : SeaLanes.Grid.Cy(toCell);
            var route = SeaLanes.WithEnds(course, x, y, ex, ey);
            double km = SeaLanes.Length(route);
            foreach (var u in at)
            {
                var t = u.Transit;
                if (t.Wait <= 0) { t.Route = route; t.Km = km; t.Done = 0; }
                else { var (sx, sy) = SeaLanes.Harbour(g, t.From); t.Route = SeaLanes.WithEnds(course, sx, sy, ex, ey); t.Km = SeaLanes.Length(t.Route); t.Done = 0; }
                t.To = destProv;
                t.DestCell = toCell;
                t.Unload = 0;
                t.Assault = false;
            }
            Cache.TouchUnits(g);
            return null;
        }

        /// <summary>One day for every convoy: embarking, steaming, holding, interception by enemy warships, and landing.</summary>
        public static void SailDay(GameState g)
        {
            var landing = new Dictionary<string, List<Unit>>();
            foreach (var u in g.Units.Values.ToList())
            {
                var t = u.Transit;
                if (t == null || u.Battle != 0) continue;
                if (t.Wait > 0) { t.Wait -= 1; continue; }
                t.DaysAtSea++;
                if (t.DaysAtSea > SeaEndurance)
                {
                    u.Org = Math.Max(0, u.Org - 1.5);
                    u.Str -= 0.3;
                }
                if (t.Route == null) { t.Route = new[] { g.Provinces[t.From].X, g.Provinces[t.From].Y }; t.Km = 0; }
                if (t.Done < t.Km)
                {
                    var (x0, y0) = Position(t);
                    double sp = ConvoyKmPerDay * Weather.Sea(Weather.AtSea(g, x0, y0));
                    t.Done = Math.Min(t.Km, t.Done + sp);
                    Intercept(g, u);
                    if (u.Str <= 0) { KillAtSea(g, u); continue; }
                    if (t.Done < t.Km) continue;
                }
                if (t.To <= 0) continue; // holding at sea
                string key = u.Owner + ":" + t.To;
                if (!landing.TryGetValue(key, out var l)) landing[key] = l = new List<Unit>();
                l.Add(u);
            }
            foreach (var grp in landing.Values) Land(g, grp);
        }

        static void KillAtSea(GameState g, Unit u)
        {
            int f = u.Formation;
            g.Units.Remove(u.Id);
            Formations.Prune(g, f);
            var n = g.Nations[u.Owner];
            n.Navy[(int)ShipType.TR] = Math.Max(0, n.Navy[(int)ShipType.TR] - 1);
            Cache.TouchUnits(g);
            if (u.Owner == g.Player) GameLog.Add(g, $"The convoy carrying the {u.Name} has been sunk with heavy loss of life.", LogKind.Bad, 0, u.Owner);
        }

        /// <summary>Enemy warships and patrol aircraft in the convoy's waters may find it.</summary>
        static void Intercept(GameState g, Unit u)
        {
            var t = u.Transit;
            var enemies = Q.EnemiesOf(g, u.Owner);
            if (enemies.Count == 0) return;
            var (x, y) = Position(t);
            double wx = Weather.Sea(Weather.AtSea(g, x, y));
            double escort = 0;
            foreach (var f in g.Fleets.Values)
            {
                if (f.Returning || !(f.Owner == u.Owner || Q.WarAllies(g, u.Owner).Contains(f.Owner))) continue;
                if (f.Mission != FleetMission.Escort && f.Mission != FleetMission.Patrol) continue;
                if (SeaLanes.Dist(f.X, f.Y, x, y) > (f.Mission == FleetMission.Escort ? 600 : f.Radius)) continue;
                escort += Power(g, f);
            }
            escort *= 1 + ModsCalc.Get(g, u.Owner).Convoy;
            foreach (var f in g.Fleets.Values)
            {
                if (!enemies.Contains(f.Owner) || f.Returning || f.Mission == FleetMission.Port || f.Mission == FleetMission.Escort) continue;
                double d = SeaLanes.Dist(f.X, f.Y, x, y);
                if (d > Reach(f)) continue;
                double spot = Air.PatrolSpotting(g, f.Owner, x, y);
                double p = 0.16 * wx * (1 + spot) * Detect(g, f.Owner);
                if (Rand.Next(g) > p) continue;
                double atk = Power(g, f, true);
                double ratio = atk / (escort + 1.5);
                if (ratio < 0.4)
                {
                    // driven off by the escort
                    f.Org = Math.Max(0, f.Org - 10);
                    continue;
                }
                double loss = Math.Min(45, 12 * Math.Pow(ratio, 0.6) * Rand.Range(g, 0.6, 1.3));
                u.Str -= loss;
                u.Org = Math.Max(0, u.Org - 30);
                if (loss > 20) { var n = g.Nations[u.Owner]; n.Navy[(int)ShipType.TR] = Math.Max(0, n.Navy[(int)ShipType.TR] - 1); }
                g.Clashes.Add(((int)x, (int)y, 2));
                if (u.Owner == g.Player || f.Owner == g.Player)
                    GameLog.Add(g, $"{Adj(g, f.Owner)} warships ({f.Name}) attack the convoy carrying the {u.Name ?? "division"} {NearestCoastName(g, x, y)}: {Math.Round(loss)}% lost.", u.Owner == g.Player ? LogKind.Bad : LogKind.Good, 0, u.Owner, f.Owner);
                break;
            }
        }

        static void Land(GameState g, List<Unit> group)
        {
            string tag = group[0].Owner;
            int to = group[0].Transit.To, from = group[0].Transit.From;
            var alive = group.Where(u => u.Str > 0).ToList();
            foreach (var u in group) if (u.Str <= 0) KillAtSea(g, u);
            if (alive.Count == 0) return;
            var q = g.Provinces[to];
            char mode = Q.CanEnter(g, tag, q);
            if (mode == '\0')
            {
                // no longer allowed ashore (peace was made, access withdrawn): hold off the coast
                foreach (var u in alive) { u.Transit.To = 0; }
                if (tag == g.Player) GameLog.Add(g, $"Our convoy cannot land at {q.Name}: it holds off the coast awaiting orders.", LogKind.Bad, to, tag);
                return;
            }
            bool defended = mode == 'a' && Q.HostileUnitsIn(g, tag, to).Count > 0;
            if (defended)
            {
                // an opposed landing: fought out on the beaches day by day
                var b = Military.Engage(g, alive, to);
                b.Amphibious = true;
                foreach (var u in alive) u.Transit.Assault = true;
                return;
            }
            // unloading takes time (quays are quick, open beaches slow)
            foreach (var u in alive)
            {
                var t = u.Transit;
                if (t.Unload <= 0) t.Unload = LandDays(q, mode == 'a');
                t.Unload -= 1;
            }
            if (alive.Any(u => u.Transit.Unload > 1e-6)) return;
            foreach (var u in alive)
            {
                u.Prov = to;
                u.Transit = null;
                u.Days = 0;
                u.Stance = Stance.Idle;
                u.Prep = 0.5;
            }
            if (mode == 'a') Military.SetControl(g, to, tag);
            Cache.TouchUnits(g);
            if (tag == g.Player) GameLog.Add(g, $"{(alive.Count == 1 ? alive[0].Name : alive.Count + " divisions")} landed at {q.Name}.", LogKind.Good, to, tag);
        }

        /// <summary>An amphibious assault that failed: the survivors re-embark and hold off the coast.</summary>
        public static void Repulsed(GameState g, List<Unit> units)
        {
            foreach (var u in units)
            {
                if (u.Transit == null) continue;
                u.Transit.To = 0;
                u.Transit.Assault = false;
                u.Transit.Unload = 0;
                u.Str = Math.Max(1, u.Str - 8);
            }
        }

        /// <summary>A successful assault: the troops are ashore.</summary>
        public static void Ashore(GameState g, List<Unit> units, int prov)
        {
            foreach (var u in units)
            {
                u.Prov = prov;
                u.Transit = null;
                u.Stance = Stance.Idle;
                u.Prep = 0.5;
            }
            Cache.TouchUnits(g);
        }

        /// <summary>Troops still at sea when their government makes peace or loses the destination go home.</summary>
        public static void Validate(GameState g)
        {
            foreach (var u in g.Units.Values)
            {
                var t = u.Transit;
                if (t == null) continue;
                if (t.Route == null || t.Km <= 0)
                {
                    // saves from before the sea lanes: set a course now
                    if (t.To > 0 && CanSail(g, u.Owner, t.From, t.To, -1, 0, out var r, out _) == null) { t.Route = r; t.Km = SeaLanes.Length(r); t.Done = Math.Min(t.Done, t.Km); }
                    else { var p = g.Provinces[t.From]; t.Route = new[] { p.X, p.Y, p.X, p.Y }; t.Km = 0; }
                }
            }
        }

        // ---- the computer's admirals -----------------------------------------------------------------------------------------------

        public static void AiMonthly(GameState g, Nation n)
        {
            var fleets = g.Fleets.Values.Where(f => f.Owner == n.Tag && ShipCount(f) > 0).ToList();
            if (fleets.Count == 0) return;
            var enemies = Q.EnemiesOf(g, n.Tag);
            if (enemies.Count == 0)
            {
                foreach (var f in fleets) if (f.Mission != FleetMission.Port && !f.Returning) SetMission(g, n.Tag, f.Id, FleetMission.Port, 0, 0, 0);
                return;
            }
            double ours = fleets.Sum(f => Power(g, f));
            var enemyFleets = g.Fleets.Values.Where(f => enemies.Contains(f.Owner)).ToList();
            double theirs = enemyFleets.Sum(f => Power(g, f) * Q.TheatreWeight(g, f.Owner, n.Tag));
            var enemyPorts = g.Provinces.Where(p => p != null && p.Id > 0 && p.Port > 0 && enemies.Contains(p.Controller) && p.SeaCell >= 0).ToList();
            foreach (var f in fleets.OrderByDescending(f => Power(g, f)))
            {
                if (f.Returning) continue;
                var (hx, hy) = SeaLanes.Harbour(g, f.Base);
                bool subs = f.Ships[(int)ShipType.SUB] > ShipCount(f) / 2;
                if (subs)
                {
                    // submarines go after the enemy's trade near its harbours
                    var tgt = enemyPorts.OrderBy(p => SeaLanes.Dist(hx, hy, p.X, p.Y)).FirstOrDefault();
                    if (tgt != null && (f.Mission != FleetMission.Raid || f.Target != tgt.Id)) { var (tx, ty) = SeaLanes.Harbour(g, tgt.Id); SetMission(g, n.Tag, f.Id, FleetMission.Raid, tx, ty, tgt.Id); }
                    continue;
                }
                if (ours > theirs * 1.4 && enemyPorts.Count > 0)
                {
                    // command of the sea: blockade the nearest enemy naval base
                    var tgt = enemyPorts.OrderByDescending(p => p.Port * 1000 - SeaLanes.Dist(hx, hy, p.X, p.Y)).First();
                    if (f.Mission != FleetMission.Blockade || f.Target != tgt.Id) SetMission(g, n.Tag, f.Id, FleetMission.Blockade, 0, 0, tgt.Id);
                }
                else if (ours > theirs * 0.7)
                {
                    // contest home waters
                    if (f.Mission != FleetMission.Patrol) SetMission(g, n.Tag, f.Id, FleetMission.Patrol, hx, hy, 0);
                }
                else if (f.Mission != FleetMission.Port) SetMission(g, n.Tag, f.Id, FleetMission.Port, 0, 0, 0); // a fleet in being
            }
            // escorts for convoys at sea
            if (g.Units.Values.Any(u => u.Owner == n.Tag && u.Transit != null))
            {
                var cr = fleets.Where(f => f.Mission == FleetMission.Patrol && f.Ships[(int)ShipType.CR] > 0).OrderBy(f => ShipCount(f)).FirstOrDefault();
                var conv = g.Units.Values.First(u => u.Owner == n.Tag && u.Transit != null);
                if (cr != null) { var (x, y) = Position(conv.Transit); SetMission(g, n.Tag, cr.Id, FleetMission.Escort, x, y, 0); }
            }
        }
    }
}
