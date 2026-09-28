using System;
using System.Globalization;

namespace IronFront.Core.Util
{
    /// <summary>Number formatting for money ($1.24B), people and dates.</summary>
    public static class Fmt
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        public static readonly string[] Months = { "Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec" };
        public static readonly string[] MonthsLong = { "January", "February", "March", "April", "May", "June", "July", "August", "September", "October", "November", "December" };

        /// <summary>$1.24T / $356.2B / $4.10M / $400,000 / $950.</summary>
        public static string Money(double v, bool sign = false)
        {
            string s = v < 0 ? "-" : sign ? "+" : "";
            double a = Math.Abs(v);
            if (a >= 1e12) return s + "$" + (a / 1e12).ToString(a >= 1e13 ? "0.0" : "0.00", Inv) + "T";
            if (a >= 1e9) return s + "$" + (a / 1e9).ToString(a >= 1e11 ? "0" : a >= 1e10 ? "0.0" : "0.00", Inv) + "B";
            if (a >= 1e6) return s + "$" + (a / 1e6).ToString(a >= 1e8 ? "0" : a >= 1e7 ? "0.0" : "0.00", Inv) + "M";
            if (a >= 1e3) return s + "$" + Math.Round(a).ToString("#,0", Inv);
            return s + "$" + a.ToString("0", Inv);
        }

        /// <summary>Exact amount with thousands separators: $400,000.</summary>
        public static string MoneyExact(double v) => (v < 0 ? "-$" : "$") + Math.Round(Math.Abs(v)).ToString("#,0", Inv);

        public static string People(double v)
        {
            double a = Math.Abs(v);
            if (a >= 1e9) return (v / 1e9).ToString("0.00", Inv) + "B";
            if (a >= 1e6) return (v / 1e6).ToString(a >= 1e7 ? "0.0" : "0.00", Inv) + "M";
            if (a >= 1e4) return Math.Round(v / 1e3).ToString("0", Inv) + "k";
            return Math.Round(v).ToString("#,0", Inv);
        }

        public static string Num(double v, int digits = 0) => v.ToString(digits == 0 ? "#,0" : "#,0." + new string('0', digits), Inv);

        public static string Pct(double v, int digits = 0) => (v * 100).ToString(digits == 0 ? "0" : "0." + new string('0', digits), Inv) + "%";

        public static string Signed(double v, int digits = 1) => (v >= 0 ? "+" : "") + v.ToString(digits == 0 ? "0" : "0." + new string('0', digits), Inv);

        public static string Date(int y, int m) => Months[m - 1] + " " + y;
        public static string DateLong(int y, int m) => MonthsLong[m - 1] + " " + y;

        public static string Km(double km) => Math.Round(km).ToString("#,0", Inv) + " km";
    }
}
