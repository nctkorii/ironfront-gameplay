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
    public static partial class WebGame
    {
        static MapData _map;
        static GameState _g;
        static GameState _template;

        // ---- JSON helpers --------------------------------------------------------------------------

        sealed class D : Dictionary<string, object>
        {
            public D Also(Action<D> f) { f(this); return this; }
        }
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
                    case "tick": return Ok(Tick(I(a, "days", 1)));
                    case "lite": return Ok(Lite(false));
                    case "stance":
                    {
                        var st = (Stance)Enum.Parse(typeof(Stance), S(a, "stance"));
                        var sel = Ints(a, "units").Where(_g.Units.ContainsKey).Select(i => _g.Units[i]).Where(u => u.Owner == _g.Player).ToList();
                        // a change of posture by hand takes divisions out of their battle plan's hands
                        BattlePlans.TakeOver(_g, sel, "posture changed");
                        string err = Military.SetStance(_g, sel, st);
                        return Ok(new D { ["msg"] = err, ["view"] = Lite(false) });
                    }
                    case "tradeQuote": return Ok(TradeQuote(a, false));
                    case "trade": return Ok(TradeQuote(a, true));
                    case "cancelTrade":
                    {
                        var d = _g.Trade.FirstOrDefault(x => x.Id == I(a, "id") && (x.Exporter == _g.Player || x.Importer == _g.Player));
                        if (d != null) Trade.Cancel(_g, d, _g.Player);
                        return Ok(View());
                    }
                    case "tradeMarket": return Ok(TradeMarket());
                    case "leaders": return Ok(LeadersView());
                    case "appoint": { string err = Leaders.Appoint(_g, _g.Player, S(a, "office"), S(a, "id")); return err == null ? Ok(new D { ["leaders"] = LeadersView(), ["view"] = View() }) : Fail(err); }
                    case "hireGeneral": { string err = Leaders.HireGeneral(_g, _g.Player, S(a, "id")); return err == null ? Ok(new D { ["leaders"] = LeadersView(), ["view"] = View() }) : Fail(err); }
                    case "dismissGeneral": Leaders.DismissGeneral(_g, _g.Player, S(a, "id")); return Ok(new D { ["leaders"] = LeadersView(), ["view"] = View() });
                    case "assignGeneral": { string err = Leaders.AssignGeneral(_g, _g.Player, S(a, "id"), I(a, "unit")); return err == null ? Ok(new D { ["leaders"] = LeadersView(), ["view"] = Lite(false) }) : Fail(err); }
                    case "roadPathQuote": return Ok(RoadPathQuote(a, false));
                    case "roadPath": return Ok(RoadPathQuote(a, true));
                    case "resolve": Turns.ResolvePending(_g, I(a, "id"), I(a, "option")); return Ok(View());
                    case "province": return Ok(ProvinceDetail(I(a, "id")));
                    case "nation": return Ok(NationDetail(S(a, "tag")));
                    case "reach": return Ok(Reach(Ints(a, "units")));
                    case "preview": return Ok(Preview(Ints(a, "units"), I(a, "target")));
                    case "move": return Ok(Move(Ints(a, "units"), I(a, "target")));
                    case "disband":
                    {
                        // (the same as recall: men back to the reserves, part of the equipment recovered — never a free delete)
                        var mine = Ints(a, "units").Where(_g.Units.ContainsKey).Select(i => _g.Units[i]).Where(u => u.Owner == _g.Player).ToList();
                        var err = Formations.Recall(_g, _g.Player, mine, out _);
                        return err == null ? Ok(View()) : Fail(err);
                    }
                    case "build": { string err = Economy.CanBuild(_g, _g.Player, S(a, "kind")); return Act(err == null && Economy.QueueBuild(_g, _g.Player, S(a, "kind"), I(a, "prov", -1)), err ?? "Could not start production."); }
                    case "cancelBuild": { var n = Me(); int i = I(a, "index"); if (i >= 0 && i < n.Production.Count) n.Production.RemoveAt(i); return Ok(View()); }
                    case "construct":
                    {
                        var k = (ConstructionKind)Enum.Parse(typeof(ConstructionKind), S(a, "kind"));
                        string err = Economy.CanConstruct(_g, _g.Player, I(a, "prov"), k);
                        return Act(err == null && Economy.QueueConstruction(_g, _g.Player, I(a, "prov"), k), err ?? "Could not start construction.");
                    }
                    case "demolish":
                    {
                        var k = (ConstructionKind)Enum.Parse(typeof(ConstructionKind), S(a, "kind"));
                        string err = Economy.Demolish(_g, _g.Player, I(a, "prov"), k);
                        return Act(err == null, err ?? "Could not demolish.");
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
                var more = Dispatch2(method, a);
                if (more != null) return more;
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
            if (meta.TryGetValue("sea", out var sea) && sea is Dictionary<string, object> seaObj) SeaLanes.Init(SeaGrid.Decode(seaObj));
            if (meta.TryGetValue("riverCross", out var rc) && rc is List<object> rcl)
                Roads.RiverPairs = new HashSet<int>(rcl.Select(o => { var l = (List<object>)o; return MapData.PairKey((int)Json.Num(l[0]), (int)Json.Num(l[1])); }));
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
                    ["men"] = u.Men, ["days"] = u.Days, ["atk"] = u.Atk, ["def"] = u.Def, ["speed"] = u.Speed, ["motor"] = u.Motor, ["tech"] = u.Tech,
                    ["oilPeace"] = u.OilPeace, ["oilWar"] = u.OilWar,
                    // the fighting values of the battle model (HOI4's)
                    ["org"] = u.Org, ["hp"] = u.Hp, ["soft"] = u.SoftAtk, ["hard"] = u.HardAtk, ["defense"] = u.Defense, ["breakthrough"] = u.Breakthrough,
                    ["hardness"] = u.Hardness, ["armor"] = u.Armor, ["piercing"] = u.Piercing, ["width"] = u.Width,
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
                ["goods"] = Trade.GoodNames.Cast<object>().ToList(),
                ["offices"] = LeaderData.OfficeNames.ToDictionary(kv => kv.Key, kv => (object)kv.Value),
                ["traits"] = LeaderData.TraitNames.ToDictionary(kv => kv.Key, kv => (object)kv.Value),
                ["parties"] = LeaderData.PartyNames.Cast<object>().ToList(),
                ["factoryLevels"] = Economy.FactoryLevelNames.Cast<object>().ToList(),
            }.Also(CatalogMore);
        }

        // ---- the view: everything the UI draws each turn ----------------------------------------------

        static object Date(GameDate d) => new D { ["y"] = d.Y, ["m"] = d.M, ["d"] = d.Day };

        static object View()
        {
            var g = _g;
            string me = g.Player;
            HashSet<int> vis = me != null ? Intel.Visible(g, me) : null;
            var prov = ProvRows();
            _lastProvHash = ProvHash();
            _lastLog = g.Log.Count > 0 ? g.Log[g.Log.Count - 1] : null;
            var nations = new D();
            foreach (var n in g.Nations.Values)
            {
                nations[n.Tag] = new D
                {
                    ["tag"] = n.Tag, ["name"] = n.Name, ["adj"] = n.Adj, ["color"] = n.Color, ["flag"] = n.Flag, ["gov"] = n.Gov.ToString(), ["alive"] = n.Alive,
                    ["major"] = n.Major, ["capital"] = n.Capital, ["faction"] = n.Faction, ["stability"] = R(n.Stability, 0), ["warSupport"] = R(n.WarSupport, 0),
                    ["overlord"] = n.Overlord, ["subject"] = n.Subject.ToString(), ["sphere"] = n.Sphere, ["infamy"] = R(n.Infamy, 0),
                };
            }
            var units = Units();
            return new D
            {
                ["full"] = true, ["day"] = g.Day, ["battlesNow"] = Battles(),
                ["date"] = Date(g.Date), ["turn"] = g.Turn, ["player"] = me, ["historical"] = g.HistoricalAI,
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
                    ["started"] = Date(new GameDate(1900 + (int)Math.Floor(w.Started / 12.0), ((w.Started % 12) + 12) % 12 + 1)), ["score"] = R(Diplomacy.WarScore(g, w), 0), ["total"] = w.Total,
                    ["leaderA"] = Diplomacy.SideLeader(g, w, 'A'), ["leaderD"] = Diplomacy.SideLeader(g, w, 'D'),
                }),
                ["factions"] = L(g.Factions, f => new D { ["id"] = f.Id, ["name"] = f.Name, ["leader"] = f.Leader, ["color"] = f.Color, ["members"] = f.Members.Cast<object>().ToList() }),
                ["rel"] = me == null ? null : g.Nations.Keys.Where(t => t != me).ToDictionary(t => t, t => (object)Relations.Get(g, me, t)),
                ["pending"] = PendingRows(),
                ["log"] = L(g.Log.Skip(Math.Max(0, g.Log.Count - 150)), LogRow),
                ["battles"] = BattleReports(),
                ["disasters"] = L(g.Disasters.Where(d => g.Now - d.Month <= 3), d => new D
                {
                    ["id"] = d.Id, ["kind"] = d.Kind.ToString(), ["name"] = d.Name, ["tag"] = d.Tag, ["provs"] = d.Provs.Cast<object>().ToList(),
                    ["deaths"] = R(d.Deaths, 0), ["damage"] = R(d.Damage, 0),
                }),
                ["me"] = me != null && g.Nations[me].Alive ? MeView() : null,
            }.Also(d => ViewMore(d, true));
        }

        // ---- the daily clock ----------------------------------------------------------------------------

        static int _lastProvHash;
        static LogEntry _lastLog;

        /// <summary>Advance the world a number of days (stopping early when a decision awaits the player).</summary>
        static object Tick(int days)
        {
            var g = _g;
            days = Math.Max(1, Math.Min(31, days));
            int month = g.Now, pending = g.Pending.Count;
            var ended = new List<BattleReport>();
            for (int i = 0; i < days && !g.IsOver; i++)
            {
                Turns.AdvanceDay(g);
                ended.AddRange(g.LastBattles);
                if (g.Pending.Count > pending || g.Now != month) break;
            }
            g.LastBattles = ended;
            return Lite(g.Now != month);
        }

        static int ProvHash()
        {
            unchecked
            {
                int h = 17;
                var ps = _g.Provinces;
                for (int i = 1; i < ps.Length; i++) h = h * 31 + (ps[i].Controller?.GetHashCode() ?? 0) + ps[i].Owner.GetHashCode() * 7 + ps[i].Ind * 131 + ps[i].Fort * 17 + ps[i].Port * 7 + ps[i].Airfield * 3;
                // what the player knows of the cities changes too (surveys, invasion)
                if (_g.Player != null) h = h * 31 + IntelStrings().city.GetHashCode();
                return h;
            }
        }

        static List<object> ProvRows()
        {
            var g = _g;
            var prov = new List<object> { null };
            string me = g.Player;
            for (int i = 1; i < g.Provinces.Length; i++)
            {
                var p = g.Provinces[i];
                // foreign industry and defences only as far as they are known (-1 = unknown)
                int ind = p.Ind, fort = p.Fort, port = p.Port, air = p.Airfield;
                if (me != null)
                {
                    int cv = Intel.CityVis(g, me, i);
                    g.Intel.TryGetValue(i, out var rec);
                    if (cv < 3) ind = rec != null && rec.Ind >= 0 ? rec.Ind : -1;
                    if (cv < 2) { fort = rec != null && rec.Fort >= 0 ? rec.Fort : -1; air = rec != null && rec.Airfield >= 0 ? rec.Airfield : -1; }
                    if (cv < 1) port = rec != null && rec.Port >= 0 ? rec.Port : -1;
                }
                prov.Add(new List<object> { p.Owner, p.Controller, R(p.Pop / 1000, 0), p.Dev, ind, fort, R(p.Devastation * 100, 0), port, air });
            }
            return prov;
        }

        static object LogRow(LogEntry l) => new D
        {
            ["turn"] = l.Turn, ["date"] = Date(l.Date), ["text"] = l.Text, ["kind"] = l.Kind.ToString(), ["prov"] = l.Prov, ["tags"] = l.Tags?.Cast<object>().ToList(),
        };

        /// <summary>Log entries added since the last view.</summary>
        static List<object> NewLog()
        {
            var log = _g.Log;
            int from = _lastLog == null ? Math.Max(0, log.Count - 20) : log.LastIndexOf(_lastLog) + 1;
            if (from <= 0 && _lastLog != null) from = Math.Max(0, log.Count - 10);
            _lastLog = log.Count > 0 ? log[log.Count - 1] : null;
            return L(log.Skip(from), LogRow);
        }

        static List<object> PendingRows() => L(_g.Pending, p => new D
        {
            ["id"] = p.Id, ["kind"] = p.Kind.ToString(), ["title"] = p.Title, ["desc"] = p.Desc, ["pic"] = p.Pic, ["subject"] = p.Subject, ["news"] = p.News,
            ["eventId"] = p.EventId, ["options"] = L(p.Options, o => new D { ["label"] = o.Label, ["tooltip"] = o.Tooltip }), ["ref"] = p.Ref,
        });

        static List<object> BattleReports() => L(_g.LastBattles, b => new D
        {
            ["prov"] = b.Prov, ["attackers"] = b.Attackers.Cast<object>().ToList(), ["defenders"] = b.Defenders.Cast<object>().ToList(),
            ["atkLoss"] = R(b.AtkLoss, 0), ["defLoss"] = R(b.DefLoss, 0), ["won"] = b.Won,
        });

        /// <summary>A day's update: armies, battles, and whatever changed (a full view on the first of the month).</summary>
        static object Lite(bool monthChanged)
        {
            if (monthChanged) return View();
            var g = _g;
            int hash = ProvHash();
            bool provChanged = hash != _lastProvHash;
            _lastProvHash = hash;
            var n = g.Player != null && g.Nations.TryGetValue(g.Player, out var nn) && nn.Alive ? nn : null;
            return new D
            {
                ["full"] = false, ["date"] = Date(g.Date), ["day"] = g.Day, ["units"] = Units(), ["battlesNow"] = Battles(), ["battles"] = BattleReports(),
                ["prov"] = provChanged ? ProvRows() : null, ["logNew"] = NewLog(), ["pending"] = PendingRows(),
                ["over"] = g.IsOver ? new D { ["reason"] = g.GameOverReason, ["victory"] = g.GameOverVictory } : null,
                ["meLite"] = n == null ? null : new D
                {
                    ["treasury"] = R(n.Treasury, 0), ["manpower"] = R(n.Manpower, 0), ["pp"] = R(n.Pp, 1), ["stability"] = R(n.Stability, 1), ["warSupport"] = R(n.WarSupport, 1),
                    ["production"] = L(n.Production, p => new D { ["kind"] = p.Kind, ["name"] = Economy.BuildName(p.Kind), ["prov"] = p.Prov, ["days"] = R(p.Days, 1), ["total"] = R(p.TotalDays, 1) }),
                },
            }.Also(d => ViewMore(d, false));
        }

        static List<object> Units()
        {
            var g = _g;
            string me = g.Player;
            var units = new List<object>();
            foreach (var u in g.Units.Values)
            {
                if (me != null && !Intel.CanSee(g, me, u)) continue;
                units.Add(UnitRow(u, me));
            }
            return units;
        }

        /// <summary>A division's standing order for the interface: [type, status, reason, description, route [[prov, x, y, city]…], target].</summary>
        static object OrderRow(Unit u)
        {
            var o = u.Order;
            if (o == null) return null;
            return new D
            {
                ["id"] = o.Id, ["type"] = o.Type.ToString(), ["status"] = o.Status.ToString(), ["reason"] = o.Reason, ["desc"] = Orders.Describe(_g, u),
                ["route"] = L(o.Route, w => new List<object> { w.Prov, R(w.X, 1), R(w.Y, 1), w.City }), ["target"] = o.Target,
            };
        }

        static object UnitRow(Unit u, string me)
        {
            var g = _g;
            bool own = u.Owner == me;
            int next = u.Path.Count > 0 ? u.Path[0] : -1;
            double prog = 0, atkProg = 0;
            string mode = "";
            if (next > 0)
            {
                var e = Roads.Edge(g, u.Prov, next);
                if (e != null)
                {
                    // in an attack the division is drawn where it stood when the battle began; the attack's own progress is sent apart
                    prog = e.Km > 0 ? Math.Min(1, (u.Battle != 0 ? u.HoldKm : u.EdgeKm) / e.Km) : 0;
                    if (u.Battle != 0) atkProg = e.Km > 0 ? Math.Min(1, u.EdgeKm / e.Km) : 0;
                    char m = Roads.Mode(g, u.Owner, e, u.Prov, next);
                    mode = m == '\0' ? "" : m.ToString();
                }
            }
            var d = new D
            {
                // what we know of foreign troops is an estimate: strength to the nearest tenth, nothing of their cohesion or supply
                ["id"] = u.Id, ["owner"] = u.Owner, ["type"] = UnitData.Land[u.Type].Id, ["name"] = u.Name ?? "", ["prov"] = u.Prov, ["str"] = own ? R(u.Str, 0) : Math.Max(10, Math.Round(u.Str / 10) * 10),
                ["next"] = next, ["prog"] = R(prog, 3), ["aprog"] = R(atkProg, 3), ["defending"] = u.Defending, ["mode"] = mode, ["stance"] = u.Stance.ToString(), ["prep"] = R(u.Prep, 1), ["battle"] = u.Battle,
                ["ent"] = u.Entrench, ["exp"] = own ? R(u.Exp, 2) : (object)null, ["oos"] = own && u.Oos, ["rail"] = u.Rail,
                ["path"] = own ? u.Path.Cast<object>().ToList() : null,
                ["general"] = own ? Formations.CommanderOf(g, u) : null,
                ["f"] = u.Formation, ["plan"] = own ? u.Plan : 0, ["org"] = own ? R(u.Org, 0) : (object)null, ["sup"] = own ? R(u.Supply, 2) : (object)null, ["city"] = u.InCity,
                ["state"] = own ? Orders.StateOf(u).ToString() : null,
                ["order"] = own ? OrderRow(u) : null,
                ["sx"] = u.SpotProv == u.Prov && u.Path.Count == 0 ? R(u.SpotX, 2) : -1, ["sy"] = u.SpotProv == u.Prov && u.Path.Count == 0 ? R(u.SpotY, 2) : -1,
                ["gx"] = own && u.GoalProv > 0 ? R(u.GoalX, 2) : -1, ["gy"] = own && u.GoalProv > 0 ? R(u.GoalY, 2) : -1, ["gp"] = own ? u.GoalProv : 0,
                ["transit"] = u.Transit == null ? null : TransitRow(u),
            };
            return d;
        }

        static object BattleRow(Battle b)
        {
            var g = _g;
            return new D
            {
                ["notes"] = b.Notes.Cast<object>().ToList(), ["amphibious"] = b.Amphibious, ["river"] = b.River,
                ["id"] = b.Id, ["prov"] = b.Prov, ["attacker"] = b.Attacker, ["atk"] = b.AttackerTags.Cast<object>().ToList(), ["def"] = b.DefenderTags.Cast<object>().ToList(),
                ["progress"] = R(b.Progress, 0), ["ratio"] = R(b.Ratio, 2), ["days"] = b.Days, ["atkLoss"] = R(b.AtkLoss, 0), ["defLoss"] = R(b.DefLoss, 0),
                ["fronts"] = g.Units.Values.Where(u => u.Battle == b.Id).Select(u => u.Prov).Distinct().Cast<object>().ToList(),
                ["units"] = g.Units.Values.Where(u => u.Battle == b.Id).Count(), ["defenders"] = Q.HostileUnitsIn(g, b.Attacker, b.Prov).Count(u => u.Transit == null),
            };
        }

        /// <summary>Battles the player can see (their own, and any fought on ground they watch).</summary>
        static List<object> Battles()
        {
            var g = _g;
            string me = g.Player;
            var vis = me != null ? Intel.Visible(g, me) : null;
            return L(g.Battles.Where(b => me == null || b.AttackerTags.Contains(me) || b.DefenderTags.Contains(me) || vis.Contains(b.Prov)), BattleRow);
        }

        // ---- trade -----------------------------------------------------------------------------------------

        static object DealRow(TradeDeal d) => new D
        {
            ["id"] = d.Id, ["exporter"] = d.Exporter, ["importer"] = d.Importer, ["good"] = (int)d.Good, ["amount"] = R(d.Amount, 0),
            ["price"] = R(d.Price1900 * Economy.Cpi(_g), 0), ["until"] = Date(new GameDate(1900 + d.Until / 12, d.Until % 12 + 1)), ["suspended"] = d.Suspended,
            ["desc"] = Trade.Describe(d.Good, d.Amount),
        };

        static object TradeQuote(Dictionary<string, object> a, bool send)
        {
            var g = _g;
            string me = g.Player, partner = S(a, "partner");
            var good = (Good)I(a, "good");
            bool buy = B(a, "buy", true);
            double amount = Arg(a, "amount") is object o ? Json.Num(o) : 0;
            double premium = Arg(a, "premium") is object pr ? Json.Num(pr) : 0;
            int months = Math.Max(3, Math.Min(120, I(a, "months", 24)));
            if (partner == null || !g.Nations.ContainsKey(partner)) return new D { ["error"] = "Choose a partner" };
            string exporter = buy ? partner : me, importer = buy ? me : partner;
            var q = Trade.Quote(g, exporter, importer, good, amount, premium, me);
            if (send)
            {
                if (q.Error != null || !q.Accepts) return new D { ["done"] = false, ["error"] = q.Error ?? q.Reason };
                Trade.Sign(g, exporter, importer, good, amount, q.Price1900, months);
                return new D { ["done"] = true, ["view"] = View() };
            }
            return new D
            {
                ["error"] = q.Error, ["accepts"] = q.Accepts, ["reason"] = q.Reason, ["price"] = R(q.PriceNow, 0), ["fair"] = R(q.Fair1900 * Economy.Cpi(g), 0),
                ["spare"] = R(Trade.Spare(g, exporter, good), 0), ["need"] = R(Trade.Need(g, importer, good), 0),
            };
        }

        static object TradeMarket()
        {
            var g = _g;
            string me = g.Player;
            var rows = Q.Alive(g).Where(n => n.Tag != me).OrderByDescending(n => n.Last.Gdp).Take(70).Select(n => (object)new D
            {
                ["tag"] = n.Tag, ["rel"] = me == null ? 0 : Relations.Get(g, me, n.Tag), ["can"] = me == null ? null : Trade.CanTrade(g, n.Tag, me),
                ["spare"] = new List<object> { R(Trade.Spare(g, n.Tag, Good.Oil), 0), R(Trade.Spare(g, n.Tag, Good.Coal), 0), R(Trade.Spare(g, n.Tag, Good.Iron), 0), R(Trade.Spare(g, n.Tag, Good.Goods), 0) },
                ["need"] = new List<object> { R(Trade.Need(g, n.Tag, Good.Oil), 0), R(Trade.Need(g, n.Tag, Good.Coal), 0), R(Trade.Need(g, n.Tag, Good.Iron), 0), R(Trade.Need(g, n.Tag, Good.Goods), 0) },
            }).ToList();
            return new D
            {
                ["nations"] = rows,
                ["mine"] = me == null ? null : new D
                {
                    ["spare"] = new List<object> { R(Trade.Spare(g, me, Good.Oil), 0), R(Trade.Spare(g, me, Good.Coal), 0), R(Trade.Spare(g, me, Good.Iron), 0), R(Trade.Spare(g, me, Good.Goods), 0) },
                    ["need"] = new List<object> { R(Trade.Need(g, me, Good.Oil), 0), R(Trade.Need(g, me, Good.Coal), 0), R(Trade.Need(g, me, Good.Iron), 0), R(Trade.Need(g, me, Good.Goods), 0) },
                },
                ["world"] = L(g.Trade.Where(d => !d.Offer).OrderByDescending(d => d.Price1900).Take(80), DealRow),
                ["oilPrice"] = R(Economy.OilPrice(g), 2),
            };
        }

        // ---- leaders ------------------------------------------------------------------------------------------

        static object LeaderRow(LeaderDef d) => d == null ? null : new D
        {
            ["id"] = d.Id, ["name"] = d.Name, ["office"] = d.Office, ["party"] = d.Party.HasValue ? (int)d.Party.Value : -1, ["trait"] = d.Trait,
            ["traitName"] = LeaderData.TraitNames.TryGetValue(d.Trait, out var tn) ? tn : d.Trait, ["skill"] = d.Skill, ["from"] = d.From, ["to"] = d.To,
            ["generated"] = d.Id.StartsWith("gen:"), ["fx"] = ModsText(Leaders.TraitMods(d.Trait)),
        };

        static object LeadersView()
        {
            var g = _g;
            var n = Me();
            var cab = new D();
            foreach (var office in LeaderData.Offices)
            {
                n.Cabinet.TryGetValue(office, out var id);
                cab[office] = new D
                {
                    ["holder"] = LeaderRow(Leaders.Get(id)), ["cost"] = office == "head" ? Leaders.AppointHeadPp : Leaders.AppointMinisterPp,
                    ["candidates"] = L(Leaders.Candidates(g, n.Tag, office).Where(c => c.Id != id), c => new D { ["row"] = LeaderRow(c), ["err"] = Leaders.CanAppoint(g, n.Tag, office, c.Id) }),
                };
            }
            return new D
            {
                ["cabinet"] = cab, ["democracy"] = Leaders.IsDemocracy(g, n), ["ruling"] = (int)n.Ruling, ["pop"] = n.Pop.Select(v => (object)R(v, 1)).ToList(),
                ["nextElection"] = n.NextElection > 0 ? Date(new GameDate(1900 + n.NextElection / 12, n.NextElection % 12 + 1)) : null,
                ["generals"] = L(n.Generals, id =>
                {
                    var u = g.Units.Values.FirstOrDefault(x => x.Owner == n.Tag && x.General == id);
                    return new D { ["row"] = LeaderRow(Leaders.Get(id)), ["unit"] = u == null ? null : new D { ["id"] = u.Id, ["name"] = u.Name, ["prov"] = u.Prov } };
                }),
                ["candidates"] = L(Leaders.Candidates(g, n.Tag, "general").Where(c => !n.Generals.Contains(c.Id)), LeaderRow),
                ["maxGenerals"] = Leaders.MaxGenerals(g, n.Tag), ["hireCost"] = Leaders.HireGeneralPp, ["pp"] = R(n.Pp, 1),
            };
        }

        // ---- roads drawn by hand --------------------------------------------------------------------------------

        static object RoadPathQuote(Dictionary<string, object> a, bool send)
        {
            var g = _g;
            var provs = Ints(a, "provs");
            int level = I(a, "level", 1);
            bool rail = B(a, "rail");
            var shapes = Arg(a, "shapes") is List<object> l ? l.Select(o => o is List<object> arr ? arr.Select(x => (float)Json.Num(x)).ToArray() : null).ToList() : null;
            var q = Roads.QuotePath(g, g.Player, provs, level, rail, shapes, out _);
            if (send)
            {
                bool ok = q.Error == null && Roads.BuildPath(g, g.Player, provs, level, rail, shapes);
                return ok ? new D { ["done"] = true, ["view"] = View() } : new D { ["done"] = false, ["error"] = q.Error ?? "Cannot build it." };
            }
            return new D { ["error"] = q.Error, ["km"] = R(q.Km, 0), ["cost"] = R(q.Cost, 0), ["months"] = q.Months, ["path"] = q.Path?.Cast<object>().ToList() };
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
                ["production"] = L(n.Production, p => new D { ["kind"] = p.Kind, ["name"] = Economy.BuildName(p.Kind), ["prov"] = p.Prov, ["days"] = R(p.Days, 1), ["total"] = R(p.TotalDays, 1) }),
                ["trade"] = L(g.Trade.Where(d => !d.Offer && (d.Exporter == n.Tag || d.Importer == n.Tag)), d => DealRow(d)),
                ["cabinet"] = LeaderData.Offices.ToDictionary(o => o, o => (object)LeaderRow(Leaders.Get(n.Cabinet.TryGetValue(o, out var id) ? id : null))),
                ["ruling"] = (int)n.Ruling, ["democracy"] = Leaders.IsDemocracy(g, n),
                ["nextElection"] = n.NextElection > 0 ? Date(new GameDate(1900 + n.NextElection / 12, n.NextElection % 12 + 1)) : null,
                ["generals"] = L(n.Generals, id => LeaderRow(Leaders.Get(id))),
                ["roadProjects"] = L(n.RoadProjects, rp => new D { ["a"] = g.Roads[rp.Edge].A, ["b"] = g.Roads[rp.Edge].B, ["rail"] = rp.Rail, ["level"] = rp.Level, ["done"] = R(rp.KmDone, 0), ["total"] = R(rp.KmTotal, 0) }),
                ["modifiers"] = L(n.Modifiers, m => new D { ["name"] = m.Name, ["months"] = m.Months }),
                ["reparations"] = L(n.Reparations, r => new D { ["to"] = r.To, ["share"] = r.Share, ["months"] = r.Months }),
                ["guarantees"] = n.Guarantees.Cast<object>().ToList(), ["access"] = n.Access.Cast<object>().ToList(), ["wargoals"] = n.Wargoals.Cast<object>().ToList(),
                ["justify"] = n.JustifyTarget == null ? null : new D { ["target"] = n.JustifyTarget, ["months"] = n.JustifyMonths },
                ["acc"] = new D
                {
                    ["gdp"] = R(a.Gdp, 0), ["revenue"] = R(a.Revenue, 0), ["tax"] = R(a.Tax, 0), ["tariffs"] = R(a.Tariffs, 0), ["oilIncome"] = R(a.OilIncome, 0),
                    ["tradeIn"] = R(a.TradeIn, 0), ["tradeOut"] = R(a.TradeOut, 0), ["prodSpeed"] = R(a.ProdSpeed, 2),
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
                    ["id"] = k, ["name"] = Economy.BuildName(k), ["cost"] = R(Economy.BuildCost(g, n.Tag, k), 0), ["days"] = Economy.BuildDays(k), ["industrial"] = Economy.Industrial(k),
                    ["men"] = Economy.BuildMen(k), ["err"] = Economy.CanBuild(g, n.Tag, k),
                    ["kind"] = UnitData.Land.Values.Any(u => u.Id == k) ? "land" : UnitData.Ships.Values.Any(s => s.Id == k) ? "ship" : "air",
                }),
                ["techs"] = L(TechData.All, t => new D
                {
                    ["id"] = t.Id, ["name"] = t.Name, ["cat"] = t.Cat.ToString(), ["year"] = t.Year, ["desc"] = t.Desc, ["unlock"] = t.Unlock,
                    ["req"] = (t.Req ?? new string[0]).Cast<object>().ToList(), ["done"] = n.Techs.Contains(t.Id), ["can"] = Economy.CanResearch(n, t.Id),
                    ["cost"] = R(Economy.TechCost(g, n, t.Id), 0), ["fx"] = ModsText(t.Effects), ["grants"] = t.Grants,
                }),
                ["lawList"] = L(LawData.All, l => new D
                {
                    ["id"] = l.Id, ["name"] = l.Name, ["cat"] = l.Cat.ToString(), ["desc"] = l.Desc, ["cost"] = R(Politics.LawCost(g, n, l), 0),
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
            var lvl = me != null ? Intel.LevelAt(g, me, id) : IntelLevel.Confirmed;
            var here = Q.UnitsIn(g, id).Where(u => me == null || Intel.CanSee(g, me, u)).GroupBy(u => u.Owner)
                .Select(grp => (object)new D { ["owner"] = grp.Key, ["count"] = grp.Count(), ["units"] = grp.Select(u => (object)u.Id).ToList() }).ToList();
            var battle = g.Battles.FirstOrDefault(b => b.Prov == id);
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
            // what the player may know of the city: exact, estimated (half-revealed), or nothing
            int cv = me == null ? 3 : Intel.CityVis(g, me, id);
            g.Intel.TryGetValue(id, out var rec);
            int Known(int actual, int remembered) => cv >= 3 ? actual : cv == 2 ? (remembered >= 0 ? remembered : actual) : remembered;
            bool ownOrOcc = me != null && (p.Controller == me || p.Owner == me);
            return new D
            {
                ["cityVis"] = cv, ["port"] = Known(p.Port, rec?.Port ?? -1), ["airfield"] = Known(p.Airfield, rec?.Airfield ?? -1),
                ["resistance"] = Occupation.Occupied(p) ? R(p.Resistance, 0) : 0, ["compliance"] = Occupation.Occupied(p) ? R(p.Compliance, 0) : 0,
                ["occPolicy"] = Occupation.Occupied(p) ? Occupation.PolicyOf(g, p.Controller, p.Owner).ToString() : null,
                ["extract"] = Occupation.Occupied(p) ? R(Occupation.Extraction(g, p) * 100, 0) : 0,
                ["supply"] = me != null && (Q.Friendly(g, me, p.Controller)) ? R(Supply.At(g, me, id), 2) : -1,
                ["weather"] = Weather.Names[p.Wx], ["urban"] = Military.Urban(p), ["dmz"] = p.Dmz > g.Now,
                // captured railways: days until they carry trains and supply for the province's holder
                ["railDays"] = Math.Max(0, p.RailReady - g.Day),
                ["rivers"] = g.RoadsOf[id].Select(ei => g.Roads[ei]).Where(e => e.River).Select(e => (object)e.Other(id)).ToList(),
                ["seen"] = rec == null || rec.Seen < 0 ? -1 : g.Day - rec.Seen, ["source"] = rec?.Source, ["surveyed"] = rec == null || rec.Surveyed < 0 ? -1 : g.Day - rec.Surveyed,
                ["garrison"] = me == null ? 0 : Q.UnitsIn(g, id).Count(u => u.InCity && (u.Owner == me || Intel.CanSee(g, me, u))),
                ["garrisonCap"] = Military.GarrisonCapacity(g.Provinces[id]),
                ["id"] = id, ["owner"] = p.Owner, ["controller"] = p.Controller, ["cores"] = p.Cores.Cast<object>().ToList(), ["claims"] = p.Claims.Cast<object>().ToList(),
                ["pop"] = me == null || lvl != IntelLevel.Unknown || cv >= 1 ? R(p.Pop, 0) : -1, ["dev"] = p.Dev, ["factories"] = ownOrOcc || cv >= 3 ? p.Ind : Known(p.Ind, rec?.Ind ?? -1), ["fort"] = Known(p.Fort, rec?.Fort ?? -1), ["vp"] = p.Vp,
                ["maxFactories"] = Economy.MaxFactories(p), ["factoryLevel"] = Economy.FactoryLevelNames[Math.Min(Economy.FactoryLevelNames.Length - 1, p.Ind)],
                ["devastation"] = R(p.Devastation, 2), ["gdp"] = R(p.GdpReal * Economy.Cpi(g) * g.Nations[p.Owner].PriceLevel, 0),
                ["res"] = p.Res.ToString(), ["resActive"] = Economy.ResourceActive(p, g.Date.Y), ["coastal"] = p.Coastal,
                ["stackLimit"] = Military.StackLimit(g, p), ["forces"] = here, ["construct"] = cons, ["links"] = links,
                ["building"] = me == null ? new List<object>() : L(Me().Constructions.Where(c => c.Prov == id), c => new D { ["kind"] = c.Kind.ToString(), ["months"] = R(c.Months, 1), ["total"] = R(c.Total, 1) }),
                ["intel"] = lvl.ToString(),
                ["battle"] = battle == null ? null : BattleRow(battle),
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
                ["overlord"] = n.Overlord, ["subject"] = n.Subject.ToString(), ["sphere"] = n.Sphere, ["infamy"] = R(n.Infamy, 0),
                ["subjects"] = g.Nations.Values.Where(o => o.Alive && o.Overlord == tag).Select(o => (object)new D { ["tag"] = o.Tag, ["kind"] = o.Subject.ToString() }).ToList(),
                ["coalition"] = Negotiation.CoalitionAgainst(g, tag)?.Members.Cast<object>().ToList(),
                ["treaties"] = me == null ? 0 : g.Treaties.Count(t => t.Parties.Contains(me) && t.Parties.Contains(tag)),
                ["polIntel"] = me != null && (g.Nations[me].GetFlag("polintel:" + tag) > g.Day || Intel.Network(g, me, tag) >= Intel.ExactThreshold),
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
            // how far the group can march in a month, by road and rail (after getting under way)
            double budget = 30;
            double prep = grp.Max(u => Math.Max(u.Prep, Military.Moving(u.Stance) ? 0 : Military.PrepDays(u.Stance)));
            var zocSet = Roads.Zoc(g, g.Player);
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
                    // (a reach never slips between two provinces in the enemy's zone of control)
                    if (ce != 'm') continue;
                    // [province, days, within the month, how, within the week]
                    move.Add(new List<object> { id, R(d + prep, 1), d <= budget, via.TryGetValue(id, out var m) ? m.ToString() : "", d + prep <= 7 });
                }
                foreach (int ei in g.RoadsOf[id])
                {
                    var e = g.Roads[ei];
                    int nb = e.Other(id);
                    char mode = Roads.Mode(g, tag, e, id, nb);
                    if (mode == '\0') continue;
                    if (zocSet.Contains(id) && zocSet.Contains(nb) && g.Provinces[nb].Controller != tag && Q.HostileUnitsIn(g, tag, nb).Count == 0) continue;
                    double t = 0;
                    foreach (var u in grp) t = Math.Max(t, Roads.EdgeDays(g, u, e, mode));
                    double nd = d + t;
                    if (nd > budget * 2) continue;
                    if (dist.TryGetValue(nb, out double old) && old <= nd) continue;
                    if (dist.ContainsKey(nb)) pq.Remove((old, nb));
                    dist[nb] = nd;
                    via[nb] = mode;
                    pq.Add((nd, nb));
                }
            }
            // the enemy's zone of control near us, and the reach for reinforcing battles (a few days' march)
            var zoc = Roads.Zoc(g, tag).Where(p => dist.ContainsKey(p) || attack.Contains(p)).ToList();
            var support = dist.Where(kv => kv.Value + prep <= Orders.ReinforceDays).Select(kv => kv.Key).ToList();
            return new D { ["from"] = from, ["budget"] = R(budget, 1), ["move"] = move, ["attack"] = attack.Cast<object>().ToList(), ["zoc"] = zoc.Cast<object>().ToList(), ["support"] = support.Cast<object>().ToList() };
        }

        static object Preview(List<int> ids, int target)
        {
            var g = _g;
            var grp = ids.Where(g.Units.ContainsKey).Select(i => g.Units[i]).Where(u => u.Owner == g.Player && u.Transit == null).ToList();
            if (grp.Count == 0 || Q.HostileUnitsIn(g, g.Player, target).Count == 0) return null;
            var pv = Military.Preview(g, grp.Where(u => u.Prov == grp[0].Prov).ToList(), target);
            return new D { ["atk"] = R(pv.Atk, 1), ["def"] = R(pv.Def, 1), ["ratio"] = R(pv.Ratio, 2), ["notes"] = pv.Notes.Cast<object>().ToList() };
        }

        static object Move(List<int> ids, int target, int join = 0, byte mode = 0, bool city = false, float gx = -1, float gy = -1)
        {
            var g = _g;
            var sel = ids.Where(g.Units.ContainsKey).Select(i => g.Units[i]).Where(u => u.Owner == g.Player).ToList();
            if (sel.Count == 0) return new D { ["msg"] = "No divisions of ours selected", ["error"] = true, ["view"] = Lite(false) };
            string msg = null;
            bool failed = false;
            // troops at sea change course for the target
            var atSea = sel.Where(u => u.Transit != null).ToList();
            if (atSea.Count > 0)
            {
                var err = Naval.Redirect(g, atSea, target, -1);
                msg = err ?? (Q.CanEnter(g, g.Player, g.Provinces[target]) == 'a' ? $"The convoy steers for {g.Provinces[target].Name}: an amphibious assault." : $"The convoy changes course for {g.Provinces[target].Name}.");
                if (err == null) Orders.Issue(g, atSea, OrderType.Embark, new[] { new Waypoint { Prov = target } });
                failed |= err != null;
                sel = sel.Where(u => u.Transit == null).ToList();
            }
            bool field = gx >= 0 && !city && join == 0;
            foreach (var grp in sel.GroupBy(u => u.Prov).ToList())
            {
                var list = grp.ToList();
                var why = list.Select(Orders.CanOrder).FirstOrDefault(x => x != null);
                if (why != null) { msg = $"Cannot move: {why.ToLower()}"; failed = true; continue; }
                if (grp.Key == target)
                {
                    if (field)
                    {
                        // within the province: straight across country to the point (turning back if bound elsewhere)
                        foreach (var u in list) { u.Path.Clear(); u.EdgeKm = 0; u.InCity = false; if (u.Stance == Stance.Entrench) u.Entrench = 0; if (!Military.Moving(u.Stance)) u.Stance = Stance.March; }
                        Orders.Issue(g, list, OrderType.Move, new[] { new Waypoint { Prov = target, X = gx, Y = gy } });
                        Military.SetFieldGoal(g, list, target, gx, gy);
                        msg = "Moving to the position.";
                        continue;
                    }
                    var r0 = Military.MoveUnits(g, list, target, join, mode, city);
                    if (r0.Reason != null) failed = true;
                    msg = r0.Reason ?? (city ? $"The troops enter {g.Provinces[target].Name}." : join > 0 ? "Merged." : null);
                    continue;
                }
                var res = Military.MoveUnits(g, list, target, join, mode, city, through: true);
                if (!res.Moved)
                {
                    // no way by land: across the sea, from this coast or from the nearest harbour we can reach
                    var here = g.Provinces[grp.Key];
                    var dest = g.Provinces[target];
                    if (dest.SeaCell >= 0 && Q.CanEnter(g, g.Player, dest) != '\0')
                    {
                        if (here.SeaCell >= 0)
                        {
                            string err = Military.CanTransport(g, g.Player, grp.Key, target, list.Count);
                            if (err == null)
                            {
                                Naval.Sail(g, list, target, -1);
                                Orders.Issue(g, list, OrderType.Embark, new[] { new Waypoint { Prov = target } });
                                msg = $"The troops embark for {dest.Name}: about {Military.TransportDays(g, grp.Key, target, g.Player)} days at sea{(Q.CanEnter(g, g.Player, dest) == 'a' ? " — an amphibious assault" : "")}.";
                                continue;
                            }
                            msg = $"Cannot embark: {err.ToLower()}";
                            failed = true;
                            continue;
                        }
                        var port = NearestPort(g, list, grp.Key);
                        if (port > 0)
                        {
                            var err2 = Naval.CanSail(g, g.Player, port, target, -1, list.Count, out _, out _);
                            if (err2 == null)
                            {
                                var rp = Military.MoveUnits(g, list, port);
                                if (rp.Moved)
                                {
                                    foreach (var u in list) u.After = new SeaOrder { Port = port, DestProv = target, DestCell = -1 };
                                    Orders.Issue(g, list, OrderType.Embark, new[] { new Waypoint { Prov = port }, new Waypoint { Prov = target } });
                                    msg = $"Marching to {g.Provinces[port].Name} ({Math.Ceiling(rp.Days)} days) to embark for {dest.Name}.";
                                    continue;
                                }
                            }
                            else { msg = $"Cannot embark: {err2.ToLower()}"; failed = true; continue; }
                        }
                    }
                    msg = res.Reason ?? "No route";
                    failed = true;
                    continue;
                }
                if (field)
                {
                    Military.SetFieldGoal(g, list, target, gx, gy);
                    foreach (var u in list) if (u.Order?.Next != null) { u.Order.Next.X = gx; u.Order.Next.Y = gy; }
                }
                bool through = res.Steps.Take(res.Steps.Count - 1).Any(p => Q.CanEnter(g, g.Player, g.Provinces[p]) == 'a');
                if (Q.HostileUnitsIn(g, g.Player, target).Count > 0 && res.Steps.Count == 1) msg = $"Advancing to attack {g.Provinces[target].Name}: contact in about {Math.Max(1, Math.Ceiling(res.Days * 0.45))} days.";
                else msg = $"On the march: about {Math.Max(1, Math.Ceiling(res.Days))} days to {g.Provinces[target].Name}{(through ? ", taking the enemy provinces on the way" : "")}.";
            }
            Cache.TouchUnits(g);
            return new D { ["msg"] = msg, ["error"] = failed, ["battle"] = null, ["view"] = Lite(false) };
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
            e.Shape == null ? null : e.Shape.Select(v => (object)Math.Round(v, 1)).ToList(),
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
