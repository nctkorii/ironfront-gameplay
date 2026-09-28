using System;
using System.Collections.Generic;
using System.Linq;
using IronFront.Core.Util;

namespace IronFront.Core.Sim
{
    /// <summary>The turn loop: the player acts, then End Turn runs the AI, the months and the upkeep.</summary>
    public static class Turns
    {
        public const int EndYear = 1946;

        public static int MonthsPerTurnFor(GameState g) => Q.IsAtWar(g, g.Player) || g.GetFlag("world_war") > 0 ? 1 : 3;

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
            Disasters.CheckHistorical(g);
            Disasters.SpanishFlu(g);
            Disasters.Monthly(g);
            CheckWarGoals(g);
            AI.Peace(g);
            Diplomacy.CheckCapitulations(g);
            Diplomacy.CheckDeaths(g);
            Roads.CheckHistoricalLines(g);
            if (g.Date.M == 12 || g.Date.M == 6) Diplomacy.RelationsDrift(g);
            var d = g.Date;
            d.M++;
            if (d.M > 12) { d.M = 1; d.Y++; }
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
                if (held >= Math.Ceiling(goal.Provinces.Count * goal.Threshold) || scripted)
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

        /// <summary>Resolves the rest of the turn after the player pressed End Turn.</summary>
        public static void EndTurn(GameState g)
        {
            if (g.IsOver) return;
            g.LastBattles.Clear();
            AiPhase(g);
            Military.ProcessTransports(g);
            int months = g.MonthsPerTurn;
            for (int m = 0; m < months; m++) MonthTick(g);
            Military.TurnUnitUpkeep(g, months);
            Diplomacy.CheckCapitulations(g);
            Diplomacy.CheckDeaths(g);
            Military.EvictUnits(g);
            g.Turn++;
            g.MonthsPerTurn = MonthsPerTurnFor(g);
            Military.ResetDays(g);
            Military.ContinuePaths(g, g.Player);
            Cache.TouchMods(g);
            Cache.TouchUnits(g);
            if (g.Now % 3 == 0) Roads.ComputeFlows(g);
            CheckGameEnd(g);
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
            if (g.Date.Y >= EndYear)
            {
                var ranking = Q.Alive(g).OrderByDescending(n => Score(g, n.Tag)).ToList();
                int rank = ranking.FindIndex(n => n.Tag == g.Player) + 1;
                g.GameOverReason = p == null ? "The age of total war is over." : $"The age of total war is over. {p.Name} finishes #{rank} among the powers of the world.";
                g.GameOverVictory = rank <= 3;
                GameLog.Add(g, "The campaign has ended.", LogKind.Info);
            }
        }
    }
}
