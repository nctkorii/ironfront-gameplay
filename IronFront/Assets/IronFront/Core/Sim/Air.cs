using System;
using System.Collections.Generic;
using System.Linq;
using IronFront.Core.Data;

namespace IronFront.Core.Sim
{
    /// <summary>
    /// Air forces. Wings fly from airfields on missions within their combat radius: fighting for command of the air over
    /// a sector, intercepting raids, photographing enemy cities and bases, bombing industry and railways, supporting the
    /// troops in battle, patrolling the sea lanes, and flying supplies to cut-off troops. Weather grounds them; enemy
    /// fighters and flak shoot them down; replacements come from the factories.
    /// </summary>
    public static class Air
    {
        public static AirDef Def(AirWing w) => UnitData.Air[w.Type];

        /// <summary>Combat radius in km: the airframe's, stretched by engines and drop tanks as the years pass.</summary>
        public static double Range(GameState g, AirWing w)
        {
            var n = g.Nations[w.Owner];
            var m = ModsCalc.Get(g, w.Owner);
            double r = Def(w).Range;
            if (n.HasTech("monoplanes")) r *= 1.6;
            if (w.Type == AirType.BMB && n.HasTech("strategic_bombing")) r *= 1.8;
            if (n.HasTech("long_range_aircraft")) r *= 1.35;
            return r * (1 + m.AirRange);
        }

        public static (float x, float y) BasePos(GameState g, AirWing w) { var p = g.Provinces[w.Base]; return (p.X, p.Y); }

        public static double DistToProv(GameState g, AirWing w, int prov)
        {
            var (bx, by) = BasePos(g, w);
            var p = g.Provinces[prov];
            return SeaLanes.PointKm(bx, by, p.X, p.Y);
        }

        public static bool InRange(GameState g, AirWing w, int prov) => prov > 0 && DistToProv(g, w, prov) <= Range(g, w);

        static bool InRangeOf(GameState g, AirWing w, float x, float y)
        {
            var (bx, by) = BasePos(g, w);
            return SeaLanes.PointKm(bx, by, x, y) <= Range(g, w);
        }

        /// <summary>The wing's working area: its target province, or the patrol point.</summary>
        public static (float x, float y) Area(GameState g, AirWing w)
        {
            if (w.Target > 0) { var p = g.Provinces[w.Target]; return (p.X, p.Y); }
            if (w.TX != 0 || w.TY != 0) return (w.TX, w.TY);
            return BasePos(g, w);
        }

        static string WingName(GameState g, string tag, AirType t)
        {
            var n = g.Nations[tag];
            string key = "wing:" + t;
            n.Serial.TryGetValue(key, out int c);
            n.Serial[key] = ++c;
            string kind = t switch { AirType.FTR => "Fighter", AirType.BMB => "Bomber", AirType.RCN => "Reconnaissance", AirType.NAV => "Maritime Patrol", _ => "Transport" };
            switch (tag)
            {
                case "GER":
                case "AUS":
                    return t switch { AirType.FTR => $"Jagdgeschwader {c}", AirType.BMB => $"Kampfgeschwader {c}", AirType.RCN => $"Aufklärungsgruppe {c}", AirType.NAV => $"Küstenfliegergruppe {c}", _ => $"Transportgeschwader {c}" };
                case "FRA":
                    return $"Groupe de {t switch { AirType.FTR => "Chasse", AirType.BMB => "Bombardement", AirType.RCN => "Reconnaissance", AirType.NAV => "Patrouille", _ => "Transport" }} {Formations.RomanOf(c)}";
                case "ITA":
                    return $"{c}° Stormo {t switch { AirType.FTR => "Caccia", AirType.BMB => "Bombardamento", AirType.RCN => "Ricognizione", AirType.NAV => "Idrovolanti", _ => "Trasporti" }}";
                case "GBR":
                    return $"No. {c * (t == AirType.FTR ? 1 : t == AirType.BMB ? 3 : 7) + (t == AirType.FTR ? 0 : 10)} Squadron {kind[0]}";
                case "RUS":
                    return $"{c}th {kind} Air Regiment";
            }
            return $"{c}{(c % 10 == 1 && c != 11 ? "st" : c % 10 == 2 && c != 12 ? "nd" : c % 10 == 3 && c != 13 ? "rd" : "th")} {kind} Wing";
        }

        // ---- wings raised, lost and counted ------------------------------------------------------------------

        public static AirWing AddWing(GameState g, string tag, AirType t, int prov)
        {
            if (prov <= 0 || g.Provinces[prov].Airfield <= 0 || g.Provinces[prov].Controller != tag)
                prov = BestAirfield(g, tag, prov);
            if (prov <= 0) return null;
            var d = UnitData.Air[t];
            var w = new AirWing { Id = g.NextWingId++, Owner = tag, Type = t, Base = prov, Planes = (int)d.Aircraft, MaxPlanes = (int)d.Aircraft, Name = WingName(g, tag, t) };
            g.Wings[w.Id] = w;
            Sync(g, tag);
            return w;
        }

        public static int BestAirfield(GameState g, string tag, int near = 0)
        {
            var fields = Q.Owned(g, tag).Where(p => p.Airfield > 0 && p.Controller == tag).ToList();
            fields.AddRange(g.Provinces.Where(p => p != null && p.Id > 0 && p.Airfield > 0 && p.Controller == tag && p.Owner != tag));
            if (fields.Count == 0) return 0;
            if (near > 0) return fields.OrderBy(p => Q.WrapDist(p, g.Provinces[near])).First().Id;
            var n = g.Nations[tag];
            return fields.OrderByDescending(p => p.Airfield * 10 + (p.Id == n.Capital ? 5 : 0)).First().Id;
        }

        /// <summary>Wing counts by type (for the budget, oil and the old strength measures).</summary>
        public static void Sync(GameState g, string tag)
        {
            if (!g.Nations.TryGetValue(tag, out var n)) return;
            if (n.Air.Length < 5) n.Air = Naval.Resize(n.Air, 5);
            for (int t = 0; t < 5; t++) n.Air[t] = 0;
            foreach (var w in g.Wings.Values) if (w.Owner == tag && w.Planes > 0) n.Air[(int)w.Type]++;
        }

        public static void RemoveWings(GameState g, string tag, AirType t, int count)
        {
            foreach (var w in g.Wings.Values.Where(x => x.Owner == tag && x.Type == t).OrderBy(x => x.Planes).Take(count).ToList()) g.Wings.Remove(w.Id);
            Sync(g, tag);
        }

        /// <summary>Old saves: wing counts become wings on an airfield (one is laid out at the capital if need be).</summary>
        public static void CreateFromCounts(GameState g, Nation n)
        {
            if (n.Air.Length < 5) n.Air = Naval.Resize(n.Air, 5);
            if (g.Wings.Values.Any(w => w.Owner == n.Tag)) return;
            int count = n.Air.Sum();
            if (count == 0) return;
            if (BestAirfield(g, n.Tag) == 0 && n.Capital > 0) g.Provinces[n.Capital].Airfield = Math.Max(1, g.Provinces[n.Capital].Airfield);
            var counts = (int[])n.Air.Clone();
            for (int t = 0; t < counts.Length; t++)
                for (int k = 0; k < counts[t]; k++) AddWing(g, n.Tag, (AirType)t, 0);
        }

        // ---- orders ------------------------------------------------------------------------------------------------

        public static string SetMission(GameState g, string tag, int wingId, AirMission mission, int prov, float x, float y)
        {
            if (!g.Wings.TryGetValue(wingId, out var w) || w.Owner != tag) return "No such air wing";
            if (mission == AirMission.Recon && w.Type != AirType.RCN) return "Only reconnaissance wings can survey targets (research Aerial Reconnaissance)";
            if (mission == AirMission.Bombing && w.Type != AirType.BMB) return "Only bomber wings can bomb strategic targets";
            if (mission == AirMission.Airlift && w.Type != AirType.TRN) return "Only transport wings can fly supplies";
            if (mission == AirMission.NavalPatrol && w.Type != AirType.NAV && w.Type != AirType.BMB && w.Type != AirType.RCN) return "Maritime patrol needs patrol aircraft, bombers or reconnaissance aircraft";
            if ((mission == AirMission.Superiority || mission == AirMission.Intercept) && w.Type != AirType.FTR) return "Only fighters can fight for the sky";
            if (mission == AirMission.Idle) { w.Mission = mission; w.Target = 0; return null; }
            if (prov > 0)
            {
                if (!InRange(g, w, prov)) return $"Out of range ({Math.Round(DistToProv(g, w, prov))} km; the wing's radius is {Math.Round(Range(g, w))} km). Move it to a nearer airfield.";
                w.Target = prov;
                w.TX = w.TY = 0;
            }
            else
            {
                if (!InRangeOf(g, w, x, y)) return $"Out of range (the wing's radius is {Math.Round(Range(g, w))} km)";
                w.Target = 0;
                w.TX = x; w.TY = y;
            }
            w.Mission = mission;
            return null;
        }

        public static string Rebase(GameState g, string tag, int wingId, int prov)
        {
            if (!g.Wings.TryGetValue(wingId, out var w) || w.Owner != tag) return "No such air wing";
            var p = g.Provinces[prov];
            if (p.Airfield <= 0) return "No airfield there";
            if (!Q.Friendly(g, tag, p.Controller)) return "Not a friendly airfield";
            int cap = p.Airfield * 3;
            if (g.Wings.Values.Count(x => x.Base == prov && x.Id != wingId) >= cap) return $"The airfield is full ({cap} wings at level {p.Airfield})";
            w.Base = prov;
            w.Org = Math.Min(w.Org, 60);
            if (w.Target > 0 && !InRange(g, w, w.Target)) { w.Mission = AirMission.Idle; w.Target = 0; }
            return null;
        }

        // ---- the day's flying ----------------------------------------------------------------------------------------

        static double Flyable(GameState g, AirWing w)
        {
            var (x, y) = Area(g, w);
            double wx;
            if (w.Target > 0) wx = Weather.Air((Wx)g.Provinces[w.Target].Wx);
            else wx = Weather.Air(Weather.AtSea(g, x, y));
            return wx * (0.3 + 0.7 * w.Org / 100);
        }

        /// <summary>Fighting value of a wing in the air (planes, type, technology, readiness).</summary>
        public static double Power(GameState g, AirWing w)
        {
            var m = ModsCalc.Get(g, w.Owner);
            double tech = w.Type == AirType.FTR ? 1 + m.AirFtr : w.Type == AirType.BMB ? 1 + m.AirBmb : 1;
            double oil = g.Nations[w.Owner].GetFlag("oilShortage") > 0 ? 0.7 : 1;
            return w.Planes * (Def(w).Power / Math.Max(1, Def(w).Aircraft)) * tech * oil;
        }

        public static void Day(GameState g)
        {
            var active = new List<AirWing>();
            foreach (var w in g.Wings.Values.ToList())
            {
                w.Sorties = 0;
                var basep = g.Provinces[w.Base];
                // a lost airfield: fly to the nearest friendly one
                if (!Q.Friendly(g, w.Owner, basep.Controller) || basep.Airfield <= 0)
                {
                    int nb = BestAirfield(g, w.Owner, w.Base);
                    if (nb == 0) { w.Planes = Math.Max(0, w.Planes - 2); if (w.Planes == 0) { g.Wings.Remove(w.Id); Sync(g, w.Owner); } continue; }
                    w.Base = nb;
                    w.Mission = AirMission.Idle;
                }
                if (w.Mission == AirMission.Idle || (w.Target > 0 && !InRange(g, w, w.Target)))
                {
                    w.Org = Math.Min(100, w.Org + 6);
                    Replace(g, w);
                    continue;
                }
                double fly = Flyable(g, w);
                w.Sorties = (int)Math.Round(w.Planes * fly * 0.5);
                w.Org = Math.Max(0, w.Org - (w.Sorties > 0 ? 1.5 : -3));
                if (w.Sorties > 0) active.Add(w);
                Replace(g, w, 0.5);
            }
            Combat(g, active);
            foreach (var w in active)
            {
                if (!g.Wings.ContainsKey(w.Id) || w.Sorties <= 0) continue;
                switch (w.Mission)
                {
                    case AirMission.Bombing: Bomb(g, w); break;
                    case AirMission.Recon: Intel.Survey(g, w.Owner, Area(g, w), 160, "recon"); break;
                    case AirMission.NavalPatrol: Intel.Survey(g, w.Owner, Area(g, w), 350, "naval", true); break;
                }
            }
        }

        /// <summary>Replacement aircraft and crews from the factories and schools (paid for).</summary>
        static void Replace(GameState g, AirWing w, double rate = 1)
        {
            if (w.Planes >= w.MaxPlanes) return;
            var n = g.Nations[w.Owner];
            double perPlane = Economy.BuildCost(g, w.Owner, Def(w).Id) / Math.Max(1, Def(w).Aircraft);
            if (n.Treasury < perPlane * 3) return;
            if (Rand.Next(g) > 0.5 * rate) return;
            w.Planes++;
            n.Treasury -= perPlane;
        }

        static void Combat(GameState g, List<AirWing> active)
        {
            for (int i = 0; i < active.Count; i++)
                for (int j = i + 1; j < active.Count; j++)
                {
                    var a = active[i];
                    var b = active[j];
                    if (a.Owner == b.Owner || !Q.AtWar(g, a.Owner, b.Owner)) continue;
                    var (ax, ay) = Area(g, a);
                    var (bx, by) = Area(g, b);
                    if (SeaLanes.PointKm(ax, ay, bx, by) > 300) continue;
                    bool aFights = a.Type == AirType.FTR, bFights = b.Type == AirType.FTR;
                    if (!aFights && !bFights) continue;
                    double pa = Power(g, a) * a.Sorties / Math.Max(1, a.Planes) + 0.1, pb = Power(g, b) * b.Sorties / Math.Max(1, b.Planes) + 0.1;
                    // fighters shoot down fighters and bombers alike; bombers' gunners hit back weakly
                    double lossA = Math.Min(a.Planes, Math.Round((bFights ? pb : pb * 0.25) / (pa + pb) * a.Sorties * 0.12 * Rand.Range(g, 0.6, 1.4)));
                    double lossB = Math.Min(b.Planes, Math.Round((aFights ? pa : pa * 0.25) / (pa + pb) * b.Sorties * 0.12 * Rand.Range(g, 0.6, 1.4)));
                    a.Planes -= (int)lossA; b.Planes -= (int)lossB;
                    a.Losses += (int)lossA; b.Losses += (int)lossB;
                    a.Kills += (int)lossB; b.Kills += (int)lossA;
                    if (lossA + lossB > 0) g.Clashes.Add(((int)((ax + bx) / 2), (int)((ay + by) / 2), 3));
                    foreach (var (w, lost) in new[] { (a, lossA), (b, lossB) })
                        if (w.Planes <= 0)
                        {
                            g.Wings.Remove(w.Id);
                            Sync(g, w.Owner);
                            if (w.Owner == g.Player) GameLog.Add(g, $"The {w.Name} has been wiped out in the air.", LogKind.Bad, 0, w.Owner);
                        }
                }
        }

        static void Bomb(GameState g, AirWing w)
        {
            var p = g.Provinces[w.Target];
            if (!Q.AtWar(g, w.Owner, p.Controller)) return;
            // flak and interceptors over the target take their toll
            double flak = 0.01 + p.Dev * 0.002 + (g.Nations.TryGetValue(p.Controller, out var tn) && tn.HasTech("radar") ? 0.01 : 0);
            int lost = (int)Math.Floor(w.Sorties * flak + Rand.Next(g));
            w.Planes = Math.Max(0, w.Planes - lost);
            w.Losses += lost;
            double weight = w.Sorties * (1 + ModsCalc.Get(g, w.Owner).AirBmb) * 0.004;
            p.Devastation = Math.Min(0.7, p.Devastation + weight * 0.3);
            if (p.Ind > 0 && Rand.Next(g) < weight * 0.12) { p.Ind--; if (p.Controller == g.Player || w.Owner == g.Player) GameLog.Add(g, $"Bombing destroys a factory complex in {p.Name}.", w.Owner == g.Player ? LogKind.Good : LogKind.Bad, p.Id, w.Owner, p.Controller); }
            if (Rand.Next(g) < weight * 0.5) Roads.Damage(g, p.Id, 0.04);
            if (p.Port > 0 && Rand.Next(g) < weight * 0.05) p.Port--;
            if (p.Airfield > 0 && Rand.Next(g) < weight * 0.05) p.Airfield--;
            g.Clashes.Add(((int)p.X, (int)p.Y, 4));
            if (w.Planes <= 0) { g.Wings.Remove(w.Id); Sync(g, w.Owner); }
        }

        // ---- effects on the ground and at sea -------------------------------------------------------------------------

        /// <summary>
        /// Command of the air over a province: -1 (the defenders own the sky) .. +1 (the attackers do), from the fighters
        /// flying superiority, interception and support missions within reach of it.
        /// </summary>
        public static double Superiority(GameState g, int prov, ICollection<string> atk, ICollection<string> def)
        {
            double A = 0, D = 0;
            var p = g.Provinces[prov];
            foreach (var w in g.Wings.Values)
            {
                if (w.Type != AirType.FTR || w.Sorties <= 0) continue;
                if (w.Mission != AirMission.Superiority && w.Mission != AirMission.Intercept && w.Mission != AirMission.Support) continue;
                var (x, y) = Area(g, w);
                if (SeaLanes.PointKm(x, y, p.X, p.Y) > 250) continue;
                double v = Power(g, w) * w.Sorties / Math.Max(1, w.Planes);
                if (atk.Contains(w.Owner)) A += v;
                else if (def.Contains(w.Owner)) D += v;
            }
            if (A + D < 0.05) return 0;
            return (A - D) / (A + D + 0.5);
        }

        /// <summary>Close support for one side's troops fighting in a province (0..0.3).</summary>
        public static double Support(GameState g, int prov, ICollection<string> side, double superiority)
        {
            var p = g.Provinces[prov];
            double s = 0;
            foreach (var w in g.Wings.Values)
            {
                if (w.Mission != AirMission.Support || w.Sorties <= 0 || !side.Contains(w.Owner)) continue;
                if (w.Target != prov)
                {
                    var (x, y) = Area(g, w);
                    if (SeaLanes.PointKm(x, y, p.X, p.Y) > 150) continue;
                }
                s += (w.Type == AirType.BMB ? 0.006 : 0.002) * w.Sorties;
            }
            return Math.Min(0.3, s * (1 + Math.Max(-0.8, superiority)));
        }

        /// <summary>Patrol aircraft over the sea help warships find convoys and fleets (0..1).</summary>
        public static double PatrolSpotting(GameState g, string tag, float x, float y)
        {
            double s = 0;
            foreach (var w in g.Wings.Values)
            {
                if (w.Owner != tag || w.Mission != AirMission.NavalPatrol || w.Sorties <= 0) continue;
                var (ax, ay) = Area(g, w);
                if (SeaLanes.PointKm(ax, ay, x, y) > 400) continue;
                s += w.Sorties * (w.Type == AirType.NAV ? 0.05 : 0.025);
            }
            return Math.Min(1, s);
        }

        // ---- the computer's air staff ---------------------------------------------------------------------------------

        public static void AiMonthly(GameState g, Nation n)
        {
            var wings = g.Wings.Values.Where(w => w.Owner == n.Tag).ToList();
            if (wings.Count == 0) return;
            var enemies = Q.EnemiesOf(g, n.Tag);
            if (enemies.Count == 0) { foreach (var w in wings) { w.Mission = AirMission.Idle; w.Target = 0; } return; }
            // the fronts: our battles first, then provinces bordering the enemy
            var battles = g.Battles.Where(b => b.AttackerTags.Contains(n.Tag) || b.DefenderTags.Contains(n.Tag)).Select(b => b.Prov).ToList();
            var front = new List<int>(battles);
            for (int i = 1; i < g.Provinces.Length && front.Count < 30; i++)
            {
                var p = g.Provinces[i];
                if (p.Controller != n.Tag) continue;
                if (p.Neighbors.Any(x => enemies.Contains(g.Provinces[x].Controller))) front.Add(i);
            }
            if (front.Count == 0) return;
            int k = 0;
            foreach (var w in wings)
            {
                // move to the airfield nearest the front if out of reach
                int target = front[k++ % front.Count];
                if (!InRange(g, w, target))
                {
                    int field = BestAirfield(g, n.Tag, target);
                    if (field > 0 && field != w.Base) Rebase(g, n.Tag, w.Id, field);
                }
                switch (w.Type)
                {
                    case AirType.FTR: SetMission(g, n.Tag, w.Id, battles.Count > 0 && k % 3 == 0 ? AirMission.Support : AirMission.Superiority, target, 0, 0); break;
                    case AirType.BMB:
                    {
                        var ind = g.Provinces.Where(p => p != null && p.Id > 0 && enemies.Contains(p.Controller) && p.Ind > 0 && InRange(g, w, p.Id)).OrderByDescending(p => p.Ind).FirstOrDefault();
                        if (ind != null && (battles.Count == 0 || k % 2 == 0)) SetMission(g, n.Tag, w.Id, AirMission.Bombing, ind.Id, 0, 0);
                        else SetMission(g, n.Tag, w.Id, AirMission.Support, battles.Count > 0 ? battles[k % battles.Count] : target, 0, 0);
                        break;
                    }
                    case AirType.RCN:
                    {
                        var tgt = g.Provinces.Where(p => p != null && p.Id > 0 && enemies.Contains(p.Controller) && InRange(g, w, p.Id)).OrderByDescending(p => p.Vp).FirstOrDefault();
                        if (tgt != null) SetMission(g, n.Tag, w.Id, AirMission.Recon, tgt.Id, 0, 0);
                        break;
                    }
                    case AirType.NAV:
                    {
                        var p = g.Provinces[w.Base];
                        SetMission(g, n.Tag, w.Id, AirMission.NavalPatrol, 0, p.X, p.Y);
                        break;
                    }
                    case AirType.TRN:
                    {
                        var cut = g.Units.Values.Where(u => u.Owner == n.Tag && u.Transit == null && u.Supply < 0.35).Select(u => u.Prov).FirstOrDefault();
                        if (cut > 0 && InRange(g, w, cut)) SetMission(g, n.Tag, w.Id, AirMission.Airlift, cut, 0, 0);
                        break;
                    }
                }
            }
        }
    }
}
