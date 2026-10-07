using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using IronFront.Core.Data;
using IronFront.Core.Sim;
using IronFront.Core.Util;
using IronFront.Web;

namespace IronFront.Tools
{
    /// <summary>
    /// Writes every piece of text the engine can show to a JSON file (tools/out/i18n-strings.json), for the translations
    /// in iron-front/src/i18n: the events (titles, descriptions, choices), the catalog and the views the browser
    /// receives, the provinces, nations, leaders and railway lines.
    /// </summary>
    public static class I18nDump
    {
        public static int Run(string root)
        {
            using var gz = new GZipStream(File.OpenRead(Path.Combine(root, "iron-front/public/data/meta.json.gz")), CompressionMode.Decompress);
            var meta = new StreamReader(gz).ReadToEnd();
            var init = WebGame.Dispatch("init", "{\"meta\":" + Json.Write(meta) + "}");
            var template = WebGame.Dispatch("template", "{}");
            var game = WebGame.Dispatch("newGame", "{\"tag\":\"CHI\",\"historical\":true}");
            Setup.RegisterContent();
            var events = Events.All.Select(e => new Dictionary<string, object>
            {
                ["id"] = e.Id, ["title"] = e.Title, ["desc"] = e.Desc,
                ["options"] = e.Options.Select(o => new Dictionary<string, object> { ["label"] = o.Label, ["tip"] = o.Tooltip }).ToList(),
            }).ToList();
            LeaderData.Load();
            var leaders = LeaderData.All.Select(l => new Dictionary<string, object> { ["tag"] = l.Tag, ["office"] = l.Office, ["name"] = l.Name }).ToList();
            var provinces = ProvinceData.All.Select(p => new Dictionary<string, object> { ["name"] = p.Name, ["region"] = p.Region, ["lat"] = p.Lat, ["lon"] = p.Lon, ["owner"] = p.Owner }).ToList();
            var nations = NationData.All.Select(n => new Dictionary<string, object> { ["tag"] = n.Tag, ["name"] = n.Name, ["adj"] = n.Adj, ["desc"] = n.Desc }).ToList();
            var lines = RailwayData.Lines.Select(l => l.Name).Distinct().ToList();
            var outDir = Path.Combine(root, "tools/out");
            Directory.CreateDirectory(outDir);
            var doc = new Dictionary<string, object>
            {
                ["events"] = events, ["leaders"] = leaders, ["provinces"] = provinces, ["nations"] = nations, ["railways"] = lines,
                ["offices"] = LeaderData.OfficeNames.ToDictionary(k => k.Key, k => (object)k.Value), ["traits"] = LeaderData.TraitNames.ToDictionary(k => k.Key, k => (object)k.Value), ["parties"] = LeaderData.PartyNames.Cast<object>().ToList(),
                ["init"] = Json.Parse(init), ["template"] = Json.Parse(template), ["game"] = Json.Parse(game),
            };
            File.WriteAllText(Path.Combine(outDir, "i18n-strings.json"), Json.Write(doc));
            Console.WriteLine($"{events.Count} events, {leaders.Count} leaders, {provinces.Count} provinces, {nations.Count} nations, {lines.Count} railway lines → tools/out/i18n-strings.json");
            return 0;
        }
    }
}
