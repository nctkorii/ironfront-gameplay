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
            foreach (var n in g.Nations.Values) if (n.Alive) n.Last = Economy.Compute(g, n.Tag);
            return g;
        }
    }
}
