using System;
using System.Collections.Generic;

namespace IronFront.Core.Data
{
    /// <summary>Historical price series. All game money is in current (nominal) US dollars.</summary>
    public static class History
    {
        // US consumer price index relative to 1900 (BLS CPI-U back-cast; 1913 = 1.16, 1920 = 2.35, 1933 = 1.53, 1945 = 2.13)
        static readonly (double year, double cpi)[] Cpi =
        {
            (1900, 1.00), (1905, 1.03), (1910, 1.12), (1913, 1.16), (1914, 1.17), (1915, 1.19), (1916, 1.28), (1917, 1.50),
            (1918, 1.77), (1919, 2.03), (1920, 2.35), (1921, 2.10), (1922, 1.97), (1923, 2.00), (1925, 2.07), (1927, 2.03),
            (1929, 2.02), (1930, 1.97), (1931, 1.80), (1932, 1.61), (1933, 1.53), (1934, 1.58), (1935, 1.62), (1936, 1.64),
            (1937, 1.70), (1938, 1.67), (1939, 1.64), (1940, 1.66), (1941, 1.74), (1942, 1.93), (1943, 2.05), (1944, 2.08),
            (1945, 2.13), (1950, 2.84),
        };

        // average US crude oil price, dollars per barrel (nominal)
        static readonly (double year, double price)[] Oil =
        {
            (1900, 1.19), (1901, 0.96), (1903, 0.94), (1905, 0.62), (1908, 0.72), (1910, 0.61), (1913, 0.95), (1916, 1.10),
            (1918, 1.98), (1920, 3.07), (1921, 1.73), (1923, 1.34), (1926, 1.88), (1929, 1.27), (1931, 0.65), (1933, 0.67),
            (1935, 0.97), (1937, 1.18), (1940, 1.02), (1943, 1.20), (1945, 1.22), (1950, 2.51),
        };

        static double Interp((double, double)[] t, double year)
        {
            if (year <= t[0].Item1) return t[0].Item2;
            for (int i = 1; i < t.Length; i++)
                if (year <= t[i].Item1)
                {
                    double f = (year - t[i - 1].Item1) / (t[i].Item1 - t[i - 1].Item1);
                    return t[i - 1].Item2 + (t[i].Item2 - t[i - 1].Item2) * f;
                }
            return t[t.Length - 1].Item2;
        }

        public static double CpiAt(double year) => Interp(Cpi, year);
        public static double OilPriceAt(double year) => Interp(Oil, year);

        /// <summary>Real GDP per head (1900 dollars/year) by development level 0..10.</summary>
        public static readonly double[] PerCapita = { 8, 11, 16, 26, 44, 68, 98, 132, 172, 218, 270 };

        /// <summary>Annual real value added by one factory complex (1900 dollars).</summary>
        public const double FactoryOutput = 6_000_000;

        /// <summary>Oil output curves, barrels per month: (year, bbl/month) points.</summary>
        public static readonly Dictionary<string, (double y, double bbl)[]> OilFields = new Dictionary<string, (double, double)[]>
        {
            ["Baku"] = new[] { (1900.0, 6_500_000.0), (1905, 3_500_000), (1913, 5_000_000), (1920, 2_000_000), (1928, 6_000_000), (1940, 13_000_000) },
            ["Grozny"] = new[] { (1900.0, 150_000.0), (1913, 600_000), (1930, 1_500_000), (1940, 1_800_000) },
            ["Lemberg"] = new[] { (1900.0, 180_000.0), (1909, 1_100_000), (1918, 500_000), (1935, 350_000) },
            ["Bucharest"] = new[] { (1900.0, 150_000.0), (1913, 1_000_000), (1920, 700_000), (1936, 5_500_000), (1943, 4_000_000) },
            ["Khuzestan"] = new[] { (1908.0, 0.0), (1913, 150_000), (1920, 1_000_000), (1930, 3_800_000), (1938, 6_500_000) },
            ["Mosul"] = new[] { (1927.0, 0.0), (1934, 2_000_000), (1940, 2_500_000) },
            ["Hasa"] = new[] { (1938.0, 0.0), (1940, 600_000), (1945, 1_800_000) },
            ["Kuwait"] = new[] { (1938.0, 0.0), (1946, 600_000) },
            ["Assam"] = new[] { (1900.0, 20_000.0), (1930, 60_000) },
            ["Mandalay"] = new[] { (1900.0, 100_000.0), (1915, 700_000), (1938, 600_000) },
            ["East Borneo"] = new[] { (1900.0, 200_000.0), (1920, 800_000), (1940, 900_000) },
            ["Medan"] = new[] { (1900.0, 150_000.0), (1920, 600_000), (1940, 800_000) },
            ["Palembang"] = new[] { (1900.0, 60_000.0), (1920, 700_000), (1940, 2_000_000) },
            ["Niigata"] = new[] { (1900.0, 60_000.0), (1915, 200_000), (1940, 150_000) },
            ["Houston"] = new[] { (1901.0, 0.0), (1902, 1_500_000), (1915, 2_500_000), (1930, 8_000_000), (1940, 12_000_000) },
            ["Oklahoma"] = new[] { (1905.0, 0.0), (1915, 8_000_000), (1927, 23_000_000), (1940, 13_000_000) },
            ["West Texas"] = new[] { (1923.0, 0.0), (1930, 8_000_000), (1940, 18_000_000) },
            ["Los Angeles"] = new[] { (1900.0, 350_000.0), (1910, 6_000_000), (1923, 21_000_000), (1930, 19_000_000), (1940, 19_000_000) },
            ["Tampico"] = new[] { (1910.0, 0.0), (1915, 3_000_000), (1921, 16_000_000), (1928, 4_000_000), (1940, 3_700_000) },
            ["Maracaibo"] = new[] { (1914.0, 0.0), (1922, 200_000), (1929, 11_000_000), (1940, 15_000_000) },
            ["Trinidad"] = new[] { (1908.0, 0.0), (1920, 180_000), (1940, 1_800_000) },
            ["Piura"] = new[] { (1900.0, 20_000.0), (1920, 250_000), (1936, 1_500_000) },
            ["Chubut"] = new[] { (1907.0, 0.0), (1920, 150_000), (1940, 1_700_000) },
            ["Tarija"] = new[] { (1924.0, 0.0), (1935, 30_000) },
            ["Calgary"] = new[] { (1914.0, 0.0), (1930, 100_000), (1940, 700_000) },
        };

        /// <summary>Gold and diamond output, 1900 dollars per year: (year, $/year) points.</summary>
        public static readonly Dictionary<string, (double y, double usd)[]> GoldFields = new Dictionary<string, (double, double)[]>
        {
            ["Pretoria"] = new[] { (1900.0, 40_000_000.0), (1903, 60_000_000), (1913, 180_000_000), (1934, 200_000_000), (1940, 250_000_000) },
            ["Kimberley"] = new[] { (1900.0, 20_000_000.0), (1914, 25_000_000), (1932, 6_000_000), (1940, 12_000_000) },
            ["Yukon"] = new[] { (1900.0, 22_000_000.0), (1905, 8_000_000), (1915, 4_000_000), (1940, 2_000_000) },
            ["Kalgoorlie"] = new[] { (1900.0, 20_000_000.0), (1903, 30_000_000), (1920, 8_000_000), (1940, 15_000_000) },
            ["Melbourne"] = new[] { (1900.0, 15_000_000.0), (1920, 3_000_000), (1940, 2_000_000) },
            ["Denver"] = new[] { (1900.0, 28_000_000.0), (1915, 20_000_000), (1930, 5_000_000), (1940, 10_000_000) },
            ["South Dakota"] = new[] { (1900.0, 6_000_000.0), (1940, 18_000_000) },
            ["Fairbanks"] = new[] { (1900.0, 2_000_000.0), (1910, 10_000_000), (1940, 12_000_000) },
            ["Nome"] = new[] { (1900.0, 5_000_000.0), (1910, 3_000_000), (1940, 1_000_000) },
            ["Medellín"] = new[] { (1900.0, 3_000_000.0), (1940, 8_000_000) },
            ["British Guiana"] = new[] { (1900.0, 1_500_000.0), (1940, 1_000_000) },
            ["French Guiana"] = new[] { (1900.0, 1_500_000.0), (1940, 1_000_000) },
            ["Gold Coast"] = new[] { (1900.0, 1_000_000.0), (1940, 15_000_000) },
            ["Ashanti"] = new[] { (1900.0, 1_000_000.0), (1940, 10_000_000) },
            ["Salisbury"] = new[] { (1900.0, 2_000_000.0), (1915, 17_000_000), (1940, 25_000_000) },
            ["Matabeleland"] = new[] { (1900.0, 1_000_000.0), (1915, 5_000_000), (1940, 8_000_000) },
            ["Lüderitz"] = new[] { (1908.0, 0.0), (1912, 8_000_000), (1940, 6_000_000) },
            ["Kirensk"] = new[] { (1900.0, 10_000_000.0), (1914, 12_000_000), (1940, 20_000_000) },
            ["Blagoveshchensk"] = new[] { (1900.0, 5_000_000.0), (1940, 10_000_000) },
            ["Kolyma"] = new[] { (1928.0, 0.0), (1935, 30_000_000), (1940, 60_000_000) },
        };

        public static double Curve((double y, double v)[] pts, double year)
        {
            if (year < pts[0].y) return 0;
            for (int i = 1; i < pts.Length; i++)
                if (year <= pts[i].y)
                {
                    double f = (year - pts[i - 1].y) / (pts[i].y - pts[i - 1].y);
                    return pts[i - 1].v + (pts[i].v - pts[i - 1].v) * f;
                }
            return pts[pts.Length - 1].v;
        }

        /// <summary>Annual population growth by broad region (fraction per year).</summary>
        public static double PopGrowth(double lat, double lon)
        {
            if (lon < -30) return 0.017; // the Americas (immigration)
            if (lat > 35 && lon > -12 && lon < 60) return 0.009; // Europe
            if (lat < -10 && lon > 110) return 0.015; // Australasia
            if (lon > 60) return 0.006; // Asia
            return 0.005; // Africa & Middle East
        }

        // ---- 1900 calibration ----------------------------------------------------------------------

        /// <summary>
        /// GDP per head in 1900, in 1900 US dollars (Maddison 1990 international dollars × 0.06, so the US is ≈ $246).
        /// Used once at setup to calibrate provincial productivity so that national output matches history.
        /// </summary>
        public static readonly Dictionary<string, double> PerCapita1900 = new Dictionary<string, double>
        {
            ["GBR"] = 255, ["USA"] = 246, ["GER"] = 179, ["FRA"] = 173, ["AUH"] = 114, ["ITA"] = 107, ["RUS"] = 74, ["JAP"] = 71,
            ["CHI"] = 33, ["OTT"] = 60, ["SPA"] = 107, ["POR"] = 78, ["HOL"] = 206, ["BEL"] = 224, ["SWI"] = 230, ["DEN"] = 181,
            ["SWE"] = 154, ["NOR"] = 116, ["GRE"] = 81, ["SER"] = 60, ["MNT"] = 45, ["ROM"] = 66, ["BUL"] = 70, ["MEX"] = 82,
            ["ARG"] = 166, ["BRA"] = 41, ["CHL"] = 117, ["COL"] = 58, ["PRU"] = 49, ["VEN"] = 49, ["URU"] = 133, ["PAR"] = 40,
            ["BOL"] = 40, ["ECU"] = 45, ["KOR"] = 51, ["SIA"] = 49, ["PER"] = 54, ["AFG"] = 35, ["NEP"] = 30, ["ETH"] = 24,
            ["MOR"] = 40, ["LBR"] = 30, ["TRA"] = 96, ["ORA"] = 90, ["CUB"] = 90, ["HAI"] = 45, ["DOM"] = 50, ["GUA"] = 55,
            ["SAL"] = 50, ["HON"] = 45, ["NIC"] = 45, ["COS"] = 60, ["OMA"] = 35, ["ARA"] = 30,
            ["BHU"] = 25, ["PHI"] = 50,
        };

        /// <summary>Per-head output of colonies and self-governing dominions, by region.</summary>
        public static double RegionPerCapita1900(double lat, double lon, bool colony)
        {
            if (!colony)
            {
                if (lon < -50 && lat > 40) return 175;                  // Canada
                if (lat < -10 && lon > 110) return 245;                 // Australia & New Zealand
                if (lat < -20 && lon > 10 && lon < 40) return 96;        // South Africa
                return double.NaN;                                      // use the nation's own figure
            }
            if (lon > 60 && lon < 100 && lat > 5 && lat < 37) return 36;  // India
            if (lat > 15 && lat < 37 && lon > -18 && lon < 60) return 54; // North Africa & the Middle East
            if (lon > 90 && lon < 150 && lat < 25) return 45;             // South-East Asia & the Indies
            if (lon < -30) return 60;                                     // the Caribbean & Guianas
            if (lat < -10 && lon > 110) return 180;                       // colonial Australasia
            return 30;                                                    // Africa and elsewhere
        }

        /// <summary>Central-government revenue in 1900 as a share of GDP (customs included).</summary>
        public static readonly Dictionary<string, double> RevenueShare1900 = new Dictionary<string, double>
        {
            ["GBR"] = 0.036, ["GER"] = 0.075, ["FRA"] = 0.03, ["AUH"] = 0.10, ["ITA"] = 0.094, ["RUS"] = 0.094, ["USA"] = 0.03,
            ["JAP"] = 0.04, ["CHI"] = 0.009, ["OTT"] = 0.055, ["SPA"] = 0.098,
            // the governments in Asia (colonial budgets for the powers whose homelands lie off the map)
            ["KOR"] = 0.02, ["SIA"] = 0.04, ["HOL"] = 0.045, ["POR"] = 0.03, ["PHI"] = 0.01,
            // the parties and cliques of the republic: the Nanking government collected some 3% of China's output, the
            // warlords less (and much of it as likin and opium taxes), the Communists little before 1949
            ["KMT"] = 0.015, ["CCP"] = 0.04, ["ANH"] = 0.012, ["ZHI"] = 0.012, ["FNG"] = 0.02, ["SHX"] = 0.015, ["GXI"] = 0.012,
            ["YUN"] = 0.012, ["SZC"] = 0.012, ["GMJ"] = 0.012, ["MAC"] = 0.01, ["XNJ"] = 0.01, ["MAN"] = 0.04, ["MNG"] = 0.01, ["RNG"] = 0.015,
        };

        /// <summary>Governments' reach grows over the century: income taxes, social insurance, the war ratchet.</summary>
        public static double FiscalTrend(double year) => Math.Min(1.8, 1 + Math.Max(0, year - 1900) * 0.018);
    }
}
