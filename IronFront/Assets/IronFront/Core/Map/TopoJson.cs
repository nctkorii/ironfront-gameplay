using System.Collections.Generic;
using IronFront.Core.Util;

namespace IronFront.Core.Map
{
    public sealed class CountryShape
    {
        public string Name;
        /// <summary>Polygons, each a list of rings, each ring flat [lon0, lat0, lon1, lat1, ...].</summary>
        public List<List<double[]>> Polygons = new List<List<double[]>>();
    }

    /// <summary>Decodes a TopoJSON topology (as shipped by world-atlas) into lon/lat polygons.</summary>
    public static class TopoJson
    {
        public static List<CountryShape> DecodeCountries(string json, string objectName = "countries")
        {
            var topo = Json.Obj(Json.Parse(json));
            var transform = Json.Obj(topo["transform"]);
            var scale = Json.Arr(transform["scale"]);
            var translate = Json.Arr(transform["translate"]);
            double sx = Json.Num(scale[0]), sy = Json.Num(scale[1]);
            double tx = Json.Num(translate[0]), ty = Json.Num(translate[1]);

            // absolute arc coordinates
            var arcsRaw = Json.Arr(topo["arcs"]);
            var arcs = new List<double[]>(arcsRaw.Count);
            foreach (var a in arcsRaw)
            {
                var pts = Json.Arr(a);
                var flat = new double[pts.Count * 2];
                double x = 0, y = 0;
                for (int i = 0; i < pts.Count; i++)
                {
                    var p = Json.Arr(pts[i]);
                    x += Json.Num(p[0]);
                    y += Json.Num(p[1]);
                    flat[i * 2] = x * sx + tx;
                    flat[i * 2 + 1] = y * sy + ty;
                }
                arcs.Add(flat);
            }

            var obj = Json.Obj(Json.Obj(topo["objects"])[objectName]);
            var result = new List<CountryShape>();
            foreach (var go in Json.Arr(obj["geometries"]))
            {
                var g = Json.Obj(go);
                var shape = new CountryShape();
                if (g.TryGetValue("properties", out var props) && props is Dictionary<string, object> pd && pd.TryGetValue("name", out var nm))
                    shape.Name = nm as string;
                string type = g.TryGetValue("type", out var t) ? t as string : null;
                if (type == "Polygon") shape.Polygons.Add(DecodePolygon(Json.Arr(g["arcs"]), arcs));
                else if (type == "MultiPolygon")
                    foreach (var poly in Json.Arr(g["arcs"])) shape.Polygons.Add(DecodePolygon(Json.Arr(poly), arcs));
                result.Add(shape);
            }
            return result;
        }

        static List<double[]> DecodePolygon(List<object> rings, List<double[]> arcs)
        {
            var list = new List<double[]>();
            foreach (var ringObj in rings)
            {
                var pts = new List<double>();
                foreach (var ai in Json.Arr(ringObj))
                {
                    int idx = (int)Json.Num(ai);
                    bool rev = idx < 0;
                    var arc = arcs[rev ? ~idx : idx];
                    int n = arc.Length / 2;
                    for (int k = 0; k < n; k++)
                    {
                        int j = rev ? n - 1 - k : k;
                        if (k == 0 && pts.Count > 0) continue; // shared endpoint
                        pts.Add(arc[j * 2]);
                        pts.Add(arc[j * 2 + 1]);
                    }
                }
                list.Add(pts.ToArray());
            }
            return list;
        }
    }
}
