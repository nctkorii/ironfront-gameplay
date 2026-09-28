using System;
using System.Collections.Generic;
using IronFront.Core.Sim;

namespace IronFront.Core.Data
{
    public sealed class LawDef
    {
        public string Id, Name, Desc;
        public LawCategory Cat;
        public Mods Effects = new Mods();
        /// <summary>Share of the core population that may be conscripted.</summary>
        public double Conscription;
        /// <summary>Share of GDP traded internationally, and the tariff charged on imports.</summary>
        public double Openness, Tariff;
        /// <summary>Share of revenue swallowed by civil administration, schools and welfare.</summary>
        public double CivilShare = double.NaN;
        public double Cost;
        /// <summary>Returns a reason if the law cannot be enacted.</summary>
        public Func<Nation, bool, string> Req;
    }

    public static class LawData
    {
        static Func<Nation, bool, string> Ws(double min) => (n, atWar) => n.WarSupport >= min || atWar ? null : $"Needs {min}% war support or being at war";

        public static readonly (LawCategory cat, string name, string desc)[] Categories =
        {
            (LawCategory.Conscription, "Conscription", "How much of the population can be called up."),
            (LawCategory.Economy, "Economy", "Balance between civilian prosperity and war production."),
            (LawCategory.Trade, "Trade", "Openness to world markets, and the tariffs that fund the state."),
            (LawCategory.Society, "Society", "The relationship between the state and its citizens."),
        };

        public static readonly List<LawDef> All = new List<LawDef>
        {
            new LawDef { Id = "volunteer", Cat = LawCategory.Conscription, Name = "Volunteer Army", Desc = "A small professional force. Soldiers must be paid well.", Conscription = 0.015, Effects = new Mods { Industry = 0.05 }, Cost = 50 },
            new LawDef { Id = "limited", Cat = LawCategory.Conscription, Name = "Limited Conscription", Desc = "Short service for some young men.", Conscription = 0.03, Cost = 50 },
            new LawDef { Id = "extensive", Cat = LawCategory.Conscription, Name = "Extensive Conscription", Desc = "Every able young man serves.", Conscription = 0.05, Effects = new Mods { Industry = -0.05, Gdp = -0.01 }, Req = Ws(40), Cost = 75 },
            new LawDef { Id = "service", Cat = LawCategory.Conscription, Name = "Service by Requirement", Desc = "Older cohorts and reservists called up.", Conscription = 0.08, Effects = new Mods { Industry = -0.1, Gdp = -0.03 }, Req = Ws(60), Cost = 100 },
            new LawDef { Id = "total_mob", Cat = LawCategory.Conscription, Name = "Total Mobilisation", Desc = "The whole nation in arms.", Conscription = 0.12, Effects = new Mods { Industry = -0.2, Stability = -10, Gdp = -0.08 }, Cost = 125,
                Req = (n, atWar) => atWar && n.WarSupport >= 70 ? null : "Needs war and 70% war support" },

            new LawDef { Id = "laissez_faire", Cat = LawCategory.Economy, Name = "Laissez-Faire", Desc = "The state stays out of business: low taxes, small government.", CivilShare = 0.3, Effects = new Mods { Gdp = 0.03, Tax = -0.15, Industry = -0.1 }, Cost = 50 },
            new LawDef { Id = "mixed", Cat = LawCategory.Economy, Name = "Mixed Economy", Desc = "Moderate state involvement.", CivilShare = 0.4, Cost = 50 },
            new LawDef { Id = "partial_mob", Cat = LawCategory.Economy, Name = "Partial Mobilisation", Desc = "Arms contracts for key industries; higher taxes.", CivilShare = 0.33, Effects = new Mods { Industry = 0.3, Tax = 0.1, Gdp = -0.01 }, Req = Ws(30), Cost = 75 },
            new LawDef { Id = "war_economy", Cat = LawCategory.Economy, Name = "War Economy", Desc = "Factories converted to war production; war taxes.", CivilShare = 0.25, Effects = new Mods { Industry = 0.8, Tax = 0.3, Stability = -5, Gdp = -0.03 }, Req = Ws(60), Cost = 100 },
            new LawDef { Id = "total_war", Cat = LawCategory.Economy, Name = "Total War", Desc = "Everything for the front.", CivilShare = 0.18, Effects = new Mods { Industry = 1.4, Tax = 0.5, Stability = -10, Gdp = -0.06 }, Cost = 125,
                Req = (n, atWar) => atWar && n.WarSupport >= 70 ? null : "Needs war and 70% war support" },

            new LawDef { Id = "free_trade", Cat = LawCategory.Trade, Name = "Free Trade", Desc = "Open markets. Imports cover any shortage of raw materials and oil.", Openness = 0.28, Tariff = 0.03, Effects = new Mods { Gdp = 0.04, Industry = -0.05 }, Cost = 50 },
            new LawDef { Id = "export_focus", Cat = LawCategory.Trade, Name = "Export Focus", Desc = "Encourage exports while protecting key goods.", Openness = 0.2, Tariff = 0.08, Effects = new Mods { Gdp = 0.02 }, Cost = 50 },
            new LawDef { Id = "protectionism", Cat = LawCategory.Trade, Name = "Protectionism", Desc = "High tariffs shield domestic industry and fill the treasury.", Openness = 0.13, Tariff = 0.2, Effects = new Mods { Industry = 0.05 }, Cost = 50 },
            new LawDef { Id = "autarky", Cat = LawCategory.Trade, Name = "Autarky", Desc = "Self-sufficiency. Almost no imports at all.", Openness = 0.04, Tariff = 0.3, Effects = new Mods { Industry = 0.1, Gdp = -0.05 }, Cost = 75,
                Req = (n, atWar) => atWar || n.Gov == Gov.Fascist || n.Gov == Gov.Communist ? null : "Needs war or a fascist/communist government" },

            new LawDef { Id = "liberal", Cat = LawCategory.Society, Name = "Civil Liberties", Desc = "Free press, free speech, free minds — and public schools.", Effects = new Mods { Stability = 5, Research = 0.1, WarSupport = -5 }, Cost = 50,
                Req = (n, _) => n.Gov == Gov.Fascist || n.Gov == Gov.Communist ? "Not allowed under this government" : null },
            new LawDef { Id = "traditional", Cat = LawCategory.Society, Name = "Traditional Order", Desc = "Church, crown and custom.", Effects = new Mods { Stability = 3 }, Cost = 50 },
            new LawDef { Id = "propaganda", Cat = LawCategory.Society, Name = "State Propaganda", Desc = "The press serves the nation.", Effects = new Mods { WarSupport = 10, Research = -0.05 }, Cost = 75 },
            new LawDef { Id = "repression", Cat = LawCategory.Society, Name = "Police State", Desc = "Dissent is crushed.", Effects = new Mods { Stability = 10, Research = -0.1, WarSupport = 5 }, Cost = 100,
                Req = (n, _) => n.Gov == Gov.Republic || n.Gov == Gov.ConstitutionalMonarchy ? "Needs an authoritarian government" : null },
        };

        static Dictionary<string, LawDef> _byId;
        public static Dictionary<string, LawDef> ById
        {
            get
            {
                if (_byId != null) return _byId;
                _byId = new Dictionary<string, LawDef>();
                foreach (var l in All) _byId[l.Id] = l;
                return _byId;
            }
        }
    }
}
