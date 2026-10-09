using System;
using System.Collections.Generic;
using System.Linq;
using IronFront.Core.Sim;
using static IronFront.Core.Sim.Fx;

namespace IronFront.Core.Data
{
    /// <summary>
    /// The historical timeline of China and East Asia, 1900–1950: the Boxers and the New Policies, the 1911 revolution
    /// and Yuan Shikai, the warlord cliques, the Northern Expedition and the Nanjing decade, the Communists, the war with
    /// Japan and the civil war. Each event has a historical default the AI follows (with historical AI on); the player can
    /// steer history elsewhere. Money is in 1900 dollars (scaled by inflation when applied).
    /// When China splits apart, a player leading China is carried over to the revolutionaries, who become the Nationalists.
    /// </summary>
    public static class EventsHistorical
    {
        static EventOption O(string label, string tip, double ai, Action<GameState, string> fx) => new EventOption { Label = label, Tooltip = tip, Ai = ai, Effect = fx };

        static War SinoJapaneseWar(GameState g) => WarById(g, g.GetFlag("sino_japanese_war"));
        static War CivilWar(GameState g) => WarById(g, g.GetFlag("civil_war"));

        // ---- regions, risings and the player's party -------------------------------------------------------------------

        /// <summary>The provinces of the given regions (Qing provinces, or countries and colonies beyond China).</summary>
        static List<int> In(GameState g, params string[] regions)
        {
            var set = new HashSet<string>(regions);
            var defs = ProvinceData.All;
            var list = new List<int>();
            for (int i = 1; i < g.Provinces.Length && i <= defs.Count; i++) if (set.Contains(defs[i - 1].Region)) list.Add(i);
            return list;
        }

        static List<int> Named(GameState g, params string[] names) => names.Select(n => P(g, n)).ToList();

        static List<int> OwnedBy(GameState g, IEnumerable<int> provs, params string[] owners) => provs.Where(id => owners.Contains(g.Provinces[id].Owner)).ToList();

        static int Count(GameState g, string tag) => g.Provinces.Count(p => p != null && p.Id > 0 && p.Owner == tag);

        /// <summary>The troops standing in these provinces go over to another flag (those in battle or at sea stay put).</summary>
        static void Defect(GameState g, IEnumerable<int> provs, string from, string to)
        {
            var set = new HashSet<int>(provs);
            foreach (var u in g.Units.Values.Where(u => u.Owner == from && set.Contains(u.Prov) && u.Battle == 0 && u.Transit == null).ToList())
            {
                u.Owner = to;
                u.Formation = 0;
                u.General = null;
                u.Path.Clear();
                u.EdgeKm = 0;
                u.Order = null;
                u.Join = 0;
                u.After = null;
                u.GoalProv = 0;
                u.SpotProv = 0;
                u.InCity = false;
                Formations.AssignNew(g, u);
            }
            Cache.TouchUnits(g);
        }

        /// <summary>
        /// A rising: a party, clique or breakaway state takes these provinces (from one owner, or any) and the troops in them.
        /// The provinces stay China's in the eyes of every Chinese government (their national cores are kept).
        /// </summary>
        static bool Rises(GameState g, string tag, IEnumerable<int> provs, string from = null)
        {
            var list = provs.Where(id => g.Provinces[id].Owner != tag && (from == null || g.Provinces[id].Owner == from)).ToList();
            if (list.Count == 0) return false;
            var owners = list.ToDictionary(id => id, id => g.Provinces[id].Owner);
            var cores = list.ToDictionary(id => id, id => g.Provinces[id].Cores.ToList());
            if (!Exists(g, tag)) Diplomacy.ReleaseNation(g, tag, null, list);
            else foreach (int id in list) Diplomacy.TransferProvince(g, id, tag);
            foreach (int id in list)
            {
                var p = g.Provinces[id];
                foreach (var c in cores[id]) if (!p.Cores.Contains(c) && (c == "CHI" || c == "KMT")) p.Cores.Add(c);
                if (!p.Cores.Contains(tag)) p.Cores.Add(tag);
            }
            foreach (var grp in list.GroupBy(id => owners[id])) Defect(g, grp, grp.Key, tag);
            Cache.TouchDiplo(g);
            return true;
        }

        /// <summary>The player leading <paramref name="from"/> carries on as <paramref name="to"/> (the revolutionaries).</summary>
        static void PlayerGoesOver(GameState g, string from, string to)
        {
            if (g.Player != from || !Exists(g, to)) return;
            g.Player = to;
            GameLog.Add(g, $"You now lead {Names.Nation(g, to)}.", LogKind.Event, g.Nations[to].Capital, to);
            Cache.TouchDiplo(g);
        }

        static void Capital(GameState g, string tag, string prov)
        {
            var n = N(g, tag);
            if (n == null) return;
            int id = P(g, prov);
            if (g.Provinces[id].Owner == tag) n.Capital = id;
        }

        static void Subject(GameState g, string tag, string overlord, SubjectKind kind)
        {
            if (Exists(g, tag) && Exists(g, overlord) && !Q.AtWar(g, tag, overlord)) Negotiation.MakeSubject(g, tag, overlord, kind);
        }

        static void Free(GameState g, string tag) { if (Exists(g, tag) && g.Nations[tag].Overlord != null) Negotiation.FreeSubject(g, tag); }

        /// <summary>An occupation that outlasts the war (lifted on the given month).</summary>
        static void Occupy(GameState g, IEnumerable<int> provs, string by, int y, int m)
        {
            foreach (int id in provs)
            {
                Military.SetControl(g, id, by);
                g.Flags["occupation:" + id] = new GameDate(y, m).Index;
            }
        }

        static void EndOccupation(GameState g, IEnumerable<int> provs)
        {
            foreach (int id in provs)
            {
                g.Flags.Remove("occupation:" + id);
                var p = g.Provinces[id];
                if (p.Controller != p.Owner) { p.Controller = p.Owner; g.Flags["mapDirty"] = 1; }
            }
        }

        static void Weaken(GameState g, string tag, IEnumerable<int> provs, double factor)
        {
            var set = new HashSet<int>(provs);
            foreach (var u in g.Units.Values.Where(u => u.Owner == tag && set.Contains(u.Prov))) u.Str = Math.Max(10, u.Str * factor);
            Cache.TouchUnits(g);
        }

        /// <summary>The Red Army fights on in the hills however many towns it loses, and party discipline holds.</summary>
        static void CommunistResolve(GameState g)
        {
            var ccp = N(g, "CCP");
            if (ccp == null) return;
            ccp.Flags["resolve"] = 30;
            ccp.WarSupport = Math.Max(ccp.WarSupport, 70);
            ccp.Flags["revolution_cooldown"] = 1000;
        }

        /// <summary>A power whose last colony in Asia is gone brings its army and fleet home (they leave the map).</summary>
        static void GoHome(GameState g, string tag)
        {
            var n = N(g, tag);
            if (n == null) return;
            DisbandTo(g, tag, 1);
            foreach (var t in new[] { ShipType.BB, ShipType.CR, ShipType.SUB, ShipType.CV }) Naval.RemoveShips(g, tag, t, Math.Max(0, n.Navy[(int)t] - 1));
            n.Production.Clear();
            Cache.TouchUnits(g);
        }

        /// <summary>A finished supply depot (a base area's granaries and arsenals): the province becomes a source of supply.</summary>
        static void BaseArea(GameState g, string tag, string prov)
        {
            int id = P(g, prov);
            var p = g.Provinces[id];
            if (p.Owner != tag || g.Structures.Any(x => x.Prov == id && x.Kind == "depot" && x.Owner == tag)) return;
            g.Structures.Add(new Structure { Id = g.NextStructureId++, Kind = "depot", Owner = tag, Prov = id, X = p.X + 1.2f, Y = p.Y + 0.8f, Rot = 0, Months = 0, Total = 5 });
            g.Flags["mapDirty"] = 1;
        }

        static readonly string[] Manchuria = { "Fengtian", "Jilin", "Heilongjiang" };
        static readonly string[] ChinaProper =
        {
            "Zhili", "Shandong", "Shanxi", "Henan", "Jiangsu", "Anhui", "Jiangxi", "Zhejiang", "Fujian", "Hubei", "Hunan", "Shaanxi",
            "Gansu", "Sichuan", "Guangdong", "Guangxi", "Yunnan", "Guizhou",
        };

        public static List<EventDef> Build()
        {
            var L = new List<EventDef>();

            // ================================================================ 1900–1901: the Boxers and the Eight Nations
            L.Add(new EventDef
            {
                Id = "boxer_uprising", Title = "The Boxer Uprising", Pic = "revolution", Who = new[] { "CHI" }, FromY = 1900, FromM = 6, UntilY = 1901, News = true,
                Trigger = (g, t) => Owns(g, "CHI", "Peking") && g.GetFlag("boxers") == 0,
                Desc = "The \"Righteous and Harmonious Fists\" have spread from Shandong into Zhili, burning churches and tearing up the railway. Now they besiege the foreign legations in Peking. The court is divided: Prince Duan and the Empress Dowager's conservatives would use them to drive out the foreigners; the viceroys warn that the Eight Nations will march on the capital.",
                Options =
                {
                    O("Declare war on the foreign powers", "War with Japan, Russia, Britain, Germany, France and the United States. They must take Peking to win.", 10, (g, t) =>
                    {
                        Flag(g, "boxers");
                        var war = DeclareWar(g, "JAP", "CHI", new WarOptions { Name = "Boxer Rebellion", Isolated = true, Goal = new WarGoal { Provinces = { P(g, "Peking") }, EventOnWin = "boxer_protocol", EventTag = "CHI", MediateAfter = 14 } });
                        if (war == null) return;
                        foreach (var x in new[] { "RUS", "GBR", "GER", "FRA", "USA" }) Join(g, war, x, 'A');
                        Units(g, "JAP", "Port Arthur", UnitType.Inf, 3);
                        Units(g, "RUS", "Port Arthur", UnitType.Inf, 2);
                        Units(g, "GBR", "Weihaiwei", UnitType.Inf, 2);
                        Units(g, "USA", "Weihaiwei", UnitType.Inf, 1);
                        Units(g, "GER", "Tsingtao", UnitType.Inf, 1);
                        Units(g, "FRA", "Tsingtao", UnitType.Inf, 1);
                        WarSupport(g, "CHI", 20);
                        Pop(g, "CHI", Ideology.Nat, 8);
                    }),
                    O("Crush the Boxers", "−10 stability; the powers are grateful, the Boxers' sympathisers are not", 1, (g, t) =>
                    {
                        Flag(g, "boxers");
                        Stability(g, "CHI", -10);
                        foreach (var x in new[] { "JAP", "RUS", "GBR", "GER", "FRA", "USA" }) Rel(g, "CHI", x, 15);
                    }),
                },
            });
            L.Add(new EventDef
            {
                Id = "southeast_mutual_protection", Title = "Southeast Mutual Protection", Pic = "diplomacy", Who = new[] { "CHI" }, FromY = 1900, FromM = 7, UntilY = 1901,
                Trigger = (g, t) => WarNamed(g, "Boxer Rebellion") != null,
                Desc = "Li Hongzhang in Canton, Zhang Zhidong in Wuchang and Liu Kunyi in Nanking have agreed with the foreign consuls to ignore the declaration of war: the Yangtze valley and the south will keep the peace if the powers keep their troops out.",
                Options =
                {
                    O("Let the viceroys keep the south at peace", "The war stays in the north: +5 stability, −15 war support for a year and a half", 10, (g, t) =>
                    {
                        AddModifier(g, "CHI", "mutual_protection", "Southeast Mutual Protection", 18, new Mods { Stability = 5, WarSupport = -15 });
                        Rel(g, "CHI", "GBR", 10);
                    }),
                    O("Order every province to fight", "+10 war support, −10 stability", 1, (g, t) => { WarSupport(g, "CHI", 10); Stability(g, "CHI", -10); }),
                },
            });
            L.Add(new EventDef
            {
                Id = "russia_occupies_manchuria", Title = "Russia Invades Manchuria", Pic = "war", Who = new[] { "RUS" }, FromY = 1900, FromM = 7, UntilY = 1901, News = true,
                Trigger = (g, t) => { var w = WarNamed(g, "Boxer Rebellion"); return w != null && InWar(w, "RUS"); },
                Desc = "Boxers have attacked the Chinese Eastern Railway and Chinese guns have shelled Blagoveshchensk across the Amur. The Priamur command proposes to take all Manchuria — and keep it.",
                Options =
                {
                    O("Occupy Manchuria", "Russian columns advance along the railway from the Amur, the Ussuri and Port Arthur", 10, (g, t) =>
                    {
                        Units(g, "RUS", "Blagoveshchensk", UnitType.Inf, 2);
                        Units(g, "RUS", "Khabarovsk", UnitType.Inf, 1);
                        Units(g, "RUS", "Vladivostok", UnitType.Inf, 1);
                        Units(g, "RUS", "Blagoveshchensk", UnitType.Cav, 1);
                        Flag(g, "russia_in_manchuria");
                        Rel(g, "RUS", "JAP", -15);
                    }),
                    O("Guard the railway only", null, 1, (g, t) => Units(g, "RUS", "Port Arthur", UnitType.Inf, 1)),
                },
            });
            L.Add(new EventDef
            {
                Id = "boxer_protocol", Manual = true, Title = "The Boxer Protocol", Pic = "peace", Who = new[] { "CHI" },
                Desc = "The legations are relieved and the court has fled to Xi'an. The powers impose their terms: an indemnity of 450 million taels over thirty-nine years, the Taku forts razed, foreign garrisons from Peking to the sea, and the execution of the princes who led the Boxers.",
                Options = { O("Sign the protocol", "Indemnity payments for 39 years; −10 stability", 10, (g, t) => BoxerProtocol(g)) },
            });
            L.Add(new EventDef
            {
                Id = "new_policies", Title = "The New Policies", Pic = "politics", Who = new[] { "CHI" }, FromY = 1901, FromM = 1, UntilY = 1903,
                Trigger = (g, t) => g.Nations["CHI"].Gov == Gov.AbsoluteMonarchy,
                Desc = "From exile in Xi'an the Empress Dowager calls for proposals to reform the state: modern schools, a new army, ministries on the Western model, chambers of commerce, railways. Many of the measures she crushed in 1898 now return as policy.",
                Options =
                {
                    O("Begin the New Policies", "+15% research and +50 political power for ten years of reform, −3 stability", 10, (g, t) =>
                    {
                        AddModifier(g, "CHI", "new_policies", "The New Policies", 120, new Mods { Research = 0.15, Stability = -3 });
                        Pp(g, "CHI", 50);
                        Pop(g, "CHI", Ideology.Lib, 5);
                    }),
                    O("Hold to the old ways", "+5 stability, −10% research for five years", 1, (g, t) => { Stability(g, "CHI", 5); AddModifier(g, "CHI", "old_ways", "The Old Ways", 60, new Mods { Research = -0.1 }); }),
                },
            });

            // ================================================================ 1902–1905: Manchuria and the Russo-Japanese War
            L.Add(new EventDef
            {
                Id = "anglo_japanese_alliance", Title = "The Anglo-Japanese Alliance", Pic = "diplomacy", Who = new[] { "GBR" }, FromY = 1902, News = true,
                Trigger = (g, t) => Exists(g, "JAP") && g.Nations["JAP"].Faction == null,
                Desc = "Britain ends its splendid isolation: an alliance with Japan to hold Russia in check in Manchuria and Korea, each to fight if the other faces two enemies.",
                Options =
                {
                    O("Sign the alliance", null, 10, (g, t) => CreateFaction(g, "GBR", "Anglo-Japanese Alliance", new[] { "GBR", "JAP" }, "#c8374a")),
                    O("Keep our hands free", null, 1, (g, t) => Rel(g, "GBR", "JAP", -10)),
                },
            });
            L.Add(new EventDef
            {
                Id = "manchuria_evacuation", Title = "The Evacuation of Manchuria", Pic = "diplomacy", Who = new[] { "RUS" }, FromY = 1903, FromM = 4, UntilY = 1904,
                Trigger = (g, t) => g.GetFlag("russia_in_manchuria") > 0 && In(g, Manchuria).Any(id => g.Provinces[id].Controller == "RUS"),
                Desc = "By the convention of 1902 Russia promised to leave Manchuria in three stages. The second is due. Bezobrazov's circle says the Tsar's troops should stay — and the timber concessions on the Yalu need guarding.",
                Options =
                {
                    O("Stay in Manchuria", "Japan and Britain take it as a provocation", 10, (g, t) => { Rel(g, "RUS", "JAP", -20); Rel(g, "RUS", "GBR", -10); WarSupport(g, "JAP", 10); }),
                    O("Withdraw as promised", "Manchuria returns to Chinese control", 1, (g, t) => { EndOccupation(g, In(g, Manchuria)); g.Flags.Remove("russia_in_manchuria"); Rel(g, "RUS", "JAP", 15); Rel(g, "RUS", "CHI", 20); }),
                },
            });
            L.Add(new EventDef
            {
                Id = "younghusband", Title = "The Younghusband Expedition", Pic = "war", Who = new[] { "GBR" }, FromY = 1903, FromM = 12, UntilY = 1905, News = true,
                Trigger = (g, t) => Owns(g, "CHI", "Lhasa"),
                Desc = "Lord Curzon fears Russian agents at the Dalai Lama's court. Colonel Younghusband proposes to march to Lhasa and force a treaty — over the heads of the Qing amban.",
                Options =
                {
                    O("March to Lhasa", "−$1 million; a trade treaty with Tibet; China protests", 10, (g, t) => { Money(g, "GBR", -1e6); Rel(g, "GBR", "CHI", -10); Stability(g, "CHI", -3); Flag(g, "lhasa_convention"); }),
                    O("Leave Tibet alone", null, 1, null),
                },
            });
            L.Add(new EventDef
            {
                Id = "russo_japanese_war", Title = "War over Manchuria", Pic = "war", Who = new[] { "JAP" }, FromY = 1904, FromM = 2, UntilY = 1906, News = true,
                Trigger = (g, t) => Owns(g, "RUS", "Port Arthur") && !Q.IsAtWar(g, "JAP") && Exists(g, "KOR"),
                Desc = "Russia will not leave Manchuria and eyes Korea. The Navy proposes a surprise torpedo attack on the Russian squadron at Port Arthur, before the Trans-Siberian Railway can bring reinforcements. China will stay neutral while two empires fight on its soil.",
                Options =
                {
                    O("Attack Port Arthur!", "War with Russia, fought in Korea and Manchuria. Take Port Arthur to win.", 10, (g, t) =>
                    {
                        DeclareWar(g, "JAP", "RUS", new WarOptions { Name = "Russo-Japanese War", Isolated = true, Goal = new WarGoal { Provinces = { P(g, "Port Arthur") }, EventOnWin = "treaty_of_portsmouth", EventTag = "RUS", MediateAfter = 18 } });
                        Access(g, "JAP", "KOR"); Access(g, "JAP", "CHI"); Access(g, "RUS", "CHI");
                        Units(g, "JAP", "Fusan", UnitType.Inf, 3);
                        Units(g, "JAP", "Seoul", UnitType.Inf, 2);
                        Units(g, "JAP", "Seoul", UnitType.Art, 1);
                        Units(g, "RUS", "Port Arthur", UnitType.Inf, 1);
                        Units(g, "RUS", "Mukden", UnitType.Inf, 3);
                        WarSupport(g, "JAP", 20);
                    }),
                    O("Negotiate a settlement", "−10 stability", 1, (g, t) => { Stability(g, "JAP", -10); Rel(g, "JAP", "RUS", 20); }),
                },
            });
            L.Add(new EventDef
            {
                Id = "trans_siberian", Title = "Reinforcements on the Trans-Siberian", Pic = "war", Who = new[] { "RUS" }, Scope = EventScope.Repeat, Cooldown = 3,
                FromY = 1904, FromM = 5, UntilY = 1905, UntilM = 9,
                Trigger = (g, t) => { var w = WarNamed(g, "Russo-Japanese War"); return w != null && InWar(w, "RUS"); },
                Desc = "Another Siberian army corps has crossed Lake Baikal and reached Harbin by the single-track railway.",
                Options = { O("Send them to the front", "Two divisions arrive in Manchuria", 10, (g, t) => Units(g, "RUS", Controls(g, "RUS", "Harbin") || Owns(g, "CHI", "Harbin") ? "Harbin" : "Khabarovsk", UnitType.Inf, 2)) },
            });
            L.Add(new EventDef
            {
                Id = "tsushima", Title = "The Battle of Tsushima", Pic = "navy", Who = new[] { "JAP" }, FromY = 1905, FromM = 5, UntilY = 1905, News = true,
                Trigger = (g, t) => WarNamed(g, "Russo-Japanese War") != null,
                Desc = "After sailing halfway round the world, Russia's Baltic Fleet has met Admiral Tōgō in the Tsushima Strait.",
                Options = { O("“The fate of the Empire depends on this battle”", "The Russian battle fleet is destroyed", 10, (g, t) => { Naval.RemoveShips(g, "RUS", ShipType.BB, 4); Stability(g, "RUS", -10); WarSupport(g, "JAP", 10); }) },
            });
            L.Add(new EventDef
            {
                Id = "treaty_of_portsmouth", Manual = true, Title = "Treaty of Portsmouth", Pic = "peace", Who = new[] { "RUS" },
                Desc = "President Roosevelt offers to mediate. Japan demands Port Arthur and the southern Manchurian railway, the south of Sakhalin and a free hand in Korea. Manchuria itself returns to China — on paper.",
                Options =
                {
                    O("Accept American mediation", "Japan gains Port Arthur and southern Sakhalin; Korea becomes a Japanese protectorate", 10, (g, t) =>
                    {
                        EndWar(g, WarNamed(g, "Russo-Japanese War"));
                        Transfer(g, new[] { "Port Arthur", "Korsakov" }, "JAP");
                        EndOccupation(g, In(g, Manchuria));
                        g.Flags.Remove("russia_in_manchuria");
                        RevokeAccess(g, "JAP", "CHI"); RevokeAccess(g, "RUS", "CHI");
                        Subject(g, "KOR", "JAP", SubjectKind.Protectorate);
                        Flag(g, "korea_protectorate");
                        // the South Manchuria Railway zone: Japan's foothold for 1931
                        Claim(g, "JAP", new[] { "Mukden", "Liaoyang", "Changchun", "Antung", "Newchwang" });
                        Stability(g, "RUS", -15); WarSupport(g, "RUS", -15); Pop(g, "RUS", Ideology.Soc, 8);
                        Stability(g, "JAP", 10);
                        Pop(g, "CHI", Ideology.Nat, 5);
                    }),
                },
            });
            L.Add(new EventDef
            {
                Id = "revolution_1905", Title = "Bloody Sunday", Pic = "revolution", Who = new[] { "RUS" }, FromY = 1905, FromM = 1, UntilY = 1906, News = true,
                Trigger = (g, t) => g.Nations["RUS"].Gov == Gov.AbsoluteMonarchy && (Q.IsAtWar(g, "RUS") || g.Nations["RUS"].Stability < 45),
                Desc = "Troops fire on a procession of workers petitioning the Tsar. Strikes spread across the empire, the Trans-Siberian stalls and the soldiers coming home from Manchuria mutiny.",
                Options =
                {
                    O("Grant the October Manifesto", "Russia becomes a constitutional monarchy with a Duma", 10, (g, t) => { SetGov(g, "RUS", Gov.ConstitutionalMonarchy); Stability(g, "RUS", 5); }),
                    O("Repress the revolution", "−10 stability, socialists grow", 1, (g, t) => { Stability(g, "RUS", -10); Pop(g, "RUS", Ideology.Soc, 8); }),
                },
            });

            // ================================================================ 1905–1911: reform, revolutionaries, the last emperor
            L.Add(new EventDef
            {
                Id = "tongmenghui", Title = "The Revolutionary Alliance", Pic = "revolution", Who = new[] { "CHI" }, FromY = 1905, FromM = 8, UntilY = 1911, News = true,
                Trigger = (g, t) => g.Nations["CHI"].Gov == Gov.AbsoluteMonarchy,
                Desc = "In Tokyo, Sun Yat-sen's Revive China Society, Huang Xing's Hunanese and the Zhejiang Restoration Society unite as the Tongmenghui: \"Expel the Manchus, restore China, establish a republic, equalise land rights.\" Thousands of Chinese students in Japan take the oath.",
                Options = { O("The court takes note", "Nationalists and liberals grow; risings will follow", 10, (g, t) => { Flag(g, "tongmenghui"); Pop(g, "CHI", Ideology.Nat, 5); Pop(g, "CHI", Ideology.Lib, 3); Stability(g, "CHI", -2); }) },
            });
            L.Add(new EventDef
            {
                Id = "examinations_abolished", Title = "The End of the Examinations", Pic = "science", Who = new[] { "CHI" }, FromY = 1905, FromM = 9, UntilY = 1907,
                Trigger = (g, t) => g.Nations["CHI"].Gov == Gov.AbsoluteMonarchy,
                Desc = "For thirteen centuries the civil service examinations on the Confucian classics have chosen the empire's officials. Yuan Shikai and Zhang Zhidong urge the throne to abolish them for modern schools.",
                Options =
                {
                    O("Abolish the examinations", "+10% research for good; −5 stability as the old gentry loses its path to office", 10, (g, t) =>
                    {
                        AddModifier(g, "CHI", "modern_schools", "Modern Schools", 600, new Mods { Research = 0.1 });
                        Stability(g, "CHI", -5); Pop(g, "CHI", Ideology.Lib, 5); Pop(g, "CHI", Ideology.Con, -5);
                    }),
                    O("Keep the examinations", "+3 stability, −5% research for ten years", 1, (g, t) => { Stability(g, "CHI", 3); AddModifier(g, "CHI", "examinations", "The Examinations", 120, new Mods { Research = -0.05 }); }),
                },
            });
            L.Add(new EventDef
            {
                Id = "new_army", Title = "The New Army", Pic = "war", Who = new[] { "CHI" }, FromY = 1906, FromM = 1, UntilY = 1908,
                Trigger = (g, t) => g.Nations["CHI"].Gov == Gov.AbsoluteMonarchy,
                Desc = "Yuan Shikai's six Beiyang divisions drill on the German model. The Commission for Army Reorganisation proposes thirty-six divisions of the New Army, one or two in every province, officered by graduates of the military academies — many of them trained in Japan, where revolution is in the air.",
                Options =
                {
                    O("Raise thirty-six divisions", "−$15 million; six divisions now and wider conscription; their officers read revolutionary pamphlets", 10, (g, t) =>
                    {
                        Money(g, "CHI", -15e6);
                        g.Nations["CHI"].Laws[LawCategory.Conscription] = "extensive";
                        Units(g, "CHI", "Paoting", UnitType.Inf, 2); Units(g, "CHI", "Tientsin", UnitType.Inf, 1);
                        Units(g, "CHI", "Wuchang", UnitType.Inf, 1); Units(g, "CHI", "Nanking", UnitType.Inf, 1); Units(g, "CHI", "Canton", UnitType.Inf, 1);
                        AddModifier(g, "CHI", "new_army", "The New Army", 120, new Mods { Atk = 0.05, Def = 0.05 });
                        Cache.TouchMods(g);
                    }),
                    O("Keep the old armies", "+2 stability", 1, (g, t) => Stability(g, "CHI", 2)),
                },
            });
            L.Add(new EventDef
            {
                Id = "constitution_preparation", Title = "Preparing for a Constitution", Pic = "politics", Who = new[] { "CHI" }, FromY = 1906, FromM = 9, UntilY = 1908,
                Trigger = (g, t) => g.Nations["CHI"].Gov == Gov.AbsoluteMonarchy,
                Desc = "The commissioners sent to study the constitutions of Japan and the West have returned. Japan's victory over Russia, they say, was a victory of a constitution over autocracy. The throne may announce that it is preparing a constitution.",
                Options =
                {
                    O("Announce preparations for a constitution", "Liberals grow; +3 stability", 10, (g, t) => { Flag(g, "constitution_prep"); Pop(g, "CHI", Ideology.Lib, 8); Stability(g, "CHI", 3); }),
                    O("The Son of Heaven rules alone", "−5 stability, nationalists grow", 1, (g, t) => { Stability(g, "CHI", -5); Pop(g, "CHI", Ideology.Nat, 5); }),
                },
            });
            L.Add(new EventDef
            {
                Id = "revolutionary_rising", Title = "A Revolutionary Rising", Pic = "revolution", Who = new[] { "CHI" }, Scope = EventScope.Repeat, Cooldown = 9, Chance = 0.35,
                FromY = 1906, FromM = 12, UntilY = 1911, UntilM = 9,
                Trigger = (g, t) => g.GetFlag("tongmenghui") > 0 && g.Nations["CHI"].Gov != Gov.Republic,
                Desc = "Tongmenghui revolutionaries, secret-society men and mutinous soldiers have risen in the south — at Pingxiang, at Huanggang, at Zhennanguan on the Tonkin border. Each rising is crushed within days, and each makes martyrs.",
                Options =
                {
                    O("Crush it", "−2 stability; the revolutionaries gain sympathisers", 10, (g, t) => { Stability(g, "CHI", -2); Pop(g, "CHI", Ideology.Nat, 2); Flag(g, "risings", g.GetFlag("risings") + 1); }),
                    O("Promise reform", "−20 political power; liberals grow", 1, (g, t) => { Pp(g, "CHI", -20); Pop(g, "CHI", Ideology.Lib, 3); }),
                },
            });
            L.Add(new EventDef
            {
                Id = "three_eastern_provinces", Title = "The Three Eastern Provinces", Pic = "politics", Who = new[] { "CHI" }, FromY = 1907, FromM = 4, UntilY = 1909,
                Trigger = (g, t) => Owns(g, "CHI", "Mukden"),
                Desc = "Manchuria, the dynasty's homeland, has been closed to Chinese settlement for two centuries. With Russia and Japan dividing it into spheres, the court makes it three provinces under a viceroy and opens it to millions of settlers from Shandong and Zhili.",
                Options =
                {
                    O("Create the three provinces", "Development rises in Mukden, Kirin, Tsitsihar and Harbin", 10, (g, t) =>
                    {
                        foreach (var nm in new[] { "Mukden", "Kirin", "Tsitsihar", "Harbin" }) { var p = g.Provinces[P(g, nm)]; p.Dev = Math.Min(10, p.Dev + 1); }
                        Stability(g, "CHI", 2);
                    }),
                },
            });
            L.Add(new EventDef
            {
                Id = "constitution_outline", Title = "The Outline of the Imperial Constitution", Pic = "politics", Who = new[] { "CHI" }, FromY = 1908, FromM = 8, UntilY = 1909,
                Trigger = (g, t) => g.GetFlag("constitution_prep") > 0 && g.Nations["CHI"].Gov == Gov.AbsoluteMonarchy,
                Desc = "Modelled on the Meiji constitution, the Outline promises a parliament after nine years of preparation — and keeps every power in the emperor's hands.",
                Options = { O("Proclaim the Outline", "Liberals grow; +2 stability", 10, (g, t) => { Pop(g, "CHI", Ideology.Lib, 4); Stability(g, "CHI", 2); Flag(g, "constitution_outline"); }) },
            });
            L.Add(new EventDef
            {
                Id = "deaths_at_court", Title = "Two Deaths in the Forbidden City", Pic = "crown", Who = new[] { "CHI" }, FromY = 1908, FromM = 11, UntilY = 1909, News = true,
                Trigger = (g, t) => g.Nations["CHI"].Gov == Gov.AbsoluteMonarchy,
                Desc = "The Guangxu Emperor, a prisoner since 1898, has died — and the Empress Dowager Cixi the next day. The new emperor, Puyi, is two years old. His father, Prince Chun, becomes regent.",
                Options = { O("Enthrone the Xuantong Emperor", "−8 stability", 10, (g, t) => { Stability(g, "CHI", -8); Flag(g, "puyi"); }) },
            });
            L.Add(new EventDef
            {
                Id = "yuan_dismissed", Title = "Yuan Shikai Dismissed", Pic = "politics", Who = new[] { "CHI" }, FromY = 1909, FromM = 1, UntilY = 1910,
                Trigger = (g, t) => g.GetFlag("puyi") > 0,
                Desc = "The regent hates Yuan Shikai, who betrayed the Guangxu Emperor's reformers in 1898. He can send the general home \"to cure his foot ailment\" — though the Beiyang Army's officers remain Yuan's men.",
                Options =
                {
                    O("Send Yuan home", "−3 stability; the Beiyang generals wait", 10, (g, t) => { Stability(g, "CHI", -3); Flag(g, "yuan_dismissed"); }),
                    O("Keep Yuan in office", "+2 stability, the Manchu princes resent it", 1, (g, t) => Stability(g, "CHI", 2)),
                },
            });
            L.Add(new EventDef
            {
                Id = "provincial_assemblies", Title = "The Provincial Assemblies", Pic = "politics", Who = new[] { "CHI" }, FromY = 1909, FromM = 10, UntilY = 1910,
                Trigger = (g, t) => g.Nations["CHI"].Gov == Gov.AbsoluteMonarchy,
                Desc = "Elected by a narrow franchise of gentry and merchants, the provincial assemblies meet for the first time — and at once petition for a parliament without delay.",
                Options = { O("Convene the assemblies", "Liberals grow; −3 stability", 10, (g, t) => { Pop(g, "CHI", Ideology.Lib, 5); Stability(g, "CHI", -3); }) },
            });
            L.Add(new EventDef
            {
                Id = "lhasa_1910", Title = "Zhao Erfeng Enters Lhasa", Pic = "war", Who = new[] { "CHI" }, FromY = 1910, FromM = 2, UntilY = 1911,
                Trigger = (g, t) => Owns(g, "CHI", "Lhasa"),
                Desc = "Zhao Erfeng, \"the Butcher of Kham\", has broken the monasteries of eastern Tibet and sends his Sichuan troops into Lhasa. The 13th Dalai Lama flees to British India.",
                Options =
                {
                    O("Occupy Lhasa", "A division in Lhasa; Britain protests", 10, (g, t) => { Units(g, "CHI", "Lhasa", UnitType.Inf, 1); Rel(g, "CHI", "GBR", -5); Flag(g, "dalai_lama_exile"); }),
                    O("Leave Tibet to the Dalai Lama", null, 1, (g, t) => Flag(g, "tibet_autonomy")),
                },
            });
            L.Add(new EventDef
            {
                Id = "national_assembly", Title = "The National Assembly", Pic = "politics", Who = new[] { "CHI" }, FromY = 1910, FromM = 10, UntilY = 1911,
                Trigger = (g, t) => g.Nations["CHI"].Gov == Gov.AbsoluteMonarchy,
                Desc = "Half its members appointed by the throne, half chosen by the provincial assemblies, the Zizhengyuan meets in Peking — and joins the call for a cabinet responsible to a parliament.",
                Options = { O("Open the assembly", "Liberals grow; −2 stability", 10, (g, t) => { Pop(g, "CHI", Ideology.Lib, 5); Stability(g, "CHI", -2); }) },
            });
            L.Add(new EventDef
            {
                Id = "royal_cabinet", Title = "The Princes' Cabinet", Pic = "politics", Who = new[] { "CHI" }, FromY = 1911, FromM = 5, UntilY = 1911,
                Trigger = (g, t) => g.Nations["CHI"].Gov == Gov.AbsoluteMonarchy,
                Desc = "The promised cabinet is announced: nine of its thirteen ministers are Manchus, five of them imperial princes, with Prince Qing at its head. The constitutionalists, the dynasty's last friends among the Han gentry, feel betrayed.",
                Options =
                {
                    O("Appoint Prince Qing's cabinet", "−6 stability; nationalists grow", 10, (g, t) => { Stability(g, "CHI", -6); Pop(g, "CHI", Ideology.Nat, 8); Flag(g, "royal_cabinet"); }),
                    O("A cabinet of all talents", "+3 stability; liberals grow", 1, (g, t) => { Stability(g, "CHI", 3); Pop(g, "CHI", Ideology.Lib, 5); Flag(g, "talents_cabinet"); }),
                },
            });
            L.Add(new EventDef
            {
                Id = "railway_protection", Title = "The Railway Protection Movement", Pic = "revolution", Who = new[] { "CHI" }, FromY = 1911, FromM = 6, UntilY = 1911,
                Trigger = (g, t) => g.GetFlag("royal_cabinet") > 0,
                Desc = "To raise a foreign loan, Sheng Xuanhuai would nationalise the Hankow–Canton and Sichuan–Hankow railways — wiping out the gentry and merchant shareholders of Sichuan. Chengdu is in uproar; the viceroy's troops fire on the crowd.",
                Options =
                {
                    O("Nationalise the trunk lines", "+$30 million from the foreign banks; −8 stability; Sichuan rises", 10, (g, t) =>
                    {
                        Money(g, "CHI", 30e6); g.Nations["CHI"].Debt += 30e6 * Economy.Cpi(g);
                        Stability(g, "CHI", -8); Devastate(g, "Chengtu", 0.05, 2000); Flag(g, "railway_protection");
                    }),
                    O("Leave the railways to the provinces", "+3 stability", 1, (g, t) => Stability(g, "CHI", 3)),
                },
            });

            // ================================================================ 1911–1916: the revolution and Yuan Shikai
            L.Add(new EventDef
            {
                Id = "wuchang_uprising", Title = "The Wuchang Uprising", Pic = "revolution", Who = new[] { "CHI" }, FromY = 1911, FromM = 10, UntilY = 1914, News = true,
                Trigger = (g, t) => g.Nations["CHI"].Gov != Gov.Republic && !Exists(g, "KMT") && (g.GetFlag("railway_protection") > 0 || g.GetFlag("royal_cabinet") > 0 || g.GetFlag("risings") >= 3 || g.Nations["CHI"].Stability < 35),
                Desc = "A bomb went off by accident in a revolutionary hideout in Hankow; the police found the membership lists. To save their own necks, the soldiers of the New Army's Eighth Division have mutinied and taken Wuchang. Colonel Li Yuanhong, found hiding under a bed, has been made their commander. The Hubei Military Government proclaims the Republic — and the provinces are listening.",
                Options =
                {
                    O("Recall Yuan Shikai", "Civil war with the revolutionaries; Yuan returns to command the Beiyang Army", 10, (g, t) => { Xinhai(g); Flag(g, "yuan_recalled"); }),
                    O("Send the Manchu generals", "Civil war with the revolutionaries; −5 stability", 1, (g, t) => { Xinhai(g); Stability(g, "CHI", -5); }),
                },
            });
            L.Add(new EventDef
            {
                Id = "provinces_secede", Title = "The Provinces Declare Independence", Pic = "revolution", Who = new[] { "KMT" }, FromY = 1911, FromM = 11, UntilY = 1912, News = true,
                Trigger = (g, t) => g.GetFlag("xinhai") > 0 && g.Now - g.GetFlag("xinhai") >= 1 && WarNamed(g, "Xinhai Revolution") != null,
                Desc = "Changsha, Xi'an, Taiyuan, Kunming, Shanghai, Hangchow, Canton, Foochow, Guilin, Chengdu: one province after another declares for the Republic, its New Army officers and assembly men taking power together. In six weeks fifteen provinces have left the empire.",
                Options =
                {
                    O("Long live the Republic!", "Fifteen provinces and their garrisons join the revolution", 10, (g, t) =>
                    {
                        Rises(g, "KMT", In(g, "Hunan", "Shaanxi", "Jiangxi", "Shanxi", "Yunnan", "Guizhou", "Zhejiang", "Guangxi", "Anhui", "Fujian", "Guangdong", "Sichuan"), "CHI");
                        Rises(g, "KMT", Named(g, "Shanghai", "Soochow", "Changchow", "Chinkiang", "Taitsang", "Nantung", "Kiaochow"), "CHI");
                        WarSupport(g, "KMT", 15);
                    }),
                },
            });
            L.Add(new EventDef
            {
                Id = "mongolia_independence", Title = "Outer Mongolia Breaks Away", Pic = "revolution", Who = new[] { "CHI" }, FromY = 1911, FromM = 12, UntilY = 1913, News = true,
                Trigger = (g, t) => g.GetFlag("xinhai") > 0 && Owns(g, "CHI", "Urga"),
                Desc = "With Russian encouragement, the Khalkha princes have expelled the Qing amban and enthroned the Jebtsundamba Khutughtu as Bogd Khan of an independent Mongolia.",
                Options = { O("We cannot prevent it", "Outer Mongolia becomes independent", 10, (g, t) => { Release(g, "MON", "CHI"); Units(g, "MON", "Urga", UnitType.Cav, 1); Rel(g, "MON", "RUS", 40); }) },
            });
            L.Add(new EventDef
            {
                Id = "nanking_falls_1911", Title = "Nanking Falls to the Republic", Pic = "war", Who = new[] { "KMT" }, FromY = 1911, FromM = 12, UntilY = 1912,
                Trigger = (g, t) => WarNamed(g, "Xinhai Revolution") != null && Owns(g, "CHI", "Nanking") && g.Now - g.GetFlag("xinhai") >= 1,
                Desc = "The Jiangsu–Zhejiang army has stormed Purple Mountain; Zhang Xun's pigtailed troops abandon Nanking, the old Ming capital.",
                Options = { O("Make Nanking the capital of the Republic", null, 10, (g, t) => { Rises(g, "KMT", Named(g, "Nanking"), "CHI"); Capital(g, "KMT", "Nanking"); }) },
            });
            L.Add(new EventDef
            {
                Id = "provisional_government", Title = "The Provisional Government", Pic = "politics", Who = new[] { "KMT" }, FromY = 1912, FromM = 1, UntilY = 1912, News = true,
                Trigger = (g, t) => WarNamed(g, "Xinhai Revolution") != null,
                Desc = "Delegates of seventeen provinces have elected Sun Yat-sen, just back from America, provisional president. On the first day of 1912 he takes the oath at Nanking. The Republic of China exists — though Peking does not recognise it.",
                Options = { O("Proclaim the Republic of China", "+15 war support", 10, (g, t) => { Rename(g, "KMT", "Provisional Government of China"); Capital(g, "KMT", "Nanking"); WarSupport(g, "KMT", 15); }) },
            });
            L.Add(new EventDef
            {
                Id = "abdication", Title = "The Edict of Abdication", Pic = "crown", Who = new[] { "CHI" }, FromY = 1912, FromM = 2, UntilY = 1914, News = true,
                Trigger = (g, t) => WarNamed(g, "Xinhai Revolution") != null && Exists(g, "KMT") && Count(g, "KMT") >= 40,
                Desc = "Yuan Shikai has made his bargain with Nanking: the presidency of the Republic for himself, if he delivers the abdication. The Empress Dowager Longyu weeps as she seals the edict. Puyi will keep his title, his palace and a pension of four million taels a year. Sun Yat-sen will resign in Yuan's favour; the southern provinces will keep their own armies.",
                Options =
                {
                    O("Abdicate", "The Qing becomes the Republic of China under Yuan Shikai; the south keeps its autonomy in an uneasy union", 10, (g, t) => Abdication(g)),
                    O("Fight on for the dynasty", "+10 war support, −15 stability", 1, (g, t) => { WarSupport(g, "CHI", 10); Stability(g, "CHI", -15); }),
                },
            });
            L.Add(new EventDef
            {
                Id = "tibet_independence", Title = "Tibet Expels the Chinese", Pic = "revolution", Who = new[] { "CHI" }, FromY = 1912, FromM = 6, UntilY = 1914, News = true,
                Trigger = (g, t) => g.GetFlag("abdication") > 0 && Owns(g, "CHI", "Lhasa"),
                Desc = "The Qing garrison of Lhasa has mutinied and been besieged by Tibetan militia. The 13th Dalai Lama returns from India and declares that the relationship of priest and patron with the emperors has ended with the dynasty.",
                Options = { O("Tibet goes its own way", "Tibet becomes independent", 10, (g, t) => { Release(g, "TIB", "CHI"); Units(g, "TIB", "Lhasa", UnitType.Inf, 1); Rel(g, "TIB", "GBR", 30); }) },
            });
            L.Add(new EventDef
            {
                Id = "song_jiaoren", Title = "Song Jiaoren Assassinated", Pic = "revolution", Who = new[] { "KMT" }, FromY = 1913, FromM = 3, UntilY = 1913, News = true,
                Trigger = (g, t) => g.Nations["KMT"].Overlord == "CHI",
                Desc = "The Kuomintang has won the first parliamentary elections and Song Jiaoren, its architect, was to be prime minister. At Shanghai station a gunman has shot him. The trail leads to the premier's office — and to Yuan Shikai.",
                Options = { O("The Kuomintang will not forget", "+15 war support; relations with Peking sour", 10, (g, t) => { WarSupport(g, "KMT", 15); Rel(g, "KMT", "CHI", -20); Stability(g, "CHI", -3); }) },
            });
            L.Add(new EventDef
            {
                Id = "reorganisation_loan", Title = "The Reorganisation Loan", Pic = "economy", Who = new[] { "CHI" }, FromY = 1913, FromM = 4, UntilY = 1914,
                Trigger = (g, t) => g.Nations["CHI"].Gov == Gov.Republic,
                Desc = "A consortium of British, French, German, Russian and Japanese banks offers £25 million, secured on the salt tax and supervised by foreign inspectors. Parliament has not approved it.",
                Options =
                {
                    O("Sign the loan", "+$120 million (and the debt); the powers back Yuan; the Kuomintang is outraged", 10, (g, t) =>
                    {
                        Money(g, "CHI", 120e6); g.Nations["CHI"].Debt += 120e6 * Economy.Cpi(g);
                        foreach (var x in new[] { "GBR", "FRA", "RUS", "JAP", "GER" }) Rel(g, "CHI", x, 5);
                        WarSupport(g, "KMT", 5);
                    }),
                    O("Refuse foreign control of the salt tax", "+5 stability", 1, (g, t) => Stability(g, "CHI", 5)),
                },
            });
            L.Add(new EventDef
            {
                Id = "second_revolution", Title = "The Second Revolution", Pic = "war", Who = new[] { "KMT" }, FromY = 1913, FromM = 7, UntilY = 1915, News = true,
                Trigger = (g, t) => g.Nations["KMT"].Overlord == "CHI" && g.GetFlag("abdication") > 0,
                Desc = "Yuan Shikai has dismissed the Kuomintang governors of Jiangxi, Guangdong and Anhui. Li Liejun has raised the standard of revolt at Hukou; Huang Xing holds Nanking. Sun Yat-sen calls for a punitive expedition against the president.",
                Options =
                {
                    O("Rise against Yuan Shikai", "War with the Beiyang government", 10, (g, t) =>
                    {
                        Free(g, "KMT");
                        DeclareWar(g, "KMT", "CHI", new WarOptions { Name = "Second Revolution", Isolated = true });
                        WarSupport(g, "KMT", 10);
                    }),
                    O("Accept Yuan's presidency", "−10 stability; the union holds", 1, (g, t) => Stability(g, "KMT", -10)),
                },
            });
            L.Add(new EventDef
            {
                Id = "second_revolution_crushed", Title = "The Second Revolution Crushed", Pic = "peace", Who = new[] { "CHI" }, FromY = 1913, FromM = 9, UntilY = 1915,
                Trigger = (g, t) =>
                {
                    var w = WarNamed(g, "Second Revolution");
                    return w != null && g.Player != "KMT" && g.Now - w.Started >= 2 && Diplomacy.WarScore(g, w) <= 10;
                },
                Desc = "The Beiyang divisions have taken Hukou, Nanking and Canton. Sun Yat-sen and Huang Xing have fled to Japan. Only in the far south do the Kuomintang's men hold out.",
                Options =
                {
                    O("Restore the Republic's authority", "The Kuomintang keeps only Guangdong", 10, (g, t) =>
                    {
                        var w = WarNamed(g, "Second Revolution");
                        var terms = new PeaceTerms();
                        var keep = new HashSet<int>(In(g, "Guangdong"));
                        foreach (var p in g.Provinces) if (p != null && p.Id > 0 && p.Owner == "KMT" && !keep.Contains(p.Id)) terms.Cede.Add((p.Id, "CHI"));
                        Diplomacy.EndWar(g, w, terms);
                        Stability(g, "KMT", -15);
                    }),
                },
            });
            L.Add(new EventDef
            {
                Id = "yuan_dictatorship", Title = "Parliament Dissolved", Pic = "politics", Who = new[] { "CHI" }, FromY = 1914, FromM = 1, UntilY = 1915,
                Trigger = (g, t) => g.GetFlag("abdication") > 0 && g.Nations["CHI"].Gov == Gov.Republic,
                Desc = "Elected president for five years, Yuan Shikai has outlawed the Kuomintang, expelled its members of parliament and dissolved what is left. A Constitutional Compact makes him president for life in all but name.",
                Options = { O("Rule by decree", "Liberals collapse; +5 stability, +30 political power", 10, (g, t) => { Pop(g, "CHI", Ideology.Lib, -10); Stability(g, "CHI", 5); Pp(g, "CHI", 30); }) },
            });
            L.Add(new EventDef
            {
                Id = "siege_of_tsingtao", Title = "War with Germany", Pic = "war", Who = new[] { "JAP" }, FromY = 1914, FromM = 8, UntilY = 1916, News = true,
                Trigger = (g, t) => Owns(g, "GER", "Tsingtao") && !Q.AtWar(g, "JAP", "GER"),
                Desc = "War has broken out in Europe. Britain asks for help against the German cruisers in the Pacific; the army sees a chance to take Tsingtao, Germany's Shandong railway and its islands in the South Seas — without asking China, whose territory the troops must cross.",
                Options =
                {
                    O("Declare war on Germany", "Japanese troops land in Shandong; take Tsingtao to win", 10, (g, t) =>
                    {
                        var war = DeclareWar(g, "JAP", "GER", new WarOptions { Name = "Siege of Tsingtao", Isolated = true, Goal = new WarGoal { Provinces = { P(g, "Tsingtao") }, EventOnWin = "tsingtao_falls", EventTag = "GER", MediateAfter = 6 } });
                        Join(g, war, "GBR", 'A');
                        Access(g, "JAP", "CHI");
                        Units(g, "JAP", "Laichow", UnitType.Inf, 2);
                        Units(g, "JAP", "Laichow", UnitType.Art, 1);
                        Units(g, "GBR", "Weihaiwei", UnitType.Inf, 1);
                        Rel(g, "JAP", "CHI", -10);
                    }),
                    O("Stay out of Europe's war", null, 1, null),
                },
            });
            L.Add(new EventDef
            {
                Id = "tsingtao_falls", Manual = true, Title = "Tsingtao Falls", Pic = "peace", Who = new[] { "GER" },
                Desc = "After a siege of two months the German garrison has blown up its guns and surrendered. Germany's empire in the Far East is gone: Japan takes Kiautschou and the islands north of the equator, the Australians New Guinea.",
                Options =
                {
                    O("Surrender", null, 10, (g, t) =>
                    {
                        EndWar(g, WarNamed(g, "Siege of Tsingtao"));
                        CedeIfOwned(g, new[] { "Tsingtao", "Koror", "Saipan" }, "GER", "JAP");
                        CedeIfOwned(g, new[] { "Madang", "Lae" }, "GER", "GBR");
                        RevokeAccess(g, "JAP", "CHI");
                        Claim(g, "JAP", new[] { "Tsinan", "Tsingchow", "Chefoo", "Kiaochow" });
                    }),
                },
            });
            L.Add(new EventDef
            {
                Id = "twenty_one_demands", Title = "The Twenty-One Demands", Pic = "diplomacy", Who = new[] { "CHI" }, FromY = 1915, FromM = 5, UntilY = 1916, News = true,
                Trigger = (g, t) => Exists(g, "JAP") && g.GetFlag("abdication") > 0,
                Desc = "Japan's minister has handed Yuan Shikai twenty-one demands in five groups: Germany's rights in Shandong, a ninety-nine-year lease of Port Arthur and the South Manchuria Railway, the Hanyeping iron works, no coastal concessions to other powers — and Japanese advisers in China's government and police. Now comes an ultimatum.",
                Options =
                {
                    O("Accept the ultimatum", "The first four groups: Japan's sphere in Shandong and Manchuria; −10 stability; 9 May becomes National Humiliation Day", 10, (g, t) =>
                    {
                        Claim(g, "JAP", new[] { "Mukden", "Liaoyang", "Changchun", "Antung", "Newchwang", "Kirin", "Tsinan", "Tsingchow" });
                        Stability(g, "CHI", -10); Pop(g, "CHI", Ideology.Nat, 10);
                        WarSupport(g, "KMT", 10);
                        Flag(g, "national_humiliation");
                    }),
                    O("Refuse and prepare to fight", "+20 war support; relations with Japan collapse", 1, (g, t) => { WarSupport(g, "CHI", 20); Rel(g, "CHI", "JAP", -40); }),
                },
            });
            L.Add(new EventDef
            {
                Id = "hongxian_emperor", Title = "The Hongxian Emperor", Pic = "crown", Who = new[] { "CHI" }, FromY = 1915, FromM = 12, UntilY = 1917, News = true,
                Trigger = (g, t) => g.GetFlag("abdication") > 0 && g.Nations["CHI"].Gov == Gov.Republic && g.GetFlag("hongxian") == 0,
                Desc = "A packed \"Representative Assembly\" has voted unanimously that Yuan Shikai should become emperor. His American adviser Goodnow writes that China is unready for a republic. Yuan's own generals are silent.",
                Options =
                {
                    O("Accept the throne", "Yuan becomes emperor of a new dynasty; −15 stability; Yunnan will rise", 10, (g, t) =>
                    {
                        SetGov(g, "CHI", Gov.AbsoluteMonarchy);
                        Rename(g, "CHI", "Empire of China");
                        Stability(g, "CHI", -15);
                        Flag(g, "hongxian");
                    }),
                    O("Refuse the throne", "+5 stability", 1, (g, t) => { Stability(g, "CHI", 5); Flag(g, "hongxian", -1); }),
                },
            });
            L.Add(new EventDef
            {
                Id = "national_protection_war", Title = "The National Protection War", Pic = "war", Who = new[] { "CHI" }, FromY = 1915, FromM = 12, UntilY = 1917, News = true,
                Trigger = (g, t) => g.GetFlag("hongxian") > 0 && WarNamed(g, "National Protection War") == null && !Exists(g, "YUN"),
                Desc = "Cai E has escaped from Peking disguised as a sick man and reached Kunming. With Tang Jiyao he declares Yunnan independent and marches the National Protection Army into Sichuan.",
                Options =
                {
                    O("Crush the rebels", "War with Yunnan and Guizhou", 10, (g, t) =>
                    {
                        if (!Rises(g, "YUN", In(g, "Yunnan", "Guizhou"), "CHI")) return;
                        Units(g, "YUN", "Kunming", UnitType.Inf, 3);
                        var war = DeclareWar(g, "YUN", "CHI", new WarOptions { Name = "National Protection War", Isolated = true });
                        // Yuan's own generals — Duan Qirui, Feng Guozhang — hold their armies back: the emperor's offensives stall
                        // (a computer-led Peking only)
                        g.Nations["CHI"].Flags["sitzkrieg"] = g.Now + 7;
                        if (war != null && Exists(g, "KMT") && g.Player != "KMT" && !Q.AtWar(g, "KMT", "CHI")) Join(g, war, "KMT", 'A');
                    }),
                },
            });
            L.Add(new EventDef
            {
                Id = "guangxi_rises", Title = "Guangxi Declares Independence", Pic = "war", Who = new[] { "CHI" }, FromY = 1916, FromM = 3, UntilY = 1917, News = true,
                Trigger = (g, t) => WarNamed(g, "National Protection War") != null && !Exists(g, "GXI"),
                Desc = "Lu Rongting, the old bandit who rules Guangxi, has joined the National Protection Army. Guangdong, Zhejiang, Shaanxi, Sichuan and Hunan waver.",
                Options =
                {
                    O("The south rises", "Guangxi joins the war against the emperor", 10, (g, t) =>
                    {
                        if (!Rises(g, "GXI", In(g, "Guangxi"), "CHI")) return;
                        Join(g, WarNamed(g, "National Protection War"), "GXI", 'A');
                        Stability(g, "CHI", -5);
                    }),
                },
            });
            L.Add(new EventDef
            {
                Id = "yuan_dies", Title = "The Death of Yuan Shikai", Pic = "politics", Who = new[] { "CHI" }, FromY = 1916, FromM = 6, UntilY = 1918, News = true,
                Trigger = (g, t) => g.GetFlag("hongxian") > 0 && g.GetFlag("warlord_era") == 0,
                Desc = "Abandoned by his generals, Yuan Shikai renounced the throne in March. Now he is dead of uraemia at fifty-six. Li Yuanhong becomes president, Duan Qirui premier — but the men who command the armies in the provinces answer to no one. The age of the warlords has begun.",
                Options =
                {
                    O("Restore the Republic", "The provinces' military governors go their own way: the warlord era", 10, (g, t) => WarlordEra(g)),
                },
            });

            // ================================================================ 1917–1928: warlords, May Fourth and the Northern Expedition
            L.Add(new EventDef
            {
                Id = "manchu_restoration", Title = "The Manchu Restoration", Pic = "crown", Who = new[] { "CHI" }, FromY = 1917, FromM = 7, UntilY = 1918,
                Trigger = (g, t) => g.GetFlag("warlord_era") > 0 && g.Nations["CHI"].Gov == Gov.Republic,
                Desc = "Invited to mediate between president and premier, General Zhang Xun has marched into Peking with his pigtailed army and restored Puyi to the throne. Duan Qirui's troops will end it in twelve days.",
                Options = { O("Twelve days of the Xuantong Emperor", "−5 stability", 10, (g, t) => Stability(g, "CHI", -5)) },
            });
            L.Add(new EventDef
            {
                Id = "china_enters_great_war", Title = "China Declares War on Germany", Pic = "diplomacy", Who = new[] { "CHI" }, FromY = 1917, FromM = 8, UntilY = 1918,
                Trigger = (g, t) => g.GetFlag("warlord_era") > 0,
                Desc = "Duan Qirui would join the Allies: a seat at the peace conference, the end of the German and Austrian concessions, and Japanese loans to build his War Participation Army. 140,000 labourers already dig trenches in France.",
                Options =
                {
                    O("Declare war on the Central Powers", "Better relations with the Allies; Japanese loans", 10, (g, t) => { foreach (var x in new[] { "GBR", "FRA", "USA" }) Rel(g, "CHI", x, 10); Money(g, "CHI", 20e6); Flag(g, "china_in_great_war"); }),
                    O("Stay neutral", null, 1, null),
                },
            });
            L.Add(new EventDef
            {
                Id = "canton_government", Title = "The Constitutional Protection Movement", Pic = "politics", Who = new[] { "KMT" }, FromY = 1917, FromM = 9, UntilY = 1919, News = true,
                Trigger = (g, t) => g.GetFlag("warlord_era") > 0 && g.GetFlag("canton_government") == 0,
                Desc = "Sun Yat-sen has sailed for Canton with the navy and the members of the dissolved parliament. A Military Government will defend the Provisional Constitution against the Beiyang warlords.",
                Options =
                {
                    O("Form the Military Government at Canton", null, 10, (g, t) =>
                    {
                        Flag(g, "canton_government");
                        Free(g, "KMT");
                        Rename(g, "KMT", "Military Government at Canton");
                        Capital(g, "KMT", "Canton");
                        Rel(g, "KMT", "YUN", 30); Rel(g, "KMT", "GXI", 30);
                    }),
                },
            });
            L.Add(new EventDef
            {
                Id = "kmt_reborn", Title = "Sun Yat-sen Returns to Canton", Pic = "revolution", Who = new[] { "CHI" }, FromY = 1917, FromM = 9, UntilY = 1922,
                Trigger = (g, t) => g.GetFlag("warlord_era") > 0 && !Exists(g, "KMT") && In(g, "Guangdong").Any(id => g.Provinces[id].Owner == "CHI" || g.Provinces[id].Owner == "GXI"),
                Desc = "The navy and the southern members of parliament have gone over to Sun Yat-sen at Canton. Guangdong's garrison declares for the Constitutional Protection Movement.",
                Options =
                {
                    O("The south breaks away again", "The Kuomintang holds Guangdong", 10, (g, t) =>
                    {
                        Rises(g, "KMT", In(g, "Guangdong"));
                        Units(g, "KMT", "Canton", UnitType.Inf, 2);
                        Rename(g, "KMT", "Military Government at Canton");
                        Capital(g, "KMT", "Canton");
                        Flag(g, "canton_government");
                    }),
                },
            });
            L.Add(new EventDef
            {
                Id = "february_revolution", Title = "The February Revolution", Pic = "revolution", Who = new[] { "RUS" }, FromY = 1917, FromM = 3, UntilY = 1918, News = true,
                Trigger = (g, t) => g.Nations["RUS"].Gov != Gov.Republic && g.Nations["RUS"].Gov != Gov.Communist,
                Desc = "Bread riots in Petrograd have become a revolution; the garrison has joined the crowds and the Tsar has abdicated. A Provisional Government rules in Petrograd — and the Soviets beside it.",
                Options = { O("The Tsar abdicates", "Russia becomes a republic", 10, (g, t) => { SetGov(g, "RUS", Gov.Republic); Stability(g, "RUS", -15); Flag(g, "rus_february", g.Now); }) },
            });
            L.Add(new EventDef
            {
                Id = "october_revolution", Title = "The October Revolution", Pic = "revolution", Who = new[] { "RUS" }, FromY = 1917, FromM = 11, UntilY = 1919, News = true,
                Trigger = (g, t) => g.Nations["RUS"].Gov == Gov.Republic,
                Desc = "The Bolsheviks have stormed the Winter Palace. Lenin promises peace, land and bread — and renounces the Tsar's unequal treaties with China. In Siberia and the Far East the civil war has only begun.",
                Options =
                {
                    O("All power to the Soviets!", "Russia becomes the Soviet Union", 10, (g, t) =>
                    {
                        SetGov(g, "RUS", Gov.Communist);
                        Stability(g, "RUS", -10);
                        var rus = g.Nations["RUS"];
                        rus.Debt = 0;
                        rus.Defaulted = true;
                        Flag(g, "soviet_union");
                        Pop(g, "CHI", Ideology.Soc, 3);
                    }),
                },
            });
            L.Add(new EventDef
            {
                Id = "siberian_intervention", Title = "The Siberian Intervention", Pic = "war", Who = new[] { "JAP" }, FromY = 1918, FromM = 8, UntilY = 1919, News = true,
                Trigger = (g, t) => g.GetFlag("soviet_union") > 0 && Owns(g, "RUS", "Vladivostok"),
                Desc = "The Allies ask for troops to rescue the Czechoslovak Legion and guard the war stores at Vladivostok. The General Staff would send not the 7,000 men agreed with America but 70,000 — and stay.",
                Options =
                {
                    O("Occupy the Russian Far East", "−$40 million; Japanese garrisons from Vladivostok to Chita until 1922, northern Sakhalin until 1925", 10, (g, t) =>
                    {
                        Money(g, "JAP", -40e6);
                        Occupy(g, Named(g, "Vladivostok", "Iman", "Khabarovsk", "Nikolayevsk", "Blagoveshchensk", "Chita"), "JAP", 1922, 10);
                        Occupy(g, Named(g, "Alexandrovsk"), "JAP", 1925, 5);
                        Rel(g, "JAP", "RUS", -40);
                    }),
                    O("Send only the agreed contingent", null, 1, (g, t) => Rel(g, "JAP", "USA", 10)),
                },
            });
            L.Add(new EventDef
            {
                Id = "may_fourth", Title = "The May Fourth Movement", Pic = "revolution", Who = new[] { "CHI" }, FromY = 1919, FromM = 5, UntilY = 1920, News = true,
                Trigger = (g, t) => g.GetFlag("warlord_era") > 0,
                Desc = "At Paris the Allies have given Germany's rights in Shandong to Japan. Three thousand students march from Tiananmen and burn the house of the pro-Japanese minister Cao Rulin. Strikes and a boycott of Japanese goods spread to every city; the delegation in Paris refuses to sign the treaty. A New Culture — science and democracy, the vernacular, Marxism — takes hold of a generation.",
                Options =
                {
                    O("Refuse to sign the Treaty of Versailles", "Nationalism surges; socialists grow; −5 stability", 10, (g, t) =>
                    {
                        Pop(g, "CHI", Ideology.Nat, 10); Pop(g, "CHI", Ideology.Soc, 3); Stability(g, "CHI", -5); Rel(g, "CHI", "JAP", -20);
                        if (Exists(g, "KMT")) { WarSupport(g, "KMT", 10); Pop(g, "KMT", Ideology.Nat, 5); Pop(g, "KMT", Ideology.Soc, 3); }
                        Flag(g, "may_fourth");
                    }),
                },
            });
            L.Add(new EventDef
            {
                Id = "mongolia_reoccupied", Title = "Xu Shuzheng in Urga", Pic = "war", Who = new[] { "CHI" }, FromY = 1919, FromM = 10, UntilY = 1920,
                Trigger = (g, t) => Exists(g, "MON") && g.Nations["MON"].Overlord == null && g.GetFlag("soviet_union") > 0,
                Desc = "With Russia in chaos, \"Little Xu\" proposes to march the Northwestern Frontier Army to Urga and end Mongolia's autonomy.",
                Options =
                {
                    O("Reoccupy Outer Mongolia", "Mongolia is annexed", 10, (g, t) => { Annex(g, "MON", "CHI"); Rel(g, "CHI", "RUS", -20); }),
                    O("Leave Mongolia alone", null, 1, null),
                },
            });
            L.Add(new EventDef
            {
                Id = "zhili_anhui_war", Title = "The Zhili–Anhui War", Pic = "war", Who = new[] { "CHI" }, FromY = 1920, FromM = 7, UntilY = 1921, News = true,
                Trigger = (g, t) => g.GetFlag("warlord_era") > 0 && !Exists(g, "ANH") && g.GetFlag("anhui_war") == 0,
                Desc = "Cao Kun and Wu Peifu of the Zhili clique, with Zhang Zuolin's blessing, demand that Duan Qirui dismiss Xu Shuzheng. Duan's Anhui clique — the War Participation Army, Shandong, Zhejiang, Fujian — answers with war.",
                Options =
                {
                    O("Wu Peifu marches", "The Anhui clique breaks away; take Hofei and Tsinan to end it", 10, (g, t) =>
                    {
                        Flag(g, "anhui_war");
                        if (!Rises(g, "ANH", In(g, "Anhui", "Shandong", "Zhejiang", "Fujian"), "CHI")) return;
                        Units(g, "ANH", "Hofei", UnitType.Inf, 2);
                        var war = DeclareWar(g, "CHI", "ANH", new WarOptions { Name = "Zhili–Anhui War", Isolated = true, Goal = new WarGoal { Provinces = { P(g, "Hofei"), P(g, "Tsinan") }, Threshold = 0.5, EventOnWin = "anhui_defeated", EventTag = "ANH", MediateAfter = 3 } });
                        if (war != null && Exists(g, "FNG")) Join(g, war, "FNG", 'A');
                    }),
                },
            });
            L.Add(new EventDef
            {
                Id = "anhui_defeated", Manual = true, Title = "The Anhui Clique Defeated", Pic = "peace", Who = new[] { "ANH" },
                Desc = "In five days the Zhili army has routed the War Participation Army. Duan Qirui resigns and retires to the Japanese concession in Tientsin.",
                Options = { O("Duan Qirui resigns", "The Anhui provinces return to Peking", 10, (g, t) => { EndWar(g, WarNamed(g, "Zhili–Anhui War")); Annex(g, "ANH", "CHI"); }) },
            });
            L.Add(new EventDef
            {
                Id = "ungern", Title = "The Mad Baron", Pic = "war", Who = new[] { "CHI" }, FromY = 1921, FromM = 2, UntilY = 1922, News = true,
                Trigger = (g, t) => Owns(g, "CHI", "Urga") && g.GetFlag("soviet_union") > 0,
                Desc = "Baron Ungern-Sternberg's White cavalry has stormed Urga and massacred the Chinese garrison. The Bogd Khan is restored — and the Red Army and Sükhbaatar's partisans are coming.",
                Options = { O("Mongolia is lost", "Outer Mongolia breaks away again, under Soviet protection", 10, (g, t) => { Release(g, "MON", "CHI"); Units(g, "MON", "Urga", UnitType.Cav, 1); Subject(g, "MON", "RUS", SubjectKind.Client); }) },
            });
            L.Add(new EventDef
            {
                Id = "tannu_tuva", Title = "The Tuvan People's Republic", Pic = "politics", Who = new[] { "RUS" }, FromY = 1921, FromM = 8, UntilY = 1923,
                Trigger = (g, t) => g.GetFlag("soviet_union") > 0 && !Owns(g, "RUS", "Uriankhai") && !Exists(g, "TUV"),
                Desc = "In the Uriankhai country beyond the Sayan, a congress of Tuvan khoshuns proclaims a people's republic under Soviet protection.",
                Options = { O("Recognise Tannu Tuva", null, 10, (g, t) => { if (Rises(g, "TUV", Named(g, "Uriankhai"))) Subject(g, "TUV", "RUS", SubjectKind.Client); }) },
            });
            L.Add(new EventDef
            {
                Id = "ccp_founded", Title = "The Chinese Communist Party", Pic = "revolution", Who = new[] { "CHI" }, FromY = 1921, FromM = 7, UntilY = 1922, News = true,
                Trigger = (g, t) => g.GetFlag("may_fourth") > 0,
                Desc = "Thirteen delegates, among them a young Hunanese librarian named Mao Zedong, met in a girls' school in the French Concession of Shanghai — and finished their congress on a tourist boat on South Lake when the police came. Chen Duxiu is general secretary of the Chinese Communist Party. It has fifty members.",
                Options = { O("Fifty members", "Socialists grow", 10, (g, t) => { Flag(g, "ccp_founded"); Pop(g, "CHI", Ideology.Soc, 3); if (Exists(g, "KMT")) Pop(g, "KMT", Ideology.Soc, 5); }) },
            });
            L.Add(new EventDef
            {
                Id = "washington_conference", Title = "The Washington Conference", Pic = "diplomacy", Who = new[] { "JAP" }, FromY = 1922, FromM = 2, UntilY = 1923, News = true,
                Trigger = (g, t) => Owns(g, "JAP", "Tsingtao"),
                Desc = "The Nine-Power Treaty pledges respect for China's sovereignty and the Open Door. Under American and British pressure Japan is asked to return Kiautschou and the Shandong railway.",
                Options =
                {
                    O("Return Shandong to China", "Better relations with America and Britain; the Anglo-Japanese Alliance lapses", 10, (g, t) =>
                    {
                        EndAngloJapaneseAlliance(g);
                        string to = Exists(g, "CHI") ? "CHI" : "KMT";
                        Transfer(g, new[] { "Tsingtao" }, to);
                        Rel(g, "JAP", "USA", 10); Rel(g, "JAP", "GBR", 10); Rel(g, "JAP", to, 15);
                    }),
                    O("Keep Tsingtao", "Relations with America and Britain fall; the Anglo-Japanese Alliance lapses", 1, (g, t) => { EndAngloJapaneseAlliance(g); Rel(g, "JAP", "USA", -20); Rel(g, "JAP", "GBR", -15); }),
                },
            });
            L.Add(new EventDef
            {
                Id = "first_zhili_fengtian_war", Title = "The First Zhili–Fengtian War", Pic = "war", Who = new[] { "FNG" }, FromY = 1922, FromM = 4, UntilY = 1923, News = true,
                Trigger = (g, t) => g.Nations["FNG"].Overlord == "CHI",
                Desc = "Zhang Zuolin, the Old Marshal of Manchuria, has fallen out with Wu Peifu over the cabinet in Peking. His armies march through the Shanhaikwan pass.",
                Options =
                {
                    O("March on Peking", "War with the Zhili-led government", 10, (g, t) =>
                    {
                        Free(g, "FNG");
                        DeclareWar(g, "FNG", "CHI", new WarOptions { Name = "First Zhili–Fengtian War", Isolated = true, Goal = new WarGoal { Provinces = { P(g, "Peking") }, EventOnWin = "fengtian_in_peking", EventTag = "CHI", MediateAfter = 2 } });
                    }),
                    O("Stay in Manchuria", null, 1, null),
                },
            });
            L.Add(new EventDef
            {
                Id = "fengtian_in_peking", Manual = true, Title = "Armistice at Shanhaikwan", Pic = "peace", Who = new[] { "CHI" },
                Desc = "The fighting along the railway is over. Zhang Zuolin withdraws behind the Great Wall and declares the Three Eastern Provinces autonomous.",
                Options = { O("Make peace", "Manchuria goes its own way", 10, (g, t) => { EndWar(g, WarNamed(g, "First Zhili–Fengtian War")); Rel(g, "CHI", "FNG", 10); }) },
            });
            L.Add(new EventDef
            {
                Id = "united_front", Title = "The First United Front", Pic = "diplomacy", Who = new[] { "KMT" }, FromY = 1923, FromM = 1, UntilY = 1925, News = true,
                Trigger = (g, t) => g.GetFlag("ccp_founded") > 0 && g.GetFlag("united_front") == 0,
                Desc = "The Western powers will not help Sun Yat-sen; Moscow will. Adolph Joffe offers money, arms and advisers — Mikhail Borodin to reorganise the party on Leninist lines, Galen to build an army — and the Communists will join the Kuomintang as individuals.",
                Options =
                {
                    O("Ally with the Soviets and the Communists", "Soviet aid: money, advisers and arms; socialists grow", 10, (g, t) =>
                    {
                        Flag(g, "united_front");
                        AddModifier(g, "KMT", "soviet_aid", "Soviet Advisers", 48, new Mods { Atk = 0.05, Org = 0.1, Industry = 0.1 });
                        Money(g, "KMT", 5e6);
                        if (Exists(g, "RUS")) Rel(g, "KMT", "RUS", 40);
                        Pop(g, "KMT", Ideology.Soc, 10);
                    }),
                    O("Go it alone", "+5 stability", 1, (g, t) => { Flag(g, "united_front", -1); Stability(g, "KMT", 5); }),
                },
            });
            L.Add(new EventDef
            {
                Id = "whampoa", Title = "The Whampoa Military Academy", Pic = "war", Who = new[] { "KMT" }, FromY = 1924, FromM = 6, UntilY = 1926,
                Trigger = (g, t) => g.GetFlag("united_front") > 0 && Owns(g, "KMT", "Canton"),
                Desc = "On Changzhou island below Canton, Chiang Kai-shek is commandant and Zhou Enlai heads the political department of an academy that will officer a party army — loyal to the revolution, not to a general.",
                Options = { O("Train the Party Army", "Two divisions of cadets; a better-led army", 10, (g, t) => { Units(g, "KMT", "Canton", UnitType.Inf, 2); AddModifier(g, "KMT", "whampoa", "Whampoa Officers", 240, new Mods { Atk = 0.05, Org = 0.05 }); }) },
            });
            L.Add(new EventDef
            {
                Id = "beijing_coup", Title = "The Peking Coup", Pic = "revolution", Who = new[] { "CHI" }, FromY = 1924, FromM = 10, UntilY = 1926, News = true,
                Trigger = (g, t) => g.GetFlag("warlord_era") > 0 && Exists(g, "FNG") && !Exists(g, "ZHI") && g.GetFlag("peking_coup") == 0,
                Desc = "In the second war with Fengtian, Wu Peifu's army is fighting at Shanhaikwan when the Christian General Feng Yuxiang turns back, seizes Peking and imprisons President Cao Kun. Puyi is expelled from the Forbidden City. Duan Qirui returns as Chief Executive, at the mercy of Zhang Zuolin and Feng's Guominjun; Wu Peifu and Sun Chuanfang hold the Yangtze.",
                Options =
                {
                    O("Feng Yuxiang takes Peking", "The Zhili clique holds the centre; the Guominjun the northwest; Fengtian dominates Peking", 10, (g, t) =>
                    {
                        Flag(g, "peking_coup");
                        // the Beiyang order collapses: the provincial cliques no longer answer to Peking
                        foreach (var x in new[] { "FNG", "SHX", "XNJ", "MAC" }) Free(g, x);
                        Rises(g, "ZHI", In(g, "Henan", "Hubei", "Hunan", "Jiangsu", "Jiangxi", "Anhui", "Zhejiang", "Fujian"), "CHI");
                        Rises(g, "GMJ", In(g, "Inner Mongolia").Concat(Named(g, "Kalgan")), "CHI");
                        Units(g, "GMJ", "Kalgan", UnitType.Inf, 3);
                        // Zhang Zuolin dominates Peking through an alliance with its government
                        if (Exists(g, "FNG") && g.Nations["FNG"].Faction == null && g.Nations["CHI"].Faction == null) CreateFaction(g, "FNG", "National Pacification Army", new[] { "FNG", "CHI" }, "#4b7f52");
                        Stability(g, "CHI", -10);
                    }),
                },
            });
            L.Add(new EventDef
            {
                Id = "sun_yatsen_dies", Title = "Sun Yat-sen Dies", Pic = "politics", Who = new[] { "KMT" }, FromY = 1925, FromM = 3, UntilY = 1926, News = true,
                Trigger = (g, t) => Exists(g, "KMT"),
                Desc = "The Father of the Nation has died of cancer in Peking, where he had gone to talk peace with the northern generals. \"The revolution is not yet completed,\" his testament reads. Wang Jingwei, Hu Hanmin and Liao Zhongkai will lead; Chiang Kai-shek commands the army.",
                Options = { O("“The revolution is not yet completed”", "−10 stability", 10, (g, t) => { Stability(g, "KMT", -10); WarSupport(g, "KMT", 5); Flag(g, "sun_dead"); }) },
            });
            L.Add(new EventDef
            {
                Id = "may_thirtieth", Title = "The May Thirtieth Movement", Pic = "revolution", Who = new[] { "KMT" }, FromY = 1925, FromM = 6, UntilY = 1926, News = true,
                Trigger = (g, t) => Exists(g, "KMT"),
                Desc = "British-led police in the Shanghai International Settlement have fired on demonstrators. A general strike follows, and in Canton and Hong Kong a strike and boycott that will last sixteen months.",
                Options = { O("Boycott Britain", "Nationalism surges; relations with Britain collapse", 10, (g, t) => { Pop(g, "KMT", Ideology.Nat, 8); Rel(g, "KMT", "GBR", -30); WarSupport(g, "KMT", 10); }) },
            });
            L.Add(new EventDef
            {
                Id = "national_government", Title = "The National Government", Pic = "politics", Who = new[] { "KMT" }, FromY = 1925, FromM = 7, UntilY = 1927,
                Trigger = (g, t) => Exists(g, "KMT") && g.GetFlag("national_government") == 0,
                Desc = "The Kuomintang reorganises its Canton regime as the National Government of the Republic of China, and its armies as the National Revolutionary Army.",
                Options = { O("Proclaim the National Government", "+30 political power", 10, (g, t) => { Flag(g, "national_government"); Rename(g, "KMT", "Nationalist Government"); Capital(g, "KMT", "Canton"); Pp(g, "KMT", 30); }) },
            });
            L.Add(new EventDef
            {
                Id = "northern_expedition", Title = "The Northern Expedition", Pic = "war", Who = new[] { "KMT" }, FromY = 1926, FromM = 7, UntilY = 1928, News = true,
                Trigger = (g, t) => Exists(g, "ZHI") && !Q.AtWar(g, "KMT", "ZHI") && g.GetFlag("national_government") > 0,
                Desc = "Chiang Kai-shek takes the oath as commander-in-chief of the National Revolutionary Army. Eight armies — Whampoa cadets, Guangxi troops under Li Zongren, Hunanese under Tang Shengzhi — will march north to destroy the warlords and unite China. First Wu Peifu on the Yangtze, then Sun Chuanfang in the east.",
                Options =
                {
                    O("March north!", "War with the Zhili clique: take Wuchang, Nanking and Shanghai", 10, (g, t) =>
                    {
                        var war = DeclareWar(g, "KMT", "ZHI", new WarOptions { Name = "Northern Expedition", Isolated = true, Goal = new WarGoal { Provinces = { P(g, "Wuchang"), P(g, "Nanking"), P(g, "Shanghai") }, Threshold = 0.67, EventOnWin = "zhili_collapse", EventTag = "ZHI", MediateAfter = 0 } });
                        if (war == null) return;
                        if (Exists(g, "GXI") && !Q.AtWar(g, "GXI", "KMT")) Join(g, war, "GXI", 'A');
                        Units(g, "KMT", "Canton", UnitType.Inf, 4);
                        Units(g, "KMT", "Canton", UnitType.Art, 1);
                        WarSupport(g, "KMT", 20);
                    }),
                    O("Not yet", null, 1, null),
                },
            });
            L.Add(new EventDef
            {
                Id = "zhili_collapse", Manual = true, Title = "The Yangtze Is Ours", Pic = "peace", Who = new[] { "ZHI" },
                Desc = "Wuchang has fallen after a siege of forty days; Sun Chuanfang's armies have broken at Nanchang and Longtan. The Zhili clique is finished south of the Yellow River.",
                Options = { O("The warlords flee north", "The Nationalists take the Yangtze provinces", 10, (g, t) => { EndWar(g, WarNamed(g, "Northern Expedition")); Annex(g, "ZHI", "KMT"); Capital(g, "KMT", "Nanking"); }) },
            });
            L.Add(new EventDef
            {
                Id = "shanghai_purge", Title = "The Shanghai Massacre", Pic = "revolution", Who = new[] { "KMT" }, FromY = 1927, FromM = 4, UntilY = 1928, News = true,
                Trigger = (g, t) => g.GetFlag("united_front") > 0 && g.GetFlag("purge") == 0 && (Owns(g, "KMT", "Shanghai") || g.Date.Y >= 1928),
                Desc = "The Communist-led unions rose to open Shanghai to the National Revolutionary Army. Now Chiang Kai-shek, with the Green Gang and the bankers behind him, turns on them: thousands are shot in the streets. In Wuhan the left Kuomintang protests — for a few months.",
                Options =
                {
                    O("Purge the Communists", "The United Front ends in blood; the Soviets cut off aid", 10, (g, t) =>
                    {
                        Flag(g, "purge");
                        g.Nations["KMT"].Modifiers.RemoveAll(m => m.Id == "soviet_aid");
                        Cache.TouchMods(g);
                        if (Exists(g, "RUS")) Rel(g, "KMT", "RUS", -40);
                        Pop(g, "KMT", Ideology.Soc, -10);
                        Money(g, "KMT", 10e6);
                    }),
                    O("Keep the United Front", "−5 stability; the left grows", 1, (g, t) => { Stability(g, "KMT", -5); Pop(g, "KMT", Ideology.Soc, 5); }),
                },
            });
            L.Add(new EventDef
            {
                Id = "nanchang_uprising", Title = "The Nanchang Uprising", Pic = "revolution", Who = new[] { "KMT" }, FromY = 1927, FromM = 8, UntilY = 1929, News = true,
                Trigger = (g, t) => g.GetFlag("purge") > 0 && !Exists(g, "CCP"),
                Desc = "Zhou Enlai, He Long, Ye Ting and Zhu De have led twenty thousand Communist soldiers out of the National Revolutionary Army at Nanchang. Driven south, the survivors join Mao Zedong's Autumn Harvest peasants in the Jinggang Mountains. The Red Army is born.",
                Options =
                {
                    O("Hunt down the bandits", "Civil war with the Communists' mountain soviet", 10, (g, t) =>
                    {
                        if (!Rises(g, "CCP", Named(g, "Kian", "Juichin"))) return;
                        foreach (var u in g.Units.Values.Where(u => u.Owner == "CCP")) u.Str = Math.Min(u.Str, 50);
                        Units(g, "CCP", "Kian", UnitType.Inf, 1, 60);
                        // the Red Army fights on in the hills however many towns it loses, and party discipline holds
                        CommunistResolve(g);
                        // the encirclement armies
                        foreach (var nm in new[] { "Nanchang", "Changsha", "Canton" }) if (Owns(g, "KMT", nm)) Units(g, "KMT", nm, UnitType.Inf, 2);
                        Capital(g, "CCP", "Kian");
                        foreach (var x in g.Nations.Values.Where(n => n.Alive && n.Tag != "CCP" && n.Tag != "RUS")) Rel(g, "CCP", x.Tag, -30);
                        DeclareWar(g, "KMT", "CCP", new WarOptions { Name = "Encirclement Campaigns", Isolated = true, Total = true });
                    }),
                },
            });
            L.Add(new EventDef
            {
                Id = "jinan_incident", Title = "The Jinan Incident", Pic = "war", Who = new[] { "KMT" }, FromY = 1928, FromM = 5, UntilY = 1929, News = true,
                Trigger = (g, t) => Exists(g, "KMT") && Exists(g, "JAP"),
                Desc = "Japanese troops sent to protect their nationals in Jinan have clashed with the Northern Expedition. The Chinese negotiator Cai Gongshi has been mutilated and shot. Chiang orders his armies to bypass the city.",
                Options = { O("Swallow the humiliation — for now", "Relations with Japan collapse; +10 war support", 10, (g, t) => { Rel(g, "KMT", "JAP", -25); WarSupport(g, "KMT", 10); Pop(g, "KMT", Ideology.Nat, 5); }) },
            });
            L.Add(new EventDef
            {
                Id = "northern_expedition_peking", Title = "On to Peking", Pic = "war", Who = new[] { "KMT" }, FromY = 1928, FromM = 4, UntilY = 1930, News = true,
                Trigger = (g, t) => Exists(g, "CHI") && !Exists(g, "ZHI") && !Q.AtWar(g, "KMT", "CHI") && g.GetFlag("national_government") > 0,
                Desc = "The Yangtze is won. Feng Yuxiang and Yan Xishan have joined the Nationalists. Only Zhang Zuolin's Peking government stands between the National Revolutionary Army and the old capital.",
                Options =
                {
                    O("Resume the Northern Expedition", "War with the Beiyang government: take Peking and Tientsin", 10, (g, t) =>
                    {
                        var war = DeclareWar(g, "KMT", "CHI", new WarOptions { Name = "Northern Expedition (1928)", Goal = new WarGoal { Provinces = { P(g, "Peking"), P(g, "Tientsin") }, Threshold = 0.5, EventOnWin = "beiyang_falls", EventTag = "CHI", MediateAfter = 0 } });
                        if (war == null) return;
                        foreach (var x in new[] { "GMJ", "SHX", "GXI" }) if (Exists(g, x) && Q.SideOf(war, x) == '\0') Join(g, war, x, 'A');
                    }),
                    O("Not yet", null, 1, null),
                },
            });
            L.Add(new EventDef
            {
                Id = "zhang_zuolin_withdraws", Title = "The Old Marshal Leaves Peking", Pic = "war", Who = new[] { "CHI" }, FromY = 1928, FromM = 6, UntilY = 1930, News = true,
                Trigger = (g, t) => Exists(g, "CHI") && WarNamed(g, "Northern Expedition (1928)") != null && g.Now - WarNamed(g, "Northern Expedition (1928)").Started >= 2,
                Desc = "The Nationalists and Yan Xishan's Shanxi army are closing on Peking from the south and west, and Tokyo warns that it will not let the fighting spill beyond the Great Wall. Zhang Zuolin's generals advise him to take the Fengtian army home to Manchuria while it is still intact.",
                Options =
                {
                    O("Withdraw beyond the Great Wall", "Peking is given up to the Nationalists; the Beiyang government ends", 10, (g, t) => Events.Trigger(g, "beiyang_falls", "CHI")),
                    O("Hold Peking", "+10 war support, −10 stability", 1, (g, t) => { WarSupport(g, "CHI", 10); Stability(g, "CHI", -10); }),
                },
            });
            L.Add(new EventDef
            {
                Id = "huanggutun", Title = "The Huanggutun Incident", Pic = "war", Who = new[] { "FNG" }, FromY = 1928, FromM = 6, UntilY = 1929, News = true,
                Trigger = (g, t) => Exists(g, "FNG") && (WarNamed(g, "Northern Expedition (1928)") != null || !Exists(g, "CHI")),
                Desc = "Retreating to Manchuria, Zhang Zuolin's train has been blown up at the bridge at Huanggutun outside Mukden. The Kwantung Army's Colonel Kōmoto set the charge. The Old Marshal is dead; his son Zhang Xueliang, the Young Marshal, inherits his armies — and his hatred of Japan.",
                Options = { O("The Young Marshal takes command", "−15 stability; Fengtian turns against Japan", 10, (g, t) => { Stability(g, "FNG", -15); Rel(g, "FNG", "JAP", -30); Rel(g, "FNG", "KMT", 20); }) },
            });
            L.Add(new EventDef
            {
                Id = "beiyang_falls", Manual = true, Title = "The Fall of the Beiyang Government", Pic = "peace", Who = new[] { "CHI" },
                Desc = "Yan Xishan's troops march into Peking. The Republic of China is united under the National Government at Nanking; Peking, the northern capital, becomes Peiping, \"northern peace\".",
                Options =
                {
                    O("Peking becomes Peiping", "The Nationalists take the north", 10, (g, t) =>
                    {
                        var w = WarNamed(g, "Northern Expedition (1928)");
                        if (w != null) EndWar(g, w);
                        Free(g, "CHI");
                        PlayerGoesOver(g, "CHI", "KMT");
                        Annex(g, "CHI", "KMT");
                        // what is left of Wu Peifu's Zhili clique and the Anhui generals goes over to Nanking with the north
                        foreach (var x in new[] { "ZHI", "ANH" })
                            if (Exists(g, x) && x != g.Player) { var xw = g.Wars.FirstOrDefault(ww => InWar(ww, x)); if (xw == null) Annex(g, x, "KMT"); }
                        Rename(g, "KMT", "Republic of China");
                        Capital(g, "KMT", "Nanking");
                        Flag(g, "beiyang_fallen");
                    }),
                },
            });
            L.Add(new EventDef
            {
                Id = "northeast_flag_replacement", Title = "The Northeast Flag Replacement", Pic = "diplomacy", Who = new[] { "FNG" }, FromY = 1928, FromM = 12, UntilY = 1931,
                Trigger = (g, t) => !Exists(g, "CHI") && Exists(g, "KMT") && g.Nations["FNG"].Overlord == null && !Q.AtWar(g, "FNG", "KMT"),
                Desc = "Ignoring Japanese warnings, Zhang Xueliang hauls down the five-coloured flag over Mukden and raises the Nationalists' Blue Sky, White Sun. The warlords of the provinces follow — in name. China is united, on paper.",
                Options =
                {
                    O("Raise the Nationalist flag", "Manchuria and the provincial cliques accept the National Government's authority", 10, (g, t) =>
                    {
                        foreach (var x in new[] { "FNG", "SHX", "GXI", "YUN", "SZC", "GMJ", "MAC", "XNJ" })
                            if (Exists(g, x) && g.Nations[x].Overlord == null && !Q.AtWar(g, x, "KMT")) Subject(g, x, "KMT", SubjectKind.Autonomous);
                        Rel(g, "FNG", "JAP", -20);
                        Flag(g, "reunification");
                        g.Nations["KMT"].Laws[LawCategory.Trade] = "protectionism";
                        Stability(g, "KMT", 10);
                    }),
                    O("Keep the Northeast apart", null, 1, (g, t) => Rel(g, "FNG", "KMT", -20)),
                },
            });

            // ================================================================ 1929–1937: the Nanjing decade
            L.Add(new EventDef
            {
                Id = "chinese_eastern_railway", Title = "The Chinese Eastern Railway", Pic = "war", Who = new[] { "FNG" }, FromY = 1929, FromM = 7, UntilY = 1930, News = true,
                Trigger = (g, t) => Exists(g, "FNG") && g.GetFlag("soviet_union") > 0 && Exists(g, "RUS"),
                Desc = "The Young Marshal has seized the Soviet-run Chinese Eastern Railway and deported its Soviet managers. Blyukher's Special Far Eastern Army is massing on the Amur.",
                Options = { O("Hold the railway", "A short war on the Manchurian border", 10, (g, t) => { var war = DeclareWar(g, "RUS", "FNG", new WarOptions { Name = "Sino-Soviet Conflict", Isolated = true, Goal = new WarGoal { Provinces = { P(g, "Hailar"), P(g, "Lahasusu") }, Threshold = 0.5, EventOnWin = "khabarovsk_protocol", EventTag = "FNG", MediateAfter = 4 } }); }) },
            });
            L.Add(new EventDef
            {
                Id = "khabarovsk_protocol", Manual = true, Title = "The Khabarovsk Protocol", Pic = "peace", Who = new[] { "FNG" },
                Desc = "Beaten at Manchouli and on the Sungari, the Young Marshal restores the joint management of the railway.",
                Options = { O("Restore Soviet management", "−10 stability", 10, (g, t) => { EndWar(g, WarNamed(g, "Sino-Soviet Conflict")); Stability(g, "FNG", -10); }) },
            });
            L.Add(new EventDef
            {
                Id = "central_plains_war", Title = "The Central Plains War", Pic = "war", Who = new[] { "SHX" }, FromY = 1930, FromM = 5, UntilY = 1931, News = true,
                Trigger = (g, t) => g.GetFlag("reunification") > 0 && g.Nations["SHX"].Overlord == "KMT" && Exists(g, "GMJ"),
                Desc = "Chiang Kai-shek's plan to disband the provincial armies has driven Yan Xishan, Feng Yuxiang and the Guangxi generals into alliance, with Wang Jingwei's left Kuomintang setting up a rival government in Peiping. A million men will fight along the Longhai and Peking–Hankow railways.",
                Options =
                {
                    O("War with Nanking", "Shanxi, the Guominjun and Guangxi against Chiang Kai-shek", 10, (g, t) =>
                    {
                        Free(g, "SHX"); Free(g, "GMJ"); Free(g, "GXI");
                        var war = DeclareWar(g, "SHX", "KMT", new WarOptions { Name = "Central Plains War", Isolated = true });
                        if (war == null) return;
                        if (Exists(g, "GMJ")) Join(g, war, "GMJ", 'A');
                        if (Exists(g, "GXI")) Join(g, war, "GXI", 'A');
                    }),
                    O("Submit to Nanking", null, 1, null),
                },
            });
            L.Add(new EventDef
            {
                Id = "young_marshal_decides", Title = "The Young Marshal Decides", Pic = "war", Who = new[] { "FNG" }, FromY = 1930, FromM = 9, UntilY = 1931, News = true,
                Trigger = (g, t) => WarNamed(g, "Central Plains War") != null && Exists(g, "FNG"),
                Desc = "Both sides have courted Zhang Xueliang. His telegram of 18 September declares for Nanking; his armies march through Shanhaikwan into Hebei behind Yan Xishan's lines.",
                Options =
                {
                    O("Back Chiang Kai-shek", "Fengtian joins the war on Nanking's side", 10, (g, t) => { var w = WarNamed(g, "Central Plains War"); if (w != null && Q.SideOf(w, "FNG") == '\0') Join(g, w, "FNG", 'D'); }),
                    O("Stay out of it", null, 1, null),
                },
            });
            L.Add(new EventDef
            {
                Id = "central_plains_peace", Title = "The End of the Central Plains War", Pic = "peace", Who = new[] { "KMT" }, FromY = 1930, FromM = 10, UntilY = 1932,
                Trigger = (g, t) => { var w = WarNamed(g, "Central Plains War"); return w != null && g.Player != "SHX" && g.Player != "GMJ" && g.Now - w.Started >= 5 && Diplomacy.WarScore(g, w) < 15; },
                Desc = "With Manchurian troops in Peiping, the coalition collapses. Yan Xishan flees to Dalian, Feng Yuxiang's army disintegrates and is absorbed by its own generals and by Nanking.",
                Options =
                {
                    O("Accept the generals' submission", "The Guominjun is dissolved; Shanxi and Guangxi submit again", 10, (g, t) =>
                    {
                        var w = WarNamed(g, "Central Plains War");
                        if (w != null) EndWar(g, w);
                        if (Exists(g, "GMJ")) Annex(g, "GMJ", "KMT");
                        foreach (var x in new[] { "SHX", "GXI" }) Subject(g, x, "KMT", SubjectKind.Autonomous);
                        Stability(g, "KMT", 5);
                    }),
                },
            });
            L.Add(new EventDef
            {
                Id = "chinese_soviet_republic", Title = "The Chinese Soviet Republic", Pic = "revolution", Who = new[] { "KMT" }, FromY = 1931, FromM = 11, UntilY = 1934, News = true,
                Trigger = (g, t) => g.GetFlag("purge") > 0 && g.GetFlag("soviet_republic") == 0,
                Desc = "Three encirclement campaigns have failed. At Ruijin, the Communists proclaim a Chinese Soviet Republic with Mao Zedong as chairman: land reform, a Red Army of a hundred thousand, its own banknotes.",
                Options =
                {
                    O("They must be destroyed", "The Communists' state grows into western Fujian", 10, (g, t) =>
                    {
                        Flag(g, "soviet_republic");
                        Rename(g, "CCP", "Chinese Soviet Republic");
                        bool reborn = !Exists(g, "CCP");
                        Rises(g, "CCP", Named(g, "Tingchow (Fukien)", "Juichin", "Kian"));
                        if (!Exists(g, "CCP")) return;
                        Capital(g, "CCP", "Juichin");
                        Units(g, "CCP", "Juichin", UnitType.Inf, 2);
                        if (reborn) CommunistResolve(g);
                        if (!Q.AtWar(g, "KMT", "CCP")) DeclareWar(g, "KMT", "CCP", new WarOptions { Name = "Encirclement Campaigns", Isolated = true, Total = true });
                    }),
                },
            });
            L.Add(new EventDef
            {
                Id = "mukden_incident", Title = "The Mukden Incident", Pic = "war", Who = new[] { "JAP" }, FromY = 1931, FromM = 9, UntilY = 1933, News = true,
                Trigger = (g, t) => !Owns(g, "JAP", "Mukden") && (Owns(g, "FNG", "Mukden") || Owns(g, "KMT", "Mukden")) && !Exists(g, "MAN"),
                Desc = "Kwantung Army officers have set off a small charge on the South Manchuria Railway outside Mukden and blamed Chinese soldiers. Colonels Itagaki and Ishiwara have planned it all: Tokyo is told afterwards. The Young Marshal, with most of his army in North China, orders non-resistance.",
                Options =
                {
                    O("The Kwantung Army moves", "War in Manchuria: take Mukden, Kirin, Harbin and Tsitsihar", 10, (g, t) =>
                    {
                        string target = Owns(g, "FNG", "Mukden") ? "FNG" : "KMT";
                        DeclareWar(g, "JAP", target, new WarOptions { Name = "Manchurian Incident", Isolated = true, Goal = new WarGoal { Provinces = { P(g, "Mukden"), P(g, "Kirin"), P(g, "Harbin"), P(g, "Tsitsihar") }, Threshold = 0.75, EventOnWin = "manchukuo", EventTag = target, MediateAfter = 6 } });
                        Units(g, "JAP", "Port Arthur", UnitType.Inf, 3);
                        Units(g, "JAP", "Antung", UnitType.Inf, 1);
                        AddModifier(g, "JAP", "kwantung_army", "The Kwantung Army", 24, new Mods { Atk = 0.3, Def = 0.2, Org = 0.2 });
                        if (Exists(g, "FNG"))
                        {
                            // non-resistance: the Northeast Army withdraws south of the Great Wall without a fight
                            AddModifier(g, "FNG", "non_resistance", "Non-Resistance", 6, new Mods { Atk = -0.5, Def = -0.3 });
                            var manchuria = new HashSet<int>(In(g, Manchuria));
                            int refuge = new[] { "Jehol", "Shanhaikwan", "Peking" }.Select(nm => P(g, nm)).FirstOrDefault(id => g.Provinces[id].Owner != "JAP" && g.Provinces[id].Owner != "MAN");
                            if (refuge > 0)
                                foreach (var u in g.Units.Values.Where(u => u.Owner == "FNG" && manchuria.Contains(u.Prov) && u.Battle == 0 && u.Transit == null).Take(1000).ToList())
                                { u.Prov = refuge; u.Path.Clear(); u.Order = null; u.EdgeKm = 0; u.InCity = false; }
                            Cache.TouchUnits(g);
                        }
                        if (g.Nations["JAP"].Gov != Gov.Fascist) Stability(g, "JAP", -5);
                    }),
                    O("Restrain the Kwantung Army", "−10 stability", 1, (g, t) => Stability(g, "JAP", -10)),
                },
            });
            L.Add(new EventDef
            {
                Id = "manchukuo", Manual = true, Title = "Manchukuo", Pic = "crown", Who = new[] { "FNG", "KMT" },
                Desc = "Manchuria has fallen. Puyi, the last emperor, has been smuggled out of Tientsin to become Chief Executive — and soon Emperor — of a \"State of Manchuria\" with Japanese advisers at every level. The League of Nations will send Lord Lytton; Japan will leave the League.",
                Options =
                {
                    O("Manchuria is lost", "Manchukuo, a Japanese puppet state; the Young Marshal's army withdraws into China", 10, (g, t) =>
                    {
                        var w = WarNamed(g, "Manchurian Incident");
                        if (w != null) EndWar(g, w);
                        var land = In(g, Manchuria).Where(id => g.Provinces[id].Owner == "FNG" || g.Provinces[id].Owner == "KMT").ToList();
                        Rises(g, "MAN", land);
                        Subject(g, "MAN", "JAP", SubjectKind.Puppet);
                        Units(g, "MAN", "Changchun", UnitType.Inf, 2);
                        Capital(g, "MAN", "Changchun");
                        if (Exists(g, "FNG"))
                        {
                            foreach (var u in g.Units.Values.Where(u => u.Owner == "FNG").ToList()) { u.Owner = "KMT"; u.Formation = 0; u.Order = null; u.Path.Clear(); }
                            Annex(g, "FNG", "KMT");
                        }
                        WarSupport(g, "KMT", 15); Pop(g, "KMT", Ideology.Nat, 8);
                        Flag(g, "manchukuo");
                    }),
                },
            });
            L.Add(new EventDef
            {
                Id = "january_28", Title = "The Shanghai Incident", Pic = "war", Who = new[] { "KMT" }, FromY = 1932, FromM = 1, UntilY = 1933, News = true,
                Trigger = (g, t) => g.GetFlag("manchukuo") > 0 && Owns(g, "KMT", "Shanghai"),
                Desc = "Japanese marines have attacked Zhabei. The 19th Route Army fights back for five weeks against three Japanese divisions before a truce demilitarises the city.",
                Options = { O("The 19th Route Army fights", "+10 war support; Shanghai is damaged", 10, (g, t) => { WarSupport(g, "KMT", 10); Devastate(g, "Shanghai", 0.1, 10000); Rel(g, "KMT", "JAP", -15); }) },
            });
            L.Add(new EventDef
            {
                Id = "japanese_militarism", Title = "The May 15 Incident", Pic = "revolution", Who = new[] { "JAP" }, FromY = 1932, FromM = 5, UntilY = 1938,
                Trigger = (g, t) => g.Nations["JAP"].Gov == Gov.ConstitutionalMonarchy && (g.GetFlag("depression") > 0 || g.GetFlag("manchukuo") > 0),
                Desc = "Young naval officers murder Prime Minister Inukai. Party government is finished; the army and navy now decide who governs Japan.",
                Options =
                {
                    O("The military takes control", "Japan becomes a militarist state", 10, (g, t) => { SetGov(g, "JAP", Gov.Fascist); g.Nations["JAP"].Aggression = 0.85; }),
                    O("Restore civilian government", "−15 stability", 1, (g, t) => Stability(g, "JAP", -15)),
                },
            });
            L.Add(new EventDef
            {
                Id = "defence_of_the_great_wall", Title = "Jehol", Pic = "war", Who = new[] { "JAP" }, FromY = 1933, FromM = 2, UntilY = 1935, News = true,
                Trigger = (g, t) => Exists(g, "MAN") && Owns(g, "KMT", "Jehol"),
                Desc = "The Kwantung Army claims Jehol for Manchukuo. Tang Yulin, its governor, will flee with his opium; the Chinese 29th Army will fight with swords at the Great Wall passes.",
                Options =
                {
                    O("Take Jehol", "War with China at the Great Wall", 10, (g, t) =>
                    {
                        var war = DeclareWar(g, "JAP", "KMT", new WarOptions { Name = "Defence of the Great Wall", Isolated = true, Goal = new WarGoal { Provinces = { P(g, "Jehol"), P(g, "Chaoyang"), P(g, "Chifeng") }, Threshold = 0.67, EventOnWin = "tanggu_truce", EventTag = "KMT", MediateAfter = 4 } });
                        if (war != null && Exists(g, "MAN")) Join(g, war, "MAN", 'A');
                        Units(g, "JAP", "Kinchow", UnitType.Inf, 3);
                    }),
                    O("Wait", null, 1, null),
                },
            });
            L.Add(new EventDef
            {
                Id = "tanggu_truce", Manual = true, Title = "The Tanggu Truce", Pic = "peace", Who = new[] { "KMT" },
                Desc = "Jehol is lost and Japanese troops stand before Peiping. At Tanggu, China agrees to a demilitarised zone between the Great Wall and the Peiping–Tientsin line.",
                Options =
                {
                    O("Sign the truce", "Jehol joins Manchukuo; northeast Hebei is demilitarised; −5 stability", 10, (g, t) =>
                    {
                        var w = WarNamed(g, "Defence of the Great Wall");
                        var terms = new PeaceTerms();
                        foreach (var nm in new[] { "Jehol", "Chaoyang", "Chifeng" }) { int id = P(g, nm); if (g.Provinces[id].Owner == "KMT") terms.Cede.Add((id, Exists(g, "MAN") ? "MAN" : "JAP")); }
                        terms.Clauses.Add(new DealItem { Kind = DealKind.Demilitarize, Giver = "KMT", Receiver = "JAP", Provs = Named(g, "Shanhaikwan", "Tsunhwa", "Kaiping"), Months = 120 });
                        if (w != null) Diplomacy.EndWar(g, w, terms); else Diplomacy.ApplyTerms(g, terms);
                        Stability(g, "KMT", -5);
                    }),
                },
            });
            L.Add(new EventDef
            {
                Id = "great_depression", Title = "Black Tuesday", Pic = "economy", Who = new[] { "USA" }, FromY = 1929, FromM = 10, News = true,
                Desc = "The New York Stock Exchange has collapsed. Banks fail, loans are recalled and world trade shrivels. China, on silver, escapes at first; Japan's silk farmers are ruined.",
                Options = { O("Brother, can you spare a dime?", "World output falls by about a quarter for several years", 10, (g, t) => GreatDepression(g)) },
            });
            L.Add(new EventDef
            {
                Id = "silver_crisis", Title = "The Silver Crisis", Pic = "economy", Who = new[] { "KMT" }, FromY = 1934, FromM = 7, UntilY = 1935, News = true,
                Trigger = (g, t) => Exists(g, "KMT"),
                Desc = "America's Silver Purchase Act has doubled the price of silver. China's silver currency flows abroad; prices and credit collapse in Shanghai.",
                Options = { O("Weather the deflation", "−5% output and −5 stability for a year and a half", 10, (g, t) => { AddModifier(g, "KMT", "silver_drain", "The Silver Drain", 18, new Mods { Gdp = -0.05, Tax = -0.05 }); Stability(g, "KMT", -5); }) },
            });
            L.Add(new EventDef
            {
                Id = "long_march", Title = "The Long March", Pic = "war", Who = new[] { "CCP" }, FromY = 1934, FromM = 10, UntilY = 1936, News = true,
                Trigger = (g, t) => WarNamed(g, "Encirclement Campaigns") != null && g.GetFlag("yanan") == 0 && (Count(g, "CCP") <= 2 || g.Date.Y >= 1935 || g.Nations["CCP"].Stability < 30),
                Desc = "The fifth encirclement campaign — blockhouses, roads and a German adviser — is strangling the Central Soviet. The Red Army must break out to the west with whatever it can carry.",
                Options =
                {
                    O("Break out", "The Communists abandon Jiangxi and march west to Zunyi", 10, (g, t) =>
                    {
                        foreach (var p in g.Provinces.Where(p => p != null && p.Id > 0 && p.Owner == "CCP").ToList()) Diplomacy.TransferProvince(g, p.Id, "KMT");
                        int z = P(g, "Tsunyi");
                        Rises(g, "CCP", new[] { z });
                        Capital(g, "CCP", "Tsunyi");
                        foreach (var u in g.Units.Values.Where(u => u.Owner == "CCP").ToList()) { u.Prov = z; u.Path.Clear(); u.Order = null; u.Battle = 0; u.Str = Math.Min(u.Str, 60); }
                        Cache.TouchUnits(g);
                        Flag(g, "long_march", g.Now);
                    }),
                },
            });
            L.Add(new EventDef
            {
                Id = "zunyi_conference", Title = "The Zunyi Conference", Pic = "politics", Who = new[] { "CCP" }, FromY = 1935, FromM = 1, UntilY = 1936,
                Trigger = (g, t) => g.GetFlag("long_march") > 0,
                Desc = "In a landlord's house in Zunyi, the Politburo blames Bo Gu and the Comintern adviser Otto Braun for the loss of the soviet. Mao Zedong enters the leadership.",
                Options = { O("Mao takes the lead", "+10 stability", 10, (g, t) => { Stability(g, "CCP", 10); Flag(g, "zunyi"); }) },
            });
            L.Add(new EventDef
            {
                Id = "yanan", Title = "The End of the Long March", Pic = "politics", Who = new[] { "CCP" }, FromY = 1935, FromM = 10, UntilY = 1937, News = true,
                WhoFn = g => new[] { Exists(g, "CCP") ? "CCP" : "KMT" },
                Trigger = (g, t) => g.GetFlag("long_march") > 0 && g.Now - g.GetFlag("long_march") >= 10 && !Owns(g, "CCP", "Yenan")
                    || g.GetFlag("purge") > 0 && !Exists(g, "CCP") && g.Now >= new GameDate(1935, 10).Index,
                Desc = "Across the Xiang, the Golden Sands, the Luding bridge, the Snowy Mountains and the grasslands: of the eighty-six thousand who left Jiangxi, eight thousand reach the loess hills of northern Shaanxi. There, in caves round Yan'an, they will rebuild.",
                Options =
                {
                    O("Make Yan'an the red capital", "The Communists hold northern Shaanxi", 10, (g, t) =>
                    {
                        int z = P(g, "Tsunyi");
                        if (g.Provinces[z].Owner == "CCP") Diplomacy.TransferProvince(g, z, Exists(g, "KMT") ? "KMT" : "YUN");
                        var bases = Named(g, "Yenan", "Suiteh", "Yulin");
                        if (!Exists(g, "CCP"))
                        {
                            // Liu Zhidan's soviet in the loess hills of northern Shaanxi carries on the revolution
                            Rename(g, "CCP", "Chinese Communist Party");
                            Rises(g, "CCP", bases);
                            Units(g, "CCP", "Yenan", UnitType.Inf, 2, 70);
                            CommunistResolve(g);
                            if (Exists(g, "KMT") && !Q.AtWar(g, "KMT", "CCP")) DeclareWar(g, "KMT", "CCP", new WarOptions { Name = "Encirclement Campaigns", Isolated = true, Total = true });
                        }
                        foreach (int id in bases) if (g.Provinces[id].Owner != "CCP") Diplomacy.TransferProvince(g, id, "CCP");
                        Capital(g, "CCP", "Yenan");
                        Flag(g, "yanan");
                        BaseArea(g, "CCP", "Suiteh");
                        int y = P(g, "Yenan");
                        foreach (var u in g.Units.Values.Where(u => u.Owner == "CCP").ToList()) { u.Prov = y; u.Path.Clear(); u.Order = null; u.Battle = 0; }
                        DisbandTo(g, "CCP", 3);
                        Rename(g, "CCP", "Chinese Communist Party");
                        Cache.TouchUnits(g);
                    }),
                },
            });
            L.Add(new EventDef
            {
                Id = "fabi", Title = "The Fabi Currency Reform", Pic = "economy", Who = new[] { "KMT" }, FromY = 1935, FromM = 11, UntilY = 1937,
                Trigger = (g, t) => Exists(g, "KMT"),
                Desc = "H. H. Kung and T. V. Soong take China off silver: the banknotes of the four government banks become the only legal tender, backed by sterling and dollars.",
                Options = { O("Nationalise silver", "+3% output and +5% taxes for five years", 10, (g, t) => AddModifier(g, "KMT", "fabi", "The Fabi", 60, new Mods { Gdp = 0.03, Tax = 0.05 })) },
            });
            L.Add(new EventDef
            {
                Id = "mengjiang", Title = "The Mongol Military Government", Pic = "politics", Who = new[] { "JAP" }, FromY = 1936, FromM = 5, UntilY = 1938, News = true,
                Trigger = (g, t) => Exists(g, "MAN") && !Exists(g, "MNG"),
                Desc = "Prince De, Demchugdongrub, wants Mongol autonomy; the Kwantung Army wants a buffer in Inner Mongolia. At Dolonnor they found a Mongol Military Government.",
                Options = { O("Back Prince De", "A Japanese client state in Chahar", 10, (g, t) => { if (Rises(g, "MNG", Named(g, "Dolonnor", "Hsilinhot", "Pailingmiao"))) { Subject(g, "MNG", "JAP", SubjectKind.Puppet); Units(g, "MNG", "Dolonnor", UnitType.Cav, 2); } }) },
            });
            L.Add(new EventDef
            {
                Id = "suiyuan_campaign", Title = "The Suiyuan Campaign", Pic = "war", Who = new[] { "KMT" }, FromY = 1936, FromM = 11, UntilY = 1937, News = true,
                Trigger = (g, t) => Exists(g, "MNG") && Owns(g, "MNG", "Pailingmiao"),
                Desc = "Prince De's Mongol and puppet troops have invaded Suiyuan. General Fu Zuoyi strikes back in a blizzard and takes their base at Bailingmiao.",
                Options = { O("Take Bailingmiao", "+10 war support", 10, (g, t) => { Transfer(g, new[] { "Pailingmiao" }, Exists(g, "SHX") && g.Nations["SHX"].Overlord == "KMT" ? "SHX" : "KMT"); WarSupport(g, "KMT", 10); }) },
            });
            L.Add(new EventDef
            {
                Id = "xian_incident", Title = "The Xi'an Incident", Pic = "politics", Who = new[] { "KMT" }, FromY = 1936, FromM = 12, UntilY = 1937, News = true,
                Trigger = (g, t) => Exists(g, "CCP") && g.Nations["CCP"].Overlord == null && !Q.AtWar(g, "KMT", "JAP"),
                Desc = "Chiang Kai-shek flew to Xi'an to order one last campaign against the Communists. The Young Marshal's troops have arrested him at Huaqing hot springs. Zhou Enlai arrives to negotiate. The price of his release: an end to the civil war and a united front against Japan.",
                Options =
                {
                    O("A united front against Japan", "Peace with the Communists, who accept the National Government's authority", 10, (g, t) =>
                    {
                        var w = WarNamed(g, "Encirclement Campaigns");
                        if (w != null) EndWar(g, w);
                        foreach (var x in new[] { "KMT", "CCP" }) if (g.Nations[x].Faction != null && g.Factions.Any(f => f.Id == g.Nations[x].Faction && f.Against != null)) Diplomacy.LeaveFaction(g, x);
                        Subject(g, "CCP", "KMT", SubjectKind.Autonomous);
                        WarSupport(g, "KMT", 15);
                        Flag(g, "second_united_front");
                    }),
                    O("No deals with bandits", "−20 stability", 1, (g, t) => Stability(g, "KMT", -20)),
                },
            });

            // ================================================================ 1937–1945: the War of Resistance
            L.Add(new EventDef
            {
                Id = "marco_polo_bridge", Title = "The Marco Polo Bridge Incident", Pic = "war", Who = new[] { "JAP" }, FromY = 1937, FromM = 7, UntilY = 1941, News = true,
                Trigger = (g, t) => Exists(g, "KMT") && !Q.AtWar(g, "JAP", "KMT") && (Exists(g, "MAN") || g.Nations["JAP"].Gov == Gov.Fascist),
                Desc = "A Japanese soldier missing after night manoeuvres near the Lugou bridge; shots in the dark; the Chinese garrison of Wanping refuses a search. Tokyo hesitates. The army does not: three divisions are ordered to North China. This time Chiang Kai-shek will not give way.",
                Options =
                {
                    O("Punish China", "Total war with China", 10, (g, t) =>
                    {
                        var war = DeclareWar(g, "JAP", "KMT", new WarOptions { Name = "Second Sino-Japanese War", Total = true });
                        if (war == null) return;
                        Flag(g, "sino_japanese_war", war.Id);
                        foreach (var x in new[] { "MAN", "MNG" }) if (Exists(g, x) && Q.SideOf(war, x) == '\0') Join(g, war, x, 'A');
                        if (Exists(g, "CCP") && Q.SideOf(war, "CCP") == '\0') Join(g, war, "CCP", 'D');
                        string staging = Owns(g, "MAN", "Kinchow") || Owns(g, "JAP", "Kinchow") ? "Kinchow" : Owns(g, "JAP", "Port Arthur") ? "Port Arthur" : "Seoul";
                        Units(g, "JAP", staging, UnitType.Inf, 4);
                        Units(g, "JAP", staging, UnitType.Art, 1);
                        if (Owns(g, "JAP", "Port Arthur")) Units(g, "JAP", "Port Arthur", UnitType.Inf, 2);
                        WarSupport(g, "KMT", 25);
                        // the War of Resistance: China fights on from the interior however much it loses
                        var kmt = g.Nations["KMT"];
                        kmt.Flags["resolve"] = 30;
                        kmt.WarSupport = Math.Max(kmt.WarSupport, 75);
                        // Chiang holds the government together for the whole war; the nation rallies behind it
                        kmt.Flags["revolution_cooldown"] = 120;
                        AddModifier(g, "KMT", "war_of_resistance", "The War of Resistance", 100, new Mods { WarSupport = 30, Stability = 10 });
                        // a Japanese division had the firepower, training and air support of three or four Chinese ones
                        AddModifier(g, "JAP", "imperial_army", "Imperial Japanese Army", 120, new Mods { Atk = 0.35, Def = 0.25, Org = 0.2, AirFtr = 0.2 });
                        // the Konoe cabinet's National Spiritual Mobilisation Movement (September 1937), then the Imperial Rule
                        // Assistance Association: the home front was held to the war until the surrender of August 1945
                        AddModifier(g, "JAP", "spiritual_mobilisation", "National Spiritual Mobilisation", 96, new Mods { WarSupport = 15 });
                        foreach (var x in new[] { "KMT", "SHX", "GXI", "YUN", "SZC", "MAC", "XNJ", "CCP" })
                            if (Exists(g, x)) AddModifier(g, x, "ill_equipped", "Ill-Equipped Divisions", 120, new Mods { Atk = -0.25, Def = -0.1 });
                    }),
                    O("Settle it locally", "−10 stability", 1, (g, t) => Stability(g, "JAP", -10)),
                },
            });
            L.Add(new EventDef
            {
                Id = "battle_of_shanghai", Title = "The Battle of Shanghai", Pic = "war", Who = new[] { "JAP" }, FromY = 1937, FromM = 8, UntilY = 1938, News = true,
                Trigger = (g, t) => SinoJapaneseWar(g) != null && Owns(g, "KMT", "Shanghai") && Controls(g, "KMT", "Shanghai"),
                Desc = "Chiang Kai-shek has thrown his German-trained divisions against the Japanese marines in Shanghai, to fight where the world can watch. Japan lands an army at Wusong.",
                Options = { O("Land at Wusong", "Japanese divisions land beside Shanghai", 10, (g, t) => { Units(g, "JAP", "Taitsang", UnitType.Inf, 3); Units(g, "JAP", "Taitsang", UnitType.Art, 1); }) },
            });
            L.Add(new EventDef
            {
                Id = "sino_soviet_pact", Title = "The Sino-Soviet Non-Aggression Pact", Pic = "diplomacy", Who = new[] { "RUS" }, FromY = 1937, FromM = 8, UntilY = 1939,
                Trigger = (g, t) => SinoJapaneseWar(g) != null && g.Nations["RUS"].Gov == Gov.Communist,
                Desc = "Stalin would keep Japan busy in China. Credits for aircraft, guns and lorries, and Soviet volunteer pilots, will flow to Chiang Kai-shek through Xinjiang.",
                Options = { O("Aid China", "Money, arms and volunteer pilots for the Nationalists", 10, (g, t) => { Rel(g, "RUS", "KMT", 30); Money(g, "KMT", 10e6); AddModifier(g, "KMT", "soviet_volunteers", "Soviet Volunteers", 36, new Mods { Atk = 0.03, AirFtr = 0.1 }); }) },
            });
            L.Add(new EventDef
            {
                Id = "capital_to_chungking", Title = "The Capital Moves to Chungking", Pic = "war", Who = new[] { "KMT" }, FromY = 1937, FromM = 11, UntilY = 1945,
                Trigger = (g, t) => SinoJapaneseWar(g) != null && Owns(g, "KMT", "Chungking") && !Controls(g, "KMT", "Nanking") && g.GetFlag("chungking") == 0,
                Desc = "Nanking has fallen and the Japanese army has turned the city into a slaughterhouse. The government moves up the Yangtze — to Hankow, and then beyond the Gorges to Chungking. Factories, universities and millions of refugees follow it west.",
                Options = { O("Trade space for time", "The capital moves to Chungking; +10 war support", 10, (g, t) => { Capital(g, "KMT", "Chungking"); WarSupport(g, "KMT", 10); Stability(g, "KMT", -5); Flag(g, "chungking"); foreach (var x in new[] { "USA", "GBR", "FRA" }) Rel(g, "KMT", x, 10); }) },
            });
            L.Add(new EventDef
            {
                Id = "yellow_river_dikes", Title = "The Yellow River Dikes", Pic = "disaster", Who = new[] { "KMT" }, FromY = 1938, FromM = 5, UntilY = 1939, News = true,
                Trigger = (g, t) => SinoJapaneseWar(g) != null && (Controls(g, "JAP", "Hsuchow") || Controls(g, "JAP", "Kaifeng")) && Controls(g, "KMT", "Chengchow"),
                Desc = "Xuzhou has fallen and Japanese armour drives for Zhengzhou and the Peking–Hankow railway. Breach the dikes at Huayuankou, and the Yellow River will stop them — and drown the farms of three provinces.",
                Options =
                {
                    O("Breach the dikes", "The Japanese advance is drowned; hundreds of thousands die", 10, (g, t) =>
                    {
                        var flood = Named(g, "Kaifeng", "Hwaiyang", "Kweiteh", "Yingchow", "Hsuchang", "Junning");
                        Weaken(g, "JAP", flood, 0.65);
                        foreach (var nm in new[] { "Kaifeng", "Hwaiyang", "Kweiteh", "Yingchow" }) Devastate(g, nm, 0.15, 100000);
                        Stability(g, "KMT", -5);
                    }),
                    O("Spare the farms", null, 1, null),
                },
            });
            L.Add(new EventDef
            {
                Id = "nomonhan", Title = "Khalkhin Gol", Pic = "war", Who = new[] { "JAP" }, FromY = 1939, FromM = 5, UntilY = 1940, News = true,
                Trigger = (g, t) => Exists(g, "MON") && g.Nations["MON"].Overlord == "RUS" && Exists(g, "MAN") && !Q.AtWar(g, "JAP", "RUS"),
                Desc = "The Kwantung Army has decided where the border between Manchukuo and Mongolia lies — on the Khalkha river — and will teach the Mongols and their Soviet friends a lesson.",
                Options =
                {
                    O("Cross the Khalkha", "A border war with the Soviets", 10, (g, t) =>
                    {
                        var war = DeclareWar(g, "JAP", "MON", new WarOptions { Name = "Khalkhin Gol", Isolated = true });
                        if (war != null) Join(g, war, "RUS", 'D');
                        Units(g, "RUS", "Kherlen", UnitType.Tank, 2);
                        Units(g, "RUS", "Kherlen", UnitType.Inf, 2);
                    }),
                    O("Keep to the line", null, 1, null),
                },
            });
            L.Add(new EventDef
            {
                Id = "nomonhan_ceasefire", Title = "Ceasefire at Nomonhan", Pic = "peace", Who = new[] { "RUS" }, FromY = 1939, FromM = 9, UntilY = 1941,
                Trigger = (g, t) => { var w = WarNamed(g, "Khalkhin Gol"); return w != null && g.Now - w.Started >= 3; },
                Desc = "Zhukov's tanks have encircled and destroyed the Japanese 23rd Division. In Moscow, Molotov and Ambassador Tōgō agree a ceasefire. Japan's army will look south, not north.",
                Options = { O("Agree the ceasefire", null, 10, (g, t) => { EndWar(g, WarNamed(g, "Khalkhin Gol")); Stability(g, "JAP", -5); Flag(g, "north_closed"); }) },
            });
            L.Add(new EventDef
            {
                Id = "reorganized_government", Title = "Wang Jingwei's Government", Pic = "politics", Who = new[] { "JAP" }, FromY = 1940, FromM = 3, UntilY = 1944, News = true,
                Trigger = (g, t) => SinoJapaneseWar(g) != null && Controls(g, "JAP", "Nanking") && !Exists(g, "RNG"),
                Desc = "Wang Jingwei, Sun Yat-sen's heir and Chiang's rival, has fled Chungking to make peace with Japan. In Nanking he returns to power as head of a Reorganized National Government — under the Blue Sky, White Sun, with a yellow pennant reading \"Peace, Anti-Communism, National Construction\".",
                Options =
                {
                    O("Recognise Wang Jingwei", "A collaborationist government for occupied central China", 10, (g, t) =>
                    {
                        var occupied = In(g, "Jiangsu", "Zhejiang", "Anhui").Where(id => g.Provinces[id].Owner == "KMT" && g.Provinces[id].Controller == "JAP").ToList();
                        if (!Rises(g, "RNG", occupied)) return;
                        Subject(g, "RNG", "JAP", SubjectKind.Puppet);
                        var w = SinoJapaneseWar(g);
                        if (w != null && Q.SideOf(w, "RNG") == '\0') Join(g, w, "RNG", 'A');
                        Capital(g, "RNG", "Nanking");
                    }),
                },
            });
            L.Add(new EventDef
            {
                Id = "hundred_regiments", Title = "The Hundred Regiments Offensive", Pic = "war", Who = new[] { "CCP" }, FromY = 1940, FromM = 8, UntilY = 1941, News = true,
                Trigger = (g, t) => SinoJapaneseWar(g) != null && InWar(SinoJapaneseWar(g), "CCP"),
                Desc = "Peng Dehuai's Eighth Route Army strikes the railways and blockhouses of North China all at once: the Zhengtai line is cut for a month. The Japanese answer will be \"kill all, burn all, loot all\".",
                Options = { O("Strike the railways", "Japanese troops in Shanxi and Zhili are weakened; +10 war support", 10, (g, t) => { Weaken(g, "JAP", In(g, "Shanxi", "Zhili"), 0.85); WarSupport(g, "CCP", 10); }) },
            });
            L.Add(new EventDef
            {
                Id = "new_fourth_army_incident", Title = "The New Fourth Army Incident", Pic = "war", Who = new[] { "KMT" }, FromY = 1941, FromM = 1, UntilY = 1942, News = true,
                Trigger = (g, t) => Exists(g, "CCP") && g.Nations["CCP"].Overlord == "KMT",
                Desc = "Ordered north of the Yangtze, the Communist New Fourth Army has been ambushed by Nationalist troops in southern Anhui; Ye Ting is a prisoner. The United Front survives in name only.",
                Options = { O("The front cracks", "Relations with the Communists collapse", 10, (g, t) => { Rel(g, "KMT", "CCP", -40); Stability(g, "CCP", -5); WarSupport(g, "CCP", 10); }) },
            });
            L.Add(new EventDef
            {
                Id = "lend_lease", Title = "American Aid", Pic = "economy", Who = new[] { "KMT" }, Scope = EventScope.Repeat, Cooldown = 12, FromY = 1941, FromM = 3, UntilY = 1945, UntilM = 8,
                Trigger = (g, t) => SinoJapaneseWar(g) != null && Exists(g, "USA") && Relations.Get(g, "USA", "KMT") > 0,
                Desc = "Lend-Lease supplies — trucks, guns, aircraft and money — reach Free China over the Burma Road, and when that is cut, over the Hump from India.",
                Options = { O("Accept American aid", "+$40 million", 10, (g, t) => Money(g, "KMT", 40e6)) },
            });
            L.Add(new EventDef
            {
                Id = "pearl_harbor", Title = "Strike South", Pic = "war", Who = new[] { "JAP" }, FromY = 1941, FromM = 12, UntilY = 1944, News = true,
                Trigger = (g, t) => SinoJapaneseWar(g) != null && Exists(g, "USA") && !Q.AtWar(g, "JAP", "USA"),
                Desc = "The American oil embargo leaves the fleet a year of fuel. Admiral Yamamoto's carriers can strike the Pacific Fleet at Pearl Harbor while the army seizes Malaya, Hong Kong, the Philippines and the oil of the Dutch East Indies.",
                Options =
                {
                    O("Climb Mount Niitaka", "War with the United States, Britain and the Netherlands", 10, (g, t) =>
                    {
                        var w = SinoJapaneseWar(g);
                        foreach (var x in new[] { "USA", "GBR", "HOL" }) if (Exists(g, x) && Q.SideOf(w, x) == '\0') Join(g, w, x, 'D');
                        if (Exists(g, "SIA") && Q.SideOf(w, "SIA") == '\0') Join(g, w, "SIA", 'A');
                        if (Exists(g, "FRA")) Access(g, "JAP", "FRA");
                        Naval.RemoveShips(g, "USA", ShipType.BB, 4);
                        Units(g, "JAP", "Takao", UnitType.Inf, 3);
                        Units(g, "JAP", Owns(g, "FRA", "Saigon") ? "Saigon" : "Takao", UnitType.Inf, 3);
                        Units(g, "JAP", "Naha", UnitType.Inf, 1);
                        WarSupport(g, "USA", 40);
                        Rel(g, "USA", "KMT", 30);
                    }),
                    O("Accept the American terms", "−25 stability; withdraw from China", 1, (g, t) => Stability(g, "JAP", -25)),
                },
            });
            L.Add(new EventDef
            {
                Id = "extraterritoriality", Title = "The End of Extraterritoriality", Pic = "diplomacy", Who = new[] { "KMT" }, FromY = 1943, FromM = 1, UntilY = 1945,
                Trigger = (g, t) => Exists(g, "KMT") && Q.AtWar(g, "KMT", "JAP") && Q.AtWar(g, "USA", "JAP"),
                Desc = "A century after the Treaty of Nanking, the United States and Britain give up their extraterritorial rights and concessions in China. The unequal treaties are over.",
                Options = { O("A hundred years of humiliation end", "+5 stability; nationalism grows", 10, (g, t) => { Stability(g, "KMT", 5); Pop(g, "KMT", Ideology.Nat, 5); Rel(g, "KMT", "USA", 10); Rel(g, "KMT", "GBR", 10); }) },
            });
            L.Add(new EventDef
            {
                Id = "cairo_conference", Title = "The Cairo Conference", Pic = "diplomacy", Who = new[] { "KMT" }, FromY = 1943, FromM = 11, UntilY = 1945, News = true,
                Trigger = (g, t) => Exists(g, "KMT") && Q.AtWar(g, "KMT", "JAP") && Q.AtWar(g, "USA", "JAP"),
                Desc = "Chiang Kai-shek sits with Roosevelt and Churchill as one of the Big Four. Their declaration: Manchuria, Formosa and the Pescadores shall be restored to the Republic of China; Korea shall be free.",
                Options = { O("China among the great powers", "Claims on Taiwan become cores", 10, (g, t) => { AddCores(g, "KMT", new[] { "Taihoku", "Shinchiku", "Taichu", "Tainan", "Takao", "Karenko" }); Stability(g, "KMT", 5); }) },
            });
            L.Add(new EventDef
            {
                Id = "china_quagmire", Title = "The China Quagmire", Pic = "war", Who = new[] { "JAP" }, FromY = 1938, FromM = 11, UntilY = 1941, News = true,
                Trigger = (g, t) => SinoJapaneseWar(g) != null && Exists(g, "KMT"),
                Desc = "Wuhan and Canton have fallen, but Chiang Kai-shek will not negotiate. A million Japanese soldiers hold the railways and the cities of a country that will not surrender; behind their lines the guerrillas own the countryside. The army asks for more men; the navy looks south.",
                Options =
                {
                    O("Hold what we have", "Japan's armies in China go over to the defensive until 1944; China digs in in the interior", 10, (g, t) =>
                    {
                        AddModifier(g, "JAP", "china_quagmire", "The China Quagmire", 64, new Mods { Atk = -0.45, Supply = -0.25 });
                        // ("trade space for time": the government in the interior will not treat however much is lost)
                        if (Exists(g, "KMT")) AddModifier(g, "KMT", "interior", "Defence of the Interior", 84, new Mods { Def = 0.3, WarSupport = 25 });
                        // no more great offensives into Free China until Ichi-Go (a computer-led Japan; the Pacific is another matter)
                        g.Nations["JAP"].Flags["hold:KMT"] = g.Now + 64;
                    }),
                    O("Drive on to Chungking", "−10 stability; the offensive continues", 1, (g, t) => Stability(g, "JAP", -10)),
                },
            });
            L.Add(new EventDef
            {
                Id = "resistance_continues", Title = "The War of Resistance Continues", Pic = "war", Who = new[] { "KMT" }, Scope = EventScope.Repeat, Cooldown = 6,
                FromY = 1938, FromM = 1, UntilY = 1945, UntilM = 8,
                Trigger = (g, t) => SinoJapaneseWar(g) != null && InWar(SinoJapaneseWar(g), "KMT") && g.Nations["KMT"].WarSupport < 50,
                Desc = "The bombers come over Chungking every clear night; the refugees keep walking west, carrying the factories and the universities on their backs. \"Trade space for time.\" There will be no surrender.",
                Options = { O("Fight on", "+20 war support", 10, (g, t) => WarSupport(g, "KMT", 20)), O("Seek terms", "−10 war support", 0, (g, t) => WarSupport(g, "KMT", -10)) },
            });
            L.Add(new EventDef
            {
                Id = "ichigo", Title = "Operation Ichi-Go", Pic = "war", Who = new[] { "JAP" }, FromY = 1944, FromM = 4, UntilY = 1945, News = true,
                Trigger = (g, t) => SinoJapaneseWar(g) != null && Controls(g, "JAP", "Wuchang"),
                Desc = "American bombers flying from airfields in south China threaten Japan itself. Half a million men will drive south from Hankow — to Changsha, Hengyang and Guilin — and open a land route to Indochina.",
                Options = { O("Launch Ichi-Go", "Eight Japanese divisions gather at Wuchang", 10, (g, t) =>
                {
                    ModsCalc.RemoveModifier(g, "JAP", "china_quagmire"); g.Nations["JAP"].Flags.Remove("hold:KMT");
                    // one campaigning season, April to December 1944
                    g.Flags["ichigo_until"] = g.Now + 7;
                    Units(g, "JAP", "Wuchang", UnitType.Inf, 6); Units(g, "JAP", "Wuchang", UnitType.Art, 2); Stability(g, "KMT", -8);
                    // the worst defeats of the war, but Chungking never considers terms: the Americans press Chiang to fight on
                    if (Exists(g, "KMT")) AddModifier(g, "KMT", "no_surrender", "No Surrender", 18, new Mods { WarSupport = 20 });
                }) },
            });
            L.Add(new EventDef
            {
                Id = "decisive_battle", Title = "The Decisive Battle", Pic = "war", Who = new[] { "JAP" }, FromY = 1944, FromM = 7, UntilY = 1945, UntilM = 7, News = true,
                Trigger = (g, t) => SinoJapaneseWar(g) != null && Exists(g, "JAP"),
                Desc = "Saipan has fallen and Tojo has resigned. The new cabinet promises one decisive battle that will bleed the Americans into a negotiated peace; schoolgirls drill with bamboo spears, and the newspapers speak of a hundred million dying together rather than surrender.",
                Options = { O("Fight to the last", "+25 war support, +10 stability until the war's end", 10, (g, t) => AddModifier(g, "JAP", "decisive_battle", "The Decisive Battle", 14, new Mods { WarSupport = 25, Stability = 10 })) },
            });
            L.Add(new EventDef
            {
                Id = "ichigo_spent", Title = "Ichi-Go Runs Out of Strength", Pic = "war", Who = new[] { "JAP" }, FromY = 1944, FromM = 10, UntilY = 1945, UntilM = 9, News = true,
                Trigger = (g, t) => SinoJapaneseWar(g) != null && g.GetFlag("ichigo_until") > 0 && g.Now >= g.GetFlag("ichigo_until"),
                Desc = "Guilin and Liuzhou have fallen and the corridor to Indochina is open, but the divisions that won it are spent. With the Americans in the Philippines and their bombers over the home islands, Imperial General Headquarters calls the armies in China back to the defensive.",
                Options = { O("Go over to the defensive", "No more offensives into Free China", 10, (g, t) => g.Nations["JAP"].Flags["hold:KMT"] = g.Now + 24) },
            });
            L.Add(new EventDef
            {
                Id = "ili_rebellion", Title = "The Ili Rebellion", Pic = "revolution", Who = new[] { "RUS" }, FromY = 1944, FromM = 11, UntilY = 1946, News = true,
                Trigger = (g, t) => !Exists(g, "ETR") && g.Nations["RUS"].Gov == Gov.Communist && (Owns(g, "XNJ", "Kulja") || Owns(g, "KMT", "Kulja")),
                Desc = "With Soviet arms and officers, Kazakh and Uyghur insurgents have taken Kulja and proclaimed an East Turkestan Republic in the three districts of Ili, Tarbagatai and Altai.",
                Options = { O("Support the rebels", "A Soviet-backed East Turkestan Republic", 10, (g, t) => { if (Rises(g, "ETR", Named(g, "Kulja", "Chuguchak", "Sharasume"))) { Subject(g, "ETR", "RUS", SubjectKind.Client); Units(g, "ETR", "Kulja", UnitType.Cav, 2); } }) },
            });
            L.Add(new EventDef
            {
                Id = "soviet_invasion_manchuria", Title = "August Storm", Pic = "war", Who = new[] { "RUS" }, FromY = 1945, FromM = 8, UntilY = 1946, News = true,
                Trigger = (g, t) => SinoJapaneseWar(g) != null && Exists(g, "JAP") && Q.SideOf(SinoJapaneseWar(g), "RUS") == '\0',
                Desc = "Three months after Germany's surrender, as promised at Yalta, a million and a half Soviet soldiers cross into Manchuria from three sides.",
                Options =
                {
                    O("Attack Manchukuo", "The Soviet Union and Mongolia enter the war against Japan", 10, (g, t) =>
                    {
                        var w = SinoJapaneseWar(g);
                        // the Neutrality Pact and every other tie with Tokyo is torn up
                        foreach (var x in new[] { "RUS", "MON" }) if (Exists(g, x) && g.Nations[x].Faction != null) Diplomacy.LeaveFaction(g, x);
                        Join(g, w, "RUS", 'D');
                        if (Exists(g, "MON") && Q.SideOf(w, "MON") == '\0') Join(g, w, "MON", 'D');
                        Units(g, "RUS", "Chita", UnitType.Inf, 6); Units(g, "RUS", "Chita", UnitType.Tank, 3);
                        Units(g, "RUS", "Vladivostok", UnitType.Inf, 4); Units(g, "RUS", "Blagoveshchensk", UnitType.Inf, 2);
                    }),
                },
            });
            L.Add(new EventDef
            {
                Id = "japan_surrenders", Title = "The Jewel Voice Broadcast", Pic = "peace", Who = new[] { "JAP" }, FromY = 1945, FromM = 8, UntilY = 1947, News = true,
                Trigger = (g, t) => { var w = SinoJapaneseWar(g); return w != null && InWar(w, "USA") && (InWar(w, "RUS") || g.Date.Y >= 1946); },
                Desc = "Two cities destroyed by atomic bombs, the Soviet armies in Manchuria: the Emperor speaks to his people for the first time, \"to endure the unendurable\". In Nanking, General Okamura will surrender a million men to the Republic of China.",
                Options = { O("Accept the Potsdam Declaration", "Japan surrenders", 10, (g, t) => { var w = SinoJapaneseWar(g); if (w != null) Diplomacy.Capitulate(g, w, "JAP"); }) },
            });
            L.Add(new EventDef
            {
                Id = "sino_soviet_treaty", Title = "The Sino-Soviet Treaty of Friendship", Pic = "diplomacy", Who = new[] { "KMT" }, FromY = 1945, FromM = 8, UntilY = 1946,
                Trigger = (g, t) => Exists(g, "KMT") && Exists(g, "MON") && g.Nations["RUS"].Gov == Gov.Communist,
                Desc = "To buy Stalin's recognition and his withdrawal from Manchuria, T. V. Soong signs away Outer Mongolia — after a plebiscite — and a share in the Manchurian railways and Port Arthur.",
                Options = { O("Recognise Mongolia's independence", null, 10, (g, t) => { foreach (var p in g.Provinces) if (p != null && p.Cores.Contains("MON")) p.Claims.Remove("KMT"); Rel(g, "KMT", "RUS", 20); }) },
            });

            // ================================================================ 1945–1950: the civil war and after
            L.Add(new EventDef
            {
                Id = "chinese_civil_war", Title = "The Civil War Resumes", Pic = "war", Who = new[] { "KMT" }, FromY = 1946, FromM = 6, UntilY = 1950, News = true,
                Trigger = (g, t) => g.GetFlag("japan_surrendered") > 0 && !Q.AtWar(g, "KMT", "CCP") && (!Exists(g, "CCP") || g.Nations["CCP"].Overlord == "KMT") && g.GetFlag("coalition_talks") == 0,
                Desc = "Marshall's truce has broken down. In Manchuria, Lin Biao's armies have taken the Japanese arsenals the Soviets left behind; the Nationalists hold the cities and the railways. Chiang Kai-shek gives the order to attack the Communist areas.",
                Options =
                {
                    O("Destroy the Communists", "Full civil war", 10, (g, t) => CivilWarBegins(g)),
                    O("Seek a coalition government", "−10 stability; the Communists will choose their moment", 1, (g, t) => { Stability(g, "KMT", -10); Flag(g, "coalition_talks"); }),
                },
            });
            L.Add(new EventDef
            {
                Id = "communists_rise", Title = "The People's Liberation Army Attacks", Pic = "war", Who = new[] { "CCP" }, FromY = 1947, FromM = 1, UntilY = 1950, News = true,
                Trigger = (g, t) => Exists(g, "KMT") && g.Nations["CCP"].Overlord == "KMT" && g.GetFlag("coalition_talks") > 0 && !Q.AtWar(g, "KMT", "JAP"),
                Desc = "The coalition talks have failed. Mao Zedong orders the People's Liberation Army over to the offensive.",
                Options = { O("Liberate China", "Full civil war", 10, (g, t) => CivilWarBegins(g)) },
            });
            L.Add(new EventDef
            {
                Id = "land_reform_recruits", Title = "Land to the Tiller", Pic = "revolution", Who = new[] { "CCP" }, Scope = EventScope.Repeat, Cooldown = 6,
                FromY = 1946, FromM = 9, UntilY = 1949, UntilM = 12,
                Trigger = (g, t) => CivilWar(g) != null && InWar(CivilWar(g), "CCP"),
                Desc = "Work teams divide the landlords' fields among the poor peasants of the liberated areas. Their sons join the People's Liberation Army to defend the land they have been given.",
                Options = { O("Expand the army", "Five new divisions", 10, (g, t) => { var n = g.Nations["CCP"]; if (n.Capital > 0) Units(g, "CCP", g.Provinces[n.Capital].Name, UnitType.Inf, 5); Manpower(g, "CCP", 300_000); }) },
            });
            L.Add(new EventDef
            {
                Id = "nationalist_defections", Title = "Defections in the Nationalist Ranks", Pic = "war", Who = new[] { "KMT" }, Scope = EventScope.Repeat, Cooldown = 6,
                FromY = 1948, FromM = 1, UntilY = 1949, UntilM = 12,
                Trigger = (g, t) => CivilWar(g) != null && InWar(CivilWar(g), "KMT"),
                Desc = "Whole divisions are going over to the Communists with their American weapons. Generals open negotiations; garrisons surrender without a fight.",
                Options = { O("Hold the line", "A fifth of the army goes over to the Communists; −5 stability, −10 war support", 10, (g, t) =>
                {
                    Stability(g, "KMT", -5); WarSupport(g, "KMT", -10);
                    var ccp = N(g, "CCP");
                    if (ccp == null || !ccp.Alive || ccp.Capital <= 0) return;
                    var kmtUnits = g.Units.Values.Where(u => u.Owner == "KMT" && u.Battle == 0 && u.Transit == null).OrderBy(u => u.Id % 7).ToList();
                    int n = kmtUnits.Count / 5;
                    foreach (var u in kmtUnits.Take(n))
                    {
                        u.Owner = "CCP"; u.Formation = 0; u.General = null; u.Order = null; u.Path.Clear(); u.EdgeKm = 0; u.InCity = false; u.Join = 0; u.After = null;
                        u.Prov = ccp.Capital;
                        Formations.AssignNew(g, u);
                    }
                    Cache.TouchUnits(g);
                }) },
            });
            // the three great campaigns of 1948–49 and the crossing of the Yangtze: whole armies surrender or go over with
            // their provinces (a Nationalist player may refuse and fight on, at a price)
            foreach (var (id, title, y, m, desc, regions, lat) in new (string, string, int, int, string, string[], double)[]
            {
                ("liaoshen", "The Liaoshen Campaign", 1948, 9,
                    "Lin Biao's Northeast Field Army has cut the corridor at Jinzhou. Wei Lihuang's armies in Changchun and Mukden, the best-equipped the Nationalists have, are trapped; Changchun's garrison, starved for five months, goes over.",
                    new[] { "Fengtian", "Jilin", "Heilongjiang" }, -90),
                ("huaihai", "The Huaihai Campaign", 1948, 11,
                    "Half a million men are encircled on the plains round Xuzhou. The peasants of the liberated areas push the PLA's supplies forward in wheelbarrows; Du Yuming's armies run out of food and ammunition in the snow.",
                    new[] { "Shandong", "Henan", "Jiangsu", "Anhui" }, 32.4),
                ("pingjin", "The Pingjin Campaign", 1949, 1,
                    "Tientsin has been stormed. Fu Zuoyi, surrounded in Peking with two hundred thousand men, negotiates the city's peaceful surrender rather than see it destroyed.",
                    new[] { "Zhili", "Shanxi", "Inner Mongolia" }, -90),
                ("yangtze_crossing", "The Crossing of the Yangtze", 1949, 4,
                    "A million men cross the river on a front of five hundred kilometres in a single night. Nanking falls without a fight; Shanghai, Hangchow, Wuhan and Xi'an follow.",
                    new[] { "Jiangsu", "Anhui", "Zhejiang", "Jiangxi", "Hubei", "Shaanxi", "Henan", "Shandong" }, -90),
                ("southwest_campaign", "The Last Campaigns", 1949, 10,
                    "Canton has fallen; the governors of Hunan, Yunnan and Xinjiang declare for the People's Republic; Chongqing and Chengdu fall in December. What is left of the Nationalist armies retreats to Hainan and Taiwan.",
                    new[] { "Hunan", "Fujian", "Guangdong", "Guangxi", "Guizhou", "Yunnan", "Sichuan", "Gansu", "Qinghai", "Xinjiang", "Zhili", "Shanxi", "Inner Mongolia", "Fengtian", "Jilin", "Heilongjiang" }, -90),
            })
            {
                var regs = regions;
                double minLat = lat;
                // the Nationalists' own provinces and those of the generals who answer to Nanking (Yan Xishan, the Ma, Lu Han)
                List<int> Falls(GameState g) => In(g, regs).Where(p =>
                {
                    string o = g.Provinces[p].Owner;
                    return (o == "KMT" || Exists(g, o) && g.Nations[o].Overlord == "KMT") && g.Provinces[p].Lat > minLat;
                }).ToList();
                bool last = id == "southwest_campaign";
                L.Add(new EventDef
                {
                    Id = id, Title = title, Pic = "war", Who = new[] { "KMT" }, FromY = y, FromM = m, UntilY = 1951, News = true,
                    Trigger = (g, t) => CivilWar(g) != null && InWar(CivilWar(g), "KMT") && InWar(CivilWar(g), "CCP") && Falls(g).Count > 0,
                    Desc = desc,
                    Options =
                    {
                        O("The armies there surrender", "The provinces and the divisions in them go over to the Communists; −10 war support", 10, (g, t) =>
                        {
                            foreach (var grp in Falls(g).GroupBy(p => g.Provinces[p].Owner).ToList())
                            {
                                foreach (int p in grp) Diplomacy.TransferProvince(g, p, "CCP");
                                Defect(g, grp, grp.Key, "CCP");
                            }
                            WarSupport(g, "KMT", -10);
                            Stability(g, "KMT", -5);
                            // the Nationalist armies that are left no longer attack: they hold what they can, and fall back
                            // (a computer-led Nanking only)
                            g.Nations["KMT"].Flags["sitzkrieg"] = Math.Max(g.Nations["KMT"].GetFlag("sitzkrieg"), g.Now + 30);
                            Cache.TouchDiplo(g);
                            if (last) StraitStandoff(g);
                        }),
                        O("Fight to the last", "The provinces are held for now; −15 stability, the army exhausted", 1, (g, t) =>
                        {
                            Stability(g, "KMT", -15);
                            AddModifier(g, "KMT", "last_stand_" + id, "Fighting to the Last", 12, new Mods { Org = -0.2 });
                        }),
                    },
                });
            }
            L.Add(new EventDef
            {
                Id = "gold_yuan", Title = "The Gold Yuan", Pic = "economy", Who = new[] { "KMT" }, FromY = 1948, FromM = 8, UntilY = 1949, News = true,
                Trigger = (g, t) => CivilWar(g) != null && InWar(CivilWar(g), "KMT"),
                Desc = "To stop the inflation, a new currency: the gold yuan, three million old fabi each, with private gold and silver called in. Within weeks the presses are running again; by spring a sack of notes buys a bag of rice.",
                Options = { O("Issue the gold yuan", "Prices multiply; −15 stability", 10, (g, t) => { Inflation(g, "KMT", 4.0); Stability(g, "KMT", -15); }) },
            });
            L.Add(new EventDef
            {
                Id = "peoples_republic", Title = "The People's Republic of China", Pic = "politics", Who = new[] { "CCP" }, FromY = 1949, FromM = 10, UntilY = 1955, News = true,
                Trigger = (g, t) => Owns(g, "CCP", "Peking") && g.GetFlag("prc") == 0,
                Desc = "From the Gate of Heavenly Peace, Mao Zedong proclaims the People's Republic. \"The Chinese people have stood up.\"",
                Options = { O("“The Chinese people have stood up”", "The Communists rule from Peking", 10, (g, t) => { Flag(g, "prc"); Rename(g, "CCP", "People's Republic of China"); Capital(g, "CCP", "Peking"); Stability(g, "CCP", 15); }) },
            });
            L.Add(new EventDef
            {
                Id = "retreat_to_taiwan", Title = "The Retreat to Taiwan", Pic = "war", Who = new[] { "KMT" }, FromY = 1949, FromM = 6, UntilY = 1955, News = true,
                Trigger = (g, t) => Exists(g, "KMT") && Owns(g, "KMT", "Taihoku") && Exists(g, "CCP") && Owns(g, "CCP", "Nanking") && g.GetFlag("taipei") == 0,
                Desc = "Nanking, Shanghai, Canton and Chungking have fallen. The government, the gold reserves, the palace treasures and two million soldiers and refugees cross the strait to Taiwan.",
                Options = { O("Make Taipei the capital", null, 10, (g, t) => { Capital(g, "KMT", "Taihoku"); Flag(g, "taipei"); }) },
            });
            L.Add(new EventDef
            {
                Id = "korean_war", Title = "The Korean War", Pic = "war", Who = new[] { "NKO" }, FromY = 1950, FromM = 6, UntilY = 1953, News = true,
                Trigger = (g, t) => Exists(g, "NKO") && Exists(g, "SKO") && !Q.AtWar(g, "NKO", "SKO"),
                Desc = "With Stalin's consent and Soviet tanks, Kim Il-sung's army crosses the 38th parallel at dawn.",
                Options =
                {
                    O("Unify Korea", "War with South Korea and the United States", 10, (g, t) =>
                    {
                        Free(g, "NKO"); Free(g, "SKO");
                        var war = DeclareWar(g, "NKO", "SKO", new WarOptions { Name = "Korean War", Isolated = true });
                        if (war != null && Exists(g, "USA")) { Join(g, war, "USA", 'D'); Units(g, "USA", "Fusan", UnitType.Inf, 3); Units(g, "USA", "Fusan", UnitType.Tank, 1); }
                        Units(g, "NKO", "Pyongyang", UnitType.Inf, 4); Units(g, "NKO", "Pyongyang", UnitType.Tank, 1);
                    }),
                    O("Wait", null, 1, null),
                },
            });
            L.Add(new EventDef
            {
                Id = "peoples_volunteers", Title = "The Chinese People's Volunteers", Pic = "war", Who = new[] { "CCP" }, FromY = 1950, FromM = 10, UntilY = 1953, News = true,
                Trigger = (g, t) => { var w = WarNamed(g, "Korean War"); return w != null && Exists(g, "NKO") && Count(g, "NKO") <= 4 && Q.SideOf(w, "CCP") == '\0'; },
                Desc = "American troops are driving for the Yalu. Peng Dehuai will lead a quarter of a million \"volunteers\" across the river by night.",
                Options = { O("Resist America, aid Korea", "China enters the Korean War", 10, (g, t) => { var w = WarNamed(g, "Korean War"); Join(g, w, "CCP", 'A'); Units(g, "CCP", "Antung", UnitType.Inf, 8); }) },
            });

            // ================================================================ the rest of Asia
            L.Add(new EventDef
            {
                Id = "aguinaldo_captured", Title = "Aguinaldo Captured", Pic = "war", Who = new[] { "USA" }, FromY = 1901, FromM = 3, UntilY = 1902, News = true,
                Trigger = (g, t) => WarNamed(g, "Philippine–American War") != null,
                Desc = "Colonel Funston's Macabebe scouts, posing as prisoners, have taken Emilio Aguinaldo in his hideout at Palanan. He swears allegiance to the United States.",
                Options = { O("Announce the capture", "Philippine war support falls", 10, (g, t) => { WarSupport(g, "PHI", -25); Stability(g, "PHI", -10); }) },
            });
            L.Add(new EventDef
            {
                Id = "korea_annexed", Title = "Annexation of Korea", Pic = "crown", Who = new[] { "JAP" }, FromY = 1910, FromM = 8, News = true,
                Trigger = (g, t) => g.GetFlag("korea_protectorate") > 0 && Exists(g, "KOR"),
                Desc = "Korea has been a Japanese protectorate since 1905; the Emperor Gojong was deposed in 1907 and the army disbanded. The Resident-General proposes to end the pretence and annex the peninsula outright.",
                Options =
                {
                    O("Annex Korea", null, 10, (g, t) => { Annex(g, "KOR", "JAP"); foreach (var p in g.Provinces) if (p != null && p.Owner == "JAP" && p.Cores.Contains("KOR")) p.Colony = true; }),
                    O("Maintain the protectorate", null, 1, (g, t) => Access(g, "JAP", "KOR")),
                },
            });
            L.Add(new EventDef
            {
                Id = "siam_cessions", Title = "The Franco-Siamese and Anglo-Siamese Treaties", Pic = "diplomacy", Who = new[] { "SIA" }, FromY = 1907, FromM = 3, UntilY = 1910,
                Trigger = (g, t) => Owns(g, "SIA", "Battambang"),
                Desc = "To end the extraterritorial rights of French and British subjects, King Chulalongkorn cedes Battambang and Siem Reap to French Cambodia, and Kedah, Kelantan and Terengganu to British Malaya.",
                Options = { O("Cede the provinces", "Siam keeps its independence and its law courts", 10, (g, t) => { CedeIfOwned(g, new[] { "Battambang" }, "SIA", "FRA"); CedeIfOwned(g, new[] { "Alor Setar", "Kota Bharu", "Kuala Terengganu" }, "SIA", "GBR"); Rel(g, "SIA", "FRA", 20); Rel(g, "SIA", "GBR", 20); }) },
            });
            L.Add(new EventDef
            {
                Id = "philippine_independence", Title = "Philippine Independence", Pic = "politics", Who = new[] { "USA" }, FromY = 1946, FromM = 7, UntilY = 1950, News = true,
                Trigger = (g, t) => !Exists(g, "PHI") && Owns(g, "USA", "Manila") && !Q.IsAtWar(g, "USA"),
                Desc = "As promised by the Tydings–McDuffie Act, the Commonwealth of the Philippines becomes an independent republic on the Fourth of July.",
                Options = { O("Grant independence", "The Philippines become independent; the army comes home", 10, (g, t) => { Release(g, "PHI", "USA"); Rel(g, "PHI", "USA", 60); GoHome(g, "USA"); }) },
            });
            L.Add(new EventDef
            {
                Id = "indian_independence", Title = "Indian Independence", Pic = "politics", Who = new[] { "GBR" }, FromY = 1947, FromM = 8, UntilY = 1950, News = true,
                Trigger = (g, t) => Owns(g, "GBR", "Delhi") && !Exists(g, "IND"),
                Desc = "At the stroke of the midnight hour, India awakes to freedom — and partition.",
                Options = { O("Transfer power", "India becomes independent", 10, (g, t) => { var india = In(g, "India").Where(id => g.Provinces[id].Owner == "GBR" && !new[] { "Colombo", "Trincomalee" }.Contains(g.Provinces[id].Name)).ToList(); Release(g, "IND", "GBR", india); }) },
            });
            L.Add(new EventDef
            {
                Id = "burmese_independence", Title = "Burmese Independence", Pic = "politics", Who = new[] { "GBR" }, FromY = 1948, FromM = 1, UntilY = 1950, News = true,
                Trigger = (g, t) => Owns(g, "GBR", "Rangoon") && !Exists(g, "BRM"),
                Desc = "Aung San's party has won the elections; Aung San himself has been assassinated. Burma leaves the Empire and the Commonwealth.",
                Options = { O("Transfer power", null, 10, (g, t) => Release(g, "BRM", "GBR", In(g, "Burma").Where(id => g.Provinces[id].Owner == "GBR").ToList())) },
            });
            L.Add(new EventDef
            {
                Id = "indonesian_revolution", Title = "Merdeka!", Pic = "revolution", Who = new[] { "HOL" }, FromY = 1945, FromM = 9, UntilY = 1948, News = true,
                Trigger = (g, t) => !Exists(g, "INS") && Owns(g, "HOL", "Batavia") && (g.GetFlag("japan_surrendered") > 0 || g.Date.Y >= 1946),
                Desc = "Sukarno and Hatta have proclaimed the independence of Indonesia. The Dutch return with British help to reclaim their colony.",
                Options =
                {
                    O("Restore Dutch rule", "War with the Republic of Indonesia", 10, (g, t) =>
                    {
                        if (!Rises(g, "INS", In(g, "East Indies").Where(id => g.Provinces[id].Owner == "HOL" && new[] { "Jogjakarta", "Madiun", "Kediri", "Malang", "Semarang" }.Contains(g.Provinces[id].Name)))) return;
                        Units(g, "INS", "Jogjakarta", UnitType.Inf, 3);
                        Capital(g, "INS", "Jogjakarta");
                        DeclareWar(g, "HOL", "INS", new WarOptions { Name = "Indonesian National Revolution", Isolated = true });
                    }),
                    O("Negotiate", null, 1, (g, t) => Release(g, "INS", "HOL", In(g, "East Indies", "Borneo").Where(id => g.Provinces[id].Owner == "HOL").ToList())),
                },
            });
            L.Add(new EventDef
            {
                Id = "round_table_conference", Title = "The Round Table Conference", Pic = "peace", Who = new[] { "HOL" }, FromY = 1949, FromM = 12, UntilY = 1952, News = true,
                Trigger = (g, t) => WarNamed(g, "Indonesian National Revolution") != null,
                Desc = "Under American pressure, the Netherlands transfers sovereignty over the East Indies — all but West New Guinea — to the United States of Indonesia.",
                Options = { O("Transfer sovereignty", null, 10, (g, t) => { EndWar(g, WarNamed(g, "Indonesian National Revolution")); foreach (int id in In(g, "East Indies", "Borneo").Where(id => g.Provinces[id].Owner == "HOL")) Diplomacy.TransferProvince(g, id, "INS"); }) },
            });
            L.Add(new EventDef
            {
                Id = "august_revolution", Title = "The August Revolution", Pic = "revolution", Who = new[] { "FRA" }, FromY = 1945, FromM = 9, UntilY = 1947, News = true,
                Trigger = (g, t) => !Exists(g, "VNM") && Owns(g, "FRA", "Hanoi") && (g.GetFlag("japan_surrendered") > 0 || g.Date.Y >= 1946),
                Desc = "In Ba Dinh square, Ho Chi Minh reads a declaration of independence that begins with the words of Thomas Jefferson. The French intend to return.",
                Options =
                {
                    O("Reconquer Indochina", "War with the Viet Minh", 10, (g, t) =>
                    {
                        if (!Rises(g, "VNM", Named(g, "Hanoi", "Thanh Hoa", "Vinh", "Cao Bang", "Lang Son", "Dien Bien Phu", "Lao Cai").Where(id => g.Provinces[id].Owner == "FRA"))) return;
                        Units(g, "VNM", "Cao Bang", UnitType.Inf, 3);
                        DeclareWar(g, "FRA", "VNM", new WarOptions { Name = "First Indochina War", Isolated = true });
                    }),
                    O("Recognise Vietnam within the French Union", null, 1, (g, t) => Release(g, "VNM", "FRA", Named(g, "Hanoi", "Haiphong", "Thanh Hoa", "Vinh", "Hue", "Cao Bang", "Lang Son", "Lao Cai", "Dien Bien Phu").Where(id => g.Provinces[id].Owner == "FRA").ToList())),
                },
            });

            _list = L;
            return L;
        }

        static List<EventDef> _list;

        // ---- the opening of the campaign ---------------------------------------------------------------------------

        /// <summary>
        /// The campaign opens the day after the abdication. The years from 1900 are played out as they happened: each
        /// historical event's historical choice takes effect on its date, in order, and the wars of those years end as
        /// they did (the Boxer Protocol, Aguinaldo's surrender, the Treaty of Portsmouth, the abdication). Whatever was
        /// raised for those wars is then stood down: the setup places the armies of 1912 afresh.
        /// </summary>
        public static void ReplayTo(GameState g, GameDate until)
        {
            if (_list == null) Build();
            string player = g.Player;
            g.Player = null; // (nobody is carried over to the revolution: in 1912 the player chooses a side)
            int end = until.Index;
            var steps = new List<(int at, int seq, string id, Action act)>();
            int seq = 0;
            // the wars of 1900–1905, settled as they were settled
            var settled = new HashSet<string> { "boxer_uprising", "russia_occupies_manchuria", "russo_japanese_war", "tsushima", "aguinaldo_captured" };
            steps.Add((new GameDate(1900, 6).Index, seq++, "boxer_uprising", () => Flag(g, "boxers")));
            steps.Add((new GameDate(1901, 9).Index, seq++, "boxer_protocol", () => BoxerProtocol(g)));
            steps.Add((new GameDate(1902, 4).Index, seq++, "aguinaldo_captured", () =>
            {
                EndWar(g, WarNamed(g, "Philippine–American War"));
                Annex(g, "PHI", "USA");
            }));
            steps.Add((new GameDate(1905, 9).Index, seq++, "treaty_of_portsmouth", () => Events.ById["treaty_of_portsmouth"].Options[0].Effect(g, "RUS")));
            foreach (var e in _list)
            {
                if (e.Manual || e.Scope != EventScope.Global || e.FromY <= 0 || settled.Contains(e.Id)) continue;
                int at = new GameDate(e.FromY, Math.Max(1, e.FromM)).Index;
                if (at > end) continue;
                var ev = e;
                steps.Add((at, seq++, e.Id, () =>
                {
                    var opt = ev.Options.OrderByDescending(o => o.Ai).FirstOrDefault();
                    string who = ev.Who != null && ev.Who.Length > 0 ? ev.Who[0] : null;
                    if (who != null && !Exists(g, who)) return;
                    opt?.Effect?.Invoke(g, who);
                }));
            }
            int now = g.Now;
            foreach (var step in steps.OrderBy(x => x.at).ThenBy(x => x.seq))
            {
                if (step.at > now) { Age(g, step.at - now); now = step.at; }
                g.Date = new GameDate(1900 + step.at / 12, step.at % 12 + 1);
                step.act();
                g.FiredEvents[step.id] = step.at;
            }
            // the risings before Wuchang (each crushed within days)
            Flag(g, "risings", 8);
            if (end > now) Age(g, end - now);
            // no war of those years outlives them; nobody occupies what is not theirs
            foreach (var w in g.Wars.ToList()) EndWar(g, w);
            foreach (var key in g.Flags.Keys.Where(k => k.StartsWith("occupation:")).ToList()) g.Flags.Remove(key);
            foreach (var p in g.Provinces) if (p != null && p.Id > 0) p.Controller = p.Owner;
            g.Units.Clear();
            g.Formations.Clear();
            foreach (var n in g.Nations.Values) n.Generals.Clear();
            g.Pending.Clear();
            g.Log.Clear();
            g.Date = until;
            g.Player = player;
            Cache.TouchUnits(g);
            Cache.TouchDiplo(g);
            Cache.TouchMods(g);
        }

        /// <summary>
        /// December 1949: the mainland is lost. Half the Nationalist soldiers still on it reach Taiwan, the rest surrender;
        /// the war settles into a stand-off across the strait (no peace is ever signed).
        /// </summary>
        static void StraitStandoff(GameState g)
        {
            var taiwan = new HashSet<int>(In(g, "Taiwan"));
            int taipei = P(g, "Taihoku");
            bool haveTaiwan = g.Provinces[taipei].Owner == "KMT";
            int k = 0;
            foreach (var u in g.Units.Values.Where(u => u.Owner == "KMT" && !taiwan.Contains(u.Prov)).ToList())
            {
                if (haveTaiwan && k++ % 2 == 0)
                {
                    u.Prov = taipei; u.Path.Clear(); u.Order = null; u.Battle = 0; u.EdgeKm = 0; u.Transit = null;
                    u.Join = 0; u.After = null; u.GoalProv = 0; u.SpotProv = 0; u.InCity = false; u.Str = Math.Min(u.Str, 60);
                }
                else g.Units.Remove(u.Id);
            }
            if (haveTaiwan) DisbandTo(g, "KMT", 20);
            var w = CivilWar(g);
            if (w != null) EndWar(g, w);
            if (haveTaiwan) Capital(g, "KMT", "Taihoku");
            WarlordsGoOver(g);
            Rel(g, "KMT", "CCP", -100);
            Flag(g, "strait_standoff");
            Cache.TouchUnits(g);
        }

        /// <summary>
        /// 1949: the generals who answered to Nanking, and the last cliques, go over to the Communists with their provinces
        /// (Yan Xishan's Taiyuan falls in April, the Ma in August, Xinjiang's governor declares for the People's Republic in
        /// September, Lu Han's Yunnan in December).
        /// </summary>
        static void WarlordsGoOver(GameState g)
        {
            if (!Exists(g, "CCP")) return;
            foreach (var x in new[] { "SHX", "GXI", "YUN", "SZC", "MAC", "GMJ", "ZHI", "ANH", "FNG", "XNJ" })
                if (Exists(g, x) && x != g.Player && !g.Wars.Any(w => InWar(w, x) && !InWar(w, "CCP"))) Annex(g, x, "CCP");
        }

        /// <summary>The Four-Power Treaty of 1921 replaces the Anglo-Japanese Alliance, which lapses in 1923.</summary>
        static void EndAngloJapaneseAlliance(GameState g)
        {
            var f = g.Factions.FirstOrDefault(x => x.Name == "Anglo-Japanese Alliance");
            if (f == null) return;
            foreach (var m in f.Members) if (g.Nations.TryGetValue(m, out var mn) && mn.Faction == f.Id) mn.Faction = null;
            g.Factions.Remove(f);
            GameLog.Add(g, "The Anglo-Japanese Alliance lapses, replaced by the Four-Power Treaty.", LogKind.Diplo, 0, "GBR", "JAP");
            Cache.TouchDiplo(g);
        }

        /// <summary>Months pass: timed modifiers and reparations run down.</summary>
        static void Age(GameState g, int months)
        {
            foreach (var n in g.Nations.Values)
            {
                n.Modifiers.RemoveAll(m => m.Months > 0 && m.Months <= months);
                foreach (var m in n.Modifiers) if (m.Months > 0) m.Months -= months;
                foreach (var r in n.Reparations) r.Months -= months;
                n.Reparations.RemoveAll(r => r.Months <= 0);
            }
        }

        // ---- the great turning points ---------------------------------------------------------------------------------

        static void BoxerProtocol(GameState g)
        {
            // the Eight Nations' wartime coalition does not outlive the war
            foreach (var f in g.Factions.Where(f => f.Id != "dual_alliance").ToList())
            {
                foreach (var m in f.Members) if (g.Nations.TryGetValue(m, out var mn)) mn.Faction = null;
                g.Factions.Remove(f);
            }
            Cache.TouchDiplo(g);
            var w = WarNamed(g, "Boxer Rebellion");
            // what Russia held in Manchuria when the shooting stopped, it keeps holding
            var russian = In(g, Manchuria).Where(id => g.Provinces[id].Controller == "RUS").ToList();
            if (w != null) EndWar(g, w);
            if (g.GetFlag("russia_in_manchuria") > 0) Occupy(g, russian, "RUS", 1905, 9);
            // the indemnity: 450 million taels over 39 years, about a fifth of the Qing's revenue, shared among the powers
            foreach (var (tag, share) in new[] { ("RUS", 0.058), ("GER", 0.04), ("FRA", 0.032), ("GBR", 0.022), ("JAP", 0.015), ("USA", 0.015) })
                if (Exists(g, tag)) AddReparations(g, "CHI", tag, share, 468);
            g.Provinces[P(g, "Tientsin")].Fort = 0; // the Taku forts razed
            Stability(g, "CHI", -10);
            WarSupport(g, "CHI", -20);
            Flag(g, "boxer_protocol");
        }

        /// <summary>October 1911: Wuchang rises; the player leading China goes over to the revolution.</summary>
        static void Xinhai(GameState g)
        {
            Rename(g, "KMT", "Hubei Military Government");
            Rises(g, "KMT", In(g, "Hubei"), "CHI");
            if (!Exists(g, "KMT")) return;
            Capital(g, "KMT", "Wuchang");
            Units(g, "KMT", "Wuchang", UnitType.Inf, 2);
            var kmt = g.Nations["KMT"];
            kmt.WarSupport = 70;
            kmt.Stability = 55;
            Politics.SetGovernment(g, "KMT", Gov.Republic, rename: false, silent: true);
            DeclareWar(g, "KMT", "CHI", new WarOptions { Name = "Xinhai Revolution", Isolated = true });
            Flag(g, "xinhai", g.Now);
            Stability(g, "CHI", -10);
            PlayerGoesOver(g, "CHI", "KMT");
        }

        /// <summary>February 1912: the Qing abdicates; Yuan Shikai's Republic in Peking, the revolutionaries' south autonomous.</summary>
        static void Abdication(GameState g)
        {
            var w = WarNamed(g, "Xinhai Revolution");
            if (w != null) EndWar(g, w);
            SetGov(g, "CHI", Gov.Republic);
            Rename(g, "CHI", "Republic of China", "#c9a24a");
            g.Nations["CHI"].Flag = "h:#d8283a,#f3c522,#4a84c4,#f4f4f4,#161616";
            Stability(g, "CHI", 10);
            if (Exists(g, "KMT"))
            {
                Subject(g, "KMT", "CHI", SubjectKind.Autonomous);
                Rename(g, "KMT", "Kuomintang");
                Capital(g, "KMT", Owns(g, "KMT", "Nanking") ? "Nanking" : "Canton");
            }
            Flag(g, "abdication");
        }

        /// <summary>June 1916: Yuan is dead; the provinces' military governors go their own way.</summary>
        static void WarlordEra(GameState g)
        {
            var w = WarNamed(g, "National Protection War");
            if (w != null) EndWar(g, w);
            SetGov(g, "CHI", Gov.Republic);
            Rename(g, "CHI", "Republic of China");
            Flag(g, "warlord_era");
            // Zhang Zuolin in Manchuria, Yan Xishan in Shanxi, Yang Zengxin in Xinjiang, the Ma in the northwest: loyal to
            // Peking in name; Sichuan's generals fight among themselves
            if (Rises(g, "FNG", In(g, Manchuria), "CHI")) { Units(g, "FNG", "Mukden", UnitType.Inf, 2); Subject(g, "FNG", "CHI", SubjectKind.Autonomous); }
            if (Rises(g, "SHX", In(g, "Shanxi"), "CHI")) Subject(g, "SHX", "CHI", SubjectKind.Autonomous);
            if (Rises(g, "XNJ", In(g, "Xinjiang"), "CHI")) Subject(g, "XNJ", "CHI", SubjectKind.Autonomous);
            if (Rises(g, "MAC", In(g, "Gansu", "Qinghai").Where(id => new[] { "Sining", "Hochow", "Ningsia", "Kokonor", "Tsaidam", "Golog", "Yushu", "Liangchow", "Changyeh", "Kiuchuan", "Tunhwang" }.Contains(g.Provinces[id].Name)), "CHI")) Subject(g, "MAC", "CHI", SubjectKind.Autonomous);
            Rises(g, "SZC", In(g, "Sichuan"), "CHI");
            if (Exists(g, "SZC")) Units(g, "SZC", "Chengtu", UnitType.Inf, 2);
            Stability(g, "CHI", -5);
        }

        static void CivilWarBegins(GameState g)
        {
            // the liberated areas of 1945: the Shaan-Gan-Ning border region and the base areas behind the old Japanese lines
            Rename(g, "CCP", "Chinese Communist Party");
            Rises(g, "CCP", Named(g, "Yenan", "Suiteh", "Yulin", "Sinchow", "Liaochow", "Changchih", "Pingting", "Ningwu", "Chichow", "Hokien", "Tingchow",
                    "Shunteh", "Kwangping", "Taming", "Ichow", "Tsaochow", "Laichow", "Wuting", "Hwaian", "Yencheng", "Haichow", "Yihsien", "Tsunhwa", "Jehol")
                .Where(id => g.Provinces[id].Owner == "KMT" || g.Provinces[id].Owner == "CCP" || !Exists(g, g.Provinces[id].Owner)));
            Capital(g, "CCP", "Yenan");
            Free(g, "CCP");
            // the Soviets hand the Manchurian countryside to the Communists as they withdraw
            var soviet = In(g, Manchuria).Where(id => g.Provinces[id].Controller == "RUS" || g.Provinces[id].Owner == "RUS").ToList();
            EndOccupation(g, soviet);
            // and the Manchurian countryside, where Lin Biao's army takes the arsenals the Soviets leave behind
            Rises(g, "CCP", Named(g, "Harbin", "Tsitsihar", "Suihwa", "Kirin", "Yenki", "Ninguta", "Sansing", "Aigun", "Mergen", "Huma", "Lahasusu").Where(id => g.Provinces[id].Owner == "KMT" || g.Provinces[id].Owner == "MAN" || g.Provinces[id].Controller == "RUS"));
            Units(g, "CCP", Owns(g, "CCP", "Harbin") ? "Harbin" : "Yenan", UnitType.Inf, 10);
            Units(g, "CCP", Owns(g, "CCP", "Harbin") ? "Harbin" : "Yenan", UnitType.Art, 2);
            Units(g, "CCP", "Yenan", UnitType.Inf, 3);
            foreach (var nm in new[] { "Ichow", "Sinchow", "Hokien", "Hwaian", "Changchih" }) if (Owns(g, "CCP", nm)) Units(g, "CCP", nm, UnitType.Inf, 3);
            Manpower(g, "CCP", 1_500_000);
            // the base areas feed and arm their own armies
            foreach (var nm in new[] { "Harbin", "Kirin", "Ichow", "Changchih", "Hokien", "Hwaian", "Sinchow" }) BaseArea(g, "CCP", nm);
            var war = DeclareWar(g, "KMT", "CCP", new WarOptions { Name = "Chinese Civil War", Isolated = true, Total = true });
            if (war != null) Flag(g, "civil_war", war.Id);
            // eight years of war, inflation and corruption have hollowed out the Nationalist armies; the PLA is a different
            // army from the guerrillas of 1937
            AddModifier(g, "KMT", "kmt_decay", "Inflation and Corruption", 48, new Mods { Atk = -0.25, Def = -0.2, Org = -0.3 });
            AddModifier(g, "CCP", "pla", "The People's Liberation Army", 60, new Mods { Atk = 0.3, Def = 0.15, Org = 0.4 });
            // the peasants who were given land fight to keep it: Yenan can fall (March 1947) without the party suing for peace
            AddModifier(g, "CCP", "land_to_the_tiller", "Land to the Tiller", 60, new Mods { WarSupport = 20 });
            CommunistResolve(g);
        }

        /// <summary>August 1945: what Japan gives up, and to whom.</summary>
        static void JapanSurrenders(GameState g, War war)
        {
            // the puppet states are wound up into the Republic (and any other regime Tokyo set up on Chinese soil)
            var china = new HashSet<int>(In(g, Setup.ChinaRegions.ToArray()));
            var puppets = new[] { "MAN", "MNG", "RNG" }.Concat(g.Nations.Values.Where(n => n.Alive && n.Overlord == "JAP" && n.Tag != g.Player
                && g.Provinces.Any(p => p != null && p.Owner == n.Tag && china.Contains(p.Id))).Select(n => n.Tag)).Distinct().ToList();
            foreach (var x in puppets) if (Exists(g, x)) Annex(g, x, Exists(g, "KMT") ? "KMT" : "CHI");
            if (Exists(g, "KMT")) foreach (var nm in new[] { "Taihoku", "Shinchiku", "Taichu", "Tainan", "Takao", "Karenko" }) CedeIfOwned(g, new[] { nm }, "JAP", "KMT");
            CedeIfOwned(g, new[] { "Korsakov", "Etorofu" }, "JAP", "RUS");
            CedeIfOwned(g, new[] { "Port Arthur" }, "JAP", "RUS");
            CedeIfOwned(g, new[] { "Koror", "Saipan" }, "JAP", "USA");
            if (Exists(g, "KMT")) CedeIfOwned(g, new[] { "Tsingtao" }, "JAP", "KMT");
            // Korea divided at the 38th parallel
            var korea = In(g, "Korea").Where(id => g.Provinces[id].Owner == "JAP").ToList();
            var north = korea.Where(id => new[] { "Pyongyang", "Uiju", "Kanggye", "Hamhung", "Chongjin", "Haeju" }.Contains(g.Provinces[id].Name)).ToList();
            var south = korea.Except(north).ToList();
            if (north.Count > 0 && Release(g, "NKO", "JAP", north)) Subject(g, "NKO", "RUS", SubjectKind.Client);
            if (south.Count > 0 && Release(g, "SKO", "JAP", south)) Subject(g, "SKO", "USA", SubjectKind.Client);
            // the Soviets stay in Manchuria for the winter
            var held = In(g, Manchuria).Where(id => g.Provinces[id].Controller == "RUS").ToList();
            EndWar(g, war);
            if (Exists(g, "RUS")) Occupy(g, held, "RUS", 1946, 5);
            // Japan under occupation: a constitutional monarchy, the army disbanded
            SetGov(g, "JAP", Gov.ConstitutionalMonarchy);
            foreach (var u in g.Units.Values.Where(u => u.Owner == "JAP" && g.Provinces[u.Prov].Owner != "JAP").ToList()) g.Units.Remove(u.Id);
            DisbandTo(g, "JAP", 4);
            Cache.TouchUnits(g);
            if (Exists(g, "KMT")) { Stability(g, "KMT", 15); WarSupport(g, "KMT", -20); Capital(g, "KMT", "Nanking"); }
            Flag(g, "japan_surrendered");
        }

        /// <summary>The soviet is lost; what is left of the Red Army reaches the loess hills of northern Shaanxi.</summary>
        static void RedArmyEscapes(GameState g)
        {
            var bases = Named(g, "Yenan", "Suiteh", "Yulin");
            string to = Exists(g, "KMT") ? "KMT" : "CHI";
            foreach (var p in g.Provinces.Where(p => p != null && p.Id > 0 && p.Owner == "CCP" && !bases.Contains(p.Id)).ToList()) Diplomacy.TransferProvince(g, p.Id, to);
            foreach (int id in bases) if (g.Provinces[id].Owner != "CCP") Diplomacy.TransferProvince(g, id, "CCP");
            int y = P(g, "Yenan");
            foreach (var u in g.Units.Values.Where(u => u.Owner == "CCP").ToList()) { u.Prov = y; u.Path.Clear(); u.Order = null; u.Battle = 0; u.EdgeKm = 0; u.Transit = null; u.Str = Math.Min(u.Str, 50); }
            DisbandTo(g, "CCP", 3);
            Capital(g, "CCP", "Yenan");
            Rename(g, "CCP", "Chinese Communist Party");
            CommunistResolve(g);
            Flag(g, "long_march", g.Now);
            Flag(g, "yanan");
            Cache.TouchUnits(g);
            News(g, "The Long March", "Encircled and outnumbered, the Red Army has broken out and marched ten thousand kilometres to northern Shaanxi. Of the eighty-six thousand who set out, eight thousand arrive. In the caves round Yan'an the Communists will rebuild.", "war");
        }

        static void GreatDepression(GameState g)
        {
            g.Flags["depression"] = 1;
            foreach (var n in g.Nations.Values.Where(x => x.Alive).ToList())
            {
                // China's silver currency shields it at first (the silver crisis comes in 1934)
                double hit = n.Tag == "KMT" || n.Tag == "CHI" ? 0.08 : 0.25;
                AddModifier(g, n.Tag, "depression", "Great Depression", 54, new Mods { Gdp = -hit, Industry = -hit * 0.8, Tax = -0.1 });
                Stability(g, n.Tag, n.Tag == "KMT" || n.Tag == "CHI" ? -3 : -10);
            }
        }

        public static void RegisterHooks()
        {
            if (Diplomacy.CapitulationHooks.Count > 0) return;
            Diplomacy.CapitulationHooks.Add((g, war, loser) =>
            {
                if (war.Id == (int)g.GetFlag("sino_japanese_war") && loser == "JAP") { JapanSurrenders(g, war); return true; }
                // a scripted war whose defenders give up before the objective falls ends in its historical settlement
                if (war.Goal != null && war.Goal.EventOnWin != null && !war.Goal.Fired && Q.SideOf(war, loser) == 'D' && Events.ById.ContainsKey(war.Goal.EventOnWin))
                {
                    war.Goal.Fired = true;
                    string tag = war.Goal.EventTag != null && Exists(g, war.Goal.EventTag) ? war.Goal.EventTag : loser;
                    Events.Trigger(g, war.Goal.EventOnWin, tag);
                    if (g.Wars.Contains(war)) EndWar(g, war);
                    return true;
                }
                if (war.Name == "Boxer Rebellion" && loser == "CHI") { BoxerProtocol(g); return true; }
                if (war.Name == "Philippine–American War" && loser == "PHI")
                {
                    EndWar(g, war);
                    Annex(g, "PHI", "USA");
                    News(g, "The Philippine–American War Ends", "The last of the republic's generals have surrendered. The archipelago is an American colony.", "peace");
                    return true;
                }
                if (war.Name == "Xinhai Revolution" && loser == "CHI")
                {
                    // the dynasty falls outright: the revolution takes all
                    EndWar(g, war);
                    Annex(g, "CHI", "KMT");
                    Rename(g, "KMT", "Republic of China");
                    Capital(g, "KMT", "Nanking");
                    Flag(g, "abdication");
                    return true;
                }
                if (war.Id == (int)g.GetFlag("civil_war") && loser == "KMT")
                {
                    // the mainland to the Communists; the Nationalists hold out on Taiwan if they have it
                    EndWar(g, war);
                    var taiwan = new HashSet<int>(In(g, "Taiwan"));
                    foreach (var p in g.Provinces.Where(p => p != null && p.Id > 0 && p.Owner == "KMT" && !taiwan.Contains(p.Id)).ToList()) Diplomacy.TransferProvince(g, p.Id, "CCP");
                    WarlordsGoOver(g);
                    if (Count(g, "KMT") == 0) Annex(g, "KMT", "CCP"); else Capital(g, "KMT", "Taihoku");
                    return true;
                }
                if (war.Name == "Encirclement Campaigns" && loser == "CCP" && g.Now >= new GameDate(1934, 10).Index && g.Date.Y < 1937)
                {
                    // the Red Army is never quite destroyed: it breaks out and marches to the northwest
                    EndWar(g, war);
                    RedArmyEscapes(g);
                    return true;
                }
                if (war.Id == (int)g.GetFlag("civil_war") && loser == "CCP")
                {
                    EndWar(g, war);
                    Annex(g, "CCP", "KMT");
                    return true;
                }
                return false;
            });
        }
    }
}
