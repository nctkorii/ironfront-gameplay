using System.Collections.Generic;

namespace IronFront.Core.Data
{
    public enum Gov { AbsoluteMonarchy, ConstitutionalMonarchy, Republic, Communist, Fascist }
    public enum Ideology { Lib, Con, Soc, Nat }

    public sealed class NationDef
    {
        public string Tag, Name, Adj, Color, Flag, Desc;
        public Gov Gov;
        public float[] Pop; // liberal, conservative, socialist, nationalist
        public bool Major, Dormant;
        public int Tech, Army, Battleships, Cruisers;
        public float Admin, Aggression;
        /// <summary>National debt in January 1900, US dollars.</summary>
        public double Debt;
        /// <summary>0..1 — how dense the 1900 railway and road network is.</summary>
        public float Rail;
    }

    /// <summary>Nations of the 1900 scenario. Dormant nations exist only as release targets.</summary>
    public static class NationData
    {
        static NationDef N(string tag, string name, string adj, string color, string flag, Gov gov, float[] pop,
            bool major = false, bool dormant = false, int tech = 1, float admin = 0.6f, int army = 1, int bb = 0, int cr = 0,
            float aggression = 0.2f, double debt = 1e7, float rail = 0.2f, string desc = null)
            => new NationDef
            {
                Tag = tag, Name = name, Adj = adj, Color = color, Flag = flag, Gov = gov, Pop = pop, Major = major, Dormant = dormant,
                Tech = tech, Admin = admin, Army = army, Battleships = bb, Cruisers = cr, Aggression = aggression, Debt = debt, Rail = rail, Desc = desc,
            };

        public static readonly List<NationDef> All = new List<NationDef>
        {
            N("GBR", "United Kingdom", "British", "#c8374a", "union", Gov.ConstitutionalMonarchy, new[] { 45f, 45f, 7f, 3f }, major: true, dormant: false, tech: 3, admin: 1f, army: 13, bb: 44, cr: 60, aggression: 0.3f, debt: 3100000000, rail: 1.0f,
                desc: "Mistress of the seas and ruler of a quarter of the globe. The Boer War drags on in South Africa while Germany's fleet grows ever larger across the North Sea."),
            N("FRA", "France", "French", "#3558b0", "v:#1f3f95,#f4f4f4,#d8283a", Gov.Republic, new[] { 55f, 25f, 15f, 5f }, major: true, dormant: false, tech: 3, admin: 0.95f, army: 22, bb: 18, cr: 22, aggression: 0.35f, debt: 5800000000, rail: 0.9f,
                desc: "The Third Republic nurses the wound of 1871. Alsace-Lorraine must return — but first France needs allies, industry and a rebuilt army."),
            N("GER", "German Empire", "German", "#6c7179", "h:#161616,#f4f4f4,#d8283a", Gov.ConstitutionalMonarchy, new[] { 30f, 45f, 20f, 5f }, major: true, dormant: false, tech: 3, admin: 1f, army: 20, bb: 14, cr: 20, aggression: 0.55f, debt: 2900000000, rail: 0.95f,
                desc: "Europe's rising industrial giant, surrounded by rivals. Build the High Seas Fleet, keep Austria close, and plan for a war on two fronts."),
            N("AUH", "Austria-Hungary", "Austro-Hungarian", "#ece2c4", "h:#161616,#f3c522", Gov.ConstitutionalMonarchy, new[] { 20f, 60f, 12f, 8f }, major: true, dormant: false, tech: 2, admin: 0.8f, army: 14, bb: 6, cr: 8, aggression: 0.45f, debt: 3000000000, rail: 0.75f,
                desc: "An ancient empire of a dozen nations held together by the old Emperor Franz Joseph. The Balkans simmer and Serbia dreams of a southern Slav state."),
            N("RUS", "Russian Empire", "Russian", "#2f6b45", "h:#f4f4f4,#1f4fa5,#d8283a", Gov.AbsoluteMonarchy, new[] { 10f, 65f, 20f, 5f }, major: true, dormant: false, tech: 1, admin: 0.55f, army: 30, bb: 14, cr: 14, aggression: 0.45f, debt: 3400000000, rail: 0.45f,
                desc: "A vast, backward colossus modernising at breakneck speed. Railways push east towards Manchuria, where Japanese ambitions collide with the Tsar's."),
            N("ITA", "Kingdom of Italy", "Italian", "#5fae6e", "v:#1c8a3a,#f4f4f4,#d8283a", Gov.ConstitutionalMonarchy, new[] { 45f, 35f, 15f, 5f }, major: true, dormant: false, tech: 2, admin: 0.75f, army: 10, bb: 10, cr: 10, aggression: 0.45f, debt: 2400000000, rail: 0.7f,
                desc: "The youngest of the great powers, bound to Berlin and Vienna by treaty yet coveting Trento and Trieste. Libya lies temptingly across the sea."),
            N("OTT", "Ottoman Empire", "Ottoman", "#b09a64", "crescent:#d8283a,#f4f4f4", Gov.AbsoluteMonarchy, new[] { 10f, 60f, 5f, 25f }, major: true, dormant: false, tech: 1, admin: 0.45f, army: 12, bb: 3, cr: 6, aggression: 0.3f, debt: 800000000, rail: 0.25f,
                desc: "“The sick man of Europe.” Reform or collapse — the Balkan states, Italy and Russia all circle the empire's remaining provinces."),
            N("USA", "United States", "American", "#5b86c9", "usa", Gov.Republic, new[] { 70f, 25f, 4f, 1f }, major: true, dormant: false, tech: 3, admin: 0.95f, army: 5, bb: 12, cr: 20, aggression: 0.2f, debt: 1260000000, rail: 0.85f,
                desc: "The world's largest economy, fresh from victory over Spain. Isolationism runs deep — but the Philippines, Panama and the Pacific call."),
            N("JAP", "Empire of Japan", "Japanese", "#f2e3df", "disc:#f7f7f7,#d8283a", Gov.ConstitutionalMonarchy, new[] { 25f, 55f, 5f, 15f }, major: true, dormant: false, tech: 2, admin: 0.9f, army: 8, bb: 6, cr: 16, aggression: 0.6f, debt: 300000000, rail: 0.55f,
                desc: "Meiji Japan has industrialised in a single generation. Korea and Manchuria stand between Tokyo and Russian expansion."),
            N("CHI", "Qing China", "Chinese", "#e9c46a", "dragon", Gov.AbsoluteMonarchy, new[] { 10f, 60f, 5f, 25f }, major: true, dormant: false, tech: 0, admin: 0.3f, army: 14, bb: 1, cr: 4, aggression: 0.1f, debt: 500000000, rail: 0.1f,
                desc: "The most populous empire on earth is carved into spheres of influence. The Boxer movement rises in the north. Can the dynasty survive?"),
            N("SPA", "Spain", "Spanish", "#d8a13a", "h3:#c8102e,#f6c700,#c8102e", Gov.ConstitutionalMonarchy, new[] { 35f, 50f, 10f, 5f }, major: false, dormant: false, tech: 2, admin: 0.65f, army: 5, bb: 1, cr: 6, aggression: 0.2f, debt: 1700000000, rail: 0.5f),
            N("POR", "Portugal", "Portuguese", "#2a8f7a", "vs:#0b6e2e,#d8283a", Gov.ConstitutionalMonarchy, new[] { 40f, 45f, 10f, 5f }, major: false, dormant: false, tech: 1, admin: 0.6f, army: 3, bb: 0, cr: 4, aggression: 0.1f, debt: 800000000, rail: 0.45f),
            N("HOL", "Netherlands", "Dutch", "#ef7d23", "h:#ae1c28,#f4f4f4,#21468b", Gov.ConstitutionalMonarchy, new[] { 60f, 30f, 8f, 2f }, major: false, dormant: false, tech: 3, admin: 0.95f, army: 3, bb: 2, cr: 8, aggression: 0.05f, debt: 450000000, rail: 0.9f),
            N("BEL", "Belgium", "Belgian", "#e9d85c", "v:#161616,#f6d500,#e8283a", Gov.ConstitutionalMonarchy, new[] { 55f, 30f, 13f, 2f }, major: false, dormant: false, tech: 3, admin: 0.95f, army: 4, bb: 0, cr: 0, aggression: 0.05f, debt: 500000000, rail: 1.0f),
            N("SWI", "Switzerland", "Swiss", "#c96b7c", "cross:#d8283a,#f4f4f4", Gov.Republic, new[] { 70f, 25f, 5f, 0f }, major: false, dormant: false, tech: 3, admin: 1f, army: 3, bb: 0, cr: 0, aggression: 0f, debt: 20000000, rail: 0.85f),
            N("DEN", "Denmark", "Danish", "#b8604f", "nordic:#c8102e,#f4f4f4", Gov.ConstitutionalMonarchy, new[] { 60f, 30f, 10f, 0f }, major: false, dormant: false, tech: 3, admin: 0.95f, army: 2, bb: 1, cr: 3, aggression: 0.05f, debt: 60000000, rail: 0.8f),
            N("SWE", "Sweden-Norway", "Swedish", "#3b8fd4", "nordic:#006aa7,#fecc00", Gov.ConstitutionalMonarchy, new[] { 50f, 40f, 10f, 0f }, major: false, dormant: false, tech: 3, admin: 0.95f, army: 4, bb: 4, cr: 6, aggression: 0.05f, debt: 100000000, rail: 0.7f),
            N("NOR", "Norway", "Norwegian", "#8e3b46", "nordic:#ba0c2f,#f4f4f4,#00205b", Gov.ConstitutionalMonarchy, new[] { 65f, 25f, 10f, 0f }, major: false, dormant: true, tech: 3, admin: 0.95f, army: 1, bb: 0, cr: 0, aggression: 0f, debt: 10000000, rail: 0.6f),
            N("GRE", "Greece", "Greek", "#7fc0e6", "greece", Gov.ConstitutionalMonarchy, new[] { 40f, 40f, 5f, 15f }, major: false, dormant: false, tech: 1, admin: 0.6f, army: 3, bb: 0, cr: 3, aggression: 0.35f, debt: 160000000, rail: 0.3f),
            N("SER", "Serbia", "Serbian", "#a8653a", "h:#c6363c,#0c4076,#f4f4f4", Gov.ConstitutionalMonarchy, new[] { 25f, 45f, 5f, 25f }, major: false, dormant: false, tech: 1, admin: 0.6f, army: 3, bb: 0, cr: 0, aggression: 0.45f, debt: 80000000, rail: 0.35f),
            N("MNT", "Montenegro", "Montenegrin", "#7d5aa6", "h:#c6363c,#0c4076,#f4f4f4", Gov.AbsoluteMonarchy, new[] { 10f, 70f, 0f, 20f }, major: false, dormant: false, tech: 0, admin: 0.5f, army: 1, bb: 0, cr: 0, aggression: 0.3f, debt: 5000000, rail: 0.2f),
            N("ROM", "Romania", "Romanian", "#d4b03a", "v:#002b7f,#fcd116,#ce1126", Gov.ConstitutionalMonarchy, new[] { 30f, 50f, 5f, 15f }, major: false, dormant: false, tech: 1, admin: 0.6f, army: 4, bb: 0, cr: 0, aggression: 0.3f, debt: 250000000, rail: 0.45f),
            N("BUL", "Bulgaria", "Bulgarian", "#8fae4d", "h:#f4f4f4,#00966e,#d62612", Gov.ConstitutionalMonarchy, new[] { 30f, 40f, 10f, 20f }, major: false, dormant: false, tech: 1, admin: 0.6f, army: 4, bb: 0, cr: 0, aggression: 0.45f, debt: 30000000, rail: 0.3f),
            N("ALB", "Albania", "Albanian", "#9c3a2a", "plain:#e41e20", Gov.ConstitutionalMonarchy, new[] { 20f, 60f, 0f, 20f }, major: false, dormant: true, tech: 0, admin: 0.4f, army: 1, bb: 0, cr: 0, aggression: 0.2f, debt: 10000000, rail: 0.05f),
            N("POL", "Poland", "Polish", "#d4506e", "h:#f4f4f4,#dc143c", Gov.Republic, new[] { 40f, 35f, 10f, 15f }, major: false, dormant: true, tech: 2, admin: 0.7f, army: 4, bb: 0, cr: 0, aggression: 0.3f, debt: 10000000, rail: 0.55f),
            N("CZE", "Czechoslovakia", "Czechoslovak", "#4aa0a8", "czech", Gov.Republic, new[] { 60f, 25f, 13f, 2f }, major: false, dormant: true, tech: 3, admin: 0.9f, army: 3, bb: 0, cr: 0, aggression: 0.2f, debt: 10000000, rail: 0.8f),
            N("FIN", "Finland", "Finnish", "#dfe7f2", "nordic:#f4f4f4,#003580", Gov.Republic, new[] { 45f, 35f, 15f, 5f }, major: false, dormant: true, tech: 2, admin: 0.9f, army: 2, bb: 0, cr: 0, aggression: 0.2f, debt: 10000000, rail: 0.55f),
            N("EST", "Estonia", "Estonian", "#4f7fbf", "h:#0072ce,#161616,#f4f4f4", Gov.Republic, new[] { 50f, 35f, 10f, 5f }, major: false, dormant: true, tech: 2, admin: 0.85f, army: 1, bb: 0, cr: 0, aggression: 0.2f, debt: 10000000, rail: 0.5f),
            N("LAT", "Latvia", "Latvian", "#9b3d52", "h3:#9e3039,#f4f4f4,#9e3039", Gov.Republic, new[] { 50f, 35f, 10f, 5f }, major: false, dormant: true, tech: 2, admin: 0.85f, army: 1, bb: 0, cr: 0, aggression: 0.2f, debt: 10000000, rail: 0.5f),
            N("LIT", "Lithuania", "Lithuanian", "#c9b93f", "h:#fdb913,#006a44,#c1272d", Gov.Republic, new[] { 45f, 40f, 10f, 5f }, major: false, dormant: true, tech: 2, admin: 0.8f, army: 1, bb: 0, cr: 0, aggression: 0.2f, debt: 10000000, rail: 0.45f),
            N("AUS", "Austria", "Austrian", "#ddd3bd", "h3:#ed2939,#f4f4f4,#ed2939", Gov.Republic, new[] { 45f, 35f, 15f, 5f }, major: false, dormant: true, tech: 3, admin: 0.9f, army: 2, bb: 0, cr: 0, aggression: 0.2f, debt: 10000000, rail: 0.8f),
            N("HUN", "Hungary", "Hungarian", "#d98b52", "h:#ce2939,#f4f4f4,#477050", Gov.ConstitutionalMonarchy, new[] { 25f, 50f, 10f, 15f }, major: false, dormant: true, tech: 2, admin: 0.8f, army: 2, bb: 0, cr: 0, aggression: 0.2f, debt: 10000000, rail: 0.7f),
            N("IRE", "Ireland", "Irish", "#4fa35a", "v:#169b62,#f4f4f4,#ff883e", Gov.Republic, new[] { 55f, 30f, 10f, 5f }, major: false, dormant: true, tech: 2, admin: 0.85f, army: 1, bb: 0, cr: 0, aggression: 0.2f, debt: 10000000, rail: 0.6f),
            N("PER", "Persia", "Persian", "#4a9c8c", "h:#239f40,#f4f4f4,#da0000", Gov.AbsoluteMonarchy, new[] { 15f, 70f, 5f, 10f }, major: false, dormant: false, tech: 0, admin: 0.35f, army: 3, bb: 0, cr: 0, aggression: 0.1f, debt: 20000000, rail: 0.05f),
            N("AFG", "Afghanistan", "Afghan", "#a08050", "plain:#161616", Gov.AbsoluteMonarchy, new[] { 5f, 85f, 0f, 10f }, major: false, dormant: false, tech: 0, admin: 0.3f, army: 2, bb: 0, cr: 0, aggression: 0.1f, debt: 0, rail: 0.2f),
            N("NEP", "Nepal", "Nepalese", "#5a7ab0", "plain:#dc143c", Gov.AbsoluteMonarchy, new[] { 5f, 90f, 0f, 5f }, major: false, dormant: false, tech: 0, admin: 0.3f, army: 1, bb: 0, cr: 0, aggression: 0.2f, debt: 0, rail: 0.2f),
            N("OMA", "Oman", "Omani", "#c2503a", "plain:#c8102e", Gov.AbsoluteMonarchy, new[] { 0f, 95f, 0f, 5f }, major: false, dormant: false, tech: 0, admin: 0.3f, army: 1, bb: 0, cr: 0, aggression: 0.2f, debt: 0, rail: 0.2f),
            N("ARA", "Arabia", "Arabian", "#9c6b3c", "plain:#006c35", Gov.AbsoluteMonarchy, new[] { 0f, 80f, 0f, 20f }, major: false, dormant: false, tech: 0, admin: 0.25f, army: 2, bb: 0, cr: 0, aggression: 0.3f, debt: 0, rail: 0.2f),
            N("SIA", "Siam", "Siamese", "#7a5fb0", "h3:#d8283a,#f4f4f4,#d8283a", Gov.AbsoluteMonarchy, new[] { 10f, 80f, 5f, 5f }, major: false, dormant: false, tech: 1, admin: 0.5f, army: 2, bb: 0, cr: 0, aggression: 0.1f, debt: 10000000, rail: 0.15f),
            N("KOR", "Korea", "Korean", "#6aa9d6", "disc:#f4f4f4,#1c4fa0", Gov.AbsoluteMonarchy, new[] { 10f, 80f, 5f, 5f }, major: false, dormant: false, tech: 0, admin: 0.4f, army: 2, bb: 0, cr: 0, aggression: 0f, debt: 5000000, rail: 0.05f),
            N("MON", "Mongolia", "Mongolian", "#5a86b8", "v:#c4272f,#015197,#c4272f", Gov.AbsoluteMonarchy, new[] { 0f, 90f, 5f, 5f }, major: false, dormant: true, tech: 0, admin: 0.3f, army: 1, bb: 0, cr: 0, aggression: 0.2f, debt: 10000000, rail: 0.02f),
            N("MEX", "Mexico", "Mexican", "#3f8a55", "v:#006847,#f4f4f4,#ce1126", Gov.Republic, new[] { 20f, 60f, 10f, 10f }, major: false, dormant: false, tech: 1, admin: 0.5f, army: 4, bb: 0, cr: 0, aggression: 0.1f, debt: 200000000, rail: 0.45f),
            N("GUA", "Guatemala", "Guatemalan", "#6fa0d0", "v:#4997d0,#f4f4f4,#4997d0", Gov.Republic, new[] { 20f, 70f, 5f, 5f }, major: false, dormant: false, tech: 0, admin: 0.4f, army: 1, bb: 0, cr: 0, aggression: 0.2f, debt: 20000000, rail: 0.2f),
            N("SAL", "El Salvador", "Salvadoran", "#8fc3e6", "h:#0f47af,#f4f4f4,#0f47af", Gov.Republic, new[] { 25f, 65f, 5f, 5f }, major: false, dormant: false, tech: 0, admin: 0.4f, army: 1, bb: 0, cr: 0, aggression: 0.2f, debt: 10000000, rail: 0.2f),
            N("HON", "Honduras", "Honduran", "#2c7fa5", "h:#0073cf,#f4f4f4,#0073cf", Gov.Republic, new[] { 25f, 65f, 5f, 5f }, major: false, dormant: false, tech: 0, admin: 0.4f, army: 1, bb: 0, cr: 0, aggression: 0.2f, debt: 30000000, rail: 0.2f),
            N("NIC", "Nicaragua", "Nicaraguan", "#c9a24a", "h:#0067c6,#f4f4f4,#0067c6", Gov.Republic, new[] { 25f, 65f, 5f, 5f }, major: false, dormant: false, tech: 0, admin: 0.4f, army: 1, bb: 0, cr: 0, aggression: 0.2f, debt: 10000000, rail: 0.2f),
            N("COS", "Costa Rica", "Costa Rican", "#b04a60", "h:#002b7f,#f4f4f4,#ce1126,#f4f4f4,#002b7f", Gov.Republic, new[] { 50f, 45f, 5f, 0f }, major: false, dormant: false, tech: 1, admin: 0.6f, army: 1, bb: 0, cr: 0, aggression: 0.2f, debt: 10000000, rail: 0.2f),
            N("PAN", "Panama", "Panamanian", "#5ab08a", "v:#f4f4f4,#d21034", Gov.Republic, new[] { 40f, 50f, 5f, 5f }, major: false, dormant: true, tech: 1, admin: 0.5f, army: 1, bb: 0, cr: 0, aggression: 0.2f, debt: 10000000, rail: 0.3f),
            N("CUB", "Cuba", "Cuban", "#3f5fae", "h:#002a8f,#f4f4f4,#002a8f,#f4f4f4,#002a8f", Gov.Republic, new[] { 40f, 45f, 10f, 5f }, major: false, dormant: false, tech: 1, admin: 0.5f, army: 1, bb: 0, cr: 0, aggression: 0.2f, debt: 20000000, rail: 0.4f),
            N("HAI", "Haiti", "Haitian", "#7c4a9e", "h:#00209f,#d21034", Gov.Republic, new[] { 20f, 70f, 5f, 5f }, major: false, dormant: false, tech: 0, admin: 0.3f, army: 1, bb: 0, cr: 0, aggression: 0.2f, debt: 20000000, rail: 0.2f),
            N("DOM", "Dominican Republic", "Dominican", "#c0674a", "cross:#002d62,#f4f4f4", Gov.Republic, new[] { 20f, 70f, 5f, 5f }, major: false, dormant: false, tech: 0, admin: 0.3f, army: 1, bb: 0, cr: 0, aggression: 0.2f, debt: 20000000, rail: 0.2f),
            N("COL", "Colombia", "Colombian", "#e3c34a", "h2:#fcd116,#003893,#ce1126", Gov.Republic, new[] { 30f, 60f, 5f, 5f }, major: false, dormant: false, tech: 0, admin: 0.4f, army: 2, bb: 0, cr: 0, aggression: 0.1f, debt: 50000000, rail: 0.15f),
            N("VEN", "Venezuela", "Venezuelan", "#b8413c", "h:#ffcc00,#00247d,#cf142b", Gov.Republic, new[] { 20f, 70f, 5f, 5f }, major: false, dormant: false, tech: 0, admin: 0.4f, army: 2, bb: 0, cr: 0, aggression: 0.2f, debt: 50000000, rail: 0.15f),
            N("ECU", "Ecuador", "Ecuadorian", "#8a6ab0", "h2:#ffdd00,#034ea2,#ed1c24", Gov.Republic, new[] { 30f, 60f, 5f, 5f }, major: false, dormant: false, tech: 0, admin: 0.4f, army: 1, bb: 0, cr: 0, aggression: 0.2f, debt: 20000000, rail: 0.1f),
            N("PRU", "Peru", "Peruvian", "#d9705a", "v:#d91023,#f4f4f4,#d91023", Gov.Republic, new[] { 30f, 60f, 5f, 5f }, major: false, dormant: false, tech: 0, admin: 0.4f, army: 2, bb: 0, cr: 0, aggression: 0.1f, debt: 50000000, rail: 0.25f),
            N("BOL", "Bolivia", "Bolivian", "#c8a466", "h:#d52b1e,#f9e300,#007934", Gov.Republic, new[] { 25f, 65f, 5f, 5f }, major: false, dormant: false, tech: 0, admin: 0.35f, army: 2, bb: 0, cr: 0, aggression: 0.2f, debt: 10000000, rail: 0.15f),
            N("CHL", "Chile", "Chilean", "#b03a3a", "chile", Gov.Republic, new[] { 45f, 45f, 5f, 5f }, major: false, dormant: false, tech: 1, admin: 0.65f, army: 2, bb: 2, cr: 4, aggression: 0.15f, debt: 100000000, rail: 0.45f),
            N("ARG", "Argentina", "Argentine", "#8ec5e8", "h:#74acdf,#f4f4f4,#74acdf", Gov.Republic, new[] { 40f, 50f, 5f, 5f }, major: false, dormant: false, tech: 1, admin: 0.65f, army: 3, bb: 2, cr: 4, aggression: 0.1f, debt: 400000000, rail: 0.6f),
            N("URU", "Uruguay", "Uruguayan", "#3f68b8", "h:#f4f4f4,#0038a8,#f4f4f4,#0038a8,#f4f4f4", Gov.Republic, new[] { 50f, 45f, 5f, 0f }, major: false, dormant: false, tech: 1, admin: 0.6f, army: 1, bb: 0, cr: 0, aggression: 0.2f, debt: 120000000, rail: 0.55f),
            N("PAR", "Paraguay", "Paraguayan", "#b06a8a", "h:#d52b1e,#f4f4f4,#0038a8", Gov.Republic, new[] { 20f, 70f, 5f, 5f }, major: false, dormant: false, tech: 0, admin: 0.35f, army: 1, bb: 0, cr: 0, aggression: 0.2f, debt: 20000000, rail: 0.15f),
            N("BRA", "Brazil", "Brazilian", "#4caf50", "brazil", Gov.Republic, new[] { 35f, 55f, 5f, 5f }, major: false, dormant: false, tech: 1, admin: 0.5f, army: 4, bb: 2, cr: 4, aggression: 0.1f, debt: 500000000, rail: 0.35f),
            N("MOR", "Morocco", "Moroccan", "#a8443c", "plain:#c1272d", Gov.AbsoluteMonarchy, new[] { 0f, 90f, 0f, 10f }, major: false, dormant: false, tech: 0, admin: 0.3f, army: 2, bb: 0, cr: 0, aggression: 0.2f, debt: 10000000, rail: 0.2f),
            N("ETH", "Ethiopia", "Ethiopian", "#4f9a50", "h:#078930,#fcdd09,#da121a", Gov.AbsoluteMonarchy, new[] { 0f, 90f, 0f, 10f }, major: false, dormant: false, tech: 0, admin: 0.3f, army: 4, bb: 0, cr: 0, aggression: 0.1f, debt: 0, rail: 0.2f),
            N("LBR", "Liberia", "Liberian", "#b0485a", "liberia", Gov.Republic, new[] { 40f, 55f, 0f, 5f }, major: false, dormant: false, tech: 0, admin: 0.3f, army: 1, bb: 0, cr: 0, aggression: 0.2f, debt: 2000000, rail: 0.2f),
            N("TRA", "Transvaal", "Boer", "#6a8f3f", "transvaal", Gov.Republic, new[] { 30f, 40f, 0f, 30f }, major: false, dormant: false, tech: 2, admin: 0.7f, army: 4, bb: 0, cr: 0, aggression: 0.3f, debt: 20000000, rail: 0.4f),
            N("ORA", "Orange Free State", "Free State", "#e0913c", "h:#f47d20,#f4f4f4,#f47d20,#f4f4f4,#f47d20", Gov.Republic, new[] { 30f, 40f, 0f, 30f }, major: false, dormant: false, tech: 2, admin: 0.7f, army: 2, bb: 0, cr: 0, aggression: 0.3f, debt: 5000000, rail: 0.35f),
        };

        static Dictionary<string, NationDef> _byTag;
        public static Dictionary<string, NationDef> ByTag
        {
            get
            {
                if (_byTag != null) return _byTag;
                _byTag = new Dictionary<string, NationDef>();
                foreach (var n in All) _byTag[n.Tag] = n;
                return _byTag;
            }
        }
    }
}
