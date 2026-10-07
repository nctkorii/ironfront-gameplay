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

    /// <summary>Nations of the 1900 scenario in East Asia. Dormant nations exist only as release targets.</summary>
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
            // ---- China and the powers in Asia, January 1900
            N("CHI", "Qing China", "Chinese", "#e9c46a", "dragon", Gov.AbsoluteMonarchy, new[] { 10f, 60f, 5f, 25f }, major: true, dormant: false, tech: 0, admin: 0.3f, army: 20, bb: 0, cr: 4, aggression: 0.1f, debt: 500000000, rail: 0.1f,
                desc: "Yesterday the Qing abdicated. Yuan Shikai, master of the Beiyang Army, is to be President of the Republic in Peking; the south obeys him only in name, the treasury is empty, the Boxer indemnity still falls due, Mongolia has broken away and Tibet is rising. Hold the Republic together — or make yourself emperor."),
            N("JAP", "Empire of Japan", "Japanese", "#f2e3df", "disc:#f7f7f7,#d8283a", Gov.ConstitutionalMonarchy, new[] { 25f, 55f, 5f, 15f }, major: true, dormant: false, tech: 2, admin: 0.9f, army: 13, bb: 6, cr: 16, aggression: 0.6f, debt: 300000000, rail: 0.55f,
                desc: "Victor over China in 1895 and Russia in 1905, Japan has annexed Korea and holds Port Arthur, Taiwan and the South Manchuria Railway. The Meiji Emperor is dying; the army looks at Manchuria, the navy south."),
            N("RUS", "Russian Empire", "Russian", "#2f6b45", "h:#f4f4f4,#1f4fa5,#d8283a", Gov.AbsoluteMonarchy, new[] { 10f, 65f, 20f, 5f }, major: true, dormant: false, tech: 1, admin: 0.55f, army: 10, bb: 4, cr: 8, aggression: 0.45f, debt: 200000000, rail: 0.45f,
                desc: "Defeated by Japan and shaken by the revolution of 1905, Russia has divided Manchuria into spheres with Tokyo and protects the new Bogd Khanate in Mongolia. The Trans-Siberian carries the Tsar's armies to the Pacific — and, one day, revolution."),
            N("GBR", "British Empire", "British", "#c8374a", "union", Gov.ConstitutionalMonarchy, new[] { 45f, 45f, 7f, 3f }, major: true, dormant: false, tech: 3, admin: 0.9f, army: 15, bb: 4, cr: 12, aggression: 0.25f, debt: 800000000, rail: 0.6f,
                desc: "From the Viceroy's palace to Hong Kong and Weihaiwei, Britain guards the Yangtze valley and the largest share of China's trade. Allied to Japan since 1902, it eyes Tibet from India."),
            N("FRA", "France", "French", "#3558b0", "v:#1f3f95,#f4f4f4,#d8283a", Gov.Republic, new[] { 55f, 25f, 15f, 5f }, major: true, dormant: false, tech: 3, admin: 0.85f, army: 3, bb: 1, cr: 4, aggression: 0.3f, debt: 100000000, rail: 0.3f,
                desc: "French Indochina reaches up to the Yunnan border; the Yunnan railway to Kunming has just opened and Kwangchowan is a French lease."),
            N("GER", "German Empire", "German", "#6c7179", "h:#161616,#f4f4f4,#d8283a", Gov.ConstitutionalMonarchy, new[] { 30f, 45f, 20f, 5f }, major: true, dormant: false, tech: 3, admin: 1f, army: 1, bb: 2, cr: 4, aggression: 0.5f, debt: 50000000, rail: 0.5f,
                desc: "Germany holds Kiautschou Bay and Tsingtao, with the Shandong railway and its mines, and a cruiser squadron in the China seas — far from home if a European war should come."),
            N("USA", "United States", "American", "#5b86c9", "usa", Gov.Republic, new[] { 70f, 25f, 4f, 1f }, major: true, dormant: false, tech: 3, admin: 0.9f, army: 5, bb: 1, cr: 6, aggression: 0.2f, debt: 50000000, rail: 0.3f,
                desc: "Master of the Philippines and champion of the Open Door, the United States lends to China, trains its students and watches Japan across the Pacific."),
            N("KOR", "Korean Empire", "Korean", "#6aa9d6", "korea", Gov.AbsoluteMonarchy, new[] { 10f, 80f, 5f, 5f }, major: false, dormant: false, tech: 0, admin: 0.4f, army: 2, bb: 0, cr: 0, aggression: 0f, debt: 5000000, rail: 0.05f),
            N("SIA", "Siam", "Siamese", "#7a5fb0", "h3:#d8283a,#f4f4f4,#d8283a", Gov.AbsoluteMonarchy, new[] { 10f, 80f, 5f, 5f }, major: false, dormant: false, tech: 1, admin: 0.5f, army: 2, bb: 0, cr: 0, aggression: 0.1f, debt: 10000000, rail: 0.15f),
            N("HOL", "Netherlands", "Dutch", "#ef7d23", "h:#ae1c28,#f4f4f4,#21468b", Gov.ConstitutionalMonarchy, new[] { 60f, 30f, 8f, 2f }, major: false, dormant: false, tech: 3, admin: 0.9f, army: 3, bb: 0, cr: 3, aggression: 0.05f, debt: 100000000, rail: 0.3f),
            N("POR", "Portugal", "Portuguese", "#2a8f7a", "vs:#0b6e2e,#d8283a", Gov.ConstitutionalMonarchy, new[] { 40f, 45f, 10f, 5f }, major: false, dormant: false, tech: 1, admin: 0.6f, army: 1, bb: 0, cr: 0, aggression: 0.05f, debt: 10000000, rail: 0.2f),
            N("AFG", "Afghanistan", "Afghan", "#a08050", "plain:#161616", Gov.AbsoluteMonarchy, new[] { 5f, 85f, 0f, 10f }, major: false, dormant: false, tech: 0, admin: 0.3f, army: 2, bb: 0, cr: 0, aggression: 0.1f, debt: 0, rail: 0.02f),
            N("NEP", "Nepal", "Nepalese", "#5a7ab0", "plain:#dc143c", Gov.AbsoluteMonarchy, new[] { 5f, 90f, 0f, 5f }, major: false, dormant: false, tech: 0, admin: 0.3f, army: 1, bb: 0, cr: 0, aggression: 0.2f, debt: 0, rail: 0.02f),
            N("BHU", "Bhutan", "Bhutanese", "#e6a23c", "v:#f6c700,#e86a10", Gov.AbsoluteMonarchy, new[] { 0f, 95f, 0f, 5f }, major: false, dormant: false, tech: 0, admin: 0.3f, army: 1, bb: 0, cr: 0, aggression: 0f, debt: 0, rail: 0.0f),
            N("PHI", "Philippine Republic", "Filipino", "#c0545e", "phi", Gov.Republic, new[] { 40f, 30f, 5f, 25f }, major: false, dormant: false, tech: 1, admin: 0.4f, army: 2, bb: 0, cr: 0, aggression: 0.3f, debt: 1000000, rail: 0.05f),
            // ---- released by events: the breakup of the empire, the warlords, the parties and Japan's client states
            N("MON", "Mongolia", "Mongolian", "#5a86b8", "v:#c4272f,#015197,#c4272f", Gov.AbsoluteMonarchy, new[] { 0f, 90f, 5f, 5f }, major: false, dormant: true, tech: 0, admin: 0.3f, army: 1, bb: 0, cr: 0, aggression: 0.2f, debt: 0, rail: 0.02f),
            N("TIB", "Tibet", "Tibetan", "#b5523b", "tibet", Gov.AbsoluteMonarchy, new[] { 0f, 95f, 0f, 5f }, major: false, dormant: true, tech: 0, admin: 0.25f, army: 1, bb: 0, cr: 0, aggression: 0.1f, debt: 0, rail: 0.0f),
            N("KMT", "Nationalist China", "Nationalist", "#3d64b0", "roc", Gov.Republic, new[] { 40f, 15f, 15f, 30f }, major: true, dormant: true, tech: 1, admin: 0.45f, army: 4, bb: 0, cr: 0, aggression: 0.45f, debt: 0, rail: 0.1f,
                desc: "The revolutionaries of 1911 hold fifteen provinces from Canton to Nanking. Sun Yat-sen has resigned the provisional presidency in Yuan Shikai's favour, and Song Jiaoren is building a party to win the first elections. Can the Kuomintang make the Republic real — or must it take it by force?"),
            N("CCP", "Chinese Communist Party", "Communist", "#b8322a", "star:#c8102e,#f6c700", Gov.Communist, new[] { 5f, 10f, 75f, 10f }, major: false, dormant: true, tech: 0, admin: 0.4f, army: 2, bb: 0, cr: 0, aggression: 0.5f, debt: 0, rail: 0.0f,
                desc: "Founded in Shanghai in 1921 with Comintern advice; armed after the purge of 1927. The soviets of the hills, the Long March and Yan'an."),
            N("ANH", "Anhui Clique", "Anhui", "#c27c3a", "h:#d8283a,#f3c522,#4a84c4,#f4f4f4,#161616", Gov.Republic, new[] { 20f, 50f, 5f, 25f }, major: false, dormant: true, tech: 1, admin: 0.4f, army: 4, bb: 0, cr: 0, aggression: 0.5f, debt: 0, rail: 0.1f),
            N("ZHI", "Zhili Clique", "Zhili", "#8e6bb0", "h:#d8283a,#f3c522,#4a84c4,#f4f4f4,#161616", Gov.Republic, new[] { 20f, 50f, 5f, 25f }, major: false, dormant: true, tech: 1, admin: 0.4f, army: 5, bb: 0, cr: 0, aggression: 0.5f, debt: 0, rail: 0.1f),
            N("FNG", "Fengtian Clique", "Fengtian", "#4b7f52", "h:#d8283a,#f3c522,#4a84c4,#f4f4f4,#161616", Gov.Republic, new[] { 15f, 55f, 5f, 25f }, major: false, dormant: true, tech: 1, admin: 0.45f, army: 6, bb: 0, cr: 0, aggression: 0.5f, debt: 0, rail: 0.15f),
            N("SHX", "Shanxi Clique", "Shanxi", "#b8a36a", "h:#d8283a,#f3c522,#4a84c4,#f4f4f4,#161616", Gov.Republic, new[] { 20f, 55f, 5f, 20f }, major: false, dormant: true, tech: 1, admin: 0.5f, army: 3, bb: 0, cr: 0, aggression: 0.2f, debt: 0, rail: 0.1f),
            N("GXI", "Guangxi Clique", "Guangxi", "#3f9a8c", "h:#d8283a,#f3c522,#4a84c4,#f4f4f4,#161616", Gov.Republic, new[] { 25f, 45f, 5f, 25f }, major: false, dormant: true, tech: 1, admin: 0.45f, army: 3, bb: 0, cr: 0, aggression: 0.4f, debt: 0, rail: 0.05f),
            N("YUN", "Yunnan Clique", "Yunnan", "#9fb84a", "h:#d8283a,#f3c522,#4a84c4,#f4f4f4,#161616", Gov.Republic, new[] { 25f, 45f, 5f, 25f }, major: false, dormant: true, tech: 1, admin: 0.4f, army: 3, bb: 0, cr: 0, aggression: 0.35f, debt: 0, rail: 0.05f),
            N("SZC", "Sichuan Clique", "Sichuan", "#c9707a", "h:#d8283a,#f3c522,#4a84c4,#f4f4f4,#161616", Gov.Republic, new[] { 15f, 55f, 5f, 25f }, major: false, dormant: true, tech: 0, admin: 0.3f, army: 4, bb: 0, cr: 0, aggression: 0.35f, debt: 0, rail: 0.02f),
            N("GMJ", "Guominjun", "Guominjun", "#6a7b9a", "h:#d8283a,#f3c522,#4a84c4,#f4f4f4,#161616", Gov.Republic, new[] { 25f, 40f, 15f, 20f }, major: false, dormant: true, tech: 1, admin: 0.4f, army: 4, bb: 0, cr: 0, aggression: 0.45f, debt: 0, rail: 0.05f),
            N("MAC", "Ma Clique", "Hui", "#7a5c3a", "h:#d8283a,#f3c522,#4a84c4,#f4f4f4,#161616", Gov.Republic, new[] { 5f, 65f, 0f, 30f }, major: false, dormant: true, tech: 0, admin: 0.35f, army: 2, bb: 0, cr: 0, aggression: 0.3f, debt: 0, rail: 0.0f),
            N("XNJ", "Xinjiang", "Xinjiang", "#5aa7d8", "h:#d8283a,#f3c522,#4a84c4,#f4f4f4,#161616", Gov.Republic, new[] { 5f, 70f, 10f, 15f }, major: false, dormant: true, tech: 0, admin: 0.35f, army: 2, bb: 0, cr: 0, aggression: 0.15f, debt: 0, rail: 0.0f),
            N("MAN", "Manchukuo", "Manchukuo", "#d8b13a", "manchukuo", Gov.AbsoluteMonarchy, new[] { 5f, 60f, 0f, 35f }, major: false, dormant: true, tech: 2, admin: 0.6f, army: 3, bb: 0, cr: 0, aggression: 0.3f, debt: 0, rail: 0.4f),
            N("MNG", "Mengjiang", "Mengjiang", "#a87fc0", "h:#f2c230,#1f5fb0,#f4f4f4,#c8283a", Gov.AbsoluteMonarchy, new[] { 0f, 70f, 0f, 30f }, major: false, dormant: true, tech: 1, admin: 0.4f, army: 1, bb: 0, cr: 0, aggression: 0.2f, debt: 0, rail: 0.05f),
            N("RNG", "Reorganized National Government", "Nanking", "#7a8fa8", "roc", Gov.Republic, new[] { 20f, 40f, 5f, 35f }, major: false, dormant: true, tech: 1, admin: 0.45f, army: 2, bb: 0, cr: 0, aggression: 0.2f, debt: 0, rail: 0.3f),
            N("ETR", "East Turkestan Republic", "Uyghur", "#62c0c9", "crescent:#5aa7d8,#f4f4f4", Gov.Republic, new[] { 10f, 50f, 10f, 30f }, major: false, dormant: true, tech: 0, admin: 0.3f, army: 1, bb: 0, cr: 0, aggression: 0.3f, debt: 0, rail: 0.0f),
            N("TUV", "Tannu Tuva", "Tuvan", "#3a7fc0", "plain:#3a7fc0", Gov.Communist, new[] { 0f, 60f, 30f, 10f }, major: false, dormant: true, tech: 0, admin: 0.3f, army: 1, bb: 0, cr: 0, aggression: 0f, debt: 0, rail: 0.0f),
            // ---- after the war: independence across Asia
            N("VNM", "Vietnam", "Vietnamese", "#c43a3a", "cstar:#da251d,#ffff00", Gov.Communist, new[] { 5f, 20f, 60f, 15f }, major: false, dormant: true, tech: 1, admin: 0.4f, army: 2, bb: 0, cr: 0, aggression: 0.4f, debt: 0, rail: 0.1f),
            N("IND", "India", "Indian", "#e8913a", "h:#ff9933,#f4f4f4,#138808", Gov.Republic, new[] { 50f, 25f, 15f, 10f }, major: false, dormant: true, tech: 1, admin: 0.6f, army: 6, bb: 0, cr: 0, aggression: 0.1f, debt: 0, rail: 0.4f),
            N("BRM", "Burma", "Burmese", "#c8a03a", "plain:#d8283a", Gov.Republic, new[] { 30f, 40f, 15f, 15f }, major: false, dormant: true, tech: 1, admin: 0.4f, army: 1, bb: 0, cr: 0, aggression: 0.1f, debt: 0, rail: 0.2f),
            N("INS", "Indonesia", "Indonesian", "#d85050", "h:#d8283a,#f4f4f4", Gov.Republic, new[] { 30f, 30f, 15f, 25f }, major: false, dormant: true, tech: 1, admin: 0.4f, army: 2, bb: 0, cr: 0, aggression: 0.2f, debt: 0, rail: 0.2f),
            N("NKO", "North Korea", "Korean", "#a8323a", "nko", Gov.Communist, new[] { 0f, 10f, 80f, 10f }, major: false, dormant: true, tech: 1, admin: 0.5f, army: 2, bb: 0, cr: 0, aggression: 0.5f, debt: 0, rail: 0.2f),
            N("SKO", "South Korea", "Korean", "#7aa9d8", "korea", Gov.Republic, new[] { 40f, 40f, 5f, 15f }, major: false, dormant: true, tech: 1, admin: 0.5f, army: 2, bb: 0, cr: 0, aggression: 0.2f, debt: 0, rail: 0.2f),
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
