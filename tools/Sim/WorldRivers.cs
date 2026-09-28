using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using IronFront.Core.Map;
using IronFront.Core.Util;

namespace IronFront.Tools
{
    /// <summary>The world's rivers for the map (Natural Earth 10 m centrelines), projected to map pixels. Scenery only.</summary>
    public static class WorldRivers
    {
        public static List<object> Load(string geojsonPath, int maxRank = 6)
        {
            var root = Json.Obj(Json.Parse(File.ReadAllText(geojsonPath)));
            var o = new List<object>();
            int W = Projection.W;
            foreach (var f in Json.Arr(root["features"]).Select(Json.Obj))
            {
                var props = Json.Obj(f["properties"]);
                int rank = props.TryGetValue("scalerank", out var sr) && sr != null ? (int)Json.Num(sr) : 99;
                if (rank > maxRank) continue;
                string name = props.TryGetValue("name", out var nm) ? nm as string ?? "" : "";
                var geom = Json.Obj(f["geometry"]);
                if (geom == null) continue;
                var type = geom["type"] as string;
                var lines = type == "LineString" ? new List<object> { geom["coordinates"] } : Json.Arr(geom["coordinates"]);
                foreach (var line in lines)
                {
                    var pts = new List<object>();
                    double lastX = double.NaN;
                    foreach (var c in Json.Arr(line))
                    {
                        var ll = Json.Arr(c);
                        Projection.Project(Json.Num(ll[0]), Json.Num(ll[1]), out double x, out double y);
                        if (!double.IsNaN(lastX) && Math.Abs(x - lastX) > W / 2)
                        {
                            if (pts.Count >= 4) o.Add(new Dictionary<string, object> { ["name"] = name, ["rank"] = rank, ["pts"] = pts });
                            pts = new List<object>();
                        }
                        pts.Add(Math.Round(x, 1));
                        pts.Add(Math.Round(y, 1));
                        lastX = x;
                    }
                    if (pts.Count >= 4) o.Add(new Dictionary<string, object> { ["name"] = name, ["rank"] = rank, ["pts"] = pts });
                }
            }
            return o;
        }
    }
}
