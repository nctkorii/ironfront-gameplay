using System;
using System.Collections.Generic;
using System.Linq;
using IronFront.Core.Data;
using IronFront.Core.Sim;
using IronFront.Core.Util;
using IronFront.Web;

namespace IronFront.Tools
{
    /// <summary>
    /// Battle plans, milestone 2: what a plan tells the player (dangers, the supply forecast, the engine's odds, how each
    /// battle ended), how it plans (doctrine and the general), the shapes a plan can take (chained objectives, a whole
    /// border, a fallback line, a landing), the railways changing hands, and the computer's own plans — including a front
    /// pushed back. Each scenario starts from the "planwar" fixture (or "planwar-ai", where Japan attacks).
    /// </summary>
    public static partial class PlanTest
    {
        /// <summary>Days pass (decisions are answered with the first option, as in the main run); `each` runs every evening.</summary>
        static void Tick(int n, Func<bool> each = null)
        {
            for (int i = 0; i < n; i++)
            {
                var r = Json.Obj(Json.Parse(WebGame.Dispatch("tick", "{\"days\":1}")));
                var v = Json.Obj(r["data"]);
                if (v.TryGetValue("pending", out var pend) && pend != null)
                    foreach (var x in Json.Arr(pend).Select(Json.Obj)) WebGame.Dispatch("resolve", "{\"id\":" + Json.Num(x["id"]) + ",\"option\":0}");
                if (each != null && each()) return;
            }
        }

        static void Fixture(string name = "planwar")
        {
            var r = Call("fixture", "{\"name\":\"" + name + "\"}");
            if (!Ok(r)) throw new Exception("fixture " + name + ": " + Err(r));
        }

        static List<Unit> Corps() => G.Units.Values.Where(u => u.Owner == "CHI" && u.Prov == P("Tsinan") && Formations.Get(G, u.Formation)?.Name == "Shantung Corps").OrderBy(u => u.Id).ToList();
        static Unit Cut() => G.Units.Values.First(u => u.Owner == "CHI" && u.Prov == P("Laichow"));
        static string Cmd(int id, string cmd) => Err(Call("planCmd", "{\"id\":" + id + ",\"cmd\":\"" + cmd + "\"}"));
        static Unit AddUnit(GameState g, string tag, int prov, UnitType t)
        {
            var u = new Unit { Id = g.NextUnitId++, Owner = tag, Type = t, Prov = prov, Exp = 0.1, Org = 100, Str = 100, Supply = 1, Brigades = Formations.Template(t, g.Date.Y) };
            u.Name = DivisionNames.Next(g, tag, t);
            g.Units[u.Id] = u;
            return u;
        }

        static List<int> NumList(object o) => o == null ? new List<int>() : Json.Arr(o).Select(x => (int)Json.Num(x)).ToList();
        static string Names_(IEnumerable<int> ids) => string.Join(", ", ids.Select(N));

        static void RunMore()
        {
            Dangers();
            Profile();
            Chained();
            WholeBorder();
            FallbackLine();
            Landing();
            Rail();
            AiPlans();
            Pushback();
        }

        // ---- dangers, the supply forecast and the odds at the spearhead -----------------------------------------------------

        static void Dangers()
        {
            Console.WriteLine("— what the plan tells the player: dangers, the supply forecast, the odds at the spearhead");
            Fixture();
            var g = G;
            var corps = Corps();
            var cut = Cut();
            Call("planCreate", "{\"units\":" + Ids(corps.Select(u => u.Id)) + ",\"front\":[" + P("Tsingchow") + "," + P("Kiaochow") + "],\"objective\":" + P("Chefoo") + "}");
            var p = g.Plans.Single();
            Check("no danger while the corps stands supplied at Tsinan", p.Warnings.Count == 0, string.Join(" | ", p.Warnings));
            Call("planEdit", "{\"id\":" + p.Id + ",\"add\":[" + cut.Id + "]}");
            var lv = Supply.Levels(g, "CHI");
            Check("the cut-off Laichow division assigned: the pocket is flagged at once (no supply line reaches it; the engine's level there is 0)",
                p.Warnings.Any(w => w.StartsWith("Laichow is cut off: no supply line reaches it (1 division of the plan)")) && p.Danger.Contains(P("Laichow")) && lv[P("Laichow")] <= 0.0001,
                string.Join(" | ", p.Warnings) + $"; engine level {lv[P("Laichow")]:0.00}");
            Check("supplied Tsinan is not", !p.Danger.Contains(P("Tsinan")) && lv[P("Tsinan")] > 0.3);
            var pv = PlanView(p.Id);
            Check("the interface gets the same warnings and danger provinces",
                Json.Arr(pv["warnings"]).Cast<string>().SequenceEqual(p.Warnings) && NumList(pv["danger"]).SequenceEqual(p.Danger));

            // the forecast: Supply.Forecast with the axis taken, province by province
            var ahead = p.Axis.Where(x => g.Provinces[x].Controller != "CHI").ToList();
            var fc = Supply.Forecast(g, "CHI", ahead);
            bool same = p.Forecast.Count == p.Axis.Count && p.Axis.Select((x, i) => Math.Abs(p.Forecast[i] - (ahead.Contains(x) ? fc[x] : lv[x])) < 1e-6).All(b => b);
            Check("a supply forecast for each province of the axis, as the engine computes it with the axis taken", same && ahead.Count > 0,
                string.Join(", ", p.Axis.Select((x, i) => $"{N(x)} {(i < p.Forecast.Count ? p.Forecast[i] : -1):0.00}/{(ahead.Contains(x) ? fc[x] : lv[x]):0.00}")));
            Check("and the interface shows it", Json.Arr(pv["forecast"]).Count == p.Axis.Count);

            // the odds: the engine's Preview for the divisions facing the spearhead province
            Call("planEdit", "{\"id\":" + p.Id + ",\"objective\":" + P("Tsingchow") + "}");
            var who = p.Units.Where(x => x.Target == p.OddsAt && !x.Manual).Select(x => g.Units[x.Unit]).ToList();
            double exp = Military.Preview(g, who, P("Tsingchow")).Ratio;
            Check("with Tsingchow the objective, the odds shown there are the engine's estimate for the divisions facing it",
                p.OddsAt == P("Tsingchow") && who.Count > 0 && Math.Abs(p.Odds - exp) < 1e-9, $"at {N(p.OddsAt)}: shown {p.Odds:0.000}, engine {exp:0.000} ({who.Count} divisions)");
            pv = PlanView(p.Id);
            Check("the interface gets the same odds (to two places) and province", Math.Abs(Json.Num(pv["odds"]) - p.Odds) < 0.0051 && (int)Json.Num(pv["oddsAt"]) == P("Tsingchow"));
            Call("planEdit", "{\"id\":" + p.Id + ",\"objective\":" + P("Kiaochow") + "}");
            Check("an undefended province ahead (Kiaochow) shows no odds: it is open", p.OddsAt == P("Kiaochow") && p.Odds == 0, $"{N(p.OddsAt)} {p.Odds:0.00}");

            // readiness: built only by divisions in supply
            Fixture();
            g = G;
            cut = Cut();
            int face = g.Provinces[P("Laichow")].Neighbors.First(x => BattlePlans.OnBorder(g, "CHI", x) && BattlePlans.Stages(g, "CHI", x).Contains(P("Laichow")));
            Call("planCreate", "{\"units\":[" + cut.Id + "],\"front\":[" + face + "]}");
            var op = g.Plans.Single();
            Tick(5);
            Check("a plan whose only division is out of supply builds no readiness (in its place, 5 days)",
                op.Units.Single().Task == PlanTask.InPosition && cut.Oos && op.Readiness == 0, $"{op.Units.Single().Task}, readiness {op.Readiness:0.00}");
        }

        // ---- doctrine and the general -------------------------------------------------------------------------------------

        static void Profile()
        {
            Console.WriteLine("— how a nation plans: doctrine and the general in command");
            Fixture();
            var g = G;
            var n = g.Nations["CHI"];
            var doctrine = new[] { "general_staff", "combined_arms", "field_telephone", "tactical_radio", "blitzkrieg" };
            n.Techs.RemoveAll(doctrine.Contains);
            var corps = Corps();
            int fid = corps[0].Formation;
            foreach (var f in g.Formations.Values) f.Commanders.Clear();
            Call("planCreate", "{\"units\":" + Ids(corps.Select(u => u.Id)) + ",\"front\":[" + P("Tsingchow") + "]}");
            var p = g.Plans.Single();
            var pl = BattlePlans.Planning(g, p);
            Check("no doctrine, no general: +10% at full readiness, built in 14 days (1/14 on the first day, all in place)",
                Math.Abs(pl.cap - 0.1) < 1e-9 && Math.Abs(pl.speed - 1) < 1e-9 && !pl.fullDefence && Math.Abs(p.Readiness - 1.0 / 14) < 1e-9, $"cap {pl.cap}, speed {pl.speed}, readiness {p.Readiness:0.0000}");
            Call("planCmd", "{\"id\":" + p.Id + ",\"cmd\":\"cancel\"}");

            n.Techs.Add("general_staff");
            n.Techs.Add("field_telephone");
            string yuan = "CHI:general:Yuan Shikai";
            if (!n.Generals.Contains(yuan)) n.Generals.Add(yuan);
            string ac = Formations.AddCommander(g, "CHI", fid, yuan);
            Call("planCreate", "{\"units\":" + Ids(corps.Select(u => u.Id)) + ",\"front\":[" + P("Tsingchow") + "]}");
            p = g.Plans.Single();
            pl = BattlePlans.Planning(g, p);
            double speed = 1.15 * 1.5;
            Check("General Staff raises the bonus to +20%; telephones and an organiser (Yuan Shikai) speed planning ×1.15 ×1.5",
                ac == null && Math.Abs(pl.cap - 0.2) < 1e-9 && Math.Abs(pl.speed - speed) < 1e-9 && Math.Abs(p.Readiness - speed / 14) < 1e-9,
                $"{ac}; cap {pl.cap}, speed {pl.speed:0.000}, readiness {p.Readiness:0.0000} (expected {speed / 14:0.0000})");
            Check("and says so, part by part", pl.parts.Any(x => x.StartsWith("General Staff")) && pl.parts.Any(x => x.StartsWith("Field Telephones")) && pl.parts.Any(x => x.StartsWith("Yuan Shikai (Organiser)")), string.Join("; ", pl.parts));
            var pv = PlanView(p.Id);
            Check("the interface gets the cap, the speed and the parts", Math.Abs(Json.Num(pv["cap"]) - 0.2) < 1e-6 && Math.Abs(Json.Num(pv["speed"]) - speed) < 0.0051 && Json.Arr(pv["planning"]).Count == pl.parts.Count);
            p.Readiness = 0.5;
            var prev = Military.Preview(g, corps.Where(u => u.Type == UnitType.Inf).ToList(), P("Tsingchow"));
            Check("the engine's battle estimate carries the bonus (+20% × 50% readiness = +10%)", prev.Notes.Contains("Planning bonus +10%"), string.Join("; ", prev.Notes));

            // on defence: half the bonus, in full under a defensive general
            var jap = g.Units.Values.Where(u => u.Owner == "JAP" && u.Prov == P("Tsingchow")).ToList();
            double Def(double ready) { p.Readiness = ready; return Military.Preview(g, jap, P("Tsinan")).Def; }
            double d0 = Def(0), d1 = Def(1);
            Check("defending, a division in a plan gets half the bonus (+10% at full readiness)", Math.Abs(d1 / d0 - 1.1) < 1e-6, $"{d1 / d0:0.0000}×");
            string song = "CHI:general:Song Qing";
            if (!n.Generals.Contains(song)) n.Generals.Add(song);
            Formations.RemoveCommander(g, fid, yuan);
            ac = Formations.AddCommander(g, "CHI", fid, song);
            pl = BattlePlans.Planning(g, p);
            d0 = Def(0); d1 = Def(1);
            Check("under a defensive general (Song Qing) the bonus counts in full on defence (+20%)", ac == null && pl.fullDefence && Math.Abs(d1 / d0 - 1.2) < 1e-6, $"{ac}; {d1 / d0:0.0000}×");
        }

        // ---- chained objectives, and how each battle ended -----------------------------------------------------------------

        static void Chained()
        {
            Console.WriteLine("— chained objectives: Kiaochow, then Chefoo");
            Fixture();
            var g = G;
            var corps = Corps();
            var cut = Cut();
            var bad = Call("planCreate", "{\"units\":" + Ids(corps.Select(u => u.Id)) + ",\"front\":[" + P("Tsingchow") + "],\"objectives\":[" + P("Kiaochow") + "," + P("Weihaiwei") + "]}");
            Check("a chain through neutral Weihaiwei is refused, saying why", !Ok(bad) && (Err(bad) ?? "").Contains("British Empire") && g.Plans.Count == 0, Err(bad));
            var r = Call("planCreate", "{\"units\":" + Ids(corps.Select(u => u.Id).Append(cut.Id)) + ",\"front\":[" + P("Tsingchow") + "," + P("Kiaochow") + "],\"objectives\":[" + P("Kiaochow") + "," + P("Chefoo") + "]}");
            var p = g.Plans.SingleOrDefault();
            Check("plan created with two objectives in turn", Ok(r) && p != null && p.Objective == P("Kiaochow") && p.Next.SequenceEqual(new[] { P("Chefoo") }), Err(r) ?? "");
            var legs = BattlePlans.Legs(g, p);
            Check("the second leg runs from Kiaochow to Chefoo over land, avoiding neutral ground", legs.Count == 1 && legs[0].First() == P("Kiaochow") && legs[0].Last() == P("Chefoo") && !legs[0].Contains(P("Tsingtao")) && !legs[0].Contains(P("Weihaiwei")), string.Join(" → ", legs.SelectMany(l => l).Select(N)));
            var pv = PlanView(p.Id);
            Check("the interface gets the chain and its legs", NumList(pv["next"]).SequenceEqual(p.Next) && Json.Arr(pv["legs"]).Count == 1);
            Check("executing", Cmd(p.Id, "execute") == null && p.Status == PlanStatus.Executing);
            int switched = -1;
            string note = null;
            var lasts = new Dictionary<int, string>();
            Tick(200, () =>
            {
                if (switched < 0 && p.Objective == P("Chefoo")) { switched = G.Day; note = p.Note; }
                foreach (var pu in p.Units) if (pu.Last != null) lasts[pu.Unit] = pu.Last;
                return p.Status == PlanStatus.Completed;
            });
            Check("Kiaochow taken, the plan goes on to Chefoo, and says so", switched >= 0 && note == "Kiaochow taken: on to Chefoo" && p.Taken.Contains(P("Kiaochow")), $"day {switched}: {note}");
            Check("the log tells the player", g.Log.Any(l => l.Text.Contains("Kiaochow is taken; the offensive goes on to Chefoo")));
            Check("Chefoo taken: the chain is complete", p.Status == PlanStatus.Completed && g.Provinces[P("Chefoo")].Controller == "CHI" && p.Next.Count == 0, $"{p.Status}, Chefoo {g.Provinces[P("Chefoo")].Controller}, day {g.Day}");
            Console.WriteLine("    battle reports: " + string.Join(" | ", lasts.Values.Distinct().Take(4)));
            var took = p.Units.FirstOrDefault(x => (x.Last ?? "").StartsWith("Took "));
            Check("a division reports the battle it won: where, how long, the casualties on each side",
                took != null && System.Text.RegularExpressions.Regex.IsMatch(took.Last, @"^Took (Tsingchow|Chefoo) after \d+ days? of battle \(casualties .+ against .+\)$"), took?.Last ?? "(none)");
            Check("the interface shows it with the day it came", took != null && (string)UnitView(PlanView(p.Id), took.Unit)["last"] == took.Last && (int)Json.Num(UnitView(PlanView(p.Id), took.Unit)["lastDay"]) == took.LastDay);
        }

        // ---- the whole border ----------------------------------------------------------------------------------------------

        static void WholeBorder()
        {
            Console.WriteLine("— a front along the whole border with Japan");
            Fixture();
            var g = G;
            var corps = Corps();
            var cand = Json.Obj(Call("planCandidates")["data"]);
            var jap = Json.Arr(cand["enemies"]).Select(Json.Obj).FirstOrDefault(e => (string)e["tag"] == "JAP");
            var border = BattlePlans.Border(g, "CHI", "JAP");
            Check("the drawing mode offers Japan, with the length of its border", jap != null && (int)Json.Num(jap["count"]) == border.Count, $"{border.Count}: {Names_(border)}");
            var bad = Call("planCreate", "{\"units\":" + Ids(corps.Select(u => u.Id)) + ",\"enemy\":\"GER\"}");
            Check("a whole front against a nation we are not at war with is refused", !Ok(bad) && (Err(bad) ?? "").Contains("not at war"), Err(bad));
            var r = Call("planCreate", "{\"units\":" + Ids(corps.Select(u => u.Id)) + ",\"enemy\":\"JAP\"}");
            var p = g.Plans.SingleOrDefault();
            Check("plan created: the front is the whole border", Ok(r) && p != null && p.Enemy == "JAP" && new HashSet<int>(p.Front).SetEquals(border), Err(r) ?? Names_(p?.Front ?? new List<int>()));
            var shantung = new HashSet<int> { P("Tsingchow"), P("Kiaochow"), P("Chefoo") };
            Check("the border runs through more than one theatre (Shantung and beyond the sea)", border.Any(x => !shantung.Contains(x)), Names_(border.Where(x => !shantung.Contains(x))));
            Check("every division of the corps takes a place in Shantung, the theatre it stands in", p.Units.All(x => shantung.Contains(x.Target)), string.Join(", ", p.Units.Select(x => N(x.Target))));
            Military.SetControl(g, P("Kiaochow"), "CHI");
            Supply.Invalidate(g);
            BattlePlans.Step(g, p);
            Check("Kiaochow taken back: the front follows the border", new HashSet<int>(p.Front).SetEquals(BattlePlans.Border(g, "CHI", "JAP")) && !p.Front.Contains(P("Kiaochow")) && p.Taken.Contains(P("Kiaochow")), Names_(p.Front));
            Check("no stretch of the Shantung front is left bare", p.Front.Where(shantung.Contains).All(f => p.Units.Any(x => x.Target == f)), string.Join(", ", p.Front.Where(shantung.Contains).Select(f => $"{N(f)}:{p.Units.Count(x => x.Target == f)}")));
        }

        // ---- the fallback line ---------------------------------------------------------------------------------------------

        static void FallbackLine()
        {
            Console.WriteLine("— a fallback line: retire, dig in, and go back to the front");
            Fixture();
            var g = G;
            var corps = Corps();
            var tsinan = g.Provinces[P("Tsinan")];
            var line = tsinan.Neighbors.Where(x => g.Provinces[x].Controller == "CHI" && !g.Provinces[x].Neighbors.Any(y => BattlePlans.Hostile(g, "CHI", y))).OrderBy(x => x).Take(2).ToList();
            // (Tsingchow reinforced, so that the battle for it lasts: the fallback is ordered while it is fought)
            for (int i = 0; i < 5; i++) AddUnit(g, "JAP", P("Tsingchow"), UnitType.Inf).Entrench = 2;
            Call("planCreate", "{\"units\":" + Ids(corps.Select(u => u.Id)) + ",\"front\":[" + P("Tsingchow") + "],\"objective\":" + P("Tsingchow") + "}");
            var p = g.Plans.Single();
            string e = Cmd(p.Id, "fallback");
            Check("falling back with no line drawn is refused, saying why", e != null && e.Contains("fallback line"), e);
            var bad = Call("planEdit", "{\"id\":" + p.Id + ",\"fallback\":[" + P("Tsingchow") + "]}");
            Check("a fallback line through enemy ground is refused", !Ok(bad) && (Err(bad) ?? "").Contains("not ours"), Err(bad));
            var ed = Call("planEdit", "{\"id\":" + p.Id + ",\"fallback\":" + Ids(line) + "}");
            Check($"the line drawn behind Tsinan ({Names_(line)})", Ok(ed) && p.Fallback.SequenceEqual(line) && line.Count > 0, Err(ed) ?? "");
            Check("the interface gets it", NumList(PlanView(p.Id)["fallback"]).SequenceEqual(line));
            Cmd(p.Id, "execute");
            Tick(15, () => p.Units.Any(x => x.Task == PlanTask.Fighting));
            bool fighting = p.Units.Any(x => g.Units[x.Unit].Battle != 0);
            int day0 = g.Day;
            e = Cmd(p.Id, "fallback");
            Check("fall back in the middle of the battle: the attack is called off, every division leaves it", fighting && e == null && p.Status == PlanStatus.FallingBack && p.Units.All(x => g.Units[x.Unit].Battle == 0), $"{e}; was fighting: {fighting}");
            int attacks = 0;
            Tick(30, () =>
            {
                attacks += p.Units.Count(x => g.Units[x.Unit].Order is var o && o != null && o.Type == OrderType.Attack && o.Plan == p.Id && o.Issued > day0);
                return p.Units.All(x => x.Task == PlanTask.DugIn && g.Units[x.Unit].Entrench > 0);
            });
            Check("each division on the line, dug in (and none sent to attack meanwhile)", p.Units.All(x => line.Contains(g.Units[x.Unit].Prov) && x.Task == PlanTask.DugIn && g.Units[x.Unit].Stance == Stance.Entrench) && attacks == 0,
                string.Join(", ", p.Units.Select(x => $"{N(g.Units[x.Unit].Prov)} {x.Task}")) + $"; {attacks} attacks");
            Check("the line held in both places, and the reasons say where", line.All(f => p.Units.Any(x => x.Stage == f)) && p.Units.All(x => x.Reason.StartsWith("Dug in on the fallback line at ") || x.Reason.StartsWith("Digging in")), p.Units[0].Reason);
            Check("digging in by the plan is not a manual order", p.Units.All(x => !x.Manual));
            Check("the plan's status reaches the interface", (string)PlanView(p.Id)["status"] == "FallingBack" && (string)UnitView(PlanView(p.Id), p.Units[0].Unit)["task"] == "DugIn");
            e = Cmd(p.Id, "front");
            Check("back to the front: the plan is prepared again", e == null && p.Status == PlanStatus.Preparing);
            Tick(25, () => p.Units.All(x => x.Task == PlanTask.InPosition));
            Check("and every division is back in its place facing Tsingchow", p.Units.All(x => x.Task == PlanTask.InPosition && g.Units[x.Unit].Prov == P("Tsinan")), string.Join(", ", p.Units.Select(x => $"{N(g.Units[x.Unit].Prov)} {x.Task}")));
        }

        // ---- a landing -----------------------------------------------------------------------------------------------------

        static void Landing()
        {
            Console.WriteLine("— a landing: embark at a harbour of ours, cross, take the shore");
            Fixture();
            var g = G;
            var n = g.Nations["CHI"];
            // the shore: undefended Kiaochow if our harbour is not next door (else Chefoo)
            int shore = 0, port = 0;
            foreach (var name in new[] { "Kiaochow", "Chefoo" })
            {
                var chk = Json.Obj(Call("planCheck", "{\"front\":[" + P(name) + "],\"landing\":true}")["data"]);
                int pt = (int)Json.Num(chk["port"]);
                if (chk["error"] == null && pt > 0 && !g.Provinces[pt].Neighbors.Contains(P(name))) { shore = P(name); port = pt; break; }
                Console.WriteLine($"    {name}: {chk["error"] ?? "port " + N(pt) + " (next door)"}");
            }
            Check("a landing can be planned on the Shantung coast from a harbour of ours", shore > 0, $"{N(shore)} from {N(port)}");
            if (shore == 0) return;
            var two = Corps().Where(u => u.Type == UnitType.Inf).Take(2).ToList();
            n.Navy[(int)ShipType.TR] = 0;
            var r = Call("planCreate", "{\"units\":" + Ids(two.Select(u => u.Id)) + ",\"front\":[" + shore + "],\"landing\":true,\"objective\":" + shore + "}");
            var p = g.Plans.SingleOrDefault();
            Check("plan created: the divisions make for the harbour", Ok(r) && p != null && p.Landing && p.Port == port && p.Units.All(x => x.Stage == port), Err(r) ?? "");
            Tick(40, () => p.Units.All(x => x.Task == PlanTask.InPosition));
            Check($"in harbour at {N(port)}, ready to embark", p.Units.All(x => x.Task == PlanTask.InPosition && x.Reason.StartsWith("In harbour at ")), string.Join(" | ", p.Units.Select(x => $"{x.Task}: {x.Reason}")));
            Cmd(p.Id, "execute");
            Check("without troopships the landing cannot sail, and says why", p.Units.All(x => x.Task == PlanTask.Blocked && x.Reason.Contains("troopships")), p.Units[0].Reason);
            n.Navy[(int)ShipType.TR] = 6;
            var seen = new HashSet<PlanTask>();
            bool atSea = false;
            Tick(60, () =>
            {
                foreach (var x in p.Units) seen.Add(x.Task);
                atSea |= two.Any(u => u.Transit != null);
                return p.Status == PlanStatus.Completed;
            });
            Console.WriteLine("    tasks: " + string.Join(", ", seen.OrderBy(t => t)));
            Check("with troopships: embarked, crossed by sea", atSea && seen.Contains(PlanTask.Embarking) && (seen.Contains(PlanTask.AtSea) || seen.Contains(PlanTask.Landing)), string.Join(", ", seen));
            Check($"{N(shore)} taken from the sea: the plan is complete", p.Status == PlanStatus.Completed && g.Provinces[shore].Controller == "CHI" && two.Any(u => u.Prov == shore), $"{p.Status}, {g.Provinces[shore].Controller}; at {Names_(two.Select(u => u.Prov))}");
            Check("no division set foot in neutral Tsingtao or Weihaiwei", two.All(u => u.Prov != P("Tsingtao") && u.Prov != P("Weihaiwei")));
        }

        // ---- railways changing hands ---------------------------------------------------------------------------------------

        static void Rail()
        {
            Console.WriteLine("— railways changing hands: converted when taken, repaired when taken back");
            Fixture();
            var g = G;
            RoadEdge edge = null;
            int a = 0, b = 0;
            foreach (var e in g.Roads)
            {
                if (e.Rail <= 0) continue;
                var pa = g.Provinces[e.A];
                var pb = g.Provinces[e.B];
                if (pa.Owner != "CHI" || pa.Controller != "CHI" || pb.Controller != "CHI" || pa.Id == g.Nations["CHI"].Capital) continue;
                if (Roads.Mode(g, "CHI", e, e.A, e.B) != 'r') continue;
                edge = e; a = e.A; b = e.B;
                break;
            }
            Check("a working Chinese railway away from the front", edge != null, edge == null ? "" : $"{N(a)}–{N(b)}");
            if (edge == null) return;
            Military.SetControl(g, a, "JAP");
            Check($"taken by the enemy, {N(a)}'s railways need {Military.RailConvertDays} days' conversion", g.Provinces[a].RailReady == g.Day + Military.RailConvertDays);
            Military.SetControl(g, a, "CHI");
            Check($"taken back, {Military.RailRepairDays} days' repair", g.Provinces[a].RailReady == g.Day + Military.RailRepairDays);
            Check("meanwhile no train runs there (troops march)", Roads.Mode(g, "CHI", edge, a, b) != 'r' && Roads.Mode(g, "CHI", edge, b, a) != 'r');
            var pd = Json.Obj(Call("province", "{\"id\":" + a + "}")["data"]);
            Check("the province panel says how long", (int)Json.Num(pd["railDays"]) == Military.RailRepairDays, $"{pd["railDays"]}");
            Tick(Military.RailRepairDays);
            Check("repaired: the trains run again", Roads.Mode(g, "CHI", edge, a, b) == 'r' && (int)Json.Num(Json.Obj(Call("province", "{\"id\":" + a + "}")["data"])["railDays"]) == 0);
        }

        // ---- the computer's plans ------------------------------------------------------------------------------------------

        static void AiPlans()
        {
            Console.WriteLine("— the computer's plans (Japan)");
            Fixture();
            var g = G;
            Tick(4);
            Check("held back by its war aims (hold), Japan makes no offensive plans: its divisions hold their ground",
                !g.Plans.Any(x => x.Owner == "JAP") && g.Units.Values.Count(u => u.Owner == "JAP" && u.Prov == P("Tsingchow")) == 1 && g.Units.Values.Count(u => u.Owner == "JAP" && u.Prov == P("Chefoo")) == 2);
            g.Nations["JAP"].Flags.Remove("hold:CHI");
            Tick(4);
            var jp = g.Plans.Where(x => x.Owner == "JAP").ToList();
            var border = BattlePlans.Border(g, "JAP", "CHI");
            Check("free to attack, Japan plans its war with us through the same plans: one per stretch of the border", jp.Count > 1 && jp.All(x => x.Ai) && new HashSet<int>(jp.SelectMany(x => x.Front)).SetEquals(border),
                string.Join(" | ", jp.Select(x => $"{x.Name}: {Names_(x.Front)} ({x.Units.Count})")));
            var shan = jp.FirstOrDefault(x => x.Front.Contains(P("Tsinan")));
            var japShan = g.Units.Values.Where(u => u.Owner == "JAP" && new[] { "Tsingchow", "Chefoo", "Kiaochow" }.Select(P).Contains(u.Prov)).ToList();
            Check("its Shantung divisions are in the Shantung plan, facing Shantung", shan != null && japShan.Count > 0 && japShan.All(u => u.Plan == shan.Id) && shan.Units.All(x => shan.Front.Contains(x.Target)),
                shan == null ? "" : string.Join(", ", shan.Units.Select(x => $"{G.Units[x.Unit].Name}→{N(x.Target)}")));
            Check("each with an objective of ours", jp.All(x => x.Objective > 0 && g.Provinces[x.Objective].Controller == "CHI"), string.Join(", ", jp.Select(x => N(x.Objective))));
            Check("the player does not see the enemy's plans", jp.All(x => PlanView(x.Id) == null));
            Check("their divisions are left to the plan by the rest of the computer's generals", jp.SelectMany(x => x.Units).All(x => !x.Manual));
            // free to attack, but outnumbered: it does not throw its divisions away
            int risky = 0;
            var holding = new List<string>();
            Tick(30, () =>
            {
                foreach (var x in g.Plans.Where(q => q.Owner == "JAP"))
                    foreach (var pu in x.Units)
                    {
                        var u = G.Units.TryGetValue(pu.Unit, out var uu) ? uu : null;
                        if (u?.Order != null && u.Order.Plan == x.Id && u.Order.Type == OrderType.Attack && u.Order.Issued == G.Day && pu.Odds > 0 && pu.Odds < BattlePlans.RiskyOdds) risky++;
                        if (pu.Task == PlanTask.Holding && pu.Reason.Contains("too risky")) holding.Add(pu.Reason);
                    }
                return false;
            });
            Check("outnumbered, Japan makes no attack the engine rates below 0.8× (30 days), and its divisions say why they hold", risky == 0 && holding.Count > 0, $"{risky} risky attacks; {(holding.Count > 0 ? holding[0] : "none holding")}");
            g.Nations["JAP"].Flags["hold:CHI"] = g.Now + 12;
            Tick(4);
            Check("held back again, it gives its plans up", !g.Plans.Any(x => x.Owner == "JAP") && g.Units.Values.All(u => u.Owner != "JAP" || u.Plan == 0));
        }

        static void Pushback()
        {
            Console.WriteLine("— a front pushed back (planwar-ai: Japan attacks in strength; four of our divisions sent away)");
            Fixture("planwar-ai");
            var g = G;
            var corps = Corps();
            foreach (var u in corps.Where(u => u.Type == UnitType.Inf).Skip(2).Concat(corps.Where(u => u.Type == UnitType.Art))) g.Units.Remove(u.Id);
            Formations.Validate(g);
            var stay = Corps();
            var cut = Cut();
            Call("planCreate", "{\"units\":" + Ids(stay.Select(u => u.Id).Append(cut.Id)) + ",\"front\":[" + P("Tsingchow") + "," + P("Kiaochow") + "]}");
            var p = g.Plans.Single(x => x.Owner == "CHI");
            var lost = new List<int>();
            bool defending = false, aiExec = false, frontFollows = false;
            string defReason = null, frontNote = null;
            Console.WriteLine($"    our front before: {Names_(p.Front)}");
            Tick(150, () =>
            {
                aiExec |= G.Plans.Any(x => x.Owner == "JAP" && x.Status == PlanStatus.Executing);
                var d = p.Units.FirstOrDefault(x => x.Task == PlanTask.Defending);
                if (d != null && !defending) { defending = true; defReason = d.Reason; }
                foreach (int prov in new[] { P("Tsinan"), P("Laichow") })
                    if (!lost.Contains(prov) && G.Provinces[prov].Controller == "JAP") lost.Add(prov);
                // (Tsinan, in our line, lost: the front is redrawn along the new border that evening)
                if (!lost.Contains(P("Tsinan"))) return false;
                frontFollows = p.Front.Count > 0 && p.Front.All(f => BattlePlans.OnBorder(G, "CHI", f)) && p.Front.Contains(P("Tsinan"));
                frontNote = $"day {G.Day}: front {Names_(p.Front)}; our divisions {string.Join(", ", p.Units.Select(x => $"{N(G.Units[x.Unit].Prov)} {x.Task}"))}";
                return true;
            });
            Check("Japan's plan goes over to the attack", aiExec);
            Check("a division of ours under attack says so: which province, the day of the battle, how far the defence is broken",
                defending && System.Text.RegularExpressions.Regex.IsMatch(defReason ?? "", @"^Defending (Tsinan|Laichow) against an attack: day \d+ of the battle, the attackers have broken \d+% of the defence$"), defReason ?? "(never defending)");
            Check("ground of ours is lost", lost.Count > 0, Names_(lost));
            Check("Tsinan lost: our front is redrawn along the new border, taking it in", frontNote != null && frontFollows, frontNote ?? "(Tsinan held)");
            Check("no division of ours is left in two plans or in none it should be", g.Units.Values.Where(u => u.Plan != 0).All(u => g.Plans.Any(x => x.Id == u.Plan && x.Units.Any(pu => pu.Unit == u.Id))));
        }
    }
}
