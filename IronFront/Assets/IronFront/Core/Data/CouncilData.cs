using System.Collections.Generic;
using IronFront.Core.Sim;

namespace IronFront.Core.Data
{
    /// <summary>How an institution takes part in a decision.</summary>
    public enum BodyRule
    {
        /// <summary>One person decides (a sovereign, a dictator).</summary>
        Decide,
        /// <summary>Must approve by majority of its seats or members.</summary>
        Majority,
        /// <summary>The head of state may veto; a two-thirds majority overrides.</summary>
        Veto,
        /// <summary>Gives its opinion: ignoring it costs stability.</summary>
        Advise,
    }

    public sealed class BodyDef
    {
        public string Name, Short, Desc;
        public BodyRule Rule;
        /// <summary>Seats (legislatures) — 0 for a person or a small council.</summary>
        public int Seats;
        /// <summary>Upper chambers lean conservative; party councils follow the ruling party.</summary>
        public double ConBias, PartyBias;
        /// <summary>Proposes the agenda (the cabinet, the sovereign, the party leadership).</summary>
        public bool Proposes;
    }

    public sealed class PolicyDef
    {
        public string Id, Name, Desc, Category;
        public Mods Effects;
        /// <summary>Support by ideology (liberal, conservative, socialist, nationalist), -1..1.</summary>
        public double[] Support;
        public string Tech;
        public bool WarOnly, PeaceOnly;
        public int Year;
        /// <summary>Political power to put it before the councils.</summary>
        public double Pp;
    }

    /// <summary>The institutions of government of each country and era, and the policies they can enact.</summary>
    public static class CouncilData
    {
        static BodyDef B(string name, string shortName, BodyRule rule, int seats = 0, bool proposes = false, double conBias = 0, double partyBias = 0, string desc = null)
            => new BodyDef { Name = name, Short = shortName, Rule = rule, Seats = seats, Proposes = proposes, ConBias = conBias, PartyBias = partyBias, Desc = desc };

        /// <summary>The institutions deciding policy in a nation today.</summary>
        public static List<BodyDef> Bodies(GameState g, Nation n)
        {
            int y = g.Date.Y;
            switch (n.Tag)
            {
                case "USA" when n.Gov == Gov.Republic:
                    return new List<BodyDef>
                    {
                        B("The President", "President", BodyRule.Veto, proposes: true, desc: "Proposes legislation and may veto it; Congress can override with two-thirds of both houses."),
                        // the House grew with each census until it was fixed at 435 (1913); two senators a state (45 states in 1900, 48 from 1912)
                        B("House of Representatives", "House", BodyRule.Majority, y < 1903 ? 357 : y < 1913 ? 391 : 435, desc: "Elected every two years; all money bills start here."),
                        B("Senate", "Senate", BodyRule.Majority, y < 1907 ? 90 : y < 1912 ? 92 : 96, conBias: 0.08, desc: "Two senators for every state."),
                    };
                case "GBR" when n.Gov == Gov.ConstitutionalMonarchy || n.Gov == Gov.Republic:
                    return new List<BodyDef>
                    {
                        B("The Cabinet", "Cabinet", BodyRule.Advise, proposes: true, desc: "The Prime Minister and the great officers of state set the government's programme."),
                        // 670 members until 1918, 707 with the 1918 franchise, 615 once the Irish Free State left (1922)
                        B("House of Commons", "Commons", BodyRule.Majority, y < 1918 ? 670 : y < 1922 ? 707 : 615, partyBias: 0.12, desc: "The elected house: the government must hold its majority."),
                        y < 1911 ? B("House of Lords", "Lords", BodyRule.Majority, 600, conBias: 0.3, desc: "The hereditary peers can still reject the Commons' bills.")
                                 : B("House of Lords", "Lords", BodyRule.Advise, 700, conBias: 0.3, desc: "Since the Parliament Act of 1911 the Lords can only delay."),
                    };
                case "FRA" when n.Gov == Gov.Republic:
                    return new List<BodyDef>
                    {
                        B("Council of Ministers", "Ministers", BodyRule.Advise, proposes: true, desc: "The Président du Conseil and his ministers."),
                        B("Chamber of Deputies", "Chamber", BodyRule.Majority, 600, desc: "Elected by universal male suffrage; governments rise and fall here."),
                        B("Senate", "Senate", BodyRule.Majority, 300, conBias: 0.12, desc: "Chosen by the notables of the départements: cautious, rural, anticlerical."),
                    };
                case "GER" when n.Gov == Gov.Fascist:
                case "ITA" when n.Gov == Gov.Fascist:
                    return new List<BodyDef>
                    {
                        B(n.Tag == "GER" ? "The Führer" : "The Duce", "Leader", BodyRule.Decide, proposes: true, desc: "Rules by decree."),
                        B(n.Tag == "GER" ? "Reich Cabinet" : "Grand Council of Fascism", "Council", BodyRule.Advise, partyBias: 0.6, desc: "The party's barons: their resentment breeds intrigue."),
                        B(n.Tag == "GER" ? "Wehrmacht High Command" : "Army General Staff", "Army", BodyRule.Advise, desc: "The generals' confidence matters."),
                    };
                case "GER" when n.Gov == Gov.Republic:
                    return new List<BodyDef>
                    {
                        B("Reichspräsident", "President", BodyRule.Veto, proposes: false, desc: "Can dissolve the Reichstag and rule by emergency decree."),
                        B("Reich Government", "Cabinet", BodyRule.Advise, proposes: true, desc: "The Chancellor and his ministers."),
                        B("Reichstag", "Reichstag", BodyRule.Majority, 490, desc: "Elected by proportional representation: fragile coalitions."),
                        B("Reichsrat", "Reichsrat", BodyRule.Advise, 66, conBias: 0.1, desc: "The states' chamber."),
                    };
                case "GER":
                    return new List<BodyDef>
                    {
                        B("The Kaiser", "Kaiser", BodyRule.Decide, proposes: true, desc: "Appoints the Chancellor and commands the armed forces."),
                        B("Chancellor & State Secretaries", "Chancellery", BodyRule.Advise, desc: "Answerable to the Kaiser, not to the Reichstag."),
                        B("Bundesrat", "Bundesrat", BodyRule.Majority, 58, conBias: 0.3, desc: "The princes' council; Prussia's votes dominate."),
                        B("Reichstag", "Reichstag", BodyRule.Majority, 397, desc: "Elected by universal male suffrage; it must vote the budget."),
                    };
                case "AUH":
                    return new List<BodyDef>
                    {
                        B("The Emperor-King", "Emperor", BodyRule.Decide, proposes: true, desc: "Franz Joseph reigns over both halves of the Monarchy."),
                        B("Common Ministerial Council", "Ministers", BodyRule.Advise, desc: "The joint ministers of war, finance and foreign affairs."),
                        B("Reichsrat (Austria)", "Reichsrat", BodyRule.Majority, 516, conBias: 0.1, desc: "Paralysed by the quarrels of the nationalities."),
                        B("Diet of Hungary", "Diet", BodyRule.Majority, 453, conBias: 0.2, desc: "The Magyar gentry guard Hungary's rights jealously."),
                    };
                case "RUS" when n.Gov == Gov.Communist:
                    return new List<BodyDef>
                    {
                        B("General Secretary", "Secretary", BodyRule.Advise, proposes: true, desc: "Controls the party apparatus."),
                        B("Politburo", "Politburo", BodyRule.Majority, 9, partyBias: 0.7, desc: "The small circle that decides everything."),
                        B("Central Committee", "CC", BodyRule.Advise, 70, partyBias: 0.8, desc: "Ratifies the Politburo's line."),
                    };
                case "RUS":
                    var r = new List<BodyDef>
                    {
                        B("The Tsar", "Tsar", BodyRule.Decide, proposes: true, desc: "Autocrat of All the Russias."),
                        B("Council of Ministers", "Ministers", BodyRule.Advise, desc: "Serves at the Tsar's pleasure."),
                    };
                    if (y >= 1906)
                    {
                        r.Add(B("State Council", "Council", BodyRule.Majority, 196, conBias: 0.35, desc: "Half appointed by the Tsar: the conservative upper house."));
                        r.Add(B("State Duma", "Duma", BodyRule.Advise, 442, desc: "The elected assembly conceded in 1905; the Tsar dissolves it at will."));
                    }
                    return r;
                case "JAP":
                    return new List<BodyDef>
                    {
                        B("The Emperor", "Emperor", BodyRule.Advise, desc: "Sacred and inviolable; decisions are made in his name."),
                        B("Cabinet", "Cabinet", BodyRule.Advise, proposes: true, desc: "Army and Navy ministers can bring it down by resigning."),
                        B(y < 1925 ? "Genrō (Elder Statesmen)" : "Privy Council", y < 1925 ? "Genrō" : "Privy", BodyRule.Majority, 12, conBias: 0.3, desc: "The oligarchs behind the throne."),
                        B("Imperial Diet", "Diet", BodyRule.Majority, 464, desc: "House of Representatives and House of Peers."),
                        B("Army & Navy General Staffs", "Staffs", BodyRule.Advise, desc: "Answerable to the Emperor alone."),
                    };
                case "ITA":
                    return new List<BodyDef>
                    {
                        B("The King", "King", BodyRule.Advise, desc: "Appoints and dismisses the Prime Minister."),
                        B("Council of Ministers", "Ministers", BodyRule.Advise, proposes: true, desc: "Government by shifting majorities (trasformismo)."),
                        B("Chamber of Deputies", "Chamber", BodyRule.Majority, 508, desc: "Elected on a narrow franchise until 1912."),
                        B("Senate of the Kingdom", "Senate", BodyRule.Majority, 350, conBias: 0.25, desc: "Appointed for life by the King."),
                    };
                case "OTT":
                    var o = new List<BodyDef>
                    {
                        B("The Sultan", "Sultan", BodyRule.Decide, proposes: true, desc: "Caliph and Padishah."),
                        B("Grand Vizier & Divan", "Divan", BodyRule.Advise, desc: "The Sublime Porte."),
                    };
                    if (y >= 1908) o.Add(B("General Assembly", "Assembly", BodyRule.Majority, 275, desc: "Restored by the Young Turk revolution of 1908."));
                    return o;
                case "CHI" when n.Gov == Gov.AbsoluteMonarchy:
                {
                    var q = new List<BodyDef>
                    {
                        B("The Throne", "Throne", BodyRule.Decide, proposes: true,
                            desc: y >= 1915 ? "The Hongxian Emperor, Yuan Shikai." : y >= 1909 ? "The child Xuantong Emperor; his father Prince Chun rules as regent." : "The Guangxu Emperor, a prisoner of the Empress Dowager Cixi since 1898."),
                        B(y >= 1911 ? "Imperial Cabinet" : "Grand Council", y >= 1911 ? "Cabinet" : "Council", BodyRule.Advise, conBias: 0.3, desc: "The Manchu princes and the senior Han officials."),
                        B("Governors-General", "Viceroys", BodyRule.Advise, desc: "The great regional viceroys command their own armies and collect their own taxes."),
                    };
                    if (y >= 1909 && y < 1915) q.Add(B("Provincial Assemblies", "Assemblies", BodyRule.Advise, 1643, desc: "Gentry and merchants elected on a narrow franchise; they petition for a parliament."));
                    if (y >= 1910 && y < 1915) q.Add(B("National Assembly (Zizhengyuan)", "Zizhengyuan", BodyRule.Majority, 200, conBias: 0.15, desc: "Half appointed by the throne, half chosen by the provincial assemblies."));
                    return q;
                }
                case "CHI" when n.Gov == Gov.Republic:
                    if (y < 1914)
                        return new List<BodyDef>
                        {
                            B("The President", "President", BodyRule.Veto, proposes: true, desc: "Yuan Shikai, with the Beiyang Army behind him."),
                            B("State Council", "Cabinet", BodyRule.Advise, desc: "The premier and the ministers, appointed by the president."),
                            B("House of Representatives", "House", BodyRule.Majority, 596, partyBias: 0.1, desc: "Elected in the winter of 1912–13; the Kuomintang won the most seats."),
                            B("Senate", "Senate", BodyRule.Majority, 274, conBias: 0.1, desc: "Chosen by the provincial assemblies."),
                        };
                    return new List<BodyDef>
                    {
                        B("The President", "President", BodyRule.Decide, proposes: true, desc: "The head of the Peking government — and the general who controls the capital."),
                        B("Cabinet", "Cabinet", BodyRule.Advise, desc: "Premiers came and went with the warlords who backed them."),
                        B("Military Governors", "Dujun", BodyRule.Advise, desc: "The provinces' military governors obey Peking when it suits them."),
                    };
                case "KMT":
                    return new List<BodyDef>
                    {
                        B("The Leader", "Leader", BodyRule.Advise, proposes: true, desc: y < 1925 ? "Sun Yat-sen, the Father of the Nation." : y < 1928 ? "Collective leadership after Sun's death; Chiang Kai-shek commands the army." : "Chiang Kai-shek, chairman of the National Government and the Military Affairs Commission."),
                        B("Central Executive Committee", "CEC", BodyRule.Majority, y < 1926 ? 24 : y < 1935 ? 36 : 120, partyBias: 0.6, desc: "The party's governing body under political tutelage."),
                        B("Military Affairs Commission", "MAC", BodyRule.Advise, desc: "The generals — Whampoa men and the provincial commanders who joined the revolution."),
                        y >= 1928 ? B("Legislative Yuan", "Yuan", BodyRule.Majority, y < 1933 ? 49 : y < 1948 ? 89 : 773, partyBias: 0.5, desc: "One of the five branches of Sun Yat-sen's constitution; appointed until the 1947 elections.")
                                  : B("Provincial Party Branches", "Branches", BodyRule.Advise, desc: "The party's organisers in the provinces, left and right."),
                    };
                case "ANH": case "ZHI": case "FNG": case "SHX": case "GXI": case "YUN": case "SZC": case "GMJ": case "MAC": case "XNJ":
                    return new List<BodyDef>
                    {
                        B("The Commander", "Marshal", BodyRule.Decide, proposes: true, desc: "The general who rules the province and pays the army."),
                        B("Staff and Subordinate Generals", "Generals", BodyRule.Advise, desc: "Divisional commanders whose loyalty must be bought — and can be bought by others."),
                        B("Provincial Assembly and Gentry", "Gentry", BodyRule.Advise, conBias: 0.2, desc: "Merchants, landlords and the assembly men who supply the taxes."),
                    };
                case "MAN":
                    return new List<BodyDef>
                    {
                        B("Kwantung Army Command", "Kwantung Army", BodyRule.Decide, proposes: true, desc: "The commander of the Kwantung Army is also Japan's ambassador; his staff decide everything."),
                        B("The Emperor", "Emperor", BodyRule.Advise, desc: "Puyi reigns; he does not rule."),
                        B("State Council", "Council", BodyRule.Advise, desc: "Chinese ministers with Japanese vice-ministers beside them."),
                    };
                case "MNG": case "RNG":
                    return new List<BodyDef>
                    {
                        B("Japanese Advisers", "Advisers", BodyRule.Decide, proposes: true, desc: "Nothing is done without the consent of the Japanese military advisers."),
                        B("The Government", "Government", BodyRule.Advise, desc: "Collaborators, idealists and opportunists."),
                    };
                case "TIB":
                    return new List<BodyDef>
                    {
                        B("The Dalai Lama", "Dalai Lama", BodyRule.Decide, proposes: true, desc: "Spiritual and temporal ruler of Tibet."),
                        B("Kashag", "Kashag", BodyRule.Advise, conBias: 0.3, desc: "The council of ministers, monks and aristocrats."),
                        B("Tsongdu", "Tsongdu", BodyRule.Advise, conBias: 0.4, desc: "The assembly of the great monasteries and the nobility."),
                    };
            }
            // by form of government
            switch (n.Gov)
            {
                case Gov.AbsoluteMonarchy:
                    return new List<BodyDef>
                    {
                        B("The Sovereign", "Sovereign", BodyRule.Decide, proposes: true, desc: "Rules as well as reigns."),
                        B("Royal Council", "Council", BodyRule.Advise, conBias: 0.2, desc: "Ministers and grandees of the court."),
                        B("Army Command", "Army", BodyRule.Advise, desc: "The officers' loyalty holds the throne up."),
                    };
                case Gov.ConstitutionalMonarchy:
                    return new List<BodyDef>
                    {
                        B("The Crown", "Crown", BodyRule.Advise, desc: "Reigns but does not rule."),
                        B("Cabinet", "Cabinet", BodyRule.Advise, proposes: true, desc: "The government of the day."),
                        B("Parliament", "Parliament", BodyRule.Majority, 200, desc: "The elected chamber."),
                        B("Upper House", "Senate", BodyRule.Majority, 100, conBias: 0.2, desc: "Peers, senators and notables."),
                    };
                case Gov.Republic:
                    return new List<BodyDef>
                    {
                        B("President", "President", BodyRule.Advise, desc: "Head of state."),
                        B("Cabinet", "Cabinet", BodyRule.Advise, proposes: true, desc: "The government of the day."),
                        B("National Assembly", "Assembly", BodyRule.Majority, 250, desc: "The elected legislature."),
                        B("Senate", "Senate", BodyRule.Majority, 80, conBias: 0.1, desc: "The upper house."),
                    };
                case Gov.Communist:
                    return new List<BodyDef>
                    {
                        B("Party Leader", "Leader", BodyRule.Advise, proposes: true, desc: "First among the comrades."),
                        B("Politburo", "Politburo", BodyRule.Majority, 9, partyBias: 0.7, desc: "The party's ruling circle."),
                        B("Central Committee", "CC", BodyRule.Advise, 60, partyBias: 0.8, desc: "Ratifies the line."),
                    };
                default:
                    return new List<BodyDef>
                    {
                        B("The Leader", "Leader", BodyRule.Decide, proposes: true, desc: "Rules by decree."),
                        B("Party Council", "Council", BodyRule.Advise, partyBias: 0.6, desc: "The movement's chiefs."),
                        B("Army Command", "Army", BodyRule.Advise, desc: "The generals' support is not unconditional."),
                    };
            }
        }

        /// <summary>Heads of state of the great powers, by reign (tag, name, from, to).</summary>
        static readonly (string tag, string name, int from, int to)[] Heads =
        {
            ("GER", "Kaiser Wilhelm II", 1888, 1918), ("AUH", "Emperor Franz Joseph I", 1848, 1916), ("AUH", "Emperor Karl I", 1916, 1918),
            ("RUS", "Tsar Nicholas II", 1894, 1917), ("GBR", "Queen Victoria", 1837, 1900), ("GBR", "King Edward VII", 1901, 1909), ("GBR", "King George V", 1910, 1935),
            ("GBR", "King George VI", 1936, 1952), ("ITA", "King Victor Emmanuel III", 1900, 1946), ("JAP", "Emperor Meiji", 1867, 1911), ("JAP", "Emperor Taishō", 1912, 1925),
            ("JAP", "Emperor Shōwa", 1926, 1989), ("OTT", "Sultan Abdul Hamid II", 1876, 1908), ("OTT", "Sultan Mehmed V", 1909, 1917), ("OTT", "Sultan Mehmed VI", 1918, 1922),
            ("FRA", "President Émile Loubet", 1899, 1905), ("FRA", "President Armand Fallières", 1906, 1912), ("FRA", "President Raymond Poincaré", 1913, 1919),
            ("FRA", "President Gaston Doumergue", 1924, 1930), ("FRA", "President Albert Lebrun", 1932, 1940), ("CHI", "The Guangxu Emperor", 1875, 1907), ("CHI", "The Xuantong Emperor", 1908, 1911),
            ("SPA", "King Alfonso XIII", 1886, 1930), ("SWE", "King Oscar II", 1872, 1906), ("SWE", "King Gustaf V", 1907, 1950), ("HOL", "Queen Wilhelmina", 1890, 1948),
            ("BEL", "King Leopold II", 1865, 1909), ("BEL", "King Albert I", 1909, 1933), ("DEN", "King Christian IX", 1863, 1905), ("POR", "King Carlos I", 1889, 1907),
            ("CHI", "President Yuan Shikai", 1912, 1915), ("CHI", "The Hongxian Emperor", 1916, 1916), ("CHI", "President Li Yuanhong", 1917, 1917), ("CHI", "President Feng Guozhang", 1918, 1918),
            ("CHI", "President Xu Shichang", 1919, 1922), ("CHI", "President Cao Kun", 1923, 1924), ("CHI", "Chief Executive Duan Qirui", 1925, 1926), ("CHI", "Generalissimo Zhang Zuolin", 1927, 1928),
            ("KMT", "Sun Yat-sen", 1911, 1925), ("KMT", "Wang Jingwei", 1926, 1927), ("KMT", "Chiang Kai-shek", 1928, 1931), ("KMT", "Lin Sen", 1932, 1943), ("KMT", "Chiang Kai-shek", 1944, 1975),
            ("CCP", "Mao Zedong", 1935, 1976), ("MAN", "Emperor Puyi", 1932, 1945), ("KOR", "Emperor Gojong", 1897, 1907), ("KOR", "Emperor Sunjong", 1908, 1910),
            ("SIA", "King Chulalongkorn", 1868, 1910), ("SIA", "King Vajiravudh", 1911, 1925), ("SIA", "King Prajadhipok", 1926, 1935), ("SIA", "King Ananda Mahidol", 1936, 1946),
            ("TIB", "The 13th Dalai Lama", 1912, 1933), ("MON", "The Bogd Khan", 1911, 1924),
        };

        /// <summary>The monarch or president of a nation in a year (null if unknown).</summary>
        public static string HeadOfState(string tag, int year)
        {
            foreach (var h in Heads) if (h.tag == tag && year >= h.from && year <= h.to) return h.name;
            return null;
        }

        /// <summary>The month each nation's councils sit for their annual session.</summary>
        public static int SessionMonth(Nation n) => n.Tag switch
        {
            "USA" => 1, "GBR" => 2, "FRA" => 1, "GER" => 11, "AUH" => 10, "RUS" => 3, "JAP" => 12, "ITA" => 11, "OTT" => 3,
            _ => 1 + (n.Tag[0] + n.Tag[1]) % 12,
        };

        static PolicyDef P(string id, string name, string cat, Mods fx, double[] support, string desc, double pp = 40, string tech = null, bool war = false, bool peace = false, int year = 1900)
            => new PolicyDef { Id = id, Name = name, Category = cat, Effects = fx, Support = support, Desc = desc, Pp = pp, Tech = tech, WarOnly = war, PeaceOnly = peace, Year = year };

        // support: liberal, conservative, socialist, nationalist
        public static readonly List<PolicyDef> Policies = new List<PolicyDef>
        {
            P("army_bill", "Army Bill", "Military", new Mods { Manpower = 0.12, Org = 0.05, Atk = 0.03 }, new[] { -0.3, 0.5, -0.6, 0.9 }, "More conscripts, longer service, new cadres of officers."),
            P("naval_law", "Naval Law", "Military", new Mods { NavalBB = 0.12, Naval = 0.08, Money = -0.03 }, new[] { 0.0, 0.6, -0.5, 0.8 }, "A long-term programme of capital ships."),
            P("fortification_programme", "Fortification Programme", "Military", new Mods { Entrench = 0.1, Def = 0.03 }, new[] { 0.0, 0.5, -0.2, 0.5 }, "Modernise the border fortresses and prepared positions."),
            P("aviation_programme", "Aviation Programme", "Military", new Mods { AirFtr = 0.1, AirBmb = 0.1, AirRange = 0.1 }, new[] { 0.3, 0.2, 0.0, 0.6 }, "State funding for aircraft factories and flying schools.", tech: "aviation"),
            P("supply_corps", "Army Service Corps", "Military", new Mods { Supply = 0.2, Org = 0.05 }, new[] { 0.3, 0.4, 0.0, 0.4 }, "Motor columns, depots and trained supply officers."),
            P("merchant_marine_act", "Merchant Marine Act", "Military", new Mods { Convoy = 0.25, Gdp = 0.005 }, new[] { 0.4, 0.4, 0.0, 0.3 }, "Subsidised shipping lines and a naval reserve of merchant seamen."),
            P("intelligence_service", "Intelligence Service Act", "Military", new Mods { Spy = 0.2, CounterIntel = 0.25 }, new[] { -0.3, 0.4, -0.5, 0.6 }, "A permanent secret service: two more agents and better counter-espionage."),
            P("income_tax", "Income Tax", "Economy", new Mods { Tax = 0.15, Stability = -3 }, new[] { 0.3, -0.6, 0.8, 0.0 }, "A graduated tax on incomes: much more revenue, much grumbling."),
            P("tariff_reform", "Tariff Reform", "Economy", new Mods { Tax = 0.05, Gdp = -0.01, Industry = 0.03 }, new[] { -0.8, 0.6, -0.2, 0.6 }, "Protective duties shelter industry and fill the treasury."),
            P("railway_nationalisation", "Railway Nationalisation", "Economy", new Mods { Construction = 0.15, Supply = 0.1, Money = -0.02 }, new[] { -0.4, 0.0, 0.8, 0.3 }, "The state takes over the private lines."),
            P("industrial_subsidies", "Industrial Subsidies", "Economy", new Mods { Industry = 0.08, Money = -0.03 }, new[] { 0.0, 0.3, 0.2, 0.5 }, "Cheap credit and state contracts for heavy industry."),
            P("gold_standard", "Hard Money", "Economy", new Mods { Gdp = 0.01, Stability = 1, Pp = -0.2 }, new[] { 0.7, 0.6, -0.8, -0.2 }, "Balanced budgets and a sound currency.", peace: true),
            P("war_bonds", "War Bonds", "Economy", new Mods { Money = 0.08, WarSupport = 5 }, new[] { 0.3, 0.6, -0.2, 0.9 }, "Patriotic loans from the public.", war: true),
            P("war_production_board", "War Production Board", "Economy", new Mods { Industry = 0.1, Stability = -2 }, new[] { 0.0, 0.3, 0.3, 0.7 }, "Central direction of industry for war.", war: true),
            P("rationing", "Rationing", "Economy", new Mods { Manpower = 0.05, Industry = 0.05, Stability = -3 }, new[] { 0.0, 0.2, 0.4, 0.5 }, "Food and fuel for the war effort first.", war: true),
            P("social_insurance", "Social Insurance", "Society", new Mods { Stability = 5, Money = -0.04 }, new[] { 0.4, -0.2, 0.9, 0.1 }, "Pensions, sickness and accident insurance for workers."),
            P("education_act", "Education Act", "Society", new Mods { Research = 0.1, Money = -0.02 }, new[] { 0.8, 0.0, 0.6, 0.2 }, "Compulsory schooling and new technical colleges."),
            P("suffrage_reform", "Suffrage Reform", "Society", new Mods { Stability = 3, Pp = 0.2 }, new[] { 0.9, -0.7, 0.8, -0.3 }, "Extend the vote: legitimacy for the government, power for new parties."),
            P("press_censorship", "Press Censorship", "Society", new Mods { Stability = 3, Research = -0.03, CounterIntel = 0.15 }, new[] { -0.9, 0.5, -0.8, 0.6 }, "Control of newspapers and public meetings."),
            P("labour_laws", "Factory & Labour Laws", "Society", new Mods { Stability = 3, Industry = -0.02 }, new[] { 0.3, -0.3, 0.9, 0.0 }, "Shorter hours, safety inspections, the right to organise."),
            P("colonial_development", "Colonial Development", "Society", new Mods { Gdp = 0.015, Money = -0.02 }, new[] { 0.3, 0.5, -0.4, 0.5 }, "Railways, ports and schools for the colonies."),
            P("neutrality_act", "Neutrality Act", "Foreign", new Mods { WarSupport = -6, Stability = 3 }, new[] { 0.4, 0.2, 0.6, -0.9 }, "Stay out of foreign quarrels: no loans or arms to belligerents.", peace: true),
            P("rearmament", "Rearmament Programme", "Foreign", new Mods { Industry = 0.06, WarSupport = 4, Money = -0.03 }, new[] { -0.3, 0.4, -0.6, 0.9 }, "Rebuild the armed forces in the face of danger.", year: 1920),
            P("mobilisation_readiness", "Mobilisation Readiness", "Military", new Mods { Manpower = 0.06, Speed = 0.03 }, new[] { -0.2, 0.4, -0.4, 0.8 }, "Reservists recalled for exercises; railway timetables for war."),
            P("motor_transport", "Motor Transport Programme", "Military", new Mods { Supply = 0.12, Speed = 0.05 }, new[] { 0.3, 0.3, 0.0, 0.5 }, "Lorries for the army's supply columns.", tech: "motorization"),
        };

        static Dictionary<string, PolicyDef> _byId;
        public static Dictionary<string, PolicyDef> ById
        {
            get
            {
                if (_byId != null) return _byId;
                _byId = new Dictionary<string, PolicyDef>();
                foreach (var p in Policies) _byId[p.Id] = p;
                return _byId;
            }
        }

        public static readonly Dictionary<string, string> CouncillorTraits = new Dictionary<string, string>
        {
            ["reformer"] = "Reformer", ["traditionalist"] = "Traditionalist", ["militarist"] = "Militarist", ["pacifist"] = "Pacifist", ["fiscal_hawk"] = "Fiscal Hawk",
            ["industrialist"] = "Friend of Industry", ["populist"] = "Populist", ["intriguer"] = "Intriguer", ["loyalist"] = "Loyalist", ["idealist"] = "Idealist",
            ["colonialist"] = "Colonialist", ["navalist"] = "Navalist", ["corrupt"] = "Corrupt", ["orator"] = "Orator",
        };

        /// <summary>Policies each councillor trait tends to champion (+) or oppose (-).</summary>
        public static readonly Dictionary<string, (string[] favour, string[] oppose)> TraitPolicies = new Dictionary<string, (string[], string[])>
        {
            ["reformer"] = (new[] { "social_insurance", "education_act", "suffrage_reform", "labour_laws" }, new[] { "press_censorship" }),
            ["traditionalist"] = (new[] { "press_censorship", "gold_standard", "tariff_reform" }, new[] { "suffrage_reform", "income_tax" }),
            ["militarist"] = (new[] { "army_bill", "fortification_programme", "mobilisation_readiness", "rearmament" }, new[] { "neutrality_act" }),
            ["pacifist"] = (new[] { "neutrality_act", "social_insurance" }, new[] { "army_bill", "naval_law", "rearmament" }),
            ["fiscal_hawk"] = (new[] { "gold_standard", "income_tax" }, new[] { "social_insurance", "industrial_subsidies", "colonial_development" }),
            ["industrialist"] = (new[] { "industrial_subsidies", "tariff_reform", "railway_nationalisation" }, new[] { "labour_laws", "income_tax" }),
            ["populist"] = (new[] { "social_insurance", "suffrage_reform", "labour_laws" }, new[] { "income_tax", "gold_standard" }),
            ["intriguer"] = (new[] { "intelligence_service", "press_censorship" }, new string[0]),
            ["loyalist"] = (new string[0], new string[0]),
            ["idealist"] = (new[] { "education_act", "suffrage_reform" }, new[] { "press_censorship", "intelligence_service" }),
            ["colonialist"] = (new[] { "colonial_development", "merchant_marine_act", "naval_law" }, new string[0]),
            ["navalist"] = (new[] { "naval_law", "merchant_marine_act" }, new[] { "army_bill" }),
            ["corrupt"] = (new[] { "industrial_subsidies", "railway_nationalisation" }, new[] { "gold_standard" }),
            ["orator"] = (new string[0], new string[0]),
        };
    }
}
