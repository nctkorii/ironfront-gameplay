using System;
using System.Collections.Generic;
using System.Linq;
using IronFront.Core.Data;
using IronFront.Core.Sim;
using D = System.Collections.Generic.Dictionary<string, object>;

namespace IronFront.Web
{
    /// <summary>
    /// Deterministic test scenarios (development only: the game never offers them). Each builds a fresh game in a fixed
    /// state, so the C# tests and the browser tests start from the same position.
    /// </summary>
    public static partial class WebGame
    {
        /// <summary>The game being played (for the native tests, which check the engine behind the answers the interface gets).</summary>
        public static GameState State => _g;

        /// <summary>
        /// "planwar": February 1912, a Japanese landing holds Tsingchow, Kiaochow and Chefoo in Shantung — a front two
        /// provinces wide facing Chinese Tsinan, Wuting, Ichow and Haichow, with German Tsingtao and British Weihaiwei
        /// neutral beside it. Six Chinese infantry divisions and an artillery brigade stand at Tsinan, facing Tsingchow, in one
        /// corps (the Shantung Corps); one Chinese division holds Laichow, cut off behind the Japanese line (no harbour, no road out:
        /// out of supply). The Japanese hold Tsingchow with one division and Chefoo with two, and leave Kiaochow open; they
        /// only defend (no offensives into Chinese land).
        /// </summary>
        static object Fixture(Dictionary<string, object> a)
        {
            string name = S(a, "name") ?? "planwar";
            if (name != "planwar" && name != "planwar-ai") return null;
            // "planwar-ai": the same position, but Japan is free to attack and strong enough to, and plans its offensive
            // as the player does (the computer's plans; a front pushed back)
            bool ai = name == "planwar-ai";
            _g = Setup.NewGame(_map, "CHI", 1900, false);
            var g = _g;
            int P(string n) => g.Provinces.First(p => p != null && p.Name == n).Id;
            // (a war of the two alone: Japan out of its alliance with Britain, so Weihaiwei and Tsingtao are neutral to both)
            if (g.Nations["JAP"].Faction != null) Diplomacy.LeaveFaction(g, "JAP");
            Diplomacy.DeclareWar(g, "JAP", "CHI", new WarOptions { Name = "Shantung Incident", Isolated = true, CallAllies = false });
            // the enemy holds its ground and does not attack (so the test sees our plan, not their offensive)
            if (!ai) g.Nations["JAP"].Flags["hold:CHI"] = g.Now + 240;
            var held = new[] { "Tsingchow", "Kiaochow", "Chefoo" }.Select(P).ToList();
            int pocket = P("Laichow");
            // (all three Chinese-owned, so what is taken back returns to China, not to a third party)
            foreach (int p in held) { g.Provinces[p].Owner = "CHI"; g.Provinces[p].Controller = "JAP"; }
            g.Provinces[pocket].Controller = "CHI";
            // a clear stage: nobody else's troops within reach of the fighting
            var near = new HashSet<int>(held) { pocket };
            for (int hop = 0; hop < 3; hop++) foreach (int x in near.ToList()) foreach (int nb in g.Provinces[x].Neighbors) near.Add(nb);
            foreach (var u in g.Units.Values.ToList()) if (near.Contains(u.Prov) || (u.Owner == "JAP" && u.Transit != null)) g.Units.Remove(u.Id);
            g.Battles.Clear();
            FixtureUnit(g, "JAP", P("Tsingchow"), UnitType.Inf);
            FixtureUnit(g, "JAP", P("Chefoo"), UnitType.Inf);
            FixtureUnit(g, "JAP", P("Chefoo"), UnitType.Inf);
            if (ai)
            {
                for (int i = 0; i < 6; i++) FixtureUnit(g, "JAP", P("Tsingchow"), UnitType.Inf);
                for (int i = 0; i < 2; i++) FixtureUnit(g, "JAP", P("Tsingchow"), UnitType.Art);
                g.Nations["JAP"].Aggression = 1;
            }
            var corps = Enumerable.Range(0, 6).Select(_ => FixtureUnit(g, "CHI", P("Tsinan"), UnitType.Inf)).ToList();
            corps.Add(FixtureUnit(g, "CHI", P("Tsinan"), UnitType.Art));
            var f = Formations.Merge(g, corps, 0);
            Formations.Rename(g, f.Id, "Shantung Corps");
            var cut = FixtureUnit(g, "CHI", pocket, UnitType.Inf);
            Formations.Rename(g, Formations.Merge(g, new List<Unit> { cut }, 0).Id, "Laichow Detachment");
            Formations.Validate(g);
            Supply.Invalidate(g);
            Supply.Day(g);
            Intel.Day(g);
            Cache.TouchUnits(g);
            Cache.TouchDiplo(g);
            return View();
        }

        static Unit FixtureUnit(GameState g, string tag, int prov, UnitType t)
        {
            int id = g.NextUnitId++;
            var u = new Unit { Id = id, Owner = tag, Type = t, Prov = prov, Exp = 0.1, Org = 100, Str = 100, Supply = 1, Brigades = Formations.Template(t, g.Date.Y) };
            u.Name = DivisionNames.Next(g, tag, t);
            g.Units[id] = u;
            return u;
        }
    }
}
