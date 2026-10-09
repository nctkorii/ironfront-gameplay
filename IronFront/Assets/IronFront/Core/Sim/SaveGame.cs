using System.Linq;
using IronFront.Core.Map;
using IronFront.Core.Util;

namespace IronFront.Core.Sim
{
    /// <summary>Saves are plain JSON of the game state; map geometry and caches are rebuilt on load.</summary>
    public static class SaveGame
    {
        public static string Write(GameState g) => Serializer.ToJson(g);

        public static GameState Read(string json, MapData map)
        {
            Setup.RegisterContent();
            var g = Serializer.FromJson<GameState>(json);
            Setup.AttachGeometry(g, map);
            Roads.BuildIndex(g);
            Cache.TouchMods(g);
            Cache.TouchUnits(g);
            if (g.Version < GameState.CurrentVersion) Migrate(g);
            Formations.Validate(g);
            Naval.Validate(g);
            Orders.Validate(g);
            BattlePlans.Validate(g);
            Weather.Update(g);
            foreach (var n in g.Nations.Values) if (n.Alive) n.Last = Economy.Compute(g, n.Tag);
            return g;
        }

        /// <summary>
        /// Bring a save from an older version up to date: fill fields the old format lacked (division names, build
        /// times, brigades), lay out the harbours, turn warship and air-wing counts into fleets and wings, form the
        /// divisions into corps, and set courses for convoys at sea.
        /// </summary>
        public static void Migrate(GameState g)
        {
            foreach (var n in g.Nations.Values)
            {
                if (n.Navy.Length < 5) n.Navy = Naval.Resize(n.Navy, 5);
                if (n.Air.Length < 5) n.Air = Naval.Resize(n.Air, 5);
                foreach (var it in n.Production)
                {
                    if (it.TotalDays <= 0) it.TotalDays = Economy.BuildDays(it.Kind);
                    if (it.Days <= 0 || it.Days > it.TotalDays) it.Days = it.TotalDays;
                }
            }
            foreach (var u in g.Units.Values)
            {
                if (string.IsNullOrEmpty(u.Name)) u.Name = DivisionNames.Next(g, u.Owner, u.Type);
                if (u.Brigades == null || u.Brigades.Count == 0) u.Brigades = Formations.Template(u.Type, g.Date.Y);
                if (u.Org <= 0) u.Org = 100;
                if (u.Supply <= 0) u.Supply = 1;
            }
            if (g.Provinces.Skip(1).All(p => p.Port == 0)) Naval.InitPorts(g);
            if (g.Fleets.Count == 0) Naval.InitNavies(g);
            if (g.Wings.Count == 0) foreach (var n in g.Nations.Values) if (n.Alive) Air.CreateFromCounts(g, n);
            foreach (var n in g.Nations.Values)
                if (n.Alive && !g.Formations.Values.Any(f => f.Owner == n.Tag)) Formations.Organise(g, n.Tag, n.Major && Q.DivisionCount(g, n.Tag) >= 12);
            // generals who commanded single divisions now command their corps
            foreach (var u in g.Units.Values)
                if (u.General != null && u.Formation > 0 && g.Nations.TryGetValue(u.Owner, out var on) && on.Generals.Contains(u.General) && Formations.StaffOf(g, u.General) == null)
                    Formations.AddCommander(g, u.Owner, u.Formation, u.General);
            g.Version = GameState.CurrentVersion;
            g.Migrated = true;
        }
    }
}
