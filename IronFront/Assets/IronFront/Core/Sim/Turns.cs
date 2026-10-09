using System;
using System.Collections.Generic;
using System.Linq;
using IronFront.Core.Util;

namespace IronFront.Core.Sim
{
    /// <summary>
    /// The clock. The world advances a day at a time: armies march, sail and fight daily and divisions assemble in days,
    /// while the economy, politics, diplomacy and events run on the first of each month, as they always have.
    /// </summary>
    public static class Turns
    {
        /// <summary>The year the historical campaign's standings are announced; play carries on afterwards.</summary>
        public const int EndYear = 1946;

        public static int MonthsPerTurnFor(GameState g) => 1;

        public static int TagSeed(string tag) => tag.Length >= 3 ? (tag[0] * 31 + tag[1]) * 31 + tag[2] : tag.Length > 0 ? tag[0] : 0;

        /// <summary>Milliseconds spent in each phase of the day (tools only; null = off).</summary>
        public static Dictionary<string, double> Profile;

        static void Time(string phase, Action f)
        {
            if (Profile == null) { f(); return; }
            var sw = System.Diagnostics.Stopwatch.StartNew();
            f();
            Profile.TryGetValue(phase, out var t);
            Profile[phase] = t + sw.Elapsed.TotalMilliseconds;
        }

        /// <summary>Advance the world by one day.</summary>
        public static void AdvanceDay(GameState g)
        {
            if (g.IsOver) return;
            g.LastBattles.Clear();
            Time("weather", () => Weather.Update(g));
            // computer generals review their orders every third day at war and once a month in peace (staggered by nation)
            Time("ai", () =>
            {
                foreach (var n in Q.Alive(g).ToList())
                {
                    if (n.Tag == g.Player || !n.Alive) continue;
                    int every = Q.IsAtWar(g, n.Tag) ? 3 : 30;
                    if ((g.Day + TagSeed(n.Tag)) % every == 0) AI.Military(g, n);
                }
            });
            Time("orders", () => Orders.Day(g));
            Time("march", () => Military.MarchDay(g));
            Time("navy", () => Naval.Day(g));
            Time("sail", () => Military.SailDay(g));
            Time("air", () => Air.Day(g));
            Time("battle", () => Military.FightBattles(g));
            Time("upkeep", () => Military.UpkeepDay(g));
            // battle plans in the evening, on the day's outcome (supply and cohesion as they now stand): the orders they
            // give are marched tomorrow, and the reasons the player reads describe the state they see
            Time("plans", () => BattlePlans.Day(g));
            Time("validate", () => { Orders.Validate(g); BattlePlans.Validate(g); Orders.Track(g); });
            Time("production", () => Economy.ProductionDay(g));
            Time("spies", () => Espionage.Day(g));
            Time("intel", () => Intel.Day(g));
            g.Day++;
            var d = g.Date;
            if (d.Day >= GameDate.DaysIn(d.Y, d.M)) Time("month", () => NewMonth(g));
            else g.Date = new GameDate(d.Y, d.M, d.Day + 1);
            if (g.LastBattles.Count > 0) Cache.TouchUnits(g);
        }

        /// <summary>The first of the month: the AI's strategy, then the month's economy, politics and events.</summary>
        static void NewMonth(GameState g)
        {
            Cache.TouchDiplo(g);
            AiPhase(g);
            MonthTick(g);
            Negotiation.CheckSurrenders(g);
            Diplomacy.CheckDeaths(g);
            Formations.Validate(g);
            Military.EvictUnits(g);
            g.Turn++;
            Cache.TouchMods(g);
            Cache.TouchUnits(g);
            if (g.Now % 3 == 0) Roads.ComputeFlows(g);
            CheckGameEnd(g);
        }

        public static void MonthTick(GameState g)
        {
            foreach (var n in Q.Alive(g).ToList())
            {
                if (!n.Alive) continue;
                Economy.Monthly(g, n.Tag);
                Politics.Monthly(g, n.Tag);
                Diplomacy.Monthly(g, n);
                Clamp(n);
            }
            Events.Run(g);
            Cache.TouchDiplo(g);
            Disasters.CheckHistorical(g);
            Disasters.SpanishFlu(g);
            Disasters.Monthly(g);
            CheckWarGoals(g);
            AI.Peace(g);
            Negotiation.Monthly(g);
            Negotiation.CheckSurrenders(g);
            Diplomacy.CheckDeaths(g);
            Roads.CheckHistoricalLines(g);
            Trade.Monthly(g);
            Leaders.Monthly(g);
            Naval.Monthly(g);
            Occupation.Monthly(g);
            Council.Monthly(g);
            SeaLanes.ClearCache();
            if (g.Date.M == 12 || g.Date.M == 6) Diplomacy.RelationsDrift(g);
            var d = g.Date;
            d.M++;
            if (d.M > 12) { d.M = 1; d.Y++; }
            d.D = 1;
            g.Date = d;
        }

        static void Clamp(Nation n)
        {
            n.Stability = Math.Max(0, Math.Min(100, n.Stability));
            n.WarSupport = Math.Max(0, Math.Min(100, n.WarSupport));
            n.WarExhaustion = Math.Max(0, Math.Min(100, n.WarExhaustion));
            n.Pp = Math.Max(0, n.Pp);
        }

        /// <summary>Scripted wars end through an event once the attackers hold their objectives.</summary>
        public static void CheckWarGoals(GameState g)
        {
            foreach (var war in g.Wars.ToList())
            {
                var goal = war.Goal;
                if (goal == null || goal.Fired || goal.EventOnWin == null || goal.Provinces.Count == 0) continue;
                int held = goal.Provinces.Count(p => war.Attackers.Contains(g.Provinces[p].Controller));
                // with historical AI, small scripted wars reach their historical outcome if the attackers are holding their own
                bool scripted = g.HistoricalAI && goal.Provinces.Count <= 3 && g.Now - war.Started >= 18 && Diplomacy.WarScore(g, war) >= -30
                    && !war.Attackers.Contains(g.Player) && !war.Defenders.Contains(g.Player);
                // a limited war that stalls with the attackers ahead ends in a mediated settlement on their terms (Portsmouth, 1905)
                bool mediated = goal.MediateAfter > 0 && !war.Total && g.Now - war.Started >= goal.MediateAfter && Diplomacy.WarScore(g, war) >= 15
                    && !war.Attackers.Contains(g.Player) && !war.Defenders.Contains(g.Player);
                if (held >= Math.Ceiling(goal.Provinces.Count * goal.Threshold) || scripted || mediated)
                {
                    goal.Fired = true;
                    string tag = goal.EventTag != null && war.Defenders.Contains(goal.EventTag) ? goal.EventTag : Diplomacy.SideLeader(g, war, 'D');
                    Events.Trigger(g, goal.EventOnWin, tag);
                }
            }
        }

        public static void AiPhase(GameState g)
        {
            var tags = Rand.Shuffle(g, Q.Alive(g).Select(n => n.Tag).Where(t => t != g.Player).ToList());
            foreach (var t in tags) AI.Turn(g, t);
        }

        /// <summary>Run the clock to the first of next month (the tools' simulation loop).</summary>
        public static void EndTurn(GameState g)
        {
            int month = g.Now, guard = 0;
            var battles = new List<BattleReport>();
            while (g.Now == month && !g.IsOver && guard++ < 40)
            {
                AdvanceDay(g);
                battles.AddRange(g.LastBattles);
            }
            g.LastBattles = battles;
        }

        /// <summary>Resolve a pending decision (event choice, peace offer, call to arms, notice).</summary>
        public static void ResolvePending(GameState g, int pendingId, int option)
        {
            var p = g.Pending.FirstOrDefault(x => x.Id == pendingId);
            if (p == null) return;
            g.Pending.Remove(p);
            switch (p.Kind)
            {
                case PendingKind.Event:
                    Events.Resolve(g, p.EventId, p.Subject ?? g.Player, option, p.Ref);
                    break;
                case PendingKind.PeaceOffer:
                {
                    var war = g.Wars.FirstOrDefault(w => w.Id == p.WarId);
                    if (war != null && option == 0) Diplomacy.EndWar(g, war, p.Terms ?? new PeaceTerms(), p.Terms == null || p.Terms.IsWhite ? "white" : "peace");
                    break;
                }
                case PendingKind.TradeOffer:
                    Trade.AnswerOffer(g, p.Ref, option == 0);
                    break;
                case PendingKind.Election:
                    Leaders.ResolveElectionNotice(g, p, option);
                    break;
                case PendingKind.Proposal:
                {
                    // 0 accept, 1 reject (the review screen sends counters separately)
                    var prop = Negotiation.Find(g, p.Ref);
                    if (prop != null && prop.Status == ProposalStatus.Pending)
                    {
                        if (option == 0) Negotiation.Accept(g, prop);
                        else if (option == 1) Negotiation.Reject(g, prop, g.Player);
                        else g.Pending.Add(p); // still under review
                    }
                    break;
                }
                case PendingKind.CallToArms:
                {
                    var war = g.Wars.FirstOrDefault(w => w.Id == p.WarId);
                    if (war != null && option == 0 && p.Side != null) Diplomacy.JoinWar(g, war, g.Player, p.Side[0]);
                    else if (p.Ally != null) Relations.Add(g, g.Player, p.Ally, -30);
                    break;
                }
            }
            Cache.TouchMods(g);
            Cache.TouchUnits(g);
        }

        public static double Score(GameState g, string tag)
        {
            if (!g.Nations.TryGetValue(tag, out var n) || !n.Alive) return 0;
            return Math.Round(Q.TotalVP(g, tag) * 2 + n.Last.Gdp / 1e9 * 3 + n.Techs.Count * 2 + n.Stability * 0.3);
        }

        static void CheckGameEnd(GameState g)
        {
            if (g.IsOver) return;
            Nation p = null;
            if (g.Player != null && (!g.Nations.TryGetValue(g.Player, out p) || !p.Alive))
            {
                g.GameOverReason = "Your nation has been destroyed.";
                g.GameOverVictory = false;
                return;
            }
            // no forced end: the standings of 1946 are announced and the world carries on
            if (g.Date.Y >= EndYear && g.GetFlag("standings_1946") == 0)
            {
                g.Flags["standings_1946"] = 1;
                var ranking = Q.Alive(g).OrderByDescending(n => Score(g, n.Tag)).ToList();
                int rank = ranking.FindIndex(n => n.Tag == g.Player) + 1;
                if (p != null) GameLog.Add(g, $"The age of total war is over. {p.Name} stands #{rank} among the powers of the world — history goes on.", LogKind.Info, 0, p.Tag);
            }
        }
    }
}
