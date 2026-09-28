using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using IronFront.Core.Data;
using IronFront.Core.Map;
using IronFront.Core.Sim;
using IronFront.Core.Util;

namespace IronFront.Web
{
    /// <summary>
    /// Iron Front as the browser sees it: one C# GameState driven through JSON calls. The web UI reads "views"
    /// (plain JSON trees built here) and sends orders; every rule stays in the shared C# core.
    /// </summary>
    public static class WebGame
    {
        static MapData _map;
        static GameState _g;
        static GameState _template;

        // ---- JSON helpers --------------------------------------------------------------------------

        sealed class D : Dictionary<string, object> { }
        static List<object> L<T>(IEnumerable<T> items, Func<T, object> f) => items.Select(f).ToList();
        static double R(double v, int d = 1) => Math.Round(v, d);
        static object Arg(Dictionary<string, object> a, string k) => a != null && a.TryGetValue(k, out var v) ? v : null;
        static string S(Dictionary<string, object> a, string k) => Arg(a, k) as string;
        static int I(Dictionary<string, object> a, string k, int def = 0) => Arg(a, k) is object o ? (int)Json.Num(o) : def;
        static bool B(Dictionary<string, object> a, string k, bool def = false) => Arg(a, k) is bool b ? b : def;
        static List<int> Ints(Dictionary<string, object> a, string k) => Arg(a, k) is List<object> l ? l.Select(o => (int)Json.Num(o)).ToList() : new List<int>();

        static string Ok(object v = null) => Json.Write(new D { ["ok"] = true, ["data"] = v });
        static string Fail(string msg) => Json.Write(new D { ["ok"] = false, ["error"] = msg });

        public static string Dispatch(string method, string argsJson)
        {
            var a = string.IsNullOrEmpty(argsJson) ? new Dictionary<string, object>() : Json.Obj(Json.Parse(argsJson));
            try
            {
                switch (method)
                {
                    case "init": return Ok(Init(S(a, "meta")));
                    case "template": _template = _template ?? Setup.NewGame(_map, null); _g = _template; return Ok(View());
                    case "newGame":
                        _g = Setup.NewGame(_map, S(a, "tag"), 1900, B(a, "historical", true));
                        return Ok(View());
                    case "load": _g = SaveGame.Read(S(a, "save"), _map); return Ok(View());
                    case "save": return Ok(SaveGame.Write(_g));
                    case "view": return Ok(View());
                    case "endTurn": Turns.EndTurn(_g); return Ok(View());
                    case "resolve": Turns.ResolvePending(_g, I(a, "id"), I(a, "option")); return Ok(View());
                    case "province": return Ok(ProvinceDetail(I(a, "id")));
                    case "nation": return Ok(NationDetail(S(a, "tag")));
                    case "reach": return Ok(Reach(Ints(a, "units")));
                    case "preview": return Ok(Preview(Ints(a, "units"), I(a, "target")));
                    case "move": return Ok(Move(Ints(a, "units"), I(a, "target")));
                    case "disband":
                        foreach (var id in Ints(a, "units")) if (_g.Units.TryGetValue(id, out var u) && u.Owner == _g.Player) _g.Units.Remove(id);
                        Cache.TouchUnits(_g);
                        return Ok(View());
                    case "build": { string err = Economy.CanBuild(_g, _g.Player, S(a, "kind")); return Act(err == null && Economy.QueueBuild(_g, _g.Player, S(a, "kind"), I(a, "prov", -1)), err ?? "Could not start production."); }
                    case "cancelBuild": { var n = Me(); int i = I(a, "index"); if (i >= 0 && i < n.Production.Count) n.Production.RemoveAt(i); return Ok(View()); }
                    case "construct":
                    {
                        var k = (ConstructionKind)Enum.Parse(typeof(ConstructionKind), S(a, "kind"));
                        string err = Economy.CanConstruct(_g, _g.Player, I(a, "prov"), k);
                        return Act(err == null && Economy.QueueConstruction(_g, _g.Player, I(a, "prov"), k), err ?? "Could not start construction.");
                    }
                    case "research": Economy.SetResearch(_g, _g.Player, S(a, "id")); return Ok(View());
                    case "law": return Act(Politics.ChangeLaw(_g, _g.Player, S(a, "id")), Politics.CanChangeLaw(_g, _g.Player, S(a, "id")) ?? "Could not change the law.");
                    case "diplo":
                    {
                        var r = Diplomacy.Do(_g, _g.Player, S(a, "target"), (DiploAction)Enum.Parse(typeof(DiploAction), S(a, "action")));
                        return Ok(new D { ["ok"] = r.Ok, ["msg"] = r.Msg, ["view"] = View() });
                    }
                    case "peaceQuote": return Ok(PeaceQuote(a, false));
                    case "peace": return Ok(PeaceQuote(a, true));
                    case "bonds": return Act(Economy.IssueBonds(_g, Me()), Economy.CanIssueBonds(_g, Me()) ?? "No one will lend.");
                    case "repay": return Act(Economy.RepayDebt(_g, Me()), "Nothing to repay.");
                    case "intel": Intel.SetBudget(_g, _g.Player, S(a, "target"), I(a, "level")); return Ok(View());
                    case "roadQuote": return Ok(RoadQuote(a));
                    case "road":
                    {
                        var q = Roads.Quote(_g, _g.Player, I(a, "from"), I(a, "to"), I(a, "level"), B(a, "rail"));
                        return Act(q.Error == null && Roads.Build(_g, _g.Player, I(a, "from"), I(a, "to"), I(a, "level"), B(a, "rail")), q.Error ?? "Cannot build it.");
                    }
                    case "ledger": return Ok(Ledger());
                    case "roads": return Ok(RoadNetwork());
                }
                return Fail("Unknown call: " + method);
            }
            catch (Exception e)
            {
                return Fail(e.GetType().Name + ": " + e.Message + "\n" + e.StackTrace);
            }
        }

        static string Act(bool ok, string err) => ok ? Ok(View()) : Json.Write(new D { ["ok"] = false, ["error"] = err, ["data"] = View() });

        static Nation Me() => _g.Nations[_g.Player];

        // ---- initialisation and the static catalog ---------------------------------------------------

        /// <summary>Rebuilds the map's province graph from the baked metadata and returns everything static the UI needs.</summary>
        static object Init(string metaJson)
        {
            var meta = Json.Obj(Json.Parse(metaJson));
            var provs = Json.Arr(meta["provinces"]);
            _map = new MapData { Width = (int)Json.Num(meta["width"]), Height = (int)Json.Num(meta["height"]), Provinces = new GenProvince[provs.Count] };
            _map.Provinces[0] = new GenProvince();
            int[] IntArr(object o) => Json.Arr(o).Select(x => (int)Json.Num(x)).ToArray();
            for (int i = 1; i < provs.Count; i++)
            {
                var p = Json.Obj(provs[i]);
                _map.Provinces[i] = new GenProvince
                {
                    Id = i, SeedX = (float)Json.Num(p["seedX"]), SeedY = (float)Json.Num(p["seedY"]), Area = (int)Json.Num(p["area"]),
                    Cx = (float)Json.Num(p["cx"]), Cy = (float)Json.Num(p["cy"]), PoleX = (float)Json.Num(p["poleX"]), PoleY = (float)Json.Num(p["poleY"]),
                    Coastal = (bool)p["coastal"], WaterBodies = IntArr(p["waterBodies"]), Neighbors = IntArr(p["neighbors"]), Straits = IntArr(p["straits"]),
                    MeanHeight = (float)Json.Num(p["meanHeight"]),
                };
            }
            Setup.RegisterContent();
            return Catalog();
        }

        static object Catalog()
        {
            var defs = ProvinceData.All;
            return new D
            {
                ["provinces"] = new List<object> { null }.Concat(defs.Select(p => (object)new D
                {
                    ["name"] = p.Name, ["terrain"] = p.Terrain.ToString(), ["res"] = p.Res.ToString(), ["resYear"] = p.ResYear, ["vp"] = p.Vp,
                    ["lat"] = R(p.Lat, 2), ["lon"] = R(p.Lon, 2), ["colony"] = p.Colony,
                })).ToList(),
                ["nations"] = L(NationData.All, n => new D
                {
                    ["tag"] = n.Tag, ["name"] = n.Name, ["adj"] = n.Adj, ["color"] = n.Color, ["flag"] = n.Flag, ["desc"] = n.Desc,
                    ["major"] = n.Major, ["dormant"] = n.Dormant,
                }),
                ["units"] = L(UnitData.Land.Values, u => new D
                {
                    ["id"] = u.Id, ["name"] = u.Name, ["short"] = u.Short, ["type"] = u.Type.ToString(), ["desc"] = u.Desc, ["cost"] = u.Cost, ["upkeep"] = u.Upkeep,
                    ["men"] = u.Men, ["months"] = u.Months, ["atk"] = u.Atk, ["def"] = u.Def, ["speed"] = u.Speed, ["motor"] = u.Motor, ["tech"] = u.Tech,
                    ["oilPeace"] = u.OilPeace, ["oilWar"] = u.OilWar,
                }),
                ["ships"] = L(UnitData.Ships.Values, s => new D { ["id"] = s.Id, ["name"] = s.Name, ["desc"] = s.Desc, ["type"] = s.Type.ToString(), ["tech"] = s.Tech }),
                ["air"] = L(UnitData.Air.Values, s => new D { ["id"] = s.Id, ["name"] = s.Name, ["desc"] = s.Desc, ["tech"] = s.Tech }),
                ["techCategories"] = L(TechData.Categories, c => new D { ["id"] = c.cat.ToString(), ["name"] = c.name }),
                ["lawCategories"] = L(LawData.Categories, c => new D { ["id"] = c.cat.ToString(), ["name"] = c.name, ["desc"] = c.desc }),
                ["terrain"] = ProvinceData.TerrainNames.ToDictionary(kv => kv.Key.ToString(), kv => (object)kv.Value),
                ["terrainDef"] = UnitData.TerrainDef.ToDictionary(kv => kv.Key.ToString(), kv => (object)kv.Value),
                ["govNames"] = Names.GovNames.ToDictionary(kv => kv.Key.ToString(), kv => (object)kv.Value),
                ["ideologies"] = Names.IdeologyNames.Cast<object>().ToList(),
                ["roadNames"] = BuildCosts.RoadNames.Cast<object>().ToList(),
                ["diploCost"] = Diplomacy.Cost.ToDictionary(kv => kv.Key.ToString(), kv => (object)kv.Value),
                ["intelLevels"] = L(Intel.BudgetLevels, b => b.label),
            };
        }

        // ---- the view: everything the UI draws each turn ----------------------------------------------

        static object Date(GameDate d) => new D { ["y"] = d.Y, ["m"] = d.M };

        static object View()
        {
            var g = _g;
            string me = g.Player;
            HashSet<int> vis = me != null ? Intel.Visible(g, me) : null;
            var prov = new List<object> { null };
            for (int i = 1; i < g.Provinces.Length; i++)
            {
                var p = g.Provinces[i];
                prov.Add(new List<object> { p.Owner, p.Controller, R(p.Pop / 1000, 0), p.Dev, p.Ind, p.Fort, R(p.Devastation * 100, 0) });
            }
            var nations = new D();
            foreach (var n in g.Nations.Values)
            {
                nations[n.Tag] = new D
                {
                    ["tag"] = n.Tag, ["name"] = n.Name, ["adj"] = n.Adj, ["color"] = n.Color, ["flag"] = n.Flag, ["gov"] = n.Gov.ToString(), ["alive"] = n.Alive,
                    ["major"] = n.Major, ["capital"] = n.Capital, ["faction"] = n.Faction, ["stability"] = R(n.Stability, 0), ["warSupport"] = R(n.WarSupport, 0),
                };
            }
            var units = new List<object>();
            foreach (var u in g.Units.Values)
            {
                if (me != null && !Intel.CanSee(g, me, u)) continue;
                units.Add(new D
                {
                    ["id"] = u.Id, ["owner"] = u.Owner, ["type"] = UnitData.Land[u.Type].Id, ["prov"] = u.Prov, ["str"] = R(u.Str, 0),
                    ["path"] = u.Owner == me ? u.Path.Cast<object>().ToList() : new List<object>(), ["days"] = R(u.Days, 1), ["oos"] = u.Oos, ["rail"] = u.Rail,
                    ["ent"] = u.Entrench, ["exp"] = R(u.Exp, 2),
                    ["transit"] = u.Transit == null ? null : new D { ["from"] = u.Transit.From, ["to"] = u.Transit.To, ["turns"] = u.Transit.Turns, ["total"] = u.Transit.Total },
                });
            }
            return new D
            {
                ["date"] = Date(g.Date), ["turn"] = g.Turn, ["player"] = me, ["monthsPerTurn"] = g.MonthsPerTurn, ["historical"] = g.HistoricalAI,
                ["over"] = g.IsOver ? new D { ["reason"] = g.GameOverReason, ["victory"] = g.GameOverVictory } : null,
                ["prov"] = prov, ["visible"] = vis?.Cast<object>().ToList(), ["nations"] = nations, ["units"] = units,
                ["cpi"] = R(Economy.Cpi(g), 3), ["oilPrice"] = R(Economy.OilPrice(g), 2),
                // the baked models each army's owner uses this year: soldier, rider, gun, tank, lorry
                ["models"] = g.Units.Values.Select(u => u.Owner).Distinct().ToDictionary(t => t, t => (object)new List<object>
                {
                    IronFront.Core.Art.ModelKeys.Soldier(t, g.Date.Y), IronFront.Core.Art.ModelKeys.Rider(t, g.Date.Y), IronFront.Core.Art.ModelKeys.Gun(t, g.Date.Y),
                    IronFront.Core.Art.ModelKeys.Tank(t, g.Date.Y), IronFront.Core.Art.ModelKeys.Lorry(t, g.Date.Y),
                }),
                ["wars"] = L(g.Wars, w => new D
                {
                    ["id"] = w.Id, ["name"] = w.Name, ["attackers"] = w.Attackers.Cast<object>().ToList(), ["defenders"] = w.Defenders.Cast<object>().ToList(),
                    ["started"] = Date(new GameDate(1900 + w.Started / 12, w.Started % 12 + 1)), ["score"] = R(Diplomacy.WarScore(g, w), 0), ["total"] = w.Total,
                    ["leaderA"] = Diplomacy.SideLeader(g, w, 'A'), ["leaderD"] = Diplomacy.SideLeader(g, w, 'D'),
                }),
                ["factions"] = L(g.Factions, f => new D { ["id"] = f.Id, ["name"] = f.Name, ["leader"] = f.Leader, ["color"] = f.Color, ["members"] = f.Members.Cast<object>().ToList() }),
                ["rel"] = me == null ? null : g.Nations.Keys.Where(t => t != me).ToDictionary(t => t, t => (object)Relations.Get(g, me, t)),
                ["pending"] = L(g.Pending, p => new D
                {
                    ["id"] = p.Id, ["kind"] = p.Kind.ToString(), ["title"] = p.Title, ["desc"] = p.Desc, ["pic"] = p.Pic, ["subject"] = p.Subject, ["news"] = p.News,
                    ["eventId"] = p.EventId, ["options"] = L(p.Options, o => new D { ["label"] = o.Label, ["tooltip"] = o.Tooltip }),
                }),
                ["log"] = L(g.Log.Skip(Math.Max(0, g.Log.Count - 150)), l => new D
                {
                    ["turn"] = l.Turn, ["date"] = Date(l.Date), ["text"] = l.Text, ["kind"] = l.Kind.ToString(), ["prov"] = l.Prov, ["tags"] = l.Tags?.Cast<object>().ToList(),
                }),
                ["battles"] = L(g.LastBattles, b => new D
                {
                    ["prov"] = b.Prov, ["attackers"] = b.Attackers.Cast<object>().ToList(), ["defenders"] = b.Defenders.Cast<object>().ToList(),
                    ["atkLoss"] = R(b.AtkLoss, 0), ["defLoss"] = R(b.DefLoss, 0), ["won"] = b.Won,
                }),
                ["disasters"] = L(g.Disasters.Where(d => g.Now - d.Month <= 3), d => new D
                {
                    ["id"] = d.Id, ["kind"] = d.Kind.ToString(), ["name"] = d.Name, ["tag"] = d.Tag, ["provs"] = d.Provs.Cast<object>().ToList(),
                    ["deaths"] = R(d.Deaths, 0), ["damage"] = R(d.Damage, 0),
                }),
                ["me"] = me != null && g.Nations[me].Alive ? MeView() : null,
            };
        }

        static IEnumerable<string> BuildIds(Nation n) =>
            UnitData.Land.Values.Select(u => u.Id).Concat(UnitData.Ships.Values.Select(s => s.Id)).Concat(UnitData.Air.Values.Select(s => s.Id));

        static object MeView()
        {
            var g = _g;
            var n = Me();
            var a = n.Last;
            var (stab, ws) = Politics.Breakdown(g, n.Tag);
            return new D
            {
                ["tag"] = n.Tag, ["treasury"] = R(n.Treasury, 0), ["debt"] = R(n.Debt, 0), ["priceLevel"] = R(n.PriceLevel, 3),
                ["manpower"] = R(n.Manpower, 0), ["pp"] = R(n.Pp, 1), ["stability"] = R(n.Stability, 1), ["warSupport"] = R(n.WarSupport, 1),
                ["warExhaustion"] = R(n.WarExhaustion, 1), ["gov"] = n.Gov.ToString(), ["pop"] = n.Pop.Select(v => (object)R(v, 1)).ToList(),
                ["laws"] = n.Laws.ToDictionary(kv => kv.Key.ToString(), kv => (object)kv.Value),
                ["research"] = n.Research, ["researchProgress"] = R(n.ResearchProgress, 1),
                ["researchCost"] = n.Research != null ? R(Economy.TechCost(g, n, n.Research), 1) : 0,
                ["navy"] = n.Navy.Cast<object>().ToList(), ["air"] = n.Air.Cast<object>().ToList(),
                ["constructions"] = L(n.Constructions, c => new D { ["prov"] = c.Prov, ["kind"] = c.Kind.ToString(), ["months"] = R(c.Months, 1), ["total"] = R(c.Total, 1) }),
                ["production"] = L(n.Production, p => new D { ["kind"] = p.Kind, ["name"] = Economy.BuildName(p.Kind), ["prov"] = p.Prov, ["months"] = R(p.Months, 1), ["total"] = R(p.Total, 1) }),
                ["roadProjects"] = L(n.RoadProjects, rp => new D { ["a"] = g.Roads[rp.Edge].A, ["b"] = g.Roads[rp.Edge].B, ["rail"] = rp.Rail, ["level"] = rp.Level, ["done"] = R(rp.KmDone, 0), ["total"] = R(rp.KmTotal, 0) }),
                ["modifiers"] = L(n.Modifiers, m => new D { ["name"] = m.Name, ["months"] = m.Months }),
                ["reparations"] = L(n.Reparations, r => new D { ["to"] = r.To, ["share"] = r.Share, ["months"] = r.Months }),
                ["guarantees"] = n.Guarantees.Cast<object>().ToList(), ["access"] = n.Access.Cast<object>().ToList(), ["wargoals"] = n.Wargoals.Cast<object>().ToList(),
                ["justify"] = n.JustifyTarget == null ? null : new D { ["target"] = n.JustifyTarget, ["months"] = n.JustifyMonths },
                ["acc"] = new D
                {
                    ["gdp"] = R(a.Gdp, 0), ["revenue"] = R(a.Revenue, 0), ["tax"] = R(a.Tax, 0), ["tariffs"] = R(a.Tariffs, 0), ["oilIncome"] = R(a.OilIncome, 0),
                    ["goldIncome"] = R(a.GoldIncome, 0), ["exports"] = R(a.Exports, 0), ["civil"] = R(a.Civil, 0), ["army"] = R(a.Army, 0), ["navy"] = R(a.Navy, 0),
                    ["air"] = R(a.Air, 0), ["interest"] = R(a.Interest, 0), ["repOut"] = R(a.ReparationsOut, 0), ["repIn"] = R(a.ReparationsIn, 0),
                    ["oilImports"] = R(a.OilImports, 0), ["construction"] = R(a.Construction, 0), ["production"] = R(a.Production, 0), ["intel"] = R(a.Intel, 0),
                    ["net"] = R(a.Net, 0), ["inflation"] = R(a.Inflation, 4), ["oilProd"] = R(a.OilProd, 0), ["oilUse"] = R(a.OilUse, 0),
                    ["manpowerMax"] = R(a.ManpowerMax, 0), ["manpowerRegen"] = R(a.ManpowerRegen, 0), ["research"] = R(a.Research, 2), ["pp"] = R(a.Pp, 2),
                    ["capacity"] = R(a.MilitaryCapacity, 0), ["stabilityTarget"] = R(a.StabilityTarget, 0), ["warSupportTarget"] = R(a.WarSupportTarget, 0),
                    ["blockaded"] = a.Blockaded, ["oilShortage"] = a.OilShortage, ["note"] = a.ResourceNote,
                },
                ["stabRows"] = L(stab, r => new List<object> { r.Item1, R(r.Item2, 1) }),
                ["wsRows"] = L(ws, r => new List<object> { r.Item1, R(r.Item2, 1) }),
                ["slots"] = Economy.ConstructionSlots(g, n.Tag),
                ["bondSize"] = R(Economy.BondIssueSize(n), 0), ["bondErr"] = Economy.CanIssueBonds(g, n),
                ["build"] = L(BuildIds(n), k => new D
                {
                    ["id"] = k, ["name"] = Economy.BuildName(k), ["cost"] = R(Economy.BuildCost(g, n.Tag, k), 0), ["months"] = Economy.BuildMonths(k),
                    ["men"] = Economy.BuildMen(k), ["err"] = Economy.CanBuild(g, n.Tag, k),
                    ["kind"] = UnitData.Land.Values.Any(u => u.Id == k) ? "land" : UnitData.Ships.Values.Any(s => s.Id == k) ? "ship" : "air",
                }),
                ["techs"] = L(TechData.All, t => new D
                {
                    ["id"] = t.Id, ["name"] = t.Name, ["cat"] = t.Cat.ToString(), ["year"] = t.Year, ["desc"] = t.Desc, ["unlock"] = t.Unlock,
                    ["req"] = (t.Req ?? new string[0]).Cast<object>().ToList(), ["done"] = n.Techs.Contains(t.Id), ["can"] = Economy.CanResearch(n, t.Id),
                    ["cost"] = R(Economy.TechCost(g, n, t.Id), 0), ["fx"] = ModsText(t.Effects),
                }),
                ["lawList"] = L(LawData.All, l => new D
                {
                    ["id"] = l.Id, ["name"] = l.Name, ["cat"] = l.Cat.ToString(), ["desc"] = l.Desc, ["cost"] = l.Cost,
                    ["active"] = n.Law(l.Cat) == l.Id, ["err"] = n.Law(l.Cat) == l.Id ? null : Politics.CanChangeLaw(g, n.Tag, l.Id), ["fx"] = ModsText(l.Effects),
                }),
                ["intel"] = n.Intel.ToDictionary(kv => kv.Key, kv => (object)new D { ["net"] = R(kv.Value, 0), ["level"] = Intel.BudgetLevel(g, n, kv.Key) }),
            };
        }

        /// <summary>Readable effects of a modifier set ("Industry +5%", "Attack +10%").</summary>
        static List<object> ModsText(Mods m)
        {
            var o = new List<object>();
            if (m == null) return o;
            foreach (var f in typeof(Mods).GetFields())
            {
                if (f.FieldType != typeof(double)) continue;
                double v = (double)f.GetValue(m);
                if (Math.Abs(v) < 1e-9) continue;
                o.Add($"{f.Name} {(v > 0 ? "+" : "")}{(Math.Abs(v) < 1.5 ? (v * 100).ToString("0", CultureInfo.InvariantCulture) + "%" : v.ToString("0.#", CultureInfo.InvariantCulture))}");
            }
            return o;
        }

        // ---- detail queries ---------------------------------------------------------------------------

        static object ProvinceDetail(int id)
        {
            var g = _g;
            var p = g.Provinces[id];
            string me = g.Player;
            var lvl = me != null ? Intel.LevelAt(g, me, id) : IntelLevel.Exact;
            var here = Q.UnitsIn(g, id).Where(u => me == null || Intel.CanSee(g, me, u)).GroupBy(u => u.Owner)
                .Select(grp => (object)new D { ["owner"] = grp.Key, ["count"] = grp.Count(), ["units"] = grp.Select(u => (object)u.Id).ToList() }).ToList();
            var cons = new List<object>();
            if (me != null && p.Owner == me && p.Controller == me)
                foreach (ConstructionKind k in Enum.GetValues(typeof(ConstructionKind)))
                    cons.Add(new D
                    {
                        ["kind"] = k.ToString(), ["name"] = Economy.ConstructionInfo[k].name, ["desc"] = Economy.ConstructionInfo[k].desc,
                        ["cost"] = R(Economy.ConstructionCost(g, me, id, k), 0), ["months"] = Economy.ConstructionMonths(k), ["err"] = Economy.CanConstruct(g, me, id, k),
                    });
            var links = g.RoadsOf[id].Select(ei => g.Roads[ei]).Select(e => (object)new D
            {
                ["to"] = e.Other(id), ["km"] = R(e.Km, 0), ["road"] = (int)e.Road, ["rail"] = (int)e.Rail, ["ferry"] = e.Ferry,
            }).ToList();
            return new D
            {
                ["id"] = id, ["owner"] = p.Owner, ["controller"] = p.Controller, ["cores"] = p.Cores.Cast<object>().ToList(), ["claims"] = p.Claims.Cast<object>().ToList(),
                ["pop"] = me == null || lvl != IntelLevel.Hidden ? R(p.Pop, 0) : -1, ["dev"] = p.Dev, ["factories"] = p.Ind, ["fort"] = p.Fort, ["vp"] = p.Vp,
                ["devastation"] = R(p.Devastation, 2), ["gdp"] = R(p.GdpReal * Economy.Cpi(g) * g.Nations[p.Owner].PriceLevel, 0),
                ["res"] = p.Res.ToString(), ["resActive"] = Economy.ResourceActive(p, g.Date.Y), ["coastal"] = p.Coastal,
                ["stackLimit"] = Military.StackLimit(g, p), ["forces"] = here, ["construct"] = cons, ["links"] = links,
                ["building"] = me == null ? new List<object>() : L(Me().Constructions.Where(c => c.Prov == id), c => new D { ["kind"] = c.Kind.ToString(), ["months"] = R(c.Months, 1), ["total"] = R(c.Total, 1) }),
                ["intel"] = lvl.ToString(),
            };
        }

        static object NationDetail(string tag)
        {
            var g = _g;
            var n = g.Nations[tag];
            string me = g.Player;
            var actions = new D();
            if (me != null && tag != me)
                foreach (DiploAction a in Enum.GetValues(typeof(DiploAction)))
                    actions[a.ToString()] = Diplomacy.Check(g, me, tag, a);
            var f = Q.FactionOf(g, tag);
            bool seeAll = me == null || tag == me || Intel.Network(g, me, tag) >= 30;
            return new D
            {
                ["tag"] = tag, ["name"] = n.Name, ["gov"] = n.Gov.ToString(), ["alive"] = n.Alive, ["desc"] = NationData.ByTag.TryGetValue(tag, out var def) ? def.Desc : "",
                ["provinces"] = Q.Owned(g, tag).Count(), ["divisions"] = seeAll ? Q.DivisionCount(g, tag) : -1, ["men"] = seeAll ? R(Q.MenUnderArms(g, tag), 0) : -1,
                ["navy"] = R(Q.NavalPower(g, tag), 0), ["gdp"] = R(n.Last.Gdp, 0), ["revenue"] = R(n.Last.Revenue, 0), ["treasury"] = seeAll ? R(n.Treasury, 0) : -1,
                ["stability"] = R(n.Stability, 0), ["warSupport"] = R(n.WarSupport, 0), ["capital"] = n.Capital, ["factories"] = Q.Owned(g, tag).Sum(p => p.Ind),
                ["faction"] = f == null ? null : new D { ["name"] = f.Name, ["leader"] = f.Leader, ["members"] = f.Members.Cast<object>().ToList() },
                ["relation"] = me == null ? 0 : Relations.Get(g, me, tag), ["relWord"] = me == null ? "" : Relations.Word(Relations.Get(g, me, tag)),
                ["atWar"] = me != null && Q.AtWar(g, me, tag), ["justified"] = me != null && tag != me && Diplomacy.IsJustified(g, me, tag),
                ["guaranteedByUs"] = me != null && g.Nations[me].Guarantees.Contains(tag), ["guaranteesUs"] = me != null && n.Guarantees.Contains(me),
                ["actions"] = actions, ["intel"] = me != null && g.Nations[me].Intel.TryGetValue(tag, out var net) ? R(net, 0) : 0,
                ["intelLevel"] = me == null ? 0 : Intel.BudgetLevel(g, g.Nations[me], tag),
            };
        }

        /// <summary>Where a group can march this turn (days left) and which hostile provinces it can attack.</summary>
        static object Reach(List<int> ids)
        {
            var g = _g;
            var grp = ids.Where(g.Units.ContainsKey).Select(i => g.Units[i]).Where(u => u.Owner == g.Player && u.Transit == null).ToList();
            if (grp.Count == 0) return new D { ["move"] = new List<object>(), ["attack"] = new List<object>() };
            int from = grp[0].Prov;
            grp = grp.Where(u => u.Prov == from).ToList();
            double budget = grp.Min(u => u.Days);
            string tag = g.Player;
            var dist = new Dictionary<int, double> { [from] = 0 };
            var via = new Dictionary<int, char>();
            var pq = new SortedSet<(double, int)> { (0, from) };
            var move = new List<object>();
            var attack = new HashSet<int>();
            while (pq.Count > 0)
            {
                var (d, id) = pq.Min;
                pq.Remove(pq.Min);
                if (d > dist[id]) continue;
                if (id != from)
                {
                    char ce = Q.CanEnter(g, tag, g.Provinces[id]);
                    if (ce == 'a' || Q.HostileUnitsIn(g, tag, id).Count > 0) { attack.Add(id); continue; }
                    if (ce != 'm') continue;
                    move.Add(new List<object> { id, R(d, 1), d <= budget, via.TryGetValue(id, out var m) ? m.ToString() : "" });
                }
                foreach (int ei in g.RoadsOf[id])
                {
                    var e = g.Roads[ei];
                    int nb = e.Other(id);
                    char mode = Roads.Mode(g, tag, e, id, nb);
                    if (mode == '\0') continue;
                    double t = 0;
                    foreach (var u in grp) t = Math.Max(t, Roads.EdgeDays(g, u, e, mode));
                    double nd = d + t;
                    if (nd > Math.Max(budget, 1) * 4 + 30) continue;
                    if (dist.TryGetValue(nb, out double old) && old <= nd) continue;
                    if (dist.ContainsKey(nb)) pq.Remove((old, nb));
                    dist[nb] = nd;
                    via[nb] = mode;
                    pq.Add((nd, nb));
                }
            }
            return new D { ["from"] = from, ["budget"] = R(budget, 1), ["move"] = move, ["attack"] = attack.Cast<object>().ToList() };
        }

        static object Preview(List<int> ids, int target)
        {
            var g = _g;
            var grp = ids.Where(g.Units.ContainsKey).Select(i => g.Units[i]).Where(u => u.Owner == g.Player && u.Transit == null).ToList();
            if (grp.Count == 0 || Q.HostileUnitsIn(g, g.Player, target).Count == 0) return null;
            var pv = Military.Preview(g, grp.Where(u => u.Prov == grp[0].Prov).ToList(), target);
            return new D { ["atk"] = R(pv.Atk, 1), ["def"] = R(pv.Def, 1), ["ratio"] = R(pv.Ratio, 2), ["notes"] = pv.Notes.Cast<object>().ToList() };
        }

        static object Move(List<int> ids, int target)
        {
            var g = _g;
            var sel = ids.Where(g.Units.ContainsKey).Select(i => g.Units[i]).Where(u => u.Owner == g.Player && u.Transit == null).ToList();
            string msg = null;
            BattleReport battle = null;
            foreach (var grp in sel.GroupBy(u => u.Prov).ToList())
            {
                if (grp.Key == target) continue;
                var list = grp.ToList();
                var path = Roads.FindPath(g, list, grp.Key, target, out double days);
                if (path == null)
                {
                    string err = Military.CanTransport(g, g.Player, grp.Key, target);
                    if (err == null) { Military.OrderTransport(g, list, target); msg = $"The troops embark for {g.Provinces[target].Name} ({Military.TransportTurns(g, grp.Key, target)} turns at sea)."; }
                    else msg = err;
                    continue;
                }
                var res = Military.MoveUnits(g, list, target);
                if (res.Battle != null) battle = res.Battle;
                else if (!res.Moved && res.Reason != null) msg = res.Reason;
                else if (list.Any(u => u.Path.Count > 0)) msg = $"On the march: {Math.Ceiling(days)} days to {g.Provinces[target].Name}.";
            }
            Cache.TouchUnits(g);
            return new D
            {
                ["msg"] = msg,
                ["battle"] = battle == null ? null : new D { ["prov"] = battle.Prov, ["won"] = battle.Won, ["atkLoss"] = R(battle.AtkLoss, 0), ["defLoss"] = R(battle.DefLoss, 0) },
                ["view"] = View(),
            };
        }

        static object PeaceQuote(Dictionary<string, object> a, bool send)
        {
            var g = _g;
            var war = g.Wars.FirstOrDefault(w => w.Id == I(a, "war"));
            if (war == null) return new D { ["error"] = "No such war." };
            char side = Q.SideOf(war, g.Player);
            var enemies = side == 'A' ? war.Defenders : war.Attackers;
            string enemyLead = Diplomacy.SideLeader(g, war, side == 'A' ? 'D' : 'A');
            var terms = new PeaceTerms();
            foreach (int id in Ints(a, "cede")) terms.Cede.Add((id, g.Provinces[id].Controller));
            int rep = I(a, "rep");
            if (rep > 0) terms.Reparations.Add(new Reparations { From = enemyLead, To = g.Player, Share = rep / 100.0, Months = 120 });
            double cost = Diplomacy.PeaceCost(g, enemies.ToList(), terms);
            bool accept = Diplomacy.AiAcceptsPeace(g, war, terms, side == 'A');
            var occupied = g.Provinces.Where(p => p != null && p.Id > 0 && enemies.Contains(p.Owner) && (p.Controller == g.Player || Q.WarAllies(g, g.Player).Contains(p.Controller)))
                .Select(p => (object)new D { ["id"] = p.Id, ["owner"] = p.Owner, ["vp"] = p.Vp }).ToList();
            if (send && accept)
            {
                Diplomacy.EndWar(g, war, terms, terms.IsWhite ? "white" : "peace");
                return new D { ["done"] = true, ["view"] = View() };
            }
            if (send) g.Flags["peace_refused:" + war.Id] = g.Now;
            return new D { ["done"] = false, ["cost"] = R(cost, 0), ["accept"] = accept, ["enemyLeader"] = enemyLead, ["occupied"] = occupied, ["score"] = R(Diplomacy.WarScore(g, war) * (side == 'A' ? 1 : -1), 0) };
        }

        static object RoadQuote(Dictionary<string, object> a)
        {
            var q = Roads.Quote(_g, _g.Player, I(a, "from"), I(a, "to"), I(a, "level"), B(a, "rail"));
            return new D { ["error"] = q.Error, ["km"] = R(q.Km, 0), ["cost"] = R(q.Cost, 0), ["months"] = q.Months, ["path"] = q.Path?.Cast<object>().ToList() };
        }

        /// <summary>Every link: [a, b, road level, rail level, ferry, people, trade $, wealth $, military men, owner-of-a].</summary>
        static object RoadNetwork() => L(_g.Roads, e => new List<object>
        {
            e.A, e.B, (int)e.Road, (int)e.Rail, e.Ferry, R(e.FlowPeople, 0), R(e.FlowTrade, 0), R(e.Wealth, 0), R(e.FlowMilitary, 0),
        });

        static object Ledger()
        {
            var g = _g;
            return L(Q.Alive(g).OrderByDescending(n => Turns.Score(g, n.Tag)).Take(40), n => new D
            {
                ["tag"] = n.Tag, ["score"] = Turns.Score(g, n.Tag), ["provinces"] = Q.Owned(g, n.Tag).Count(), ["divisions"] = Q.DivisionCount(g, n.Tag),
                ["men"] = R(Q.MenUnderArms(g, n.Tag), 0), ["gdp"] = R(n.Last.Gdp, 0), ["navy"] = R(Q.NavalPower(g, n.Tag), 0), ["techs"] = n.Techs.Count,
                ["factories"] = Q.Owned(g, n.Tag).Sum(p => p.Ind),
            });
        }
    }
}
