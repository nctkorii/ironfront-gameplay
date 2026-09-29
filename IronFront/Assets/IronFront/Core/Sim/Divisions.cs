using System;

namespace IronFront.Core.Sim
{
    /// <summary>Division designations in each army's own style, numbered in the order they are raised.</summary>
    public static class DivisionNames
    {
        public static string Next(GameState g, string tag, UnitType type)
        {
            if (!g.Nations.TryGetValue(tag, out var n)) return Format(tag, type, 1, Data.Gov.Republic);
            string k = type.ToString();
            n.Serial.TryGetValue(k, out int c);
            n.Serial[k] = ++c;
            return Format(tag, type, c, n.Gov);
        }

        static string Ord(int n)
        {
            int t = n % 100;
            string suf = t >= 11 && t <= 13 ? "th" : (n % 10) switch { 1 => "st", 2 => "nd", 3 => "rd", _ => "th" };
            return n + suf;
        }

        public static string Format(string tag, UnitType t, int c, Data.Gov gov)
        {
            switch (tag)
            {
                case "GER":
                case "AUS":
                    return $"{c}. " + t switch
                    {
                        UnitType.Inf => "Infanterie-Division",
                        UnitType.Cav => "Kavallerie-Division",
                        UnitType.Art => "Artillerie-Brigade",
                        UnitType.Tank => "Panzer-Division",
                        _ => "Infanterie-Division (mot.)",
                    };
                case "AUH":
                    return $"k.u.k. {c}. " + t switch
                    {
                        UnitType.Inf => "Infanterietruppendivision",
                        UnitType.Cav => "Kavalleriedivision",
                        UnitType.Art => "Feldartilleriebrigade",
                        UnitType.Tank => "Panzerdivision",
                        _ => "Motorisierte Division",
                    };
                case "FRA":
                case "BEL":
                    return $"{c}{(c == 1 ? "re" : "e")} " + t switch
                    {
                        UnitType.Inf => "Division d'Infanterie",
                        UnitType.Cav => "Division de Cavalerie",
                        UnitType.Art => "Brigade d'Artillerie",
                        UnitType.Tank => "Division Cuirassée",
                        _ => "Division d'Infanterie Motorisée",
                    };
                case "ITA":
                    return $"{c}ª " + t switch
                    {
                        UnitType.Inf => "Divisione di Fanteria",
                        UnitType.Cav => "Divisione di Cavalleria",
                        UnitType.Art => "Brigata d'Artiglieria",
                        UnitType.Tank => "Divisione Corazzata",
                        _ => "Divisione Motorizzata",
                    };
                case "SPA":
                    return $"{c}ª " + t switch
                    {
                        UnitType.Inf => "División de Infantería",
                        UnitType.Cav => "División de Caballería",
                        UnitType.Art => "Brigada de Artillería",
                        UnitType.Tank => "División Acorazada",
                        _ => "División Motorizada",
                    };
                case "RUS":
                    if (gov == Data.Gov.Communist)
                        return Ord(c) + " " + t switch
                        {
                            UnitType.Inf => "Rifle Division",
                            UnitType.Cav => "Cavalry Division",
                            UnitType.Art => "Artillery Brigade",
                            UnitType.Tank => "Tank Division",
                            _ => "Motor Rifle Division",
                        };
                    return Ord(c) + " " + t switch
                    {
                        UnitType.Inf => "Infantry Division",
                        UnitType.Cav => "Cavalry Division",
                        UnitType.Art => "Artillery Brigade",
                        UnitType.Tank => "Tank Division",
                        _ => "Motorised Division",
                    };
                case "JAP":
                    return Ord(c) + " " + t switch
                    {
                        UnitType.Inf => "Division",
                        UnitType.Cav => "Cavalry Brigade",
                        UnitType.Art => "Field Artillery Brigade",
                        UnitType.Tank => "Tank Division",
                        _ => "Motorised Division",
                    };
            }
            return Ord(c) + " " + t switch
            {
                UnitType.Inf => "Infantry Division",
                UnitType.Cav => "Cavalry Division",
                UnitType.Art => "Artillery Brigade",
                UnitType.Tank => "Armoured Division",
                _ => "Motorised Division",
            };
        }

        /// <summary>A short form for counters: "3. ID", "12e DI", "1st Rifle".</summary>
        public static string Short(string name)
        {
            if (string.IsNullOrEmpty(name)) return "";
            var parts = name.Split(' ');
            if (parts.Length <= 2) return name;
            return parts[0] + " " + parts[1];
        }
    }
}
