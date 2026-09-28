using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using IronFront.Core.Util;
using IronFront.Web;

namespace IronFront.Tools
{
    /// <summary>Drives the browser API natively: the same calls, in the same order, as the web frontend.</summary>
    public static class WebTest
    {
        static string Call(string m, string args = "{}")
        {
            var sw = Stopwatch.StartNew();
            var r = WebGame.Dispatch(m, args);
            var o = Json.Obj(Json.Parse(r));
            Console.WriteLine($"  {m,-12} {sw.ElapsedMilliseconds,5} ms  {r.Length / 1024,5} KB  ok={o["ok"]}{(o.TryGetValue("error", out var e) ? "  " + e : "")}");
            return r;
        }

        static string Esc(string s) => Json.Write(s);

        public static int Run(string root)
        {
            using var gz = new GZipStream(File.OpenRead(Path.Combine(root, "iron-front/public/data/meta.json.gz")), CompressionMode.Decompress);
            var meta = new StreamReader(gz).ReadToEnd();
            Call("init", "{\"meta\":" + Esc(meta) + "}");
            Call("template");
            var v = Json.Obj(Json.Obj(Json.Parse(Call("newGame", "{\"tag\":\"GER\",\"historical\":true}")))["data"]);
            Call("view");
            Call("province", "{\"id\":1}");
            Call("nation", "{\"tag\":\"FRA\"}");
            var units = Json.Arr(v["units"]).Select(Json.Obj).Where(u => (string)u["owner"] == "GER").Select(u => (int)Json.Num(u["id"])).Take(3).ToList();
            Console.WriteLine($"    visible divisions: {Json.Arr(v["units"]).Count}");
            var r = Json.Obj(Json.Obj(Json.Parse(Call("reach", "{\"units\":[" + string.Join(",", units) + "]}")))["data"]);
            var move = Json.Arr(r["move"]);
            Console.WriteLine($"    reachable {move.Count}, attackable {Json.Arr(r["attack"]).Count}, budget {r["budget"]} days");
            if (move.Count > 0) Call("move", "{\"units\":[" + string.Join(",", units) + "],\"target\":" + Json.Num(Json.Arr(move[0])[0]) + "}");
            Call("build", "{\"kind\":\"inf\"}");
            Call("diplo", "{\"target\":\"FRA\",\"action\":\"Improve\"}");
            Call("roadQuote", "{\"from\":1,\"to\":2,\"level\":2,\"rail\":false}");
            var sw = Stopwatch.StartNew();
            for (int i = 0; i < 12; i++)
            {
                var view = Json.Obj(Json.Obj(Json.Parse(WebGame.Dispatch("view", "{}")))["data"]);
                foreach (var p in Json.Arr(view["pending"]).Select(Json.Obj)) WebGame.Dispatch("resolve", "{\"id\":" + Json.Num(p["id"]) + ",\"option\":0}");
                Call("endTurn");
            }
            Console.WriteLine($"  12 turns in {sw.ElapsedMilliseconds} ms");
            var save = (string)Json.Obj(Json.Parse(Call("save")))["data"];
            Call("load", "{\"save\":" + Esc(save) + "}");
            Call("ledger");
            Call("roads");
            return 0;
        }
    }
}
