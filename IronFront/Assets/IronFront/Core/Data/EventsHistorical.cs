using System;
using System.Collections.Generic;
using System.Linq;
using IronFront.Core.Sim;
using static IronFront.Core.Sim.Fx;

namespace IronFront.Core.Data
{
    /// <summary>
    /// Historical events 1900–1945. Each has a historical default the AI follows (with historical AI on);
    /// the player can steer history elsewhere. Money is in 1900 dollars (scaled by inflation when applied).
    /// </summary>
    public static class EventsHistorical
    {
        static EventOption O(string label, string tip, double ai, Action<GameState, string> fx) => new EventOption { Label = label, Tooltip = tip, Ai = ai, Effect = fx };

        static War GreatWar(GameState g) => WarById(g, g.GetFlag("great_war"));
        static War Ww2(GameState g) => WarById(g, g.GetFlag("ww2"));

        public static List<EventDef> Build()
        {
            var L = new List<EventDef>();

            // ---------------------------------------------------------------- 1900–1905
            L.Add(new EventDef
            {
                Id = "boer_reinforcements", Title = "Black Week", Pic = "war", Who = new[] { "GBR" }, FromY = 1900,
                Trigger = (g, t) => WarNamed(g, "Second Boer War") != null,
                Desc = "Three stinging defeats in a single week have shocked the Empire. Lord Roberts and Kitchener are ready to sail for the Cape with a great army — if Parliament votes the money.",
                Options =
                {
                    O("Send Roberts with the army", "−$45 million; five infantry divisions and an artillery brigade land at Cape Town", 10, (g, t) => { Money(g, "GBR", -45e6); Units(g, "GBR", "Cape Town", UnitType.Inf, 5); Units(g, "GBR", "Cape Town", UnitType.Art, 1); }),
                    O("Make do with the garrison", "+5 stability, no reinforcements", 0, (g, t) => Stability(g, "GBR", 5)),
                },
            });
            L.Add(new EventDef
            {
                Id = "boxer_rebellion", Title = "The Boxer Uprising", Pic = "revolution", Who = new[] { "CHI" }, FromY = 1900, FromM = 6, News = true,
                Trigger = (g, t) => Owns(g, "CHI", "Peking"),
                Desc = "The \"Righteous and Harmonious Fists\" besiege the foreign legations in Peking. The Empress Dowager must decide: embrace the Boxers and declare war on the foreign powers, or crush them to appease the Eight Nations.",
                Options =
                {
                    O("Support the Boxers — drive out the foreigners!", "War with Japan, Russia, Britain, Germany, France and the USA. They must take Peking to win.", 10, (g, t) =>
                    {
                        var war = DeclareWar(g, "JAP", "CHI", new WarOptions { Name = "Boxer Rebellion", Isolated = true, Goal = new WarGoal { Provinces = { P(g, "Peking") }, EventOnWin = "boxer_protocol", EventTag = "CHI" } });
                        foreach (var x in new[] { "RUS", "GBR", "GER", "FRA", "USA" }) Join(g, war, x, 'A');
                        Units(g, "JAP", "Port Arthur", UnitType.Inf, 3);
                        Units(g, "RUS", "Port Arthur", UnitType.Inf, 1);
                        Units(g, "GBR", "Weihaiwei", UnitType.Inf, 2);
                        Units(g, "GER", "Tsingtao", UnitType.Inf, 1);
                        Units(g, "USA", "Weihaiwei", UnitType.Inf, 1);
                        Access(g, "JAP", "RUS");
                        Access(g, "USA", "GBR");
                        WarSupport(g, "CHI", 25);
                        Pop(g, "CHI", Ideology.Nat, 8);
                    }),
                    O("Suppress the Boxers", "−15 stability, better relations with the powers", 2, (g, t) => { Stability(g, "CHI", -15); foreach (var x in new[] { "GBR", "JAP", "RUS", "USA" }) Rel(g, "CHI", x, 15); }),
                },
            });
            L.Add(new EventDef
            {
                Id = "boxer_protocol", Manual = true, Title = "The Boxer Protocol", Pic = "peace", Who = new[] { "CHI" },
                Desc = "Allied columns have marched into Peking and the court has fled to Xi'an. The powers dictate an indemnity of 450 million taels — so vast it will cripple the treasury for a generation.",
                Options =
                {
                    O("Sign the Protocol", "War ends. China pays 3% of its revenue to each of six powers for ten years.", 10, (g, t) =>
                    {
                        EndWar(g, WarNamed(g, "Boxer Rebellion"));
                        foreach (var x in new[] { "GBR", "RUS", "JAP", "GER", "FRA", "USA" }) AddReparations(g, "CHI", x, 0.03, 120);
                        Stability(g, "CHI", -10);
                        Pop(g, "CHI", Ideology.Nat, 10);
                        Pop(g, "CHI", Ideology.Lib, 5);
                    }),
                },
            });
            L.Add(new EventDef
            {
                Id = "anglo_japanese_alliance", Title = "The Anglo-Japanese Alliance", Pic = "diplomacy", Who = new[] { "GBR" }, FromY = 1902, News = true,
                Trigger = (g, t) => Exists(g, "JAP") && g.Nations["GBR"].Faction == null && Relations.Get(g, "GBR", "JAP") > 0,
                Desc = "Splendid isolation grows lonely as Russia pushes towards India and China. Tokyo proposes a formal alliance: each will fight if the other faces two enemies at once.",
                Options =
                {
                    O("Sign the alliance", "Form an alliance with Japan", 10, (g, t) => { CreateFaction(g, "GBR", "Anglo-Japanese Alliance", new[] { "JAP" }, "#c8374a"); Rel(g, "GBR", "JAP", 30); }),
                    O("Remain in splendid isolation", null, 1, (g, t) => Stability(g, "GBR", 3)),
                },
            });
            L.Add(new EventDef
            {
                Id = "treaty_of_vereeniging", Title = "Treaty of Vereeniging", Pic = "peace", Who = new[] { "GBR" }, FromY = 1902, FromM = 5,
                Trigger = (g, t) => WarNamed(g, "Second Boer War") != null && Controls(g, "GBR", "Pretoria") && Controls(g, "GBR", "Bloemfontein"),
                Desc = "With their capitals lost and their farms burned, the last Boer commandos agree to lay down their arms in exchange for self-government in the future — and £3 million to rebuild.",
                Options = { O("Annex the Boer republics", "−$15 million reconstruction grant", 10, (g, t) => { BoerAnnex(g); Money(g, "GBR", -15e6); }) },
            });
            L.Add(new EventDef
            {
                Id = "panama_independence", Title = "Panama Secedes", Pic = "diplomacy", Who = new[] { "USA" }, FromY = 1903, FromM = 11, News = true,
                Trigger = (g, t) => Owns(g, "COL", "Panama"),
                Desc = "Colombia has rejected the canal treaty. In Panama City, rebels ready to declare independence ask whether American gunboats will keep Colombian troops away.",
                Options =
                {
                    O("Recognise Panama — the canal will be dug", "Panama becomes independent. The canal (costing about $375 million over ten years) opens in 1914.", 10, (g, t) =>
                    {
                        Release(g, "PAN", "COL");
                        Rel(g, "USA", "PAN", 60);
                        Rel(g, "USA", "COL", -40);
                        Flag(g, "panama_canal");
                        Guarantee(g, "USA", "PAN");
                        Money(g, "USA", -40e6);
                    }),
                    O("Respect Colombian sovereignty", null, 1, (g, t) => Rel(g, "USA", "COL", 20)),
                },
            });
            L.Add(new EventDef
            {
                Id = "panama_canal", Title = "The Panama Canal Opens", Pic = "economy", Who = new[] { "USA" }, FromY = 1914, FromM = 8,
                Trigger = (g, t) => g.GetFlag("panama_canal") > 0,
                Desc = "After a decade of toil and disease, the canal joins the Atlantic and the Pacific. American commerce — and the American fleet — can now pass between the oceans in days.",
                Options = { O("A triumph of engineering", "+2% GDP permanently", 10, (g, t) => AddModifier(g, "USA", "panama_canal", "Panama Canal", -1, new Mods { Gdp = 0.02 })) },
            });
            L.Add(new EventDef
            {
                Id = "may_coup", Title = "The May Coup", Pic = "revolution", Who = new[] { "SER" }, FromY = 1903, FromM = 6, News = true,
                Desc = "Army officers storm the palace in Belgrade and murder King Alexander. The new Karađorđević king looks to St. Petersburg rather than Vienna for protection.",
                Options =
                {
                    O("Turn to Russia", "Russia guarantees Serbia. Relations with Austria-Hungary collapse.", 10, (g, t) => { Guarantee(g, "RUS", "SER"); Rel(g, "SER", "RUS", 40); Rel(g, "SER", "AUH", -50); Pop(g, "SER", Ideology.Nat, 10); }),
                    O("Keep good terms with Vienna", null, 1, (g, t) => { Rel(g, "SER", "AUH", 10); Stability(g, "SER", -10); }),
                },
            });
            L.Add(new EventDef
            {
                Id = "entente_cordiale", Title = "The Entente Cordiale", Pic = "diplomacy", Who = new[] { "GBR" }, FromY = 1904, FromM = 4, News = true,
                Trigger = (g, t) => Exists(g, "FRA") && !Q.AtWar(g, "GBR", "FRA"),
                Desc = "Centuries of rivalry end in a series of agreements: Egypt for Britain, Morocco for France. Not an alliance — but no longer enemies.",
                Options =
                {
                    O("Sign the Entente Cordiale", null, 10, (g, t) => { Rel(g, "GBR", "FRA", 45); Rel(g, "GBR", "GER", -10); Flag(g, "entente_cordiale"); }),
                    O("Keep France at arm's length", null, 1, (g, t) => Rel(g, "GBR", "GER", 10)),
                },
            });
            L.Add(new EventDef
            {
                Id = "russo_japanese_war", Title = "War over Manchuria", Pic = "war", Who = new[] { "JAP" }, FromY = 1904, FromM = 2, UntilY = 1906, News = true,
                Trigger = (g, t) => Owns(g, "RUS", "Port Arthur") && !Q.IsAtWar(g, "JAP") && Exists(g, "KOR"),
                Desc = "Russia refuses to withdraw from Manchuria and eyes Korea. The Navy proposes a surprise torpedo attack on the Russian squadron at Port Arthur, before the Trans-Siberian Railway can bring reinforcements.",
                Options =
                {
                    O("Attack Port Arthur!", "War with Russia. Korea and China grant passage. Take Port Arthur to win.", 10, (g, t) =>
                    {
                        DeclareWar(g, "JAP", "RUS", new WarOptions { Name = "Russo-Japanese War", Isolated = true, Goal = new WarGoal { Provinces = { P(g, "Port Arthur") }, EventOnWin = "treaty_of_portsmouth", EventTag = "RUS", MediateAfter = 18 } });
                        Access(g, "JAP", "KOR"); Access(g, "JAP", "CHI"); Access(g, "RUS", "CHI");
                        Units(g, "JAP", "Busan", UnitType.Inf, 3);
                        Units(g, "JAP", "Seoul", UnitType.Inf, 2);
                        Units(g, "JAP", "Seoul", UnitType.Art, 1);
                        Units(g, "RUS", "Port Arthur", UnitType.Inf, 1);
                        Units(g, "RUS", "Mukden", UnitType.Inf, 3);
                        g.Provinces[P(g, "Mukden")].Controller = "RUS";
                        WarSupport(g, "JAP", 20);
                    }),
                    O("Negotiate a settlement", "−10 stability", 1, (g, t) => { Stability(g, "JAP", -10); Rel(g, "JAP", "RUS", 20); }),
                },
            });
            L.Add(new EventDef
            {
                Id = "treaty_of_portsmouth", Manual = true, Title = "Treaty of Portsmouth", Pic = "peace", Who = new[] { "RUS" },
                Desc = "Port Arthur has fallen and the Baltic Fleet lies at the bottom of the Tsushima Strait. President Roosevelt offers to mediate. Japan demands Port Arthur, Sakhalin and a free hand in Korea.",
                Options =
                {
                    O("Accept American mediation", "Japan gains Port Arthur and Sakhalin and dominates Korea.", 10, (g, t) =>
                    {
                        EndWar(g, WarNamed(g, "Russo-Japanese War"));
                        Transfer(g, new[] { "Port Arthur", "Sakhalin" }, "JAP");
                        var mk = g.Provinces[P(g, "Mukden")];
                        mk.Controller = mk.Owner;
                        RevokeAccess(g, "JAP", "CHI"); RevokeAccess(g, "RUS", "CHI");
                        Claim(g, "JAP", new[] { "Seoul", "Busan", "Pyongyang", "Hamhung", "Jeolla" });
                        Flag(g, "korea_protectorate");
                        Stability(g, "RUS", -15); WarSupport(g, "RUS", -15); Pop(g, "RUS", Ideology.Soc, 8);
                        Flag(g, "russia_humiliated");
                        Stability(g, "JAP", 10);
                    }),
                },
            });
            L.Add(new EventDef
            {
                Id = "revolution_1905", Title = "Bloody Sunday", Pic = "revolution", Who = new[] { "RUS" }, FromY = 1905, UntilY = 1907,
                Trigger = (g, t) => g.Nations["RUS"].Gov == Gov.AbsoluteMonarchy && (g.GetFlag("russia_humiliated") > 0 || g.Nations["RUS"].Stability < 45),
                Desc = "Troops fire on a peaceful procession of workers bearing icons of the Tsar. Strikes spread from St. Petersburg to every corner of the empire; sailors mutiny on the Potemkin.",
                Options =
                {
                    O("Issue the October Manifesto", "Create the Duma: +8 stability for 5 years, liberals strengthen", 10, (g, t) => { AddModifier(g, "RUS", "duma", "The State Duma", 60, new Mods { Stability = 8 }); Pop(g, "RUS", Ideology.Lib, 10); Stability(g, "RUS", 5); }),
                    O("Crush the revolution", "−10 stability, socialists grow", 2, (g, t) => { Stability(g, "RUS", -10); Pop(g, "RUS", Ideology.Soc, 10); WarSupport(g, "RUS", 5); }),
                },
            });
            L.Add(new EventDef
            {
                Id = "norway_independence", Title = "Dissolution of the Union", Pic = "crown", Who = new[] { "SWE" }, FromY = 1905, FromM = 6, News = true,
                Trigger = (g, t) => Owns(g, "SWE", "Christiania"),
                Desc = "The Storting has declared the union with Sweden dissolved. Norwegians vote overwhelmingly for independence. Stockholm must decide whether to accept — or fight.",
                Options =
                {
                    O("Let Norway go in peace", null, 10, (g, t) => { Release(g, "NOR", "SWE"); Rel(g, "SWE", "NOR", 60); }),
                    O("Preserve the union by force", "War with Norway", 0, (g, t) => { Release(g, "NOR", "SWE"); DeclareWar(g, "SWE", "NOR", new WarOptions { Isolated = true }); }),
                },
            });
            L.Add(new EventDef
            {
                Id = "tangier_crisis", Title = "The Tangier Crisis", Pic = "diplomacy", Who = new[] { "GER" }, FromY = 1905, FromM = 3,
                Trigger = (g, t) => Exists(g, "MOR") && g.GetFlag("entente_cordiale") > 0,
                Desc = "The Kaiser can land at Tangier and proclaim support for Moroccan independence — testing the new Anglo-French friendship. Or Berlin can let Paris have its way in North Africa.",
                Options =
                {
                    O("The Kaiser lands at Tangier", "Relations with France and Britain worsen; they draw closer together", 10, (g, t) => { Rel(g, "GER", "FRA", -15); Rel(g, "GER", "GBR", -10); Rel(g, "GBR", "FRA", 15); Rel(g, "GER", "MOR", 30); }),
                    O("Let France have Morocco", null, 2, (g, t) => { Rel(g, "GER", "FRA", 10); Stability(g, "GER", -3); }),
                },
            });
            L.Add(new EventDef
            {
                Id = "dreadnought", Title = "HMS Dreadnought", Pic = "navy", Who = new[] { "GBR" }, FromY = 1906, FromM = 2, News = true,
                Desc = "Admiral Fisher's new battleship carries ten 12-inch guns and steam turbines, and cost £1.8 million. At a stroke she makes every battleship afloat — including Britain's own — obsolete.",
                Options = { O("Launch her!", "Gain All-Big-Gun Battleships. The naval race begins.", 10, (g, t) => { Tech(g, "GBR", "dreadnought"); Flag(g, "naval_race"); }) },
            });
            L.Add(new EventDef
            {
                Id = "naval_race", Title = "The Naval Race", Pic = "navy", Who = new[] { "GER" }, FromY = 1906, FromM = 6,
                Trigger = (g, t) => g.GetFlag("naval_race") > 0,
                Desc = "Tirpitz argues that only a fleet of dreadnoughts can make Britain respect Germany. Every ship we build, the Admiralty will answer with two.",
                Options =
                {
                    O("Build the High Seas Fleet", "Gain All-Big-Gun Battleships; relations with Britain worsen", 10, (g, t) => { Tech(g, "GER", "dreadnought"); Rel(g, "GER", "GBR", -25); WarSupport(g, "GER", 5); }),
                    O("Concede the seas to Britain", "Relations with Britain improve", 1, (g, t) => Rel(g, "GER", "GBR", 25)),
                },
            });
            L.Add(new EventDef
            {
                Id = "triple_entente", Title = "The Anglo-Russian Convention", Pic = "diplomacy", Who = new[] { "GBR" }, FromY = 1907, FromM = 8, News = true,
                Trigger = (g, t) => g.GetFlag("entente_cordiale") > 0 && Exists(g, "RUS") && g.Nations["FRA"].Faction != null && g.Nations["FRA"].Faction == g.Nations["RUS"].Faction && !Q.AtWar(g, "GBR", "RUS"),
                Desc = "Persia, Afghanistan and Tibet are divided into spheres of influence and the Great Game is called off. Britain, France and Russia now stand together — the Triple Entente.",
                Options =
                {
                    O("Join the Triple Entente", "Britain (and its allies) join France and Russia", 10, (g, t) =>
                    {
                        // Britain joins France and Russia; the Anglo-Japanese treaty survives as a separate guarantee
                        bool japan = g.Nations["GBR"].Faction != null && g.Nations["JAP"].Faction == g.Nations["GBR"].Faction;
                        JoinFactionOf(g, "GBR", "FRA");
                        if (japan) { Guarantee(g, "GBR", "JAP"); Guarantee(g, "JAP", "GBR"); }
                        var fac = g.Factions.FirstOrDefault(x => x.Id == g.Nations["FRA"].Faction);
                        if (fac != null) fac.Name = "Triple Entente";
                        Rel(g, "GBR", "RUS", 40);
                        Rel(g, "JAP", "RUS", 30);
                    }),
                    O("Splendid isolation it is", null, 1, (g, t) => Rel(g, "GBR", "GER", 15)),
                },
            });
            L.Add(new EventDef
            {
                Id = "young_turks", Title = "The Young Turk Revolution", Pic = "revolution", Who = new[] { "OTT" }, FromY = 1908, FromM = 7, News = true,
                // a revolution needs discontent: an unstable empire or a strong nationalist movement in the army
                Trigger = (g, t) => g.Nations["OTT"].Gov == Gov.AbsoluteMonarchy && (g.Nations["OTT"].Stability < 55 || g.Nations["OTT"].Pop[(int)Ideology.Nat] >= 15 || g.Nations["OTT"].WarExhaustion > 20),
                Desc = "Officers of the Committee of Union and Progress march on Constantinople and force the Sultan to restore the constitution of 1876. Crowds of Turks, Greeks, Armenians and Arabs celebrate together — for now.",
                Options =
                {
                    O("Restore the constitution", "Constitutional monarchy; nationalists strengthen", 10, (g, t) => { SetGov(g, "OTT", Gov.ConstitutionalMonarchy); Pop(g, "OTT", Ideology.Nat, 10); Stability(g, "OTT", 5); }),
                    O("Crush the Committee", "−15 stability", 1, (g, t) => Stability(g, "OTT", -15)),
                },
            });
            L.Add(new EventDef
            {
                Id = "bosnian_crisis", Title = "The Bosnian Crisis", Pic = "diplomacy", Who = new[] { "AUH" }, FromY = 1908, FromM = 10, News = true,
                Trigger = (g, t) => Owns(g, "AUH", "Sarajevo"),
                Desc = "Occupied since 1878, Bosnia-Herzegovina is still nominally Ottoman. Foreign Minister Aehrenthal proposes formal annexation — Serbia will be furious, and Russia humiliated.",
                Options =
                {
                    O("Annex Bosnia-Herzegovina", "Serbia and Russia are enraged", 10, (g, t) => { Rel(g, "AUH", "SER", -30); Rel(g, "AUH", "RUS", -25); WarSupport(g, "SER", 15); Flag(g, "bosnian_crisis"); AddCores(g, "AUH", new[] { "Sarajevo", "Banja Luka" }); }),
                    O("Leave matters as they are", null, 1, (g, t) => Rel(g, "AUH", "SER", 10)),
                },
            });
            L.Add(new EventDef
            {
                Id = "korea_annexed", Title = "Annexation of Korea", Pic = "crown", Who = new[] { "JAP" }, FromY = 1910, FromM = 8, News = true,
                Trigger = (g, t) => g.GetFlag("korea_protectorate") > 0 && Exists(g, "KOR"),
                Desc = "Korea has been a Japanese protectorate since 1905. The Resident-General proposes to end the pretence and annex the peninsula outright.",
                Options =
                {
                    O("Annex Korea", null, 10, (g, t) => { Annex(g, "KOR", "JAP"); foreach (var p in g.Provinces) if (p != null && p.Owner == "JAP" && p.Cores.Contains("KOR")) p.Colony = true; }),
                    O("Maintain the protectorate", null, 1, (g, t) => Access(g, "JAP", "KOR")),
                },
            });
            L.Add(new EventDef
            {
                Id = "mexican_revolution", Title = "The Mexican Revolution", Pic = "revolution", Who = new[] { "MEX" }, FromY = 1910, FromM = 11,
                Desc = "After thirty years of Porfirio Díaz, Francisco Madero calls for revolution. Villa rides in the north and Zapata in the south.",
                Options = { O("¡Viva la revolución!", "−25 stability, socialists and liberals grow", 10, (g, t) => { Stability(g, "MEX", -25); Pop(g, "MEX", Ideology.Soc, 12); Pop(g, "MEX", Ideology.Lib, 8); }) },
            });
            L.Add(new EventDef
            {
                Id = "xinhai_revolution", Title = "The Xinhai Revolution", Pic = "revolution", Who = new[] { "CHI" }, FromY = 1911, FromM = 10, News = true,
                Trigger = (g, t) => g.Nations["CHI"].Gov == Gov.AbsoluteMonarchy && (g.Nations["CHI"].Stability < 50 || g.Nations["CHI"].WarExhaustion > 20 || g.Nations["CHI"].Pop[(int)Ideology.Nat] >= 20),
                Desc = "An accidental bomb blast in Wuchang sparks a mutiny, and province after province declares for the revolutionaries. Sun Yat-sen returns from exile. The child emperor's regents weigh abdication.",
                Options =
                {
                    O("The Qing abdicate — a Republic is born", "China becomes a republic; Mongolia breaks away", 10, (g, t) => { SetGov(g, "CHI", Gov.Republic); Stability(g, "CHI", -15); Release(g, "MON", "CHI"); Rel(g, "MON", "RUS", 40); }),
                    O("Fight for the Dragon Throne", "−25 stability", 1, (g, t) => { Stability(g, "CHI", -25); Pop(g, "CHI", Ideology.Lib, 15); }),
                },
            });
            L.Add(new EventDef
            {
                Id = "treaty_of_fez", Title = "The Treaty of Fez", Pic = "crown", Who = new[] { "FRA" }, FromY = 1912, FromM = 3, News = true,
                Trigger = (g, t) => Exists(g, "MOR") && !Q.IsAtWar(g, "MOR") && Relations.Get(g, "FRA", "GER") < 30,
                Desc = "After the Agadir Crisis, Germany accepts French predominance in Morocco in return for part of the Congo. The Sultan is left no choice but to accept a French protectorate.",
                Options =
                {
                    O("Establish the protectorate", "France annexes Morocco (Spain takes Tangier)", 10, (g, t) =>
                    {
                        Transfer(g, new[] { "Tangier" }, "SPA", o => o == "MOR");
                        Annex(g, "MOR", "FRA");
                        foreach (var p in g.Provinces) if (p != null && p.Owner == "FRA" && p.Cores.Contains("MOR")) p.Colony = true;
                        Rel(g, "FRA", "GER", -10);
                    }),
                    O("Leave the Sultan his throne", null, 1, (g, t) => Rel(g, "FRA", "MOR", 20)),
                },
            });
            L.Add(new EventDef
            {
                Id = "italo_turkish_war", Title = "The Italo-Turkish War", Pic = "war", Who = new[] { "ITA" }, FromY = 1911, FromM = 9, UntilY = 1913, News = true,
                Trigger = (g, t) => Owns(g, "OTT", "Tripoli") && !Q.IsAtWar(g, "ITA"),
                Desc = "Rome has long considered Tripolitania its natural share of the Mediterranean. The Ottoman garrison is weak and the fleet is ready. An ultimatum could be delivered within days.",
                Options =
                {
                    O("Seize Libya", "War with the Ottoman Empire; Italian troops land at Tripoli", 10, (g, t) =>
                    {
                        var war = DeclareWar(g, "ITA", "OTT", new WarOptions { Name = "Italo-Turkish War", Isolated = true, Goal = new WarGoal { Provinces = { P(g, "Tripoli"), P(g, "Benghazi") }, EventOnWin = "treaty_of_ouchy", EventTag = "OTT" } });
                        if (war == null) return;
                        int trip = P(g, "Tripoli");
                        foreach (var u in g.Units.Values.Where(u => u.Owner == "OTT" && u.Prov == trip).ToList()) { u.Str = 40; u.Prov = P(g, "Fezzan"); }
                        Cache.TouchUnits(g);
                        Control(g, "Tripoli", "ITA");
                        Units(g, "ITA", "Tripoli", UnitType.Inf, 4);
                        Units(g, "ITA", "Tripoli", UnitType.Art, 1);
                    }),
                    O("Leave Libya to the Turks", null, 1, (g, t) => Stability(g, "ITA", -5)),
                },
            });
            L.Add(new EventDef
            {
                Id = "treaty_of_ouchy", Manual = true, Title = "Treaty of Ouchy", Pic = "peace", Who = new[] { "OTT" },
                Desc = "With Tripoli and Benghazi in Italian hands and the Balkan states mobilising, the Porte must make peace quickly.",
                Options =
                {
                    O("Cede Libya to Italy", null, 10, (g, t) =>
                    {
                        EndWar(g, WarNamed(g, "Italo-Turkish War"));
                        var libya = new[] { "Tripoli", "Benghazi", "Fezzan", "Kufra", "Sirte" };
                        Transfer(g, libya, "ITA", o => o == "OTT");
                        foreach (var nm in libya) g.Provinces[P(g, nm)].Colony = true;
                    }),
                },
            });
            L.Add(new EventDef
            {
                Id = "balkan_league", Title = "The Balkan League", Pic = "diplomacy", Who = new[] { "SER" }, FromY = 1912, FromM = 3, News = true,
                Trigger = (g, t) => new[] { "BUL", "GRE", "MNT" }.All(x => Exists(g, x)) && Owns(g, "OTT", "Salonika"),
                Desc = "Encouraged by Russia and the Ottoman defeat in Libya, Serbia, Bulgaria, Greece and Montenegro sign secret treaties. Their target: the last Ottoman lands in Europe.",
                Options =
                {
                    O("Form the Balkan League", null, 10, (g, t) => { foreach (var x in new[] { "BUL", "GRE", "MNT" }) Rel(g, "SER", x, 50); Rel(g, "BUL", "GRE", 40); Flag(g, "balkan_league"); }),
                    O("Go it alone", null, 1, null),
                },
            });
            L.Add(new EventDef
            {
                Id = "first_balkan_war", Title = "The First Balkan War", Pic = "war", Who = new[] { "SER" }, FromY = 1912, FromM = 10, UntilY = 1914, UntilM = 6, News = true,
                Trigger = (g, t) => g.GetFlag("balkan_league") > 0 && Owns(g, "OTT", "Salonika") && !Q.IsAtWar(g, "OTT") && !Q.IsAtWar(g, "SER"),
                Desc = "Montenegro fires the first shot. Serbia, Bulgaria and Greece follow within days. Four armies converge on Macedonia and Thrace.",
                Options =
                {
                    O("Liberate Macedonia!", null, 10, (g, t) =>
                    {
                        var goals = new[] { "Üsküp", "Monastir", "Salonika", "Priština", "Janina", "Scutari", "Berat", "Kavala", "Adrianople" }.Select(n => P(g, n)).ToList();
                        var war = DeclareWar(g, "SER", "OTT", new WarOptions { Name = "First Balkan War", Isolated = true, Goal = new WarGoal { Provinces = goals, Threshold = 0.6, EventOnWin = "treaty_of_london", EventTag = "OTT", MediateAfter = 7 } });
                        foreach (var x in new[] { "BUL", "GRE", "MNT" }) Join(g, war, x, 'A');
                        foreach (var x in new[] { "SER", "BUL", "GRE" }) WarSupport(g, x, 20);
                        // the League mobilises some 700,000 men against 335,000 Ottoman troops scattered across Europe
                        if (Exists(g, "SER")) { Units(g, "SER", "Niš", UnitType.Inf, 4); Units(g, "SER", "Niš", UnitType.Art, 1); Units(g, "SER", "Belgrade", UnitType.Inf, 2); }
                        if (Exists(g, "BUL")) { Units(g, "BUL", "Plovdiv", UnitType.Inf, 5); Units(g, "BUL", "Plovdiv", UnitType.Art, 1); Units(g, "BUL", "Sofia", UnitType.Inf, 2); }
                        if (Exists(g, "GRE")) { Units(g, "GRE", "Larissa", UnitType.Inf, 3); Units(g, "GRE", "Athens", UnitType.Inf, 1); }
                        if (Exists(g, "MNT")) Units(g, "MNT", "Cetinje", UnitType.Inf, 1);
                    }),
                    O("Wait for a better moment", null, 1, null),
                },
            });
            L.Add(new EventDef
            {
                Id = "treaty_of_london", Manual = true, Title = "Treaty of London", Pic = "peace", Who = new[] { "OTT" },
                Desc = "The Ottoman armies in Europe have been routed. The great powers impose a settlement: everything west of the Enos–Midia line is lost, and a new state of Albania is to be created.",
                Options = { O("Sign the treaty", null, 10, (g, t) => LondonTreaty(g)) },
            });
            L.Add(new EventDef
            {
                Id = "second_balkan_war", Title = "The Second Balkan War", Pic = "war", Who = new[] { "BUL" }, FromY = 1913, FromM = 6, UntilY = 1913, News = true,
                Trigger = (g, t) => g.GetFlag("london_treaty") > 0 && !Q.IsAtWar(g, "BUL") && (Owns(g, "SER", "Üsküp") || Owns(g, "GRE", "Salonika")),
                Desc = "Bulgaria bore the brunt of the fighting, yet Serbia and Greece have divided Macedonia between them. Tsar Ferdinand's generals propose a surprise attack on our former allies.",
                Options =
                {
                    O("Attack Serbia and Greece", null, 6, (g, t) =>
                    {
                        var war = DeclareWar(g, "BUL", "SER", new WarOptions { Name = "Second Balkan War", Isolated = true });
                        Join(g, war, "GRE", 'D'); Join(g, war, "ROM", 'D'); Join(g, war, "MNT", 'D');
                        if (Exists(g, "OTT") && Owns(g, "BUL", "Adrianople")) Join(g, war, "OTT", 'D');
                    }),
                    O("Accept the partition", "−10 stability, nationalists grow", 4, (g, t) => { Stability(g, "BUL", -10); Pop(g, "BUL", Ideology.Nat, 10); }),
                },
            });

            L.Add(new EventDef
            {
                Id = "treaty_of_bucharest", Title = "Treaty of Bucharest", Pic = "peace", Who = new[] { "BUL" }, FromY = 1913, FromM = 7, UntilY = 1916,
                Trigger = (g, t) =>
                {
                    var w = WarNamed(g, "Second Balkan War");
                    if (w == null || !w.Attackers.Contains("BUL")) return false;
                    int months = g.Now - w.Started;
                    // attacked on every side, Bulgaria sues for peace within weeks
                    return months >= 4 || (months >= 1 && (Diplomacy.WarScore(g, w) <= -10 || Negotiation.OccupiedShare(g, "BUL") >= 0.2));
                },
                Desc = "Romanian cavalry is within a day's ride of Sofia, the Ottomans have retaken Adrianople and the Serbian and Greek armies hold Macedonia. Tsar Ferdinand asks for terms.",
                Options = { O("Sign the treaty", "Bulgaria gives up what its enemies hold of its conquests", 10, (g, t) => BucharestTreaty(g)) },
            });

            AddGreatWar(L);
            AddInterwar(L);
            AddSecondWorldWar(L);
            return L;
        }

        // ---------------------------------------------------------------- The Great War
        static void AddGreatWar(List<EventDef> L)
        {
            L.Add(new EventDef
            {
                Id = "sarajevo", Title = "Assassination in Sarajevo", Pic = "war", Who = new[] { "AUH" }, FromY = 1914, FromM = 6, UntilY = 1916, News = true,
                Trigger = (g, t) => Owns(g, "AUH", "Sarajevo") && Exists(g, "SER") && !Q.AtWar(g, "AUH", "SER") && g.GetFlag("great_war") == 0,
                Desc = "Archduke Franz Ferdinand and his wife Sophie have been shot dead in Sarajevo by a young Bosnian Serb. The trail leads to Belgrade. Berlin promises its full support — whatever we decide.",
                Options =
                {
                    O("Deliver an ultimatum Serbia cannot accept", "War with Serbia. Russia, Germany, France and Britain must choose sides.", 10, (g, t) =>
                    {
                        var war = DeclareWar(g, "AUH", "SER", new WarOptions { Name = "The Great War", Isolated = true, Total = true });
                        if (war == null) return;
                        g.Flags["great_war"] = war.Id;
                        g.Flags["world_war"] = 1;
                        Join(g, war, "MNT", 'D');
                        WarSupport(g, "AUH", 20);
                        WarSupport(g, "SER", 30);
                    }),
                    O("Accept Serbia's concessions", "−15 stability; war is avoided — for now", 1, (g, t) => { Stability(g, "AUH", -15); Flag(g, "july_crisis_averted"); }),
                },
            });
            L.Add(new EventDef
            {
                Id = "russia_mobilizes", Title = "General Mobilisation", Pic = "war", Who = new[] { "RUS" }, News = true,
                Trigger = (g, t) => { var w = GreatWar(g); return w != null && InWar(w, "SER") && InWar(w, "AUH") && !InWar(w, "RUS"); },
                Desc = "Austria-Hungary has declared war on Serbia. Pan-Slav opinion demands that Russia protect her little Slav brother. The generals warn that mobilisation, once begun, cannot be stopped.",
                Options =
                {
                    O("Mobilise in defence of Serbia", "Join the Great War against Austria-Hungary", 10, (g, t) => { Join(g, GreatWar(g), "RUS", 'D'); WarSupport(g, "RUS", 25); }),
                    O("Abandon Serbia", "−15 stability", 1, (g, t) => { Stability(g, "RUS", -15); Rel(g, "RUS", "SER", -40); }),
                },
            });
            L.Add(new EventDef
            {
                Id = "blank_cheque", Title = "The Schlieffen Plan", Pic = "war", Who = new[] { "GER" }, News = true,
                Trigger = (g, t) => { var w = GreatWar(g); return w != null && InWar(w, "RUS") && InWar(w, "AUH") && !InWar(w, "GER"); },
                Desc = "Russia is mobilising against our Austrian ally. The General Staff's plan is clear: knock out France in six weeks by marching through Belgium, then turn east against Russia.",
                Options =
                {
                    O("Execute the Schlieffen Plan", "War with Russia, France and Belgium", 10, (g, t) => { var w = GreatWar(g); Join(g, w, "GER", 'A'); Join(g, w, "FRA", 'D'); Join(g, w, "BEL", 'D'); WarSupport(g, "GER", 25); WarSupport(g, "FRA", 30); }),
                    O("Stand by Austria — but only in the East", "War with Russia and France; Belgium stays neutral", 2, (g, t) => { var w = GreatWar(g); Join(g, w, "GER", 'A'); Join(g, w, "FRA", 'D'); }),
                    O("Leave Austria to her fate", "Stay out of the war", 0, (g, t) => { Rel(g, "GER", "AUH", -50); Stability(g, "GER", -10); }),
                },
            });
            L.Add(new EventDef
            {
                Id = "britain_enters", Title = "A Scrap of Paper", Pic = "war", Who = new[] { "GBR" }, News = true,
                Trigger = (g, t) => { var w = GreatWar(g); return w != null && InWar(w, "GER") && (InWar(w, "BEL") || InWar(w, "FRA")) && !InWar(w, "GBR"); },
                DescFn = (g, t) => InWar(GreatWar(g), "BEL")
                    ? "German armies have crossed into Belgium, whose neutrality Britain guaranteed in 1839. Berlin asks whether we really mean to go to war over \"a scrap of paper\"."
                    : "Germany is at war with France. Belgium is untouched, and many in the Cabinet argue Britain has no obligation to fight.",
                Options =
                {
                    O("Declare war on Germany", null, 10, (g, t) => { Join(g, GreatWar(g), "GBR", 'D'); WarSupport(g, "GBR", 30); }),
                    O("Stay out of the Continental war", null, 1, (g, t) => Rel(g, "GBR", "FRA", -40)),
                },
            });
            L.Add(new EventDef
            {
                Id = "japan_enters", Title = "Japan and the Great War", Pic = "war", Who = new[] { "JAP" }, News = true,
                Trigger = (g, t) => { var w = GreatWar(g); return w != null && InWar(w, "GBR") && InWar(w, "GER") && !InWar(w, "JAP") && !Q.AtWar(g, "JAP", "GBR"); },
                Desc = "Britain invokes the alliance. With Germany's armies in Europe, Tsingtao and Germany's Pacific islands are there for the taking.",
                Options = { O("Declare war on Germany", null, 10, (g, t) => Join(g, GreatWar(g), "JAP", 'D')), O("Stay neutral", null, 1, null) },
            });
            L.Add(new EventDef
            {
                Id = "ottoman_enters", Title = "The Goeben and the Breslau", Pic = "war", Who = new[] { "OTT" }, FromY = 1914, FromM = 10, News = true,
                Trigger = (g, t) => { var w = GreatWar(g); return w != null && InWar(w, "GER") && !InWar(w, "OTT") && !Q.AtWar(g, "OTT", "GER"); },
                Desc = "Two German warships have fled into the Dardanelles and been \"sold\" to us. Enver Pasha wants them to shell the Russian Black Sea ports and bring us into the war on Germany's side.",
                Options = { O("Join the Central Powers", null, 9, (g, t) => Join(g, GreatWar(g), "OTT", 'A')), O("Stay neutral", null, 1, null) },
            });
            L.Add(new EventDef
            {
                Id = "italy_enters", Title = "The Treaty of London", Pic = "diplomacy", Who = new[] { "ITA" }, FromY = 1915, FromM = 5, News = true,
                Trigger = (g, t) => { var w = GreatWar(g); return w != null && InWar(w, "AUH") && !InWar(w, "ITA"); },
                Desc = "Both sides court Rome. The Entente offers Trento, Trieste, Dalmatia and colonies; the Central Powers offer far less. Italy's treaty with Vienna is only defensive — and Austria attacked first.",
                Options =
                {
                    O("Join the Entente", "War with Austria-Hungary", 8, (g, t) => { Diplomacy.LeaveFaction(g, "ITA"); Join(g, GreatWar(g), "ITA", 'D'); Claim(g, "ITA", new[] { "Spalato", "Laibach" }); }),
                    O("Honour the Triple Alliance", "War with France and Britain", 1, (g, t) => Join(g, GreatWar(g), "ITA", 'A')),
                    O("Remain neutral", null, 2, null),
                },
            });
            L.Add(new EventDef
            {
                Id = "bulgaria_enters", Title = "Bulgaria Chooses", Pic = "war", Who = new[] { "BUL" }, FromY = 1915, FromM = 10, News = true,
                Trigger = (g, t) => { var w = GreatWar(g); return w != null && InWar(w, "SER") && !InWar(w, "BUL"); },
                Desc = "Berlin promises all of Macedonia if we strike Serbia in the back while Mackensen attacks from the north.",
                Options = { O("Join the Central Powers", null, 8, (g, t) => Join(g, GreatWar(g), "BUL", 'A')), O("Stay neutral", null, 2, null) },
            });
            L.Add(new EventDef
            {
                Id = "romania_enters", Title = "Romania Enters the War", Pic = "war", Who = new[] { "ROM" }, FromY = 1916, FromM = 8, News = true,
                Trigger = (g, t) => { var w = GreatWar(g); return w != null && InWar(w, "AUH") && !InWar(w, "ROM"); },
                Desc = "The Brusilov Offensive has shaken Austria-Hungary. The Entente promises Transylvania, Bukovina and the Banat if we attack now.",
                Options = { O("Join the Entente", null, 7, (g, t) => Join(g, GreatWar(g), "ROM", 'D')), O("Stay neutral", null, 3, null) },
            });
            L.Add(new EventDef
            {
                Id = "war_loans", Title = "War Loans", Pic = "economy", WhoFn = g => { var w = GreatWar(g); return w == null ? new string[0] : w.Attackers.Concat(w.Defenders).Where(t => g.Nations[t].Major).ToArray(); }, Scope = EventScope.Nation, FromY = 1915,
                Trigger = (g, t) => { var w = GreatWar(g); return w != null && InWar(w, t) && g.Nations[t].Treasury < g.Nations[t].Last.Revenue * 2; },
                Desc = "The war is devouring money faster than any government imagined. Posters on every wall urge citizens to lend their savings to the state.",
                Options =
                {
                    O("Float a great war loan", "Borrow 10% of GDP; debt rises accordingly", 10, (g, t) => { var n = g.Nations[t]; double v = n.Last.Gdp * 0.1; n.Debt += v; n.Treasury += v; }),
                    O("Raise taxes instead", "+5% of GDP in revenue now, −8 stability", 3, (g, t) => { var n = g.Nations[t]; n.Treasury += n.Last.Gdp * 0.05; Stability(g, t, -8); }),
                },
            });
            L.Add(new EventDef
            {
                Id = "unrestricted_uboat", Title = "Unrestricted Submarine Warfare", Pic = "navy", Who = new[] { "GER" }, FromY = 1917,
                Trigger = (g, t) => { var w = GreatWar(g); return w != null && InWar(w, "GER") && InWar(w, "GBR"); },
                Desc = "The Admiralty promises to starve Britain into surrender within six months if the U-boats may sink every ship around the British Isles without warning. The Americans will be outraged.",
                Options =
                {
                    O("Unleash the U-boats", "Britain loses 8% of GDP for a year; the USA turns hostile", 10, (g, t) => { AddModifier(g, "GBR", "uboats", "U-boat Campaign", 12, new Mods { Gdp = -0.08 }); Rel(g, "GER", "USA", -50); Flag(g, "uboat_war"); }),
                    O("Respect the prize rules", null, 1, null),
                },
            });
            L.Add(new EventDef
            {
                Id = "usa_enters", Title = "The Zimmermann Telegram", Pic = "war", Who = new[] { "USA" }, FromY = 1917, FromM = 4, News = true,
                Trigger = (g, t) => { var w = GreatWar(g); return w != null && InWar(w, "GER") && !InWar(w, "USA") && (g.GetFlag("uboat_war") > 0 || g.Date.Y >= 1918); },
                Desc = "British codebreakers have intercepted a German offer to Mexico: Texas, New Mexico and Arizona in return for an alliance. Together with the sinking of American ships, the country is ready for war.",
                Options =
                {
                    O("Make the world safe for democracy", "Declare war on Germany; an expeditionary force lands in France", 10, (g, t) => { Join(g, GreatWar(g), "USA", 'D'); WarSupport(g, "USA", 30); if (Owns(g, "FRA", "Bordeaux")) Units(g, "USA", "Bordeaux", UnitType.Inf, 4); }),
                    O("Keep America out of the war", null, 1, (g, t) => Stability(g, "USA", 5)),
                },
            });
            L.Add(new EventDef
            {
                Id = "russian_crisis_1916", Title = "Bread Queues in Petrograd", Pic = "revolution", Who = new[] { "RUS" }, FromY = 1916, FromM = 11, UntilY = 1917, UntilM = 6,
                Trigger = (g, t) => g.Nations[t].Gov == Gov.AbsoluteMonarchy && Q.IsAtWar(g, t),
                Desc = "The railways are choked with military traffic and grain no longer reaches the cities. Women queue all night for bread in the freezing cold. At court, the Tsarina's favourite Rasputin has been murdered by nobles desperate to save the dynasty. The Duma warns that the country is on the edge of revolution.",
                Options =
                {
                    O("Trust in God and the Tsar", "−15 stability, +12 war exhaustion", 10, (g, t) => { Stability(g, t, -15); g.Nations[t].WarExhaustion += 12; Pop(g, t, Ideology.Soc, 8); }),
                    O("Appoint a ministry the Duma trusts", "−5 stability, liberals strengthen", 1, (g, t) => { Stability(g, t, -5); Pop(g, t, Ideology.Lib, 10); }),
                },
            });
            L.Add(new EventDef
            {
                Id = "february_revolution", Title = "The February Revolution", Pic = "revolution", Who = new[] { "RUS" }, FromY = 1917, FromM = 2, UntilY = 1920, News = true,
                Trigger = (g, t) => g.Nations["RUS"].Gov == Gov.AbsoluteMonarchy && Q.IsAtWar(g, "RUS") && (g.Nations["RUS"].Stability < 40 || g.Nations["RUS"].WarExhaustion > 30),
                Desc = "Bread riots in Petrograd; the garrison refuses to fire on the crowds and joins them instead. The Tsar's generals advise abdication.",
                Options =
                {
                    O("Nicholas II abdicates", "Russia becomes a republic", 10, (g, t) => { SetGov(g, "RUS", Gov.Republic); Stability(g, "RUS", -5); Pop(g, "RUS", Ideology.Soc, 15); Flag(g, "rus_february", g.Now); }),
                    O("Suppress the mutiny", "−20 stability", 1, (g, t) => { Stability(g, "RUS", -20); Pop(g, "RUS", Ideology.Soc, 10); }),
                },
            });
            L.Add(new EventDef
            {
                Id = "october_revolution", Title = "The October Revolution", Pic = "revolution", Who = new[] { "RUS" }, News = true,
                Trigger = (g, t) => g.GetFlag("rus_february") > 0 && g.Now - g.GetFlag("rus_february") >= 7 && g.Nations["RUS"].Gov == Gov.Republic && (Q.IsAtWar(g, "RUS") || g.Nations["RUS"].Stability < 40),
                Desc = "The Bolsheviks storm the Winter Palace. Lenin promises \"Peace, Land and Bread\" — which means peace with Germany at any price.",
                Options =
                {
                    O("All power to the Soviets!", "Russia becomes the Soviet Union and makes a separate peace (Brest-Litovsk)", 10, (g, t) =>
                    {
                        SetGov(g, "RUS", Gov.Communist);
                        Stability(g, "RUS", -10);
                        var w = GreatWar(g);
                        if (w != null && InWar(w, "RUS")) BrestLitovsk(g, w);
                        var rus = g.Nations["RUS"];
                        rus.Flags["repudiated"] = 1;
                        GameLog.Add(g, $"The Bolsheviks repudiate the Tsarist debt of {Util.Fmt.Money(rus.Debt)}.", LogKind.Econ, 0, "RUS");
                        rus.Debt = 0;
                        rus.Defaulted = true;
                        Flag(g, "soviet_union");
                    }),
                },
            });
            L.Add(new EventDef
            {
                Id = "armistice", Title = "The Armistice", Pic = "peace", Who = new[] { "GER" }, FromY = 1918, FromM = 9, News = true,
                Trigger = (g, t) => { var w = GreatWar(g); if (w == null || !InWar(w, "GER")) return false; var n = g.Nations["GER"]; return n.WarExhaustion > 30 || n.Stability < 30 || (InWar(w, "USA") && g.Date.Y >= 1918 && g.Date.M >= 10); },
                Desc = "Our allies are collapsing, the Americans arrive by the hundred thousand and the fleet mutinies at Kiel. Ludendorff himself demands an immediate armistice.",
                Options =
                {
                    O("Seek an armistice", "Germany capitulates", 9, (g, t) => { var w = GreatWar(g); if (w != null) Diplomacy.Capitulate(g, w, "GER"); }),
                    O("Fight to the last man", "−20 stability", 1, (g, t) => Stability(g, "GER", -20)),
                },
            });
        }

        // ---------------------------------------------------------------- Interwar
        static void AddInterwar(List<EventDef> L)
        {
            L.Add(new EventDef
            {
                Id = "irish_free_state", Title = "The Anglo-Irish Treaty", Pic = "diplomacy", Who = new[] { "GBR" }, FromY = 1921, FromM = 12, News = true,
                // only after a war has exhausted Britain or unrest has shaken it — not out of a clear sky
                Trigger = (g, t) => Owns(g, "GBR", "Dublin") && (g.Nations["GBR"].WarExhaustion > 10 || g.Nations["GBR"].Stability < 60 || g.GetFlag("great_war") > 0),
                Desc = "After the Easter Rising and a bitter guerrilla war, Sinn Féin's delegates are in London. They will accept a Free State in the south; the six counties of Ulster will stay British.",
                Options =
                {
                    O("Recognise the Irish Free State", null, 10, (g, t) => { Release(g, "IRE", "GBR", new[] { "Dublin", "Cork", "Galway" }.Select(n => P(g, n)).Where(id => g.Provinces[id].Owner == "GBR").ToList()); Rel(g, "GBR", "IRE", 20); }),
                    O("Crush the rebellion", "−15 stability", 0, (g, t) => { Stability(g, "GBR", -15); WarSupport(g, "GBR", -10); }),
                },
            });
            L.Add(new EventDef
            {
                Id = "turkish_republic", Title = "The Republic of Turkey", Pic = "revolution", Who = new[] { "OTT" }, FromY = 1922, FromM = 9, UntilY = 1930, News = true,
                Trigger = (g, t) => g.Nations["OTT"].Gov != Gov.Republic && (g.GetFlag("sevres") > 0 || !Owns(g, "OTT", "Baghdad")),
                Desc = "Mustafa Kemal's nationalists have driven the invaders from Anatolia. The sultanate is abolished. A new, secular Turkey rises from the ruins of the Ottoman Empire.",
                Options = { O("Proclaim the Republic", null, 10, (g, t) => { SetGov(g, "OTT", Gov.Republic); Rename(g, "OTT", "Turkey", "#b0564a", "Turkish"); Pop(g, "OTT", Ideology.Nat, 15); Stability(g, "OTT", 15); CedeIfOwned(g, new[] { "Smyrna", "Adrianople" }, "GRE", "OTT"); }) },
            });
            L.Add(new EventDef
            {
                Id = "march_on_rome", Title = "The March on Rome", Pic = "revolution", Who = new[] { "ITA" }, FromY = 1922, FromM = 10, UntilY = 1930, News = true,
                Trigger = (g, t) => g.Nations["ITA"].Gov != Gov.Fascist && g.Nations["ITA"].Gov != Gov.Communist && (g.Nations["ITA"].Pop[(int)Ideology.Nat] >= 15 || g.Nations["ITA"].Stability < 55),
                Desc = "Thousands of Blackshirts converge on Rome. The King can declare a state of siege — or invite Benito Mussolini to form a government.",
                Options =
                {
                    O("Invite Mussolini to govern", "Italy becomes a fascist state", 10, (g, t) => { SetGov(g, "ITA", Gov.Fascist); g.Nations["ITA"].Aggression = 0.7; WarSupport(g, "ITA", 10); }),
                    O("Declare a state of siege", "−10 stability", 2, (g, t) => { Stability(g, "ITA", -10); Pop(g, "ITA", Ideology.Nat, -10); }),
                },
            });
            L.Add(new EventDef
            {
                Id = "ruhr_occupation", Title = "The Occupation of the Ruhr", Pic = "economy", Who = new[] { "FRA" }, FromY = 1923, UntilY = 1925,
                Trigger = (g, t) => g.Nations["GER"].Reparations.Any(r => r.To == "FRA") && Owns(g, "GER", "Essen"),
                Desc = "Germany has defaulted on its coal deliveries. Poincaré proposes to send troops into the Ruhr to take what is owed. Berlin's answer will be passive resistance — paid for with the printing press.",
                Options =
                {
                    O("Occupy the Ruhr", "France seizes coal; German hyperinflation erupts", 10, (g, t) =>
                    {
                        MoneyMonths(g, "FRA", 0.5);
                        Stability(g, "GER", -15);
                        Pop(g, "GER", Ideology.Nat, 8); Pop(g, "GER", Ideology.Soc, 5);
                        Rel(g, "FRA", "GER", -20);
                        Inflation(g, "GER", 1e9);
                        Devastate(g, "Essen", 0.3, 0);
                        Flag(g, "hyperinflation", g.Now);
                    }),
                    O("Negotiate", null, 2, (g, t) => Rel(g, "FRA", "GER", 10)),
                },
            });
            L.Add(new EventDef
            {
                Id = "rentenmark", Title = "The Rentenmark", Pic = "economy", Who = new[] { "GER" }, FromY = 1923, FromM = 11,
                Trigger = (g, t) => g.Nations["GER"].PriceLevel > 1000,
                Desc = "A loaf of bread costs 200 billion marks. Hjalmar Schacht proposes a new currency backed by a mortgage on German land and industry: one Rentenmark for a trillion paper marks.",
                Options = { O("Introduce the Rentenmark", "Inflation ends; +10 stability", 10, (g, t) => { g.Nations[t].PriceLevel = 1; Stability(g, t, 10); }) },
            });
            L.Add(new EventDef
            {
                Id = "dawes_plan", Title = "The Dawes Plan", Pic = "economy", Who = new[] { "USA" }, FromY = 1924, FromM = 8,
                Trigger = (g, t) => Exists(g, "GER") && g.Nations["GER"].Reparations.Count > 0,
                Desc = "American bankers propose to lend Germany $200 million to stabilise its economy, and to stretch the reparation payments out.",
                Options =
                {
                    O("Lend to Germany", "Germany's reparations are halved; a $200 million loan flows to Berlin", 10, (g, t) =>
                    {
                        var n = g.Nations["GER"];
                        foreach (var r in n.Reparations) r.Share /= 2;
                        n.Treasury += 200e6;
                        n.Debt += 200e6;
                        Stability(g, "GER", 10);
                        Rel(g, "USA", "GER", 20);
                        AddModifier(g, "GER", "golden_twenties", "Golden Twenties", 60, new Mods { Gdp = 0.04, Stability = 5 });
                    }),
                },
            });
            L.Add(new EventDef
            {
                Id = "great_depression", Title = "Black Tuesday", Pic = "economy", Who = new[] { "USA" }, FromY = 1929, FromM = 10, News = true,
                Desc = "The New York Stock Exchange has collapsed. Banks fail, loans are recalled from Europe, and world trade shrivels by two-thirds. Across the world, desperate voters turn to the extremes.",
                Options = { O("Brother, can you spare a dime?", "World GDP falls by about a quarter for several years", 10, (g, t) => GreatDepression(g)) },
            });
            L.Add(new EventDef
            {
                Id = "depression_ends", Title = "Recovery", Pic = "economy", Who = new[] { "USA" }, FromY = 1934, FromM = 6,
                Trigger = (g, t) => g.GetFlag("depression") > 0,
                Desc = "Public works, rearmament and cheap money have finally lifted the world out of the worst of the Depression.",
                Options = { O("Happy days are here again", null, 10, (g, t) => g.Flags["depression"] = 0) },
            });
            L.Add(new EventDef
            {
                Id = "mukden_incident", Title = "The Mukden Incident", Pic = "war", Who = new[] { "JAP" }, FromY = 1931, FromM = 9, UntilY = 1936, News = true,
                Trigger = (g, t) => Owns(g, "JAP", "Port Arthur") && Owns(g, "CHI", "Mukden") && !Q.IsAtWar(g, "JAP"),
                Desc = "Officers of the Kwantung Army have blown up a stretch of the South Manchuria Railway and blamed Chinese saboteurs. They are already moving on Mukden — Tokyo can support them or rein them in.",
                Options =
                {
                    O("Occupy Manchuria", "War with China for Manchuria", 10, (g, t) =>
                    {
                        DeclareWar(g, "JAP", "CHI", new WarOptions { Name = "Manchurian Incident", Isolated = true, Goal = new WarGoal { Provinces = new[] { "Mukden", "Kirin", "Harbin" }.Select(n => P(g, n)).ToList(), Threshold = 0.66, EventOnWin = "manchukuo", EventTag = "CHI" } });
                        Units(g, "JAP", "Port Arthur", UnitType.Inf, 3);
                        Rel(g, "JAP", "USA", -20); Rel(g, "JAP", "GBR", -10);
                    }),
                    O("Rein in the Kwantung Army", "−10 stability", 1, (g, t) => Stability(g, "JAP", -10)),
                },
            });
            L.Add(new EventDef
            {
                Id = "manchukuo", Manual = true, Title = "Manchukuo", Pic = "peace", Who = new[] { "CHI" },
                Desc = "Manchuria is lost. Japan installs the last Qing emperor, Puyi, as the puppet ruler of \"Manchukuo\". China can only protest to the League of Nations.",
                Options = { O("Sign the Tanggu Truce", null, 10, (g, t) => { EndWar(g, WarNamed(g, "Manchurian Incident")); Transfer(g, new[] { "Mukden", "Kirin", "Harbin", "Tsitsihar", "Nenjiang", "Mudanjiang", "Hulunbuir", "Jehol" }, "JAP", o => o == "CHI"); Pop(g, "CHI", Ideology.Nat, 10); }) },
            });
            L.Add(new EventDef
            {
                Id = "japanese_militarism", Title = "The May 15 Incident", Pic = "revolution", Who = new[] { "JAP" }, FromY = 1932, FromM = 5, UntilY = 1938,
                Trigger = (g, t) => g.Nations["JAP"].Gov == Gov.ConstitutionalMonarchy && (g.GetFlag("depression") > 0 || g.Nations["JAP"].Pop[(int)Ideology.Nat] > 25),
                Desc = "Young naval officers murder Prime Minister Inukai. Party government is finished; the army and navy now decide who governs Japan.",
                Options =
                {
                    O("The military takes control", "Japan becomes a militarist (fascist) state", 10, (g, t) => { SetGov(g, "JAP", Gov.Fascist); g.Nations["JAP"].Aggression = 0.85; }),
                    O("Restore civilian government", "−15 stability", 1, (g, t) => Stability(g, "JAP", -15)),
                },
            });
            L.Add(new EventDef
            {
                Id = "hitler_chancellor", Title = "Hitler Becomes Chancellor", Pic = "revolution", Who = new[] { "GER" }, FromY = 1933, UntilY = 1938, News = true,
                Trigger = (g, t) => g.Nations["GER"].Gov != Gov.Fascist && g.Nations["GER"].Gov != Gov.Communist && g.Nations["GER"].Pop[(int)Ideology.Nat] >= 25 && g.Nations["GER"].Stability < 65,
                Desc = "The Depression has made the National Socialists the largest party in the Reichstag. Conservatives around President Hindenburg believe they can control Hitler if they make him Chancellor.",
                Options =
                {
                    O("Appoint Hitler Chancellor", "Germany becomes a fascist dictatorship, repudiates reparations and rearms", 10, (g, t) =>
                    {
                        SetGov(g, "GER", Gov.Fascist);
                        var n = g.Nations["GER"];
                        n.Aggression = 0.95;
                        n.Reparations.Clear();
                        AddModifier(g, "GER", "rearmament", "Rearmament (Mefo bills)", 96, new Mods { Industry = 0.5, Manpower = 0.2, Gdp = 0.05 });
                        Claim(g, "GER", new[] { "Vienna", "Linz", "Innsbruck", "Graz", "Reichenberg", "Danzig", "Posen", "Kattowitz", "Strasbourg", "Metz" });
                        WarSupport(g, "GER", 20);
                    }),
                    O("Keep the Weimar coalition", "−15 stability", 1, (g, t) => { Stability(g, "GER", -15); Pop(g, "GER", Ideology.Nat, -10); }),
                },
            });
            L.Add(new EventDef
            {
                Id = "maginot_line", Title = "The Maginot Line", Pic = "war", Who = new[] { "FRA" }, FromY = 1930,
                Trigger = (g, t) => Owns(g, "FRA", "Metz") || Owns(g, "FRA", "Nancy"),
                Desc = "Never again will French soil be the battlefield. War Minister André Maginot proposes a chain of concrete fortresses along the German border — at 3 billion francs, leaving little for tanks and aircraft.",
                Options =
                {
                    O("Build the Maginot Line", "−$70 million; forts along the border; a defensive doctrine (−10% attack) until 1941", 10, (g, t) =>
                    {
                        Money(g, "FRA", -70e6);
                        foreach (var nm in new[] { "Metz", "Strasbourg", "Nancy" }) if (Owns(g, "FRA", nm)) g.Provinces[P(g, nm)].Fort = 3;
                        AddModifier(g, "FRA", "maginot", "Maginot Mentality", 132, new Mods { Atk = -0.1, Def = 0.05 });
                    }),
                    O("Invest in a mobile army instead", "+10% attack for armour and motorised units", 1, (g, t) => AddModifier(g, "FRA", "mobile_army", "Mobile Army", -1, new Mods { AtkTank = 0.1, AtkMot = 0.1 })),
                },
            });
            L.Add(new EventDef
            {
                Id = "wehrmacht", Title = "The Wehrmacht", Pic = "war", Who = new[] { "GER" }, FromY = 1935, FromM = 3,
                Trigger = (g, t) => g.Nations["GER"].Gov == Gov.Fascist,
                Desc = "Hitler repudiates the military clauses of Versailles and announces conscription. Guderian's panzer theories find a receptive audience.",
                Options =
                {
                    O("Rebuild the army", "Conscription, experienced cadres and panzer doctrine (+15% attack for 8 years)", 10, (g, t) =>
                    {
                        g.Nations["GER"].Laws[LawCategory.Conscription] = "extensive";
                        AddModifier(g, "GER", "wehrmacht", "Wehrmacht Doctrine", 96, new Mods { Atk = 0.15, AtkTank = 0.15 });
                        foreach (var u in g.Units.Values) if (u.Owner == "GER") u.Exp = Math.Max(u.Exp, 0.3);
                        Cache.TouchMods(g);
                    }),
                },
            });
        }

        // ---------------------------------------------------------------- 1935–1945
        static void AddSecondWorldWar(List<EventDef> L)
        {
            L.Add(new EventDef
            {
                Id = "ethiopia_war", Title = "The Abyssinia Crisis", Pic = "war", Who = new[] { "ITA" }, FromY = 1935, FromM = 10, UntilY = 1938, News = true,
                Trigger = (g, t) => Exists(g, "ETH") && Owns(g, "ITA", "Eritrea") && !Q.IsAtWar(g, "ITA") && !Q.IsAtWar(g, "ETH"),
                Desc = "A border skirmish at Walwal gives Rome its pretext. Forty years after Adwa, the humiliation can be avenged — whatever the League of Nations says.",
                Options =
                {
                    O("Invade Ethiopia", null, 10, (g, t) =>
                    {
                        DeclareWar(g, "ITA", "ETH", new WarOptions { Name = "Second Italo-Ethiopian War", Isolated = true, Goal = new WarGoal { Provinces = { P(g, "Addis Ababa") }, EventOnWin = "ethiopia_falls", EventTag = "ETH" } });
                        Units(g, "ITA", "Eritrea", UnitType.Inf, 4); Units(g, "ITA", "Eritrea", UnitType.Art, 2); Units(g, "ITA", "Mogadishu", UnitType.Inf, 2);
                        Rel(g, "ITA", "GBR", -25); Rel(g, "ITA", "FRA", -15); Rel(g, "ITA", "GER", 20);
                    }),
                    O("Respect the League", null, 1, (g, t) => Rel(g, "ITA", "GBR", 15)),
                },
            });
            L.Add(new EventDef
            {
                Id = "ethiopia_falls", Manual = true, Title = "The Fall of Addis Ababa", Pic = "peace", Who = new[] { "ETH" },
                Desc = "Emperor Haile Selassie flees into exile and appeals in vain to the League of Nations.",
                Options = { O("Ethiopia is annexed", null, 10, (g, t) => { EndWar(g, WarNamed(g, "Second Italo-Ethiopian War")); Annex(g, "ETH", "ITA"); foreach (var p in g.Provinces) if (p != null && p.Cores.Contains("ETH")) p.Colony = true; }) },
            });
            L.Add(new EventDef
            {
                Id = "spanish_civil_war", Title = "The Spanish Civil War", Pic = "revolution", Who = new[] { "SPA" }, FromY = 1936, FromM = 7, News = true,
                Trigger = (g, t) => g.Nations["SPA"].Gov != Gov.Fascist && g.Nations["SPA"].Stability < 50 && (g.Nations["SPA"].Pop[(int)Ideology.Nat] >= 15 || g.Nations["SPA"].Pop[(int)Ideology.Soc] >= 20),
                Desc = "General Franco's Army of Africa rises against the Popular Front government. Germany and Italy send aid to the Nationalists, the Soviet Union to the Republic.",
                Options =
                {
                    O("The Nationalists win", "Spain becomes a fascist state", 6, (g, t) => { SetGov(g, "SPA", Gov.Fascist); Stability(g, "SPA", -20); Rel(g, "SPA", "GER", 30); Rel(g, "SPA", "ITA", 30); foreach (var nm in new[] { "Madrid", "Barcelona", "Valencia", "Bilbao", "Zaragoza" }) Devastate(g, nm, 0.25, 40_000); }),
                    O("The Republic survives", "Spain stays a republic", 4, (g, t) => { SetGov(g, "SPA", Gov.Republic); Stability(g, "SPA", -20); Pop(g, "SPA", Ideology.Soc, 15); foreach (var nm in new[] { "Madrid", "Seville", "Valladolid", "Zaragoza" }) Devastate(g, nm, 0.25, 40_000); }),
                },
            });
            L.Add(new EventDef
            {
                Id = "axis", Title = "The Rome–Berlin Axis", Pic = "diplomacy", Who = new[] { "GER" }, FromY = 1936, FromM = 10, News = true,
                Trigger = (g, t) => g.Nations["GER"].Gov == Gov.Fascist && Exists(g, "ITA") && g.Nations["ITA"].Gov == Gov.Fascist,
                Desc = "Mussolini speaks of an \"axis\" around which the other states of Europe will revolve. Hitler proposes to make it a formal alliance.",
                Options =
                {
                    O("Form the Axis", null, 10, (g, t) => { var m = new List<string> { "ITA" }; if (Exists(g, "JAP") && g.Nations["JAP"].Gov == Gov.Fascist) m.Add("JAP"); CreateFaction(g, "GER", "Axis", m, "#5a5a5a"); Rel(g, "GER", "ITA", 40); }),
                    O("Go alone", null, 1, null),
                },
            });
            L.Add(new EventDef
            {
                Id = "marco_polo_bridge", Title = "The Marco Polo Bridge Incident", Pic = "war", Who = new[] { "JAP" }, FromY = 1937, FromM = 7, UntilY = 1941, News = true,
                Trigger = (g, t) => g.Nations["JAP"].Gov == Gov.Fascist && Exists(g, "CHI") && !Q.AtWar(g, "JAP", "CHI") && Owns(g, "JAP", "Mukden"),
                Desc = "Shots in the night near Peking. The army demands a decisive blow that will bring China to its knees in three months.",
                Options = { O("Total war with China", null, 10, (g, t) => { DeclareWar(g, "JAP", "CHI", new WarOptions { Name = "Second Sino-Japanese War", Isolated = true }); Rel(g, "JAP", "USA", -20); Units(g, "JAP", "Mukden", UnitType.Inf, 4); }), O("Localise the incident", null, 1, null) },
            });
            L.Add(new EventDef
            {
                Id = "anschluss", Title = "Anschluss", Pic = "crown", Who = new[] { "GER" }, FromY = 1938, FromM = 3, UntilY = 1941, News = true,
                Trigger = (g, t) => g.Nations["GER"].Gov == Gov.Fascist && Exists(g, "AUS") && !Q.IsAtWar(g, "AUS"),
                Desc = "Austrian Nazis demand union with the Reich. Chancellor Schuschnigg's plebiscite must be stopped before it can be held.",
                Options = { O("Unite Austria with the Reich", "Austria decides whether to resist", 10, (g, t) => Events.Trigger(g, "anschluss_demand", "AUS")), O("Not yet", null, 1, null) },
            });
            L.Add(new EventDef
            {
                Id = "anschluss_demand", Manual = true, Title = "German Ultimatum", Pic = "crown", Who = new string[0],
                Desc = "German troops are massing on the border. Berlin demands that the government resign and invite the Wehrmacht in.",
                Options = { O("Yield", "Austria is annexed by Germany", 9, (g, t) => Annex(g, t, "GER")), O("Resist", "War with Germany", 1, (g, t) => DeclareWar(g, "GER", t)) },
            });
            L.Add(new EventDef
            {
                Id = "munich", Title = "The Sudeten Crisis", Pic = "diplomacy", Who = new[] { "GER" }, FromY = 1938, FromM = 9, UntilY = 1941, News = true,
                Trigger = (g, t) => g.Nations["GER"].Gov == Gov.Fascist && Owns(g, "CZE", "Reichenberg") && !Q.IsAtWar(g, "GER"),
                Desc = "Hitler demands the German-speaking Sudetenland. Britain and France call a conference at Munich to preserve the peace.",
                Options = { O("Demand the Sudetenland", null, 10, (g, t) => Events.Trigger(g, "munich_agreement", "CZE")), O("Drop the demand", null, 1, null) },
            });
            L.Add(new EventDef
            {
                Id = "munich_agreement", Manual = true, Title = "The Munich Agreement", Pic = "diplomacy", Who = new string[0],
                Desc = "Chamberlain and Daladier have agreed to Hitler's demands over our heads. We can yield — or fight alone.",
                Options = { O("Yield the Sudetenland", "Reichenberg goes to Germany", 9, (g, t) => { Transfer(g, new[] { "Reichenberg" }, "GER", o => o == "CZE"); Flag(g, "munich"); Stability(g, "CZE", -20); }), O("Fight!", null, 1, (g, t) => DeclareWar(g, "GER", t, new WarOptions { Name = "Sudeten War" })) },
            });
            L.Add(new EventDef
            {
                Id = "guarantee_poland", Title = "Peace for Our Time?", Pic = "diplomacy", Who = new[] { "GBR" }, FromY = 1939, FromM = 3, UntilY = 1941, News = true,
                Trigger = (g, t) => Exists(g, "POL") && g.Nations["GER"].Gov == Gov.Fascist && (g.GetFlag("munich") > 0 || !Exists(g, "CZE") || g.Date.Y >= 1939),
                Desc = "The Wehrmacht has marched into Prague — Munich is torn up. Poland is plainly next. The Cabinet proposes a guarantee of Polish independence, together with France.",
                Options =
                {
                    O("Guarantee Poland", null, 10, (g, t) => { Guarantee(g, "GBR", "POL"); Guarantee(g, "FRA", "POL"); if (g.GetFlag("munich") > 0) Annex(g, "CZE", "GER"); WarSupport(g, "GBR", 20); WarSupport(g, "FRA", 15); }),
                    O("Poland is not our concern", null, 1, (g, t) => { if (g.GetFlag("munich") > 0) Annex(g, "CZE", "GER"); }),
                },
            });
            L.Add(new EventDef
            {
                Id = "molotov_ribbentrop", Title = "The Molotov–Ribbentrop Pact", Pic = "diplomacy", Who = new[] { "GER" }, FromY = 1939, FromM = 8, UntilY = 1941, UntilM = 5, News = true,
                Trigger = (g, t) => g.Nations["GER"].Gov == Gov.Fascist && Exists(g, "RUS") && g.Nations["RUS"].Gov == Gov.Communist && !Q.AtWar(g, "GER", "RUS"),
                Desc = "The world is stunned: the sworn enemies, Nazi Germany and the Soviet Union, sign a pact of non-aggression. A secret protocol divides Eastern Europe between them.",
                Options = { O("Sign the pact", null, 10, (g, t) => { NapPact(g, "GER", "RUS", 120); Claim(g, "RUS", new[] { "Vilna", "Lemberg", "Brest-Litovsk", "Pinsk", "Białystok", "Riga", "Reval", "Kovno", "Kishinev" }); Flag(g, "mr_pact"); }), O("Never deal with the Bolsheviks", null, 1, null) },
            });
            L.Add(new EventDef
            {
                Id = "case_white", Title = "Case White", Pic = "war", Who = new[] { "GER" }, FromY = 1939, FromM = 8, UntilY = 1942, News = true,
                Trigger = (g, t) => g.Nations["GER"].Gov == Gov.Fascist && Exists(g, "POL") && !Q.AtWar(g, "GER", "POL") && g.GetFlag("ww2") == 0,
                Desc = "Danzig and the Corridor. Poland refuses every demand, trusting in London and Paris. The generals are ready; a staged \"Polish attack\" on a radio station at Gleiwitz will provide the pretext.",
                Options =
                {
                    O("Invade Poland", "Britain and France will declare war", 10, (g, t) =>
                    {
                        var war = DeclareWar(g, "GER", "POL", new WarOptions { Name = "Second World War", Total = true, CallAllies = false });
                        if (war != null) { g.Flags["ww2"] = war.Id; g.Flags["world_war"] = 1; }
                        // the Phoney War: London and Paris declare war, then wait behind the Maginot Line (at most ten months)
                        foreach (var x in new[] { "FRA", "GBR" }) if (Exists(g, x)) g.Nations[x].Flags["sitzkrieg"] = g.Now + 10;
                    }),
                    O("Negotiate over Danzig", null, 1, (g, t) => Stability(g, "GER", -5)),
                },
            });
            L.Add(new EventDef
            {
                Id = "soviet_poland", Title = "The Soviet Invasion of Poland", Pic = "war", Who = new[] { "RUS" }, News = true,
                Trigger = (g, t) => g.GetFlag("mr_pact") > 0 && Ww2(g) != null && InWar(Ww2(g), "POL") && g.Nations["RUS"].Gov == Gov.Communist,
                Desc = "The Polish army is collapsing before the German onslaught. The Red Army is poised to cross the eastern border \"to protect Ukrainians and Belorussians\".",
                Options = { O("Take our share", null, 10, (g, t) => CedeIfOwned(g, new[] { "Vilna", "Lemberg", "Brest-Litovsk", "Pinsk", "Białystok" }, "POL", "RUS")), O("Stay behind our borders", null, 1, null) },
            });
            L.Add(new EventDef
            {
                Id = "fall_gelb", Title = "Case Yellow", Pic = "war", Who = new[] { "GER" }, FromY = 1940, FromM = 5, UntilY = 1942, News = true,
                Trigger = (g, t) => { var w = Ww2(g); return w != null && InWar(w, "GER") && InWar(w, "FRA") && !InWar(w, "RUS"); },
                Desc = "The Phoney War is over. Manstein's plan sends Army Group B into Holland and Belgium to draw the Allied armies north, while the panzers of Army Group A cut through the \"impassable\" Ardennes towards the Channel.",
                Options =
                {
                    O("Strike through the Ardennes", "War with the Netherlands and Belgium; the sickle cut (+20% attack for 4 months); the Allies are caught off balance", 10, (g, t) =>
                    {
                        var w = Ww2(g);
                        foreach (var x in new[] { "HOL", "BEL", "LUX" }) if (Exists(g, x) && !InWar(w, x) && !Q.IsAtWar(g, x)) Join(g, w, x, 'D');
                        AddModifier(g, "GER", "sichelschnitt", "Sickle Cut", 4, new Mods { Atk = 0.2, AtkTank = 0.2, AtkMot = 0.2 });
                        foreach (var x in new[] { "FRA", "GBR" }) if (Exists(g, x)) g.Nations[x].Flags.Remove("sitzkrieg");
                        foreach (var u in g.Units.Values) if (u.Owner == "FRA" || u.Owner == "GBR") u.Org *= 0.6;
                        Cache.TouchMods(g);
                    }),
                    O("Stay on the defensive in the West", null, 1, (g, t) => { foreach (var x in new[] { "FRA", "GBR" }) if (Exists(g, x)) g.Nations[x].Flags.Remove("sitzkrieg"); }),
                },
            });
            L.Add(new EventDef
            {
                Id = "italy_ww2", Title = "Italy Enters the War", Pic = "war", Who = new[] { "ITA" }, FromY = 1940, FromM = 6, News = true,
                Trigger = (g, t) => { var w = Ww2(g); return w != null && InWar(w, "GER") && InWar(w, "FRA") && !InWar(w, "ITA") && g.Nations["ITA"].Gov == Gov.Fascist; },
                Desc = "France is collapsing. Mussolini needs \"a few thousand dead\" to sit at the peace table as a victor.",
                Options = { O("Declare war on France and Britain", null, 10, (g, t) => Join(g, Ww2(g), "ITA", 'A')), O("Stay non-belligerent", null, 1, null) },
            });
            L.Add(new EventDef
            {
                Id = "lend_lease", Title = "Lend-Lease", Pic = "economy", Who = new[] { "USA" }, FromY = 1941, FromM = 3, News = true,
                Trigger = (g, t) => { var w = Ww2(g); return w != null && InWar(w, "GBR") && !InWar(w, "USA"); },
                Desc = "Britain has run out of dollars. The President proposes to lend, lease or give war materials to any nation whose defence is vital to the United States.",
                Options =
                {
                    O("Become the arsenal of democracy", "Britain (and later the USSR) receive $150 million a month; relations with Germany collapse", 10, (g, t) => { AddModifier(g, "GBR", "lend_lease", "Lend-Lease", 60, new Mods { Industry = 0.3 }); MoneyMonths(g, "GBR", 1); Rel(g, "USA", "GER", -40); Flag(g, "lend_lease"); }),
                    O("Cash and carry only", null, 1, null),
                },
            });
            L.Add(new EventDef
            {
                Id = "barbarossa", Title = "Operation Barbarossa", Pic = "war", Who = new[] { "GER" }, FromY = 1941, FromM = 6, UntilY = 1943, News = true,
                Trigger = (g, t) => g.Nations["GER"].Gov == Gov.Fascist && Exists(g, "RUS") && g.Nations["RUS"].Gov == Gov.Communist && !Q.AtWar(g, "GER", "RUS") && Ww2(g) != null && (!Exists(g, "FRA") || !InWar(Ww2(g), "FRA")),
                Desc = "France has fallen. Three million men stand along the Soviet border. \"We have only to kick in the door and the whole rotten structure will come crashing down.\"",
                Options =
                {
                    O("Launch Barbarossa", null, 10, (g, t) =>
                    {
                        g.Nations["GER"].Naps.RemoveAll(x => x.Tag == "RUS");
                        g.Nations["RUS"].Naps.RemoveAll(x => x.Tag == "GER");
                        var w = Ww2(g);
                        if (w != null) Join(g, w, "RUS", 'D'); else DeclareWar(g, "GER", "RUS");
                        foreach (var x in new[] { "ROM", "HUN", "FIN" }) if (Exists(g, x) && Relations.Get(g, x, "GER") > 20) Join(g, Ww2(g), x, 'A');
                    }),
                    O("Keep the pact", null, 1, null),
                },
            });
            L.Add(new EventDef
            {
                Id = "pearl_harbor", Title = "Pearl Harbor", Pic = "war", Who = new[] { "JAP" }, FromY = 1941, FromM = 12, UntilY = 1944, News = true,
                Trigger = (g, t) => g.Nations["JAP"].Gov == Gov.Fascist && Exists(g, "USA") && !Q.AtWar(g, "JAP", "USA") && (Ww2(g) != null || Q.IsAtWar(g, "JAP")),
                Desc = "The American oil embargo leaves the fleet a year of fuel. Admiral Yamamoto's carriers can strike the Pacific Fleet at anchor in Hawaii while the army seizes the oil of the Dutch East Indies.",
                Options =
                {
                    O("Climb Mount Niitaka", "War with the USA, Britain and the Netherlands", 10, (g, t) =>
                    {
                        var w = Ww2(g);
                        if (w != null && Exists(g, "USA")) { Join(g, w, "JAP", 'A'); Join(g, w, "USA", 'D'); Join(g, w, "HOL", 'D'); Join(g, w, "GBR", 'D'); }
                        else DeclareWar(g, "JAP", "USA", new WarOptions { Name = "Pacific War" });
                        // Pearl Harbor: the battle line of the Pacific Fleet is sunk at its moorings
                        Naval.RemoveShips(g, "USA", ShipType.BB, 6);
                        WarSupport(g, "USA", 40);
                    }),
                    O("Accept the American terms", "−25 stability", 1, (g, t) => Stability(g, "JAP", -25)),
                },
            });
            L.Add(new EventDef
            {
                Id = "usa_ww2", Title = "The Arsenal of Democracy Goes to War", Pic = "war", Who = new[] { "USA" }, FromY = 1941, FromM = 12, UntilY = 1945, UntilM = 6, News = true,
                Trigger = (g, t) => { var w = Ww2(g); return w != null && !InWar(w, "USA") && InWar(w, "GBR") && InWar(w, "GER") && (g.Date.Y >= 1942 || Q.IsAtWar(g, "USA")); },
                Desc = "Britain fights on, but cannot win alone. The President believes America can no longer stand aside.",
                Options = { O("Declare war on the Axis", null, 10, (g, t) => Join(g, Ww2(g), "USA", 'D')), O("Stay neutral", null, 1, null) },
            });
            L.Add(new EventDef
            {
                Id = "atomic_bomb", Title = "Trinity", Pic = "science", Who = new[] { "USA" }, FromY = 1945, FromM = 7,
                Trigger = (g, t) => Exists(g, "JAP") && Q.AtWar(g, "USA", "JAP"),
                Desc = "In the New Mexico desert, the Manhattan Project — two billion dollars and 130,000 workers — has detonated the first atomic bomb. It can be used on Japan within weeks.",
                Options =
                {
                    O("Drop the bomb", "Japan's stability and war support collapse", 10, (g, t) => { Stability(g, "JAP", -50); WarSupport(g, "JAP", -50); g.Nations["JAP"].WarExhaustion += 40; Devastate(g, "Hiroshima", 0.6, 140_000); }),
                    O("Invade the home islands", null, 1, null),
                },
            });
        }

        // ---------------------------------------------------------------- helpers & peace treaties

        public static void BoerAnnex(GameState g)
        {
            var war = WarNamed(g, "Second Boer War");
            if (war != null) Diplomacy.EndWar(g, war, new PeaceTerms());
            Annex(g, "TRA", "GBR");
            Annex(g, "ORA", "GBR");
            foreach (var p in g.Provinces) if (p != null && (p.Cores.Contains("TRA") || p.Cores.Contains("ORA")) && !p.Cores.Contains("GBR")) p.Cores.Add("GBR");
            g.Flags["boer_war"] = 0;
            Stability(g, "GBR", 5);
        }

        static void BucharestTreaty(GameState g)
        {
            var war = WarNamed(g, "Second Balkan War");
            if (war == null) return;
            // Bulgaria keeps its own land; the conquests of 1912–13 its enemies now hold go to them
            var terms = new PeaceTerms();
            foreach (var p in g.Provinces)
                if (p != null && p.Owner == "BUL" && !p.Cores.Contains("BUL") && p.Controller != "BUL" && war.Defenders.Contains(p.Controller)) terms.Cede.Add((p.Id, p.Controller));
            Diplomacy.EndWar(g, war, terms);
            foreach (var p in g.Provinces) if (p != null && p.Owner == "BUL" && p.Controller != "BUL") p.Controller = "BUL";
            g.Flags["mapDirty"] = 1;
        }

        static void LondonTreaty(GameState g)
        {
            var war = WarNamed(g, "First Balkan War");
            var terms = new PeaceTerms();
            foreach (var name in new[] { "Üsküp", "Monastir", "Salonika", "Priština", "Janina", "Kavala", "Adrianople", "Crete" })
            {
                var p = g.Provinces[P(g, name)];
                if (p.Owner != "OTT") continue;
                if (p.Controller != "OTT") terms.Cede.Add((p.Id, p.Controller));
                else if (name == "Crete" && Exists(g, "GRE")) terms.Cede.Add((p.Id, "GRE"));
            }
            var alb = new[] { "Scutari", "Berat" }.Select(n => P(g, n)).Where(id => g.Provinces[id].Owner == "OTT").ToList();
            if (alb.Count > 0) terms.Release.Add(new Release { Tag = "ALB", From = "OTT", Provs = alb });
            if (war != null) Diplomacy.EndWar(g, war, terms);
            else Diplomacy.ApplyTerms(g, terms);
            g.Flags["london_treaty"] = 1;
        }

        static void BrestLitovsk(GameState g, War war)
        {
            Diplomacy.LeaveWar(g, war, "RUS");
            foreach (var tag in new[] { "FIN", "EST", "LAT", "LIT", "POL" })
            {
                var provs = g.Provinces.Where(p => p != null && p.Id > 0 && p.Owner == "RUS" && p.Cores.Contains(tag)).Select(p => p.Id).ToList();
                if (provs.Count > 0)
                {
                    Release(g, tag, "RUS", provs);
                    Rel(g, tag, "GER", 40);
                    Rel(g, tag, "RUS", -40);
                }
            }
            Stability(g, "RUS", -10);
            GameLog.Add(g, "The Treaty of Brest-Litovsk: Russia leaves the war and gives up Poland, Finland and the Baltic lands.", LogKind.Diplo, 0, "RUS", "GER");
        }

        static void GreatDepression(GameState g)
        {
            g.Flags["depression"] = 1;
            foreach (var n in g.Nations.Values.Where(x => x.Alive).ToList())
            {
                AddModifier(g, n.Tag, "depression", "Great Depression", 54, new Mods { Gdp = -0.25, Industry = -0.2, Tax = -0.1 });
                Stability(g, n.Tag, -10);
            }
        }

        public static void RegisterHooks()
        {
            if (Diplomacy.CapitulationHooks.Count > 0) return;
            Diplomacy.CapitulationHooks.Add((g, war, loser) =>
            {
                if (war.Name == "Second Boer War" && (loser == "TRA" || loser == "ORA"))
                {
                    BoerAnnex(g);
                    News(g, "Treaty of Vereeniging", "The Boer republics have surrendered and are annexed to the British Empire.", "peace");
                    return true;
                }
                if (war.Name == "Second Boer War" && loser == "GBR")
                {
                    var t = new PeaceTerms();
                    t.Cede.Add((P(g, "Kimberley"), "ORA"));
                    t.Cede.Add((P(g, "Natal"), "TRA"));
                    Diplomacy.EndWar(g, war, t);
                    return true;
                }
                if (war.Id != (int)g.GetFlag("great_war")) return false;
                if (loser == "GER" && Q.SideOf(war, "GER") != '\0') { Versailles(g, war); return true; }
                if (loser == "AUH" && Q.SideOf(war, "AUH") != '\0' && (war.Attackers.Count > 1 || war.Defenders.Count > 1)) { DissolveAustria(g, war); return true; }
                if (loser == "OTT" && Q.SideOf(war, "OTT") != '\0') { Sevres(g, war); return true; }
                return false;
            });
        }

        static void Versailles(GameState g, War war)
        {
            var winners = Q.SideOf(war, "GER") == 'A' ? war.Defenders.ToList() : war.Attackers.ToList();
            bool Win(string x) => winners.Contains(x) && Exists(g, x);
            foreach (var t in (Q.SideOf(war, "GER") == 'A' ? war.Attackers : war.Defenders).Where(x => x != "GER").ToList())
            {
                if (t == "AUH") DissolveAustria(g, war, true);
                else if (t == "OTT") Sevres(g, war, true);
            }
            if (Win("FRA")) CedeIfOwned(g, new[] { "Strasbourg", "Metz" }, "GER", "FRA");
            CedeIfOwned(g, new[] { "Hadersleben" }, "GER", "DEN");
            var polish = new[] { "Posen", "Danzig", "Kattowitz" }.Select(n => P(g, n)).Where(id => g.Provinces[id].Owner == "GER").ToList();
            if (polish.Count > 0) Release(g, "POL", "GER", polish);
            var colonies = new (string[] names, string to)[]
            {
                (new[] { "Togoland", "Duala", "Yaoundé", "Garoua", "East Kamerun" }, "FRA"),
                (new[] { "Dar es Salaam", "Tabora", "Kilimanjaro", "Mwanza", "Dodoma", "Mbeya", "Lindi", "Windhoek", "Lüderitz", "Ovamboland", "Gobabis", "Kaiser-Wilhelmsland", "New Britain" }, "GBR"),
                (new[] { "Ruanda-Urundi" }, "BEL"),
                (new[] { "Tsingtao" }, "JAP"),
            };
            foreach (var (names, to) in colonies)
            {
                string target = Win(to) ? to : winners.FirstOrDefault(w => Exists(g, w) && g.Nations[w].Major) ?? to;
                CedeIfOwned(g, names, "GER", target);
            }
            AddReparations(g, "GER", winners.Contains("FRA") ? "FRA" : winners[0], 0.15, 150);
            if (Win("GBR")) AddReparations(g, "GER", "GBR", 0.08, 150);
            AddModifier(g, "GER", "versailles", "Versailles Diktat", 180, new Mods { Stability = -8 });
            Pop(g, "GER", Ideology.Nat, 12);
            Pop(g, "GER", Ideology.Soc, 8);
            if (g.Nations["GER"].Gov != Gov.Communist) SetGov(g, "GER", Gov.Republic);
            DisbandTo(g, "GER", 7);
            Naval.SetShips(g, "GER", ShipType.BB, 6);
            Naval.SetShips(g, "GER", ShipType.SUB, 0);
            Naval.SetShips(g, "GER", ShipType.CV, 0);
            foreach (AirType t in Enum.GetValues(typeof(AirType))) Air.RemoveWings(g, "GER", t, 999);
            var w2 = g.Wars.FirstOrDefault(x => x.Id == war.Id);
            if (w2 != null) Diplomacy.EndWar(g, w2, new PeaceTerms());
            g.Flags["world_war"] = 0;
            g.Flags["versailles"] = 1;
            News(g, "The Treaty of Versailles",
                "In the Hall of Mirrors, Germany signs the peace. Alsace-Lorraine returns to France, Poland is reborn, the German colonies are divided among the victors, the army is cut to 100,000 men and Germany must pay 132 billion gold marks in reparations. Many Germans call it a \"Diktat\" — and swear it will not stand.", "peace");
        }

        static void DissolveAustria(GameState g, War war, bool silent = false)
        {
            var winners = Q.SideOf(war, "AUH") == 'A' ? war.Defenders.ToList() : war.Attackers.ToList();
            bool Won(string x) => winners.Contains(x) && Exists(g, x);
            List<int> ByCore(string tag) => g.Provinces.Where(p => p != null && p.Id > 0 && p.Owner == "AUH" && p.Cores.Contains(tag)).Select(p => p.Id).ToList();
            if (Won("ITA")) foreach (int id in ByCore("ITA")) Diplomacy.TransferProvince(g, id, "ITA");
            if (Exists(g, "ROM")) foreach (int id in ByCore("ROM")) Diplomacy.TransferProvince(g, id, "ROM");
            if (Exists(g, "POL")) foreach (int id in ByCore("POL")) Diplomacy.TransferProvince(g, id, "POL");
            else Release(g, "POL", "AUH", ByCore("POL"));
            if (Exists(g, "SER"))
            {
                foreach (int id in ByCore("YUG")) Diplomacy.TransferProvince(g, id, "SER");
                Rename(g, "SER", "Yugoslavia", "#7a6fb5", "Yugoslav");
            }
            Release(g, "CZE", "AUH", ByCore("CZE"));
            Release(g, "HUN", "AUH", ByCore("HUN"));
            var rest = g.Provinces.Where(p => p != null && p.Id > 0 && p.Owner == "AUH").Select(p => p.Id).ToList();
            Release(g, "AUS", "AUH", rest);
            if (Exists(g, "AUH")) Annex(g, "AUH", "AUS");
            if (Exists(g, "AUS")) AddReparations(g, "AUS", winners.FirstOrDefault(w => Exists(g, w) && g.Nations[w].Major) ?? winners[0], 0.1, 120);
            if (!silent)
            {
                var w = g.Wars.FirstOrDefault(x => x.Id == war.Id);
                if (w != null && Q.SideOf(w, "AUH") != '\0') Diplomacy.LeaveWar(g, w, "AUH");
                News(g, "The Dual Monarchy Dissolves", "Austria-Hungary has fallen apart. Czechoslovakia, Hungary and Austria declare independence; the South Slavs unite with Serbia in a new Kingdom of Yugoslavia; Galicia goes to Poland and Transylvania to Romania.", "revolution");
            }
        }

        static void Sevres(GameState g, War war, bool silent = false)
        {
            var winners = Q.SideOf(war, "OTT") == 'A' ? war.Defenders.ToList() : war.Attackers.ToList();
            string Pick(string pref) => winners.Contains(pref) && Exists(g, pref) ? pref : winners.FirstOrDefault(w => Exists(g, w) && g.Nations[w].Major) ?? pref;
            var mandatesGb = new[] { "Baghdad", "Mosul", "Basra", "Jerusalem", "Amman" };
            var mandatesFr = new[] { "Aleppo", "Damascus", "Beirut", "Deir ez-Zor" };
            CedeIfOwned(g, mandatesGb, "OTT", Pick("GBR"));
            CedeIfOwned(g, mandatesFr, "OTT", Pick("FRA"));
            CedeIfOwned(g, new[] { "Mecca", "Medina", "Tabuk", "Asir", "Hasa", "Qatar", "Sana'a" }, "OTT", Exists(g, "ARA") ? "ARA" : Pick("GBR"));
            if (Exists(g, "GRE")) CedeIfOwned(g, new[] { "Smyrna", "Adrianople" }, "OTT", "GRE");
            foreach (var nm in mandatesGb.Concat(mandatesFr)) { var p = g.Provinces[P(g, nm)]; if (p.Owner != "OTT") p.Colony = true; }
            g.Flags["sevres"] = 1;
            if (!silent)
            {
                var w = g.Wars.FirstOrDefault(x => x.Id == war.Id);
                if (w != null && Q.SideOf(w, "OTT") != '\0') Diplomacy.LeaveWar(g, w, "OTT");
                News(g, "The Treaty of Sèvres", "The Ottoman Empire is partitioned. Mesopotamia and Palestine become British mandates, Syria and Lebanon French; the Hejaz goes to the Arabs and Smyrna to Greece.", "peace");
            }
        }
    }
}
