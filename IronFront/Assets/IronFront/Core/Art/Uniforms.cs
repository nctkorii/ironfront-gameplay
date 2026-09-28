using System;

namespace IronFront.Core.Art
{
    public enum Headgear { Kepi, Pickelhaube, PeakedCap, FieldCap, Slouch, Brodie, Adrian, Stahlhelm, M1, SSh40, Type90, Kabalak, Pith, Fez }

    public enum Longarm { Mauser, LeeEnfield, Lebel, Mosin, Carcano, Springfield, Arisaka, Mannlicher }

    /// <summary>What a soldier of a given nation wore in a given year (colours in sRGB hex).</summary>
    public sealed class Uniform
    {
        public string Coat, Trousers, Leggings, Boots, Webbing, Helmet, Trim;
        public Headgear Head;
        public Longarm Rifle;
        public bool Greatcoat, Puttees, Backpack = true;

        public C4 CoatC => C4.Hex(Coat);
        public C4 TrousersC => C4.Hex(Trousers ?? Coat);
        public C4 LeggingsC => C4.Hex(Leggings ?? Trousers ?? Coat);
        public C4 BootsC => C4.Hex(Boots ?? "2a2019");
        public C4 WebbingC => C4.Hex(Webbing ?? "5a4630");
        public C4 HelmetC => C4.Hex(Helmet ?? Coat);
        public C4 TrimC => C4.Hex(Trim ?? Coat);

        /// <summary>Historical service dress by nation and date.</summary>
        public static Uniform For(string tag, int year)
        {
            switch (tag)
            {
                case "GER":
                case "AUS" when year >= 1938:
                    if (year < 1910) return new Uniform { Coat = "1f2a44", Trousers = "20242b", Boots = "1b1714", Webbing = "3b2b1c", Head = Headgear.Pickelhaube, Helmet = "1c1a18", Trim = "b4232a", Rifle = Longarm.Mauser };
                    if (year < 1916) return new Uniform { Coat = "6d705c", Trousers = "5e6156", Boots = "1b1714", Webbing = "3b2b1c", Head = Headgear.Pickelhaube, Helmet = "7a7658", Trim = "8a2a2a", Rifle = Longarm.Mauser };
                    if (year < 1936) return new Uniform { Coat = "6d705c", Trousers = "5e6156", Boots = "1b1714", Webbing = "3b2b1c", Head = Headgear.Stahlhelm, Helmet = "5f6553", Rifle = Longarm.Mauser };
                    return new Uniform { Coat = "5f6450", Trousers = "56594b", Boots = "1b1714", Webbing = "2a2622", Head = Headgear.Stahlhelm, Helmet = "4f5446", Rifle = Longarm.Mauser };
                case "FRA":
                    if (year < 1915) return new Uniform { Coat = "283a6e", Trousers = "b3262c", Boots = "1f1a16", Webbing = "3a2a1c", Head = Headgear.Kepi, Helmet = "b3262c", Trim = "283a6e", Greatcoat = true, Rifle = Longarm.Lebel };
                    if (year < 1935) return new Uniform { Coat = "7a8ea8", Trousers = "7a8ea8", Leggings = "6a7d96", Boots = "2a2019", Webbing = "4a3a28", Head = Headgear.Adrian, Helmet = "6f8298", Greatcoat = true, Puttees = true, Rifle = Longarm.Lebel };
                    return new Uniform { Coat = "8a7c55", Trousers = "857852", Leggings = "7d704c", Boots = "2a2019", Webbing = "4a3a28", Head = Headgear.Adrian, Helmet = "6b6446", Greatcoat = true, Puttees = true, Rifle = Longarm.Lebel };
                case "GBR":
                case "IRE":
                    if (year < 1902) return new Uniform { Coat = "a08a5a", Trousers = "9a8556", Leggings = "8e7a4e", Head = Headgear.Pith, Helmet = "b8a47a", Puttees = true, Webbing = "6b5638", Rifle = Longarm.LeeEnfield };
                    if (year < 1915) return new Uniform { Coat = "7b6a45", Trousers = "76663f", Leggings = "70613c", Head = Headgear.PeakedCap, Helmet = "74653f", Puttees = true, Webbing = "8e7f55", Rifle = Longarm.LeeEnfield };
                    return new Uniform { Coat = "7b6a45", Trousers = "76663f", Leggings = "70613c", Head = Headgear.Brodie, Helmet = "5d5a3e", Puttees = true, Webbing = "8e7f55", Rifle = Longarm.LeeEnfield };
                case "USA":
                    if (year < 1917) return new Uniform { Coat = "6f6743", Trousers = "7a7048", Leggings = "8a7d55", Head = Headgear.Slouch, Helmet = "6b5d3d", Webbing = "8a7d55", Rifle = Longarm.Springfield };
                    if (year < 1941) return new Uniform { Coat = "6f6743", Trousers = "6f6743", Leggings = "7a7048", Head = Headgear.Brodie, Helmet = "5b5a3e", Puttees = true, Webbing = "8a7d55", Rifle = Longarm.Springfield };
                    return new Uniform { Coat = "6b6444", Trousers = "5e5a43", Leggings = "9c8f68", Head = Headgear.M1, Helmet = "4d5037", Webbing = "8f8560", Rifle = Longarm.Springfield };
                case "RUS":
                    if (year < 1918) return new Uniform { Coat = "8a8458", Trousers = "5d5a3f", Boots = "1d1915", Webbing = "4a3a28", Head = Headgear.FieldCap, Helmet = "7d7a52", Greatcoat = true, Rifle = Longarm.Mosin };
                    if (year < 1940) return new Uniform { Coat = "7d7752", Trousers = "5f5c42", Boots = "1d1915", Webbing = "4a3a28", Head = Headgear.FieldCap, Helmet = "6f6c4a", Rifle = Longarm.Mosin };
                    return new Uniform { Coat = "7b7650", Trousers = "5f5c42", Boots = "1d1915", Webbing = "4a3a28", Head = Headgear.SSh40, Helmet = "4c5a3c", Rifle = Longarm.Mosin };
                case "AUH":
                case "AUS":
                case "HUN":
                    if (year < 1916) return new Uniform { Coat = "8d9ba0", Trousers = "8d9ba0", Boots = "1d1915", Webbing = "3b2b1c", Head = Headgear.FieldCap, Helmet = "8d9ba0", Rifle = Longarm.Mannlicher };
                    return new Uniform { Coat = "6d705c", Trousers = "63665a", Boots = "1d1915", Webbing = "3b2b1c", Head = Headgear.Stahlhelm, Helmet = "5f6553", Puttees = true, Rifle = Longarm.Mannlicher };
                case "ITA":
                    if (year < 1916) return new Uniform { Coat = "737a64", Trousers = "6c725d", Head = Headgear.FieldCap, Helmet = "6c725d", Puttees = true, Rifle = Longarm.Carcano };
                    return new Uniform { Coat = "737a64", Trousers = "6c725d", Head = Headgear.Adrian, Helmet = "5f6452", Puttees = true, Rifle = Longarm.Carcano };
                case "JAP":
                case "KOR" when year >= 1911:
                    if (year < 1932) return new Uniform { Coat = "8a7a4c", Trousers = "857548", Leggings = "7a6b42", Head = Headgear.FieldCap, Helmet = "8a7a4c", Puttees = true, Rifle = Longarm.Arisaka };
                    return new Uniform { Coat = "857a4f", Trousers = "7e734a", Leggings = "766b45", Head = Headgear.Type90, Helmet = "6b6440", Puttees = true, Rifle = Longarm.Arisaka };
                case "OTT":
                    if (year < 1923) return new Uniform { Coat = "8a7d5a", Trousers = "7e7152", Leggings = "70654a", Head = Headgear.Kabalak, Helmet = "8a7d5a", Puttees = true, Rifle = Longarm.Mauser };
                    return new Uniform { Coat = "7b7552", Trousers = "736d4c", Head = Headgear.Stahlhelm, Helmet = "5f6450", Puttees = true, Rifle = Longarm.Mauser };
                case "CHI":
                    return new Uniform { Coat = year < 1912 ? "4a5a78" : "6a6e5a", Trousers = year < 1912 ? "3a3f4d" : "626654", Leggings = "5a5d4c", Head = year < 1930 ? Headgear.FieldCap : Headgear.Stahlhelm, Helmet = "5f6553", Puttees = true, Rifle = Longarm.Mauser, Backpack = false };
                case "TRA":
                case "ORA":
                    return new Uniform { Coat = "5b4a36", Trousers = "4d4032", Head = Headgear.Slouch, Helmet = "4a3a2a", Webbing = "3b2b1c", Rifle = Longarm.Mauser, Backpack = false };
            }
            // generic: khaki service dress, cap before the Great War, steel helmet after
            return new Uniform { Coat = "7e7450", Trousers = "766d4b", Leggings = "6d6446", Head = year < 1916 ? Headgear.FieldCap : Headgear.Adrian, Helmet = "5f6450", Puttees = true, Rifle = Longarm.Mauser };
        }
    }
}
