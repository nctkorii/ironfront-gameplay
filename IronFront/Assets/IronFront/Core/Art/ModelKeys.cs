using System.Collections.Generic;
using System.Globalization;

namespace IronFront.Core.Art
{
    /// <summary>
    /// Names the baked models a nation's troops use in a given year, so the web build can pick them from the model file:
    /// soldiers and riders by their uniform (many nations and years share one), guns, tanks and lorries by the
    /// nation's paint and the period's pattern.
    /// </summary>
    public static class ModelKeys
    {
        /// <summary>Years at which some uniform, vehicle or paint scheme changes (the bake covers each period).</summary>
        public static readonly int[] Eras = { 1900, 1902, 1910, 1912, 1915, 1916, 1917, 1918, 1923, 1925, 1930, 1932, 1935, 1936, 1938, 1940, 1941, 1943 };

        /// <summary>Nations with their own vehicle paint or patterns; everyone else uses the generic ones.</summary>
        static readonly HashSet<string> VehicleNations = new HashSet<string> { "GER", "FRA", "GBR", "USA", "RUS", "JAP", "ITA" };

        public static string Soldier(string tag, int year)
        {
            var u = Uniform.For(tag, year);
            return "s:" + string.Join("|", u.Coat, u.Trousers, u.Leggings, u.Boots, u.Webbing, u.Helmet, u.Trim, ((int)u.Head).ToString(CultureInfo.InvariantCulture),
                ((int)u.Rifle).ToString(CultureInfo.InvariantCulture), u.Greatcoat ? "g" : "", u.Puttees ? "p" : "", u.Backpack ? "b" : "");
        }

        public static string Rider(string tag, int year) => "r" + Soldier(tag, year).Substring(1);

        static string Family(string tag) => VehicleNations.Contains(tag) ? tag : "GEN";

        static int Period(int year)
        {
            int p = Eras[0];
            foreach (int e in Eras) if (year >= e) p = e;
            return p;
        }

        public static string Gun(string tag, int year) => $"g:{Family(tag)}:{Period(year)}";
        public static string Tank(string tag, int year) => $"t:{Family(tag)}:{Period(year)}";
        public static string Lorry(string tag, int year) => $"l:{Family(tag)}:{Period(year)}";

        /// <summary>A representative nation tag for a vehicle family (to build its mesh).</summary>
        public static string FamilyTag(string family) => family == "GEN" ? "XXX" : family;
    }
}
