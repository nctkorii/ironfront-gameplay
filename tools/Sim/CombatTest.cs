using System;
using System.Collections.Generic;
using System.Linq;
using IronFront.Core.Data;
using IronFront.Core.Sim;

namespace IronFront.Tools
{
    /// <summary>
    /// Controlled land battles (tools/Sim combattest): two adjacent provinces cleared of troops, a set of attackers and
    /// defenders placed, the attack ordered, and the days run (orders, marching, battle, upkeep — without the computer
    /// generals). Prints how long each battle lasts, who wins, the losses, and how fast the survivors recover, against
    /// what Hearts of Iron IV would give; the exit code is the number of failed expectations.
    /// </summary>
    public static class CombatTest
    {
        static int _fail;

        sealed class Result
        {
            public bool Won, Entered, Teleported;
            public int Days, ArriveDay = -1, Destroyed;
            public double AtkStr, AtkOrg, DefStr, DefOrg;
            public string Log = "";
        }

        static (int a, int b) FindPair(GameState g, char terrain, bool river)
        {
            for (int i = 1; i < g.Provinces.Length; i++)
            {
                var p = g.Provinces[i];
                if (p == null || p.Owner != "CHI" || p.Controller != "CHI" || p.Id == g.Nations["CHI"].Capital) continue;
                foreach (int nb in p.Neighbors)
                {
                    var q = g.Provinces[nb];
                    if (q.Owner != "CHI" || q.Terrain != terrain || q.Fort > 0 || Military.Urban(q) || q.Id == g.Nations["CHI"].Capital) continue;
                    var e = Roads.Edge(g, i, nb);
                    if (e == null || e.Ferry || e.Road == 0 || e.River != river) continue;
                    // the target must have somewhere to fall back to besides the attacker's province
                    if (q.Neighbors.Count(x => x != i && g.Provinces[x].Owner == "CHI") < 2) continue;
                    return (i, nb);
                }
            }
            return (-1, -1);
        }

        static Unit Put(GameState g, string tag, int prov, UnitType t, int entrench)
        {
            int id = g.NextUnitId++;
            var u = new Unit { Id = id, Owner = tag, Type = t, Prov = prov, Entrench = entrench, Exp = 0.1, Org = 100, Str = 100, Supply = 1, Name = $"{tag} {t} {id}", Brigades = Formations.Template(t, g.Date.Y) };
            g.Units[id] = u;
            return u;
        }

        static Result Fight(Func<GameState> make, string label, UnitType[] atk, UnitType[] def, char terrain = 'P', int entrench = 0, bool river = false, int maxDays = 60)
        {
            var g = make();
            var (a, b) = FindPair(g, terrain, river);
            var r = new Result();
            if (a < 0) { Console.WriteLine($"  ----  {label}: no {terrain} pair{(river ? " across a river" : "")} found"); return null; }
            // the Japanese hold the province attacked; everyone else is cleared from the area
            if (!Q.AtWar(g, "JAP", "CHI")) Diplomacy.DeclareWar(g, "JAP", "CHI");
            var area = new HashSet<int>(g.Provinces[a].Neighbors.Concat(g.Provinces[b].Neighbors)) { a, b };
            foreach (var u in g.Units.Values.ToList()) if (area.Contains(u.Prov) || u.Transit != null) g.Units.Remove(u.Id);
            g.Battles.Clear();
            g.Provinces[b].Controller = "JAP";
            // the defenders' rear: the provinces behind them are theirs, so a broken division can fall back
            foreach (int nb in g.Provinces[b].Neighbors) if (nb != a && !g.Provinces[a].Neighbors.Contains(nb)) g.Provinces[nb].Controller = "JAP";
            var A = atk.Select(t => Put(g, "CHI", a, t, 0)).ToList();
            var D = def.Select(t => Put(g, "JAP", b, t, entrench)).ToList();
            foreach (var u in D) if (entrench > 0) u.Stance = Stance.Entrench;
            Military.ResetDays(g);
            var res = Military.MoveUnits(g, A, b);
            if (!res.Moved) { Console.WriteLine($"  ----  {label}: attack refused: {res.Reason}"); return null; }
            var pv = Military.Preview(g, A, b);
            int day = 0, battleDays = 0;
            bool started = false;
            for (; day < maxDays; day++)
            {
                foreach (var u in g.Units.Values) u.Days = 1;
                Orders.Day(g);
                Military.MarchDay(g);
                started |= A.Any(u => g.Units.ContainsKey(u.Id) && u.Battle != 0);
                Military.FightBattles(g);
                Military.UpkeepDay(g);
                foreach (var u in A.Concat(D)) u.Supply = 1;
                Orders.Validate(g);
                bool fighting = g.Battles.Any(x => x.Prov == b);
                if (fighting) battleDays++;
                // fought from where they stood: never drawn half-way up the road and snapped back
                foreach (var u in A) if (g.Units.ContainsKey(u.Id) && u.Battle != 0 && u.Back) r.Teleported = true;
                if (started && !fighting)
                {
                    if (r.ArriveDay < 0 && A.Any(u => g.Units.ContainsKey(u.Id) && u.Prov == b)) r.ArriveDay = day + 1;
                    if (r.ArriveDay >= 0 || A.All(u => !g.Units.ContainsKey(u.Id) || (u.Path.Count == 0 && u.Battle == 0))) break;
                }
                g.Day++;
            }
            r.Days = battleDays;
            r.Won = g.Provinces[b].Controller == "CHI" || A.Any(u => g.Units.ContainsKey(u.Id) && u.Prov == b);
            r.Entered = A.Any(u => g.Units.ContainsKey(u.Id) && u.Prov == b);
            r.Destroyed = D.Count(u => !g.Units.ContainsKey(u.Id));
            var al = A.Where(u => g.Units.ContainsKey(u.Id)).ToList();
            var dl = D.Where(u => g.Units.ContainsKey(u.Id)).ToList();
            r.AtkStr = al.Count > 0 ? al.Average(u => u.Str) : 0;
            r.AtkOrg = al.Count > 0 ? al.Average(u => u.Org) : 0;
            r.DefStr = dl.Count > 0 ? dl.Average(u => u.Str) : 0;
            r.DefOrg = dl.Count > 0 ? dl.Average(u => u.Org) : 0;
            Console.WriteLine($"  {label,-44} odds {pv.Ratio,5:0.00}  {(r.Won ? "WON " : "LOST")} in {r.Days,2} days{(r.ArriveDay >= 0 ? $", in the town on day {r.ArriveDay}" : "")}" +
                $"  · attackers str {r.AtkStr:0}% org {r.AtkOrg:0}%  · defenders str {r.DefStr:0}% org {r.DefOrg:0}%, {r.Destroyed} destroyed");
            return r;
        }

        static void Expect(string what, bool ok)
        {
            if (!ok) _fail++;
            Console.WriteLine($"        {(ok ? "PASS" : "FAIL")}  {what}");
        }

        static void Recovery(Func<GameState> make)
        {
            var g = make();
            var (a, b) = FindPair(g, 'P', false);
            foreach (var x in g.Units.Values.ToList()) if (x.Prov == a) g.Units.Remove(x.Id);
            var u = Put(g, "CHI", a, UnitType.Inf, 0);
            u.Org = 5; u.Str = 60;
            int orgDays = -1, strDays = -1;
            for (int d = 1; d <= 40 && (orgDays < 0 || strDays < 0); d++)
            {
                Military.UpkeepDay(g);
                if (orgDays < 0 && u.Org >= 90) orgDays = d;
                if (strDays < 0 && u.Str >= 95) strDays = d;
            }
            Console.WriteLine($"  recovery at rest, supplied: organisation 5% → 90% in {orgDays} days, strength 60% → 95% in {strDays} days");
            Expect("organisation comes back within a few days of rest (HOI4: 2–5 days)", orgDays >= 2 && orgDays <= 6);
            Expect("strength is rebuilt over one to three weeks", strDays >= 7 && strDays <= 21);
        }

        /// <summary>Five divisions told to attack one enemy division: they attack it, and go after it when it falls back.</summary>
        static void Hunt(Func<GameState> make)
        {
            var g = make();
            var (a, b) = FindPair(g, 'P', false);
            if (!Q.AtWar(g, "JAP", "CHI")) Diplomacy.DeclareWar(g, "JAP", "CHI");
            var area = new HashSet<int>(g.Provinces[a].Neighbors.Concat(g.Provinces[b].Neighbors)) { a, b };
            foreach (int x in area.ToList()) foreach (int y in g.Provinces[x].Neighbors) area.Add(y);
            foreach (var u in g.Units.Values.ToList()) if (area.Contains(u.Prov) || u.Transit != null) g.Units.Remove(u.Id);
            g.Battles.Clear();
            g.Provinces[b].Controller = "JAP";
            foreach (int nb in g.Provinces[b].Neighbors) if (nb != a && !g.Provinces[a].Neighbors.Contains(nb)) g.Provinces[nb].Controller = "JAP";
            var A = Enumerable.Range(0, 5).Select(_ => Put(g, "CHI", a, UnitType.Inf, 0)).ToList();
            var t = Put(g, "JAP", b, UnitType.Inf, 0);
            Military.ResetDays(g);
            string err = Orders.Hunt(g, A, t.Id);
            int battles = 0, lastBattle = -1, provsSeen = 1, at = t.Prov, day = 0;
            for (; day < 60 && g.Units.ContainsKey(t.Id); day++)
            {
                foreach (var u in g.Units.Values) u.Days = 1;
                Orders.Day(g);
                Military.MarchDay(g);
                var bt = g.Battles.FirstOrDefault(x => A.Any(u => g.Units.ContainsKey(u.Id) && u.Battle == x.Id));
                if (bt != null && bt.Id != lastBattle) { battles++; lastBattle = bt.Id; }
                Military.FightBattles(g);
                Military.UpkeepDay(g);
                foreach (var u in A.Append(t)) u.Supply = 1;
                Orders.Validate(g);
                if (g.Units.ContainsKey(t.Id) && t.Prov != at) { provsSeen++; at = t.Prov; }
                g.Day++;
            }
            bool gone = !g.Units.ContainsKey(t.Id);
            Console.WriteLine($"  hunt: 5 infantry ordered to attack one division — {(err ?? "order given")}; {battles} battle(s); the quarry stood in {provsSeen} province(s); {(gone ? $"destroyed on day {day}" : $"still alive after {day} days")}");
            Expect("the hunters attack their quarry", err == null && battles >= 1);
            Expect("and go after it when it falls back, until it is destroyed", gone || battles >= 2);
        }

        public static int Run(Func<GameState> make)
        {
            var I = UnitType.Inf; var Ar = UnitType.Art; var T = UnitType.Tank;
            Console.WriteLine("combat test — battles fought hour by hour (HOI4 rules)");
            var r1 = Fight(make, "1 infantry vs 1 infantry, plains", new[] { I }, new[] { I });
            if (r1 != null) Expect("an even attack with infantry alone fails, within days", !r1.Won && r1.Days <= 5);
            var r2 = Fight(make, "2 infantry vs 1 infantry, plains", new[] { I, I }, new[] { I });
            if (r2 != null) Expect("two to one wins in a few days", r2.Won && r2.Days <= 5);
            var r3 = Fight(make, "5 infantry vs 1 infantry, plains", new[] { I, I, I, I, I }, new[] { I });
            if (r3 != null) Expect("five to one breaks the defender within a day or two", r3.Won && r3.Days <= 2);
            if (r3 != null) Expect("the winners march into the province", r3.Entered && r3.ArriveDay >= 0);
            if (r3 != null) Expect("attackers never jump along the road (fought from their own province)", !r3.Teleported);
            var r4 = Fight(make, "5 infantry vs 2 infantry, hills, dug in ×2", new[] { I, I, I, I, I }, new[] { I, I }, 'H', 2);
            if (r4 != null) Expect("a strong attack into dug-in hills takes longer, but succeeds", r4.Won && r4.Days >= 2 && r4.Days <= 10);
            var r5 = Fight(make, "3 infantry + 2 artillery vs 2 infantry", new[] { I, I, I, Ar, Ar }, new[] { I, I });
            if (r5 != null) Expect("artillery carries the attack", r5.Won);
            var r6 = Fight(make, "2 armoured vs 2 infantry", new[] { T, T }, new[] { I, I });
            if (r6 != null) Expect("armour breaks infantry", r6.Won && r6.Days <= 4);
            var r7 = Fight(make, "2 infantry vs 2 infantry across a river", new[] { I, I }, new[] { I, I }, 'P', 1, true);
            if (r7 != null) Expect("an even attack across a river fails", !r7.Won);
            var r8 = Fight(make, "1 infantry vs 1 artillery brigade alone", new[] { I }, new[] { Ar });
            if (r8 != null) Expect("guns without infantry cannot hold a province", r8.Won && r8.Days <= 2);
            foreach (var r in new[] { r1, r2, r3, r4, r5, r6, r7, r8 })
                if (r != null) Expect("defenders do not grind on for weeks (battle over within 10 days)", r.Days <= 10);
            Recovery(make);
            Hunt(make);
            Console.WriteLine(_fail == 0 ? "all expectations met" : $"{_fail} expectation(s) failed");
            return _fail;
        }
    }
}
