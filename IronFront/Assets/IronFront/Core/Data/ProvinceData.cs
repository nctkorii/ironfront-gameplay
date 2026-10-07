using System;
using System.Collections.Generic;
using System.Globalization;

namespace IronFront.Core.Data
{
    public enum Resource { None, Coal, Iron, Oil, Gold }

    public sealed class ProvinceDef
    {
        public string Name;
        /// <summary>The region the province belongs to: its Qing province, or the country or colony beyond China.</summary>
        public string Region = "";
        public double Lat, Lon;
        public string Owner;
        public char Terrain;
        public double Pop; // millions
        public int Dev, Ind;
        public Resource Res;
        public int ResYear;
        public int Vp;
        public bool Capital, Colony;
        public List<string> Cores = new List<string>();
        public List<string> Claims = new List<string>();
    }

    public static partial class ProvinceData
    {
        public static readonly Dictionary<char, string> TerrainNames = new Dictionary<char, string>
        {
            ['P'] = "Plains", ['F'] = "Forest", ['H'] = "Hills", ['M'] = "Mountains",
            ['D'] = "Desert", ['J'] = "Jungle", ['S'] = "Marsh", ['T'] = "Tundra",
        };

        static List<ProvinceDef> _all;
        public static List<ProvinceDef> All => _all ?? (_all = Parse());

        static List<ProvinceDef> Parse()
        {
            var inv = CultureInfo.InvariantCulture;
            var list = new List<ProvinceDef>();
            string region = "";
            foreach (var rawLine in Raw.Split('\n'))
            {
                var line = rawLine.Trim();
                // a section header ("# ---- Sichuan ----") names the region of the provinces below it
                if (line.StartsWith("# ----")) { region = line.Trim('#', '-', ' '); continue; }
                if (line.Length == 0 || line.StartsWith("#")) continue;
                var f = line.Split('|');
                if (f.Length < 10) throw new FormatException("bad province line: " + line);
                var flags = f.Length > 10 ? f[10].Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries) : new string[0];
                var d = new ProvinceDef
                {
                    Name = f[0],
                    Region = region,
                    Lat = double.Parse(f[1], inv),
                    Lon = double.Parse(f[2], inv),
                    Owner = f[3],
                    Terrain = f[4][0],
                    Pop = double.Parse(f[5], inv),
                    Dev = int.Parse(f[6], inv),
                    Ind = int.Parse(f[7], inv),
                    Vp = int.Parse(f[9], inv),
                };
                if (f[8].Length > 0)
                {
                    var r = f[8].Split(':');
                    switch (r[0])
                    {
                        case "coal": d.Res = Resource.Coal; break;
                        case "iron": d.Res = Resource.Iron; break;
                        case "oil": d.Res = Resource.Oil; break;
                        case "gold": d.Res = Resource.Gold; break;
                    }
                    if (r.Length > 1) d.ResYear = int.Parse(r[1], inv);
                }
                foreach (var raw in flags)
                {
                    var fl = raw.Trim();
                    if (fl == "cap") d.Capital = true;
                    else if (fl == "col") d.Colony = true;
                    else if (fl.StartsWith("+")) d.Cores.Add(fl.Substring(1));
                    else if (fl.StartsWith("~")) d.Claims.Add(fl.Substring(1));
                }
                if (!d.Colony) d.Cores.Insert(0, d.Owner);
                list.Add(d);
            }
            return list;
        }
    }
}
