using System;
using System.Collections.Generic;
using System.Linq;
using IronFront.Core.Data;
using IronFront.Core.Util;

namespace IronFront.Core.Sim
{
    public enum DiploAction { Improve, Denounce, Alliance, Guarantee, Access, Nap, Justify, War, LeaveFaction, RevokeGuarantee, RequestIntel, ShareIntel, RevokeIntel }

    public sealed class DiploResult
    {
        public bool Ok;
        public string Msg;
    }

    public sealed class WarOptions
    {
        public string Name;
        public WarGoal Goal;
        public bool NoPenalty, Isolated, Total;
        public bool CallAllies = true;
    }

    /// <summary>Wars, peace, alliances, treaties and territorial change.</summary>
    public static class Diplomacy
    {
        // ---- territory ------------------------------------------------------------------------------

        public static void TransferProvince(GameState g, int prov, string to)
        {
            var p = g.Provinces[prov];
            string from = p.Owner;
            if (from == to) { p.Controller = to; return; }
            p.Owner = to;
            p.Controller = to;
            if (g.Nations.TryGetValue(from, out var fn))
            {
                if (fn.Capital == prov)
                {
                    var next = Q.Owned(g, from).OrderByDescending(q => q.Vp).FirstOrDefault();
                    fn.Capital = next?.Id ?? 0;
                }
                fn.Constructions.RemoveAll(c => c.Prov == prov);
                fn.RoadProjects.RemoveAll(rp => g.Roads[rp.Edge].Has(prov));
            }
            g.Flags["mapDirty"] = 1;
        }

        public static bool ReleaseNation(GameState g, string tag, string from = null, List<int> provs = null)
        {
            Cache.TouchDiplo(g);
            if (!g.Nations.TryGetValue(tag, out var n)) return false;
            var list = provs ?? g.Provinces.Where(p => p != null && p.Id > 0 && p.Cores.Contains(tag) && (from == null || p.Owner == from)).Select(p => p.Id).ToList();
            if (list.Count == 0) return false;
            bool wasAlive = n.Alive;
            foreach (int id in list)
            {
                string old = g.Provinces[id].Owner;
                TransferProvince(g, id, tag);
                var p = g.Provinces[id];
                if (old != tag) p.Cores.Remove(old);
                if (!p.Cores.Contains(tag)) p.Cores.Add(tag);
                p.Colony = false;
            }
            if (!wasAlive)
            {
                n.Alive = true;
                var best = list.Select(id => g.Provinces[id]).OrderByDescending(p => p.Vp + p.Dev).First();
                n.Capital = best.Id;
                double F = Economy.Cpi(g);
                n.Treasury = 5_000_000 * F * list.Count;
                n.Debt = 0;
                n.Manpower = 60_000;
                n.Stability = 55;
                n.WarSupport = 35;
                n.CoreVP = g.Provinces.Where(p => p != null && p.Cores.Contains(tag)).Sum(p => p.Vp);
                n.Faction = null;
                n.Wargoals.Clear();
                n.Reparations.Clear();
                int units = Math.Max(1, Math.Min(4, list.Count / 2));
                for (int i = 0; i < units; i++)
                {
                    int uid = g.NextUnitId++;
                    g.Units[uid] = new Unit { Id = uid, Owner = tag, Type = UnitType.Inf, Prov = list[i % list.Count], Str = 80, Name = DivisionNames.Next(g, tag, UnitType.Inf) };
                }
                Cache.TouchUnits(g);
            }
            else if (n.Capital <= 0 || g.Provinces[n.Capital].Owner != tag) n.Capital = list[0];
            if (from != null) Relations.Add(g, tag, from, -30);
            GameLog.Add(g, $"{n.Name} {(wasAlive ? "gains new territory" : "declares its independence")}{(from != null ? " from " + Names.Nation(g, from) : "")}.", LogKind.Event, n.Capital, tag);
            Cache.TouchMods(g);
            return true;
        }

        public static void AnnexNation(GameState g, string tag, string by)
        {
            foreach (var p in g.Provinces) if (p != null && p.Id > 0 && p.Owner == tag) TransferProvince(g, p.Id, by);
            KillNation(g, tag, $"{Names.Nation(g, tag)} has been annexed by {Names.Nation(g, by)}.");
        }

        public static void KillNation(GameState g, string tag, string msg = null)
        {
            Cache.TouchDiplo(g);
            if (!g.Nations.TryGetValue(tag, out var n) || !n.Alive) return;
            n.Alive = false;
            foreach (var u in Q.UnitsOf(g, tag)) g.Units.Remove(u.Id);
            Cache.TouchUnits(g);
            foreach (var w in g.Wars) { w.Attackers.Remove(tag); w.Defenders.Remove(tag); }
            foreach (var f in g.Factions) f.Members.Remove(tag);
            g.Factions.RemoveAll(f => f.Members.Count == 0);
            foreach (var f in g.Factions) if (!f.Members.Contains(f.Leader)) f.Leader = f.Members[0];
            n.Faction = null;
            foreach (var o in g.Nations.Values)
            {
                o.Guarantees.Remove(tag);
                o.Access.Remove(tag);
                o.Reparations.RemoveAll(r => r.To == tag);
                o.IntelShare.Remove(tag);
                if (o.Overlord == tag) { o.Overlord = null; o.Subject = SubjectKind.None; }
                if (o.Sphere == tag) o.Sphere = null;
            }
            foreach (var f in g.Fleets.Values.Where(f => f.Owner == tag).ToList()) g.Fleets.Remove(f.Id);
            foreach (var w in g.Wings.Values.Where(w => w.Owner == tag).ToList()) g.Wings.Remove(w.Id);
            foreach (var f in g.Formations.Values.Where(f => f.Owner == tag).ToList()) g.Formations.Remove(f.Id);
            foreach (var sp in g.Spies.Values.Where(x => x.Owner == tag || x.Target == tag)) { if (sp.Owner == tag) sp.Status = SpyStatus.Retired; else { sp.Target = null; sp.Position = null; sp.Level = 0; sp.Network = 0; sp.Mission = SpyMission.None; if (sp.Status == SpyStatus.Travelling || sp.Status == SpyStatus.Infiltrating) sp.Status = SpyStatus.Active; } }
            foreach (var pr in g.Proposals.Where(x => x.Status == ProposalStatus.Pending && (x.From == tag || x.To == tag))) pr.Status = ProposalStatus.Withdrawn;
            g.Pending.RemoveAll(x => x.Kind == PendingKind.Proposal && g.Proposals.Any(pr => pr.Id == x.Ref && pr.Status == ProposalStatus.Withdrawn));
            n.Overlord = null;
            n.Subject = SubjectKind.None;
            foreach (var w in g.Wars.ToList()) if (w.Attackers.Count == 0 || w.Defenders.Count == 0) EndWar(g, w, new PeaceTerms(), "collapse");
            GameLog.Add(g, msg ?? $"{n.Name} has ceased to exist.", LogKind.Event, 0, tag);
            if (tag == g.Player) { g.GameOverReason = $"{n.Name} has been wiped off the map."; g.GameOverVictory = false; }
        }

        public static void CheckDeaths(GameState g)
        {
            foreach (var n in g.Nations.Values.ToList())
            {
                if (!n.Alive) continue;
                if (!g.Provinces.Any(p => p != null && p.Id > 0 && p.Owner == n.Tag)) KillNation(g, n.Tag);
                else if (n.Capital <= 0 || g.Provinces[n.Capital].Owner != n.Tag)
                    n.Capital = Q.Owned(g, n.Tag).OrderByDescending(q => q.Vp).First().Id;
            }
        }

        // ---- wars -----------------------------------------------------------------------------------

        public static bool HasClaimOn(GameState g, string a, string b) =>
            g.Provinces.Any(p => p != null && p.Id > 0 && p.Owner == b && (p.Cores.Contains(a) || p.Claims.Contains(a)));

        public static bool IsJustified(GameState g, string a, string b) => g.Nations[a].Wargoals.Contains(b) || HasClaimOn(g, a, b);

        public static string CanDeclareWar(GameState g, string a, string b)
        {
            var na = g.Nations[a];
            if (!g.Nations.TryGetValue(b, out var nb) || !nb.Alive || a == b) return "Invalid target";
            if (Q.AtWar(g, a, b)) return "Already at war";
            if (Q.SameFaction(g, a, b)) return "You are allies";
            if (na.Naps.Any(x => x.Tag == b && x.Until > g.Now)) return "Non-aggression pact in force";
            if (g.GetFlag("truce:" + Relations.Key(a, b)) > g.Now) return "Truce after the last war";
            if (na.Gov == Gov.Republic && na.WarSupport < 45) return "Democracies need 45% war support to declare war";
            if (Negotiation.DirectsForeignPolicy(na)) return $"Our foreign policy is directed from {Names.Nation(g, na.Overlord)}";
            if (nb.Overlord == a) return "They are our subject";
            return null;
        }

        public static War DeclareWar(GameState g, string attacker, string target, WarOptions o = null)
        {
            Cache.TouchDiplo(g);
            o = o ?? new WarOptions();
            if (Q.AtWar(g, attacker, target)) return null;
            if (!g.Nations.TryGetValue(attacker, out var na) || !na.Alive || !g.Nations.TryGetValue(target, out var nt) || !nt.Alive) return null;
            bool justified = o.NoPenalty || IsJustified(g, attacker, target);
            if (!justified)
            {
                na.Stability -= 10;
                na.WarSupport -= 5;
                na.Infamy = Math.Min(100, na.Infamy + 10);
                foreach (var other in Q.Alive(g)) if (other.Tag != attacker && other.Tag != target) Relations.Add(g, attacker, other.Tag, -8);
            }
            // breaking a pact is remembered
            foreach (var t in g.Treaties.Where(t => !t.Broken && t.Parties.Contains(attacker) && t.Parties.Contains(target) && t.Items.Any(i => i.Kind == DealKind.NonAggression || i.Kind == DealKind.Armistice) && g.Day - t.Day < 1825))
            {
                t.Broken = true;
                if (t.Parties[0] != attacker) { t.Parties.Remove(attacker); t.Parties.Insert(0, attacker); }
            }
            na.Naps.RemoveAll(x => x.Tag == target);
            nt.Naps.RemoveAll(x => x.Tag == attacker);
            na.Wargoals.Remove(target);
            var war = new War { Id = g.NextWarId++, Name = o.Name ?? $"{na.Adj}–{nt.Adj} War", Started = g.Now, Goal = o.Goal, Total = o.Total };
            war.Attackers.Add(attacker);
            war.Defenders.Add(target);
            g.Wars.Add(war);
            Cache.TouchDiplo(g);
            Relations.Add(g, attacker, target, -60);
            GameLog.Add(g, $"{na.Name} declares war on {nt.Name}!", LogKind.War, nt.Capital, attacker, target);
            NationalUnity(g, war, attacker);
            NationalUnity(g, war, target);
            if (o.Isolated) { Cache.TouchMods(g); return war; }

            var joiners = new HashSet<string>();
            var df = Q.FactionOf(g, target);
            if (df != null && (df.Against == null || df.Against == attacker)) foreach (var m in df.Members) joiners.Add(m);
            foreach (var other in Q.Alive(g)) if (other.Guarantees.Contains(target)) joiners.Add(other.Tag);
            // an overlord defends its subjects; subjects stand by their overlord
            if (nt.Overlord != null && nt.Subject != SubjectKind.Autonomous) joiners.Add(nt.Overlord);
            foreach (var sub in Q.Alive(g)) if (sub.Overlord == target) joiners.Add(sub.Tag);
            // a coalition against the aggressor closes ranks
            var coalition = Negotiation.CoalitionAgainst(g, attacker);
            if (coalition != null && coalition.Members.Contains(target)) foreach (var m in coalition.Members) joiners.Add(m);
            foreach (var t in joiners)
            {
                if (t == target || t == attacker || Q.SameFaction(g, t, attacker)) continue;
                JoinWar(g, war, t, 'D');
            }
            // puppets and client states follow their overlord into war
            foreach (var sub in Q.Alive(g).ToList())
                if (sub.Overlord == attacker && (sub.Subject == SubjectKind.Puppet || sub.Subject == SubjectKind.Client) && Q.SideOf(war, sub.Tag) == '\0') JoinWar(g, war, sub.Tag, 'A');
            if (o.CallAllies)
            {
                var af = Q.FactionOf(g, attacker);
                if (af != null && af.Against != null) af = null;
                if (af != null)
                    foreach (var m in af.Members.ToList())
                    {
                        if (m == attacker || Q.SideOf(war, m) != '\0') continue;
                        if (m == g.Player)
                            g.Pending.Add(new Pending
                            {
                                Id = g.NextPendingId++, Kind = PendingKind.CallToArms, Title = "Call to Arms", Pic = "war",
                                Desc = $"Our ally {na.Name} has gone to war against {nt.Name} and asks us to join the {war.Name}. Refusing will anger them and may break the {af.Name}.",
                                Options = { new PendingOption { Label = "Honour the alliance", Tooltip = "Join the war on their side" }, new PendingOption { Label = "Stay out of it", Tooltip = "Leave the alliance" } },
                                WarId = war.Id, Side = "A", Ally = attacker,
                            });
                        else if (EvaluateCallToArms(g, m, war, 'A')) JoinWar(g, war, m, 'A');
                        else Relations.Add(g, m, attacker, -15);
                    }
            }
            Cache.TouchMods(g);
            return war;
        }

        public static bool EvaluateCallToArms(GameState g, string tag, War war, char side)
        {
            var n = g.Nations[tag];
            var enemies = side == 'A' ? war.Defenders : war.Attackers;
            var friends = side == 'A' ? war.Attackers : war.Defenders;
            double score = 30 + n.Aggression * 30 + (n.WarSupport - 40) * 0.5;
            foreach (var e in enemies)
            {
                score -= Relations.Get(g, tag, e) * 0.3;
                if (HasClaimOn(g, tag, e)) score += 15;
            }
            foreach (var f in friends) score += Relations.Get(g, tag, f) * 0.2;
            if (n.GetFlag("neutral") > 0) score -= 100;
            return score > 45;
        }

        public static void JoinWar(GameState g, War war, string tag, char side)
        {
            Cache.TouchDiplo(g);
            if (Q.SideOf(war, tag) != '\0' || war.Capitulated.Contains(tag)) return;
            if (!g.Nations.TryGetValue(tag, out var n) || !n.Alive) return;
            var mySide = side == 'A' ? war.Attackers : war.Defenders;
            var other = side == 'A' ? war.Defenders : war.Attackers;
            var allies = Q.WarAllies(g, tag);
            if (other.Any(allies.Contains)) return;
            mySide.Add(tag);
            Cache.TouchDiplo(g);
            foreach (var e in other) Relations.Add(g, tag, e, -40);
            string lead = SideLeader(g, war, side);
            GameLog.Add(g, lead == tag ? $"{n.Name} joins the {war.Name}." : $"{n.Name} joins the {war.Name} alongside {Names.Nation(g, lead)}.", LogKind.War, 0, tag);
            NationalUnity(g, war, tag);
        }

        static readonly Dictionary<string, string> UnityNames = new Dictionary<string, string>
        {
            ["GER"] = "Burgfrieden", ["FRA"] = "Union sacrée", ["GBR"] = "The party truce", ["RUS"] = "Tsar and people united",
            ["AUH"] = "Loyalty to the Emperor", ["ITA"] = "Radiant May", ["USA"] = "Over there", ["JAP"] = "Nation in arms",
            ["OTT"] = "Holy war", ["SOV"] = "The Great Patriotic War", ["KMT"] = "The War of Resistance", ["CHI"] = "Loyalty to the Throne",
        };

        /// <summary>
        /// A great power entering a total war closes ranks: parties suspend their quarrels and the country rallies (the
        /// Burgfrieden and the Union sacrée of August 1914). The effect fades after two and a half years of slaughter.
        /// </summary>
        static void NationalUnity(GameState g, War war, string tag)
        {
            if (!war.Total || !g.Nations.TryGetValue(tag, out var n) || !n.Major || n.Modifiers.Any(x => x.Id == "unity")) return;
            ModsCalc.AddModifier(g, tag, "unity", UnityNames.TryGetValue(tag, out var nm) ? nm : "National unity", 30, new Mods { WarSupport = 18, Stability = 5 });
        }

        public static string SideLeader(GameState g, War war, char side)
        {
            var list = side == 'A' ? war.Attackers : war.Defenders;
            string best = list.FirstOrDefault();
            double bestV = -1;
            foreach (var t in list)
            {
                if (!g.Nations.TryGetValue(t, out var n) || !n.Alive) continue;
                double v = Q.TotalVP(g, t) + n.Last.Gdp / 1e8 + (n.Major ? 50 : 0);
                if (v > bestV) { bestV = v; best = t; }
            }
            return best;
        }

        public static double WarScore(GameState g, War war)
        {
            double Occ(List<string> occupiers, List<string> owners)
            {
                double taken = 0, total = 0;
                for (int i = 1; i < g.Provinces.Length; i++)
                {
                    var p = g.Provinces[i];
                    if (!owners.Contains(p.Owner)) continue;
                    double w = p.Vp + 0.5;
                    total += w;
                    if (occupiers.Contains(p.Controller)) taken += w;
                }
                return total > 0 ? taken / total : 0;
            }
            double a = Occ(war.Attackers, war.Defenders), d = Occ(war.Defenders, war.Attackers);
            return Math.Max(-100, Math.Min(100, Math.Round((a - d) * 150 + war.BattleScore)));
        }

        public static void ApplyTerms(GameState g, PeaceTerms t)
        {
            // annexation swallows everything; the other clauses would be moot
            foreach (var c in t.Clauses.Where(c => c.Kind == DealKind.Annex).ToList())
            {
                Negotiation.ApplyClauses(g, new PeaceTerms { Clauses = { c } });
                t.Clauses.Remove(c);
            }
            foreach (var (prov, to) in t.Cede) TransferProvince(g, prov, to);
            foreach (var r in t.Release) ReleaseNation(g, r.Tag, r.From, r.Provs);
            foreach (var r in t.Reparations)
            {
                if (!g.Nations.TryGetValue(r.From, out var n) || !n.Alive || r.From == r.To) continue;
                n.Reparations.Add(new Reparation { To = r.To, Share = r.Share, Months = r.Months });
                GameLog.Add(g, $"{n.Name} must pay {Math.Round(r.Share * 100)}% of its revenue in reparations to {Names.Nation(g, r.To)} for {Math.Round(r.Months / 12.0)} years.", LogKind.Econ, 0, r.From, r.To);
            }
            Negotiation.ApplyClauses(g, t);
        }

        public static void RestoreControl(GameState g)
        {
            for (int i = 1; i < g.Provinces.Length; i++)
            {
                var p = g.Provinces[i];
                if (p.Controller != p.Owner && !Q.AtWar(g, p.Controller, p.Owner) && g.GetFlag("occupation:" + i) <= g.Now) { p.Controller = p.Owner; g.Flags["mapDirty"] = 1; }
            }
        }

        public static void EndWar(GameState g, War war, PeaceTerms terms, string reason = "peace")
        {
            Cache.TouchDiplo(g);
            if (!g.Wars.Remove(war)) return;
            Cache.TouchDiplo(g);
            foreach (var a in war.Attackers) foreach (var d in war.Defenders) g.Flags["truce:" + Relations.Key(a, d)] = g.Now + 60;
            // the war's battles end with it
            foreach (var b in g.Battles.Where(b => b.AttackerTags.Any(t => war.Attackers.Contains(t) || war.Defenders.Contains(t))).ToList())
            {
                foreach (var u in g.Units.Values.Where(u => u.Battle == b.Id)) { u.Battle = 0; u.Path.Clear(); u.EdgeKm = 0; }
                g.Battles.Remove(b);
            }
            ApplyTerms(g, terms);
            RestoreControl(g);
            Military.EvictUnits(g);
            foreach (var t in war.Attackers.Concat(war.Defenders))
                if (g.Nations.TryGetValue(t, out var n) && n.Alive && !Q.IsAtWar(g, t)) Politics.ValidateLaws(g, t);
            string text = reason == "white" ? $"{Cap(war.Name)} ends in a white peace." : reason == "collapse" ? $"{Cap(war.Name)} is over." : $"Peace is signed, ending {(war.Name.StartsWith("The ") ? "the " + war.Name.Substring(4) : "the " + war.Name)}.";
            GameLog.Add(g, text, LogKind.Diplo, 0, war.Attackers.Concat(war.Defenders).ToArray());
            g.Flags["war_over:" + war.Id] = 1;
            g.Flags["mapDirty"] = 1;
            CheckDeaths(g);
        }

        public static void LeaveWar(GameState g, War war, string tag)
        {
            Cache.TouchDiplo(g);
            var opp = war.Attackers.Contains(tag) ? war.Defenders : war.Attackers;
            foreach (var o in opp) g.Flags["truce:" + Relations.Key(tag, o)] = g.Now + 60;
            war.Attackers.Remove(tag);
            war.Defenders.Remove(tag);
            Cache.TouchDiplo(g);
            if (war.Attackers.Count == 0 || war.Defenders.Count == 0) { EndWar(g, war, new PeaceTerms()); return; }
            RestoreControl(g);
            Military.EvictUnits(g);
            if (!Q.IsAtWar(g, tag)) Politics.ValidateLaws(g, tag);
        }

        /// <summary>"The Great War" stays as it is, "Russo-Japanese War" becomes "The Russo-Japanese War".</summary>
        static string Cap(string warName) => warName.StartsWith("The ") ? warName : "The " + warName;

        public static PeaceTerms DefaultCapitulationTerms(GameState g, War war, string loser)
        {
            char side = Q.SideOf(war, loser);
            var winners = side == 'A' ? war.Defenders : war.Attackers;
            string leader = SideLeader(g, war, side == 'A' ? 'D' : 'A');
            var terms = new PeaceTerms();
            var releases = new Dictionary<string, List<int>>();
            for (int i = 1; i < g.Provinces.Length; i++)
            {
                var p = g.Provinces[i];
                if (p.Owner != loser || !winners.Contains(p.Controller)) continue;
                string coreWinner = winners.FirstOrDefault(w => p.Cores.Contains(w) && g.Nations[w].Alive);
                string claimWinner = winners.FirstOrDefault(w => p.Claims.Contains(w) && g.Nations[w].Alive);
                string dormant = p.Cores.FirstOrDefault(c => c != loser && g.Nations.TryGetValue(c, out var cn) && !cn.Alive && !cn.Major);
                if (coreWinner != null) terms.Cede.Add((p.Id, coreWinner));
                else if (claimWinner != null && claimWinner == p.Controller) terms.Cede.Add((p.Id, claimWinner));
                else if (dormant != null)
                {
                    if (!releases.TryGetValue(dormant, out var l)) releases[dormant] = l = new List<int>();
                    l.Add(p.Id);
                }
                else if (!p.Cores.Contains(loser)) terms.Cede.Add((p.Id, p.Controller));
            }
            foreach (var kv in releases) terms.Release.Add(new Release { Tag = kv.Key, From = loser, Provs = kv.Value });
            if (leader != null && leader != loser) terms.Reparations.Add(new Reparations { From = loser, To = leader, Share = 0.15, Months = 60 });
            return terms;
        }

        public delegate bool CapitulationHook(GameState g, War war, string loser);
        public static readonly List<CapitulationHook> CapitulationHooks = new List<CapitulationHook>();

        /// <summary>Historical settlements (Vereeniging, Versailles, Saint-Germain, Sèvres) replace the terms when these nations surrender.</summary>
        public static bool RunCapitulationHooks(GameState g, War war, string loser)
        {
            foreach (var h in CapitulationHooks) if (h(g, war, loser)) return true;
            return false;
        }

        public static void Capitulate(GameState g, War war, string loser)
        {
            var n = g.Nations[loser];
            if (Q.SideOf(war, loser) == '\0') return;
            war.Capitulated.Add(loser);
            g.Flags["capitulated:" + loser] = g.Now + 1;
            GameLog.Add(g, $"{n.Name} capitulates!", LogKind.War, n.Capital, loser);
            ReleaseSubjectsOf(g, loser);
            foreach (var h in CapitulationHooks) if (h(g, war, loser)) return;
            char side = Q.SideOf(war, loser);
            var mySide = side == 'A' ? war.Attackers : war.Defenders;
            var terms = DefaultCapitulationTerms(g, war, loser);
            n.Stability = Math.Max(n.Stability, 30);
            n.WarExhaustion *= 0.5;
            if (mySide.Count <= 1) EndWar(g, war, terms, "capitulation");
            else
            {
                ApplyTerms(g, terms);
                LeaveWar(g, war, loser);
            }
            NotifyTerms(g, loser, terms, war);
        }

        /// <summary>A defeated power loses its puppets and client states (Versailles undid Brest-Litovsk's satellites).</summary>
        public static void ReleaseSubjectsOf(GameState g, string loser)
        {
            foreach (var sub in Q.Alive(g).Where(x => x.Overlord == loser && (x.Subject == SubjectKind.Puppet || x.Subject == SubjectKind.Client)).ToList())
                Negotiation.FreeSubject(g, sub.Tag);
        }

        static void NotifyTerms(GameState g, string loser, PeaceTerms terms, War war)
        {
            bool involved = war.Attackers.Contains(g.Player) || war.Defenders.Contains(g.Player) || loser == g.Player;
            if (!involved) return;
            var lines = new List<string>();
            foreach (var grp in terms.Cede.GroupBy(c => c.to))
            {
                var names = grp.Select(c => g.Provinces[c.prov].Name).ToList();
                lines.Add($"{Names.Nation(g, grp.Key)} annexes {string.Join(", ", names.Take(6))}{(names.Count > 6 ? $" and {names.Count - 6} more" : "")}.");
            }
            foreach (var r in terms.Release) lines.Add($"{Names.Nation(g, r.Tag)} is freed.");
            foreach (var r in terms.Reparations) lines.Add($"{Names.Nation(g, r.From)} pays {Math.Round(r.Share * 100)}% of its revenue to {Names.Nation(g, r.To)} for {r.Months / 12} years.");
            g.Pending.Add(new Pending
            {
                Id = g.NextPendingId++, Kind = PendingKind.Notice, Pic = "peace",
                Title = loser == g.Player ? "We Have Capitulated" : $"{Names.Nation(g, loser)} Capitulates",
                Desc = (loser == g.Player ? "Our armies are broken and the government has sued for peace. The victors dictate their terms:\n\n" : "The enemy has laid down its arms. The terms of surrender:\n\n") + (lines.Count > 0 ? string.Join("\n", lines) : "Occupied territory is returned."),
                Options = { new PendingOption { Label = loser == g.Player ? "A bitter day" : "Victory!" } },
            });
        }

        public static void CheckCapitulations(GameState g)
        {
            foreach (var war in g.Wars.ToList())
            {
                if (!g.Wars.Contains(war)) continue;
                foreach (var t in war.Attackers.Concat(war.Defenders).ToList())
                {
                    if (!g.Wars.Contains(war)) break;
                    if (!g.Nations.TryGetValue(t, out var n) || !n.Alive) continue;
                    double total = 0, lost = 0;
                    for (int i = 1; i < g.Provinces.Length; i++)
                    {
                        var p = g.Provinces[i];
                        if (p.Owner != t) continue;
                        double w = p.Vp + 0.5;
                        total += w;
                        if (p.Controller != t) lost += w;
                    }
                    double occ = total > 0 ? lost / total : 1;
                    bool capLost = n.Capital <= 0 || g.Provinces[n.Capital].Controller != t;
                    bool broken = n.Stability < 12 && n.WarSupport < 15 && n.WarExhaustion > 55;
                    if (occ >= 0.75 || (occ >= 0.5 && capLost) || broken || total == 0) Capitulate(g, war, t);
                }
            }
        }

        // ---- negotiated peace -------------------------------------------------------------------------

        public static double PeaceCost(GameState g, List<string> losers, PeaceTerms t)
        {
            double vp = losers.Sum(x => Q.TotalVP(g, x) + 1);
            double cost = 0;
            foreach (var (prov, _) in t.Cede) cost += (g.Provinces[prov].Vp + 0.5) / vp * 140;
            foreach (var r in t.Reparations) cost += r.Share * 150 * (r.Months / 60.0);
            foreach (var r in t.Release) foreach (var p in r.Provs) cost += (g.Provinces[p].Vp + 0.5) / vp * 100;
            return Math.Round(cost);
        }

        public static bool AiAcceptsPeace(GameState g, War war, PeaceTerms t, bool forAttackers)
        {
            double score = WarScore(g, war) * (forAttackers ? 1 : -1);
            var losers = forAttackers ? war.Defenders : war.Attackers;
            double cost = PeaceCost(g, losers, t);
            var leader = g.Nations[SideLeader(g, war, forAttackers ? 'D' : 'A')];
            double tired = leader.WarExhaustion * 0.3 + (50 - leader.WarSupport) * 0.2;
            if (cost == 0) return score + tired >= -5;
            return score + tired >= cost + 5;
        }

        public static void WhitePeace(GameState g, War war) => EndWar(g, war, new PeaceTerms(), "white");

        // ---- factions & treaties -------------------------------------------------------------------------

        public static string CreateFaction(GameState g, string leader, string name, string color = null)
        {
            Cache.TouchDiplo(g);
            string id = $"f{g.Factions.Count + 1}_{leader}_{g.Now}";
            var n = g.Nations[leader];
            var f = new Faction { Id = id, Name = name, Leader = leader, Color = color ?? n.Color };
            f.Members.Add(leader);
            g.Factions.Add(f);
            n.Faction = id;
            return id;
        }

        public static void JoinFaction(GameState g, string factionId, string tag)
        {
            Cache.TouchDiplo(g);
            var f = g.Factions.FirstOrDefault(x => x.Id == factionId);
            if (f == null || !g.Nations.TryGetValue(tag, out var n) || !n.Alive) return;
            if (n.Faction != null && n.Faction != factionId) LeaveFaction(g, tag);
            if (!f.Members.Contains(tag)) f.Members.Add(tag);
            n.Faction = factionId;
            foreach (var m in f.Members) if (m != tag) Relations.Add(g, tag, m, 20);
            GameLog.Add(g, $"{n.Name} joins the {f.Name}.", LogKind.Diplo, 0, tag, f.Leader);
        }

        public static void LeaveFaction(GameState g, string tag)
        {
            Cache.TouchDiplo(g);
            var n = g.Nations[tag];
            var f = Q.FactionOf(g, tag);
            if (f == null) return;
            f.Members.Remove(tag);
            n.Faction = null;
            if (f.Members.Count == 0) g.Factions.Remove(f);
            else if (f.Leader == tag) f.Leader = f.Members[0];
            GameLog.Add(g, $"{n.Name} leaves the {f.Name}.", LogKind.Diplo, 0, tag);
        }

        public static readonly Dictionary<DiploAction, double> Cost = new Dictionary<DiploAction, double>
        {
            [DiploAction.Improve] = 15, [DiploAction.Denounce] = 5, [DiploAction.Alliance] = 40, [DiploAction.Guarantee] = 25, [DiploAction.Access] = 20,
            [DiploAction.Nap] = 25, [DiploAction.Justify] = 30, [DiploAction.War] = 0, [DiploAction.LeaveFaction] = 0, [DiploAction.RevokeGuarantee] = 0,
            [DiploAction.RequestIntel] = 10, [DiploAction.ShareIntel] = 0, [DiploAction.RevokeIntel] = 0,
        };

        public static string Check(GameState g, string from, string to, DiploAction action)
        {
            var a = g.Nations[from];
            if (!g.Nations.TryGetValue(to, out var b) || !b.Alive || from == to) return "Invalid";
            double cost = Cost[action];
            if (a.Pp < cost) return $"Needs {cost} political power";
            if (a.Cooldowns.TryGetValue(action + ":" + to, out int cd) && cd > g.Now) return "Recently attempted";
            bool hostile = Q.AtWar(g, from, to);
            switch (action)
            {
                case DiploAction.Improve: return hostile ? "At war" : Relations.Get(g, from, to) >= 100 ? "Already at maximum" : null;
                case DiploAction.Denounce: return hostile ? "At war" : null;
                case DiploAction.Alliance: return hostile ? "At war" : Q.SameFaction(g, from, to) ? "Already allied" : null;
                case DiploAction.Guarantee: return hostile ? "At war" : a.Guarantees.Contains(to) ? "Already guaranteed" : null;
                case DiploAction.RevokeGuarantee: return a.Guarantees.Contains(to) ? null : "No guarantee";
                case DiploAction.Access: return hostile ? "At war" : a.Access.Contains(to) ? "Already granted" : null;
                case DiploAction.Nap: return hostile ? "At war" : a.Naps.Any(x => x.Tag == to && x.Until > g.Now) ? "Already signed" : null;
                case DiploAction.Justify:
                    if (hostile) return "At war";
                    if (a.JustifyTarget != null) return "Already justifying a war goal";
                    if (IsJustified(g, from, to)) return "Already have a war goal";
                    return Q.SameFaction(g, from, to) ? "They are allies" : null;
                case DiploAction.War: return CanDeclareWar(g, from, to);
                case DiploAction.LeaveFaction: return a.Faction != null ? null : "Not in a faction";
                case DiploAction.RequestIntel:
                    if (!Allied(g, from, to)) return "Only allies share troop dispositions";
                    return b.IntelShare.Contains(from) ? "They already share their dispositions" : null;
                case DiploAction.ShareIntel:
                    if (!Allied(g, from, to)) return "Only allies share troop dispositions";
                    return a.IntelShare.Contains(to) ? "Already sharing" : null;
                case DiploAction.RevokeIntel: return a.IntelShare.Contains(to) ? null : "Not sharing with them";
            }
            return null;
        }

        static bool Allied(GameState g, string a, string b) => Q.SameFaction(g, a, b) || Q.WarAllies(g, a).Contains(b);

        public static bool AiAccepts(GameState g, string from, string to, DiploAction action)
        {
            var a = g.Nations[from];
            var b = g.Nations[to];
            double rel = Relations.Get(g, from, to);
            double strA = Q.ArmyStrength(g, from), strB = Q.ArmyStrength(g, to);
            switch (action)
            {
                case DiploAction.Alliance:
                    {
                        if (b.GetFlag("neutral") > 0) return false;
                        double s = rel * 0.8;
                        var eb = Q.EnemiesOf(g, to);
                        s += Q.EnemiesOf(g, from).Count(eb.Contains) * 25;
                        if ((a.Gov == Gov.Communist) != (b.Gov == Gov.Communist)) s -= 40;
                        if ((a.Gov == Gov.Fascist) != (b.Gov == Gov.Fascist)) s -= 20;
                        if (a.Major && !b.Major) s += 15;
                        if (strA > strB * 2) s += 10;
                        if (b.Faction != null && b.Faction != a.Faction) s -= 30;
                        return s >= 50;
                    }
                case DiploAction.Access: return rel >= 35 && !Q.EnemiesOf(g, from).Any(e => Relations.Get(g, to, e) > 40);
                case DiploAction.RequestIntel: return rel >= 30 || Q.WarAllies(g, from).Contains(to);
                case DiploAction.Nap: return rel >= -10 && !HasClaimOn(g, from, to);
                default: return true;
            }
        }

        public static DiploResult Do(GameState g, string from, string to, DiploAction action)
        {
            Cache.TouchDiplo(g);
            var err = Check(g, from, to, action);
            if (err != null) return new DiploResult { Msg = err };
            var a = g.Nations[from];
            var b = g.Nations[to];
            a.Pp -= Cost[action];
            void Cool(int months) => a.Cooldowns[action + ":" + to] = g.Now + months;
            switch (action)
            {
                case DiploAction.Improve:
                    Relations.Add(g, from, to, 15);
                    Cool(6);
                    return new DiploResult { Ok = true, Msg = $"Relations with {b.Name} improve." };
                case DiploAction.Denounce:
                    Relations.Add(g, from, to, -25);
                    a.WarSupport = Math.Min(100, a.WarSupport + 3);
                    Cool(6);
                    return new DiploResult { Ok = true, Msg = $"We publicly denounce {b.Name}." };
                case DiploAction.Guarantee:
                    a.Guarantees.Add(to);
                    Relations.Add(g, from, to, 20);
                    GameLog.Add(g, $"{a.Name} guarantees the independence of {b.Name}.", LogKind.Diplo, 0, from, to);
                    return new DiploResult { Ok = true, Msg = $"We guarantee {b.Name}'s independence." };
                case DiploAction.RevokeGuarantee:
                    a.Guarantees.Remove(to);
                    Relations.Add(g, from, to, -20);
                    return new DiploResult { Ok = true, Msg = $"Guarantee of {b.Name} withdrawn." };
                case DiploAction.Access:
                    Cool(12);
                    if (to != g.Player && !AiAccepts(g, from, to, action)) return new DiploResult { Msg = $"{b.Name} refuses military access." };
                    a.Access.Add(to);
                    return new DiploResult { Ok = true, Msg = $"{b.Name} grants us military access." };
                case DiploAction.Nap:
                    Cool(12);
                    if (to != g.Player && !AiAccepts(g, from, to, action)) return new DiploResult { Msg = $"{b.Name} rejects a non-aggression pact." };
                    a.Naps.Add(new Nap { Tag = to, Until = g.Now + 60 });
                    b.Naps.Add(new Nap { Tag = from, Until = g.Now + 60 });
                    Relations.Add(g, from, to, 10);
                    GameLog.Add(g, $"{a.Name} and {b.Name} sign a non-aggression pact.", LogKind.Diplo, 0, from, to);
                    return new DiploResult { Ok = true, Msg = $"Non-aggression pact signed with {b.Name}." };
                case DiploAction.Alliance:
                    Cool(12);
                    if (to != g.Player && !AiAccepts(g, from, to, action)) return new DiploResult { Msg = $"{b.Name} declines an alliance." };
                    if (a.Faction != null) JoinFaction(g, a.Faction, to);
                    else if (b.Faction != null) JoinFaction(g, b.Faction, from);
                    else JoinFaction(g, CreateFaction(g, from, $"{a.Adj}–{b.Adj} Alliance"), to);
                    return new DiploResult { Ok = true, Msg = $"Alliance formed with {b.Name}." };
                case DiploAction.Justify:
                    a.JustifyTarget = to;
                    a.JustifyMonths = 6;
                    GameLog.Add(g, $"{a.Name} is fabricating a claim against {b.Name}.", LogKind.Diplo, 0, from, to);
                    Relations.Add(g, from, to, -15);
                    return new DiploResult { Ok = true, Msg = $"Justifying a war goal against {b.Name} (6 months)." };
                case DiploAction.War:
                    var w = DeclareWar(g, from, to);
                    return w != null ? new DiploResult { Ok = true, Msg = $"War declared on {b.Name}!" } : new DiploResult { Msg = "Could not declare war" };
                case DiploAction.LeaveFaction:
                    LeaveFaction(g, from);
                    return new DiploResult { Ok = true, Msg = "We have left our alliance." };
                case DiploAction.RequestIntel:
                    Cool(6);
                    if (to != g.Player && !AiAccepts(g, from, to, action)) return new DiploResult { Msg = $"{b.Name} keeps its troop dispositions to itself." };
                    b.IntelShare.Add(from);
                    Relations.Add(g, from, to, 5);
                    return new DiploResult { Ok = true, Msg = $"{b.Name} will share its troop dispositions with our general staff." };
                case DiploAction.ShareIntel:
                    a.IntelShare.Add(to);
                    Relations.Add(g, from, to, 5);
                    return new DiploResult { Ok = true, Msg = $"Our troop dispositions are now shared with {b.Name}." };
                case DiploAction.RevokeIntel:
                    a.IntelShare.Remove(to);
                    Relations.Add(g, from, to, -5);
                    return new DiploResult { Ok = true, Msg = $"We no longer share our dispositions with {b.Name}." };
            }
            return new DiploResult { Msg = "Unknown action" };
        }

        public static void Monthly(GameState g, Nation n)
        {
            if (n.JustifyTarget != null)
            {
                n.JustifyMonths--;
                if (n.JustifyMonths <= 0)
                {
                    if (!n.Wargoals.Contains(n.JustifyTarget)) n.Wargoals.Add(n.JustifyTarget);
                    if (n.Tag == g.Player) GameLog.Add(g, $"We now have a war goal against {Names.Nation(g, n.JustifyTarget)}.", LogKind.Diplo, 0, n.Tag);
                    n.JustifyTarget = null;
                }
            }
            n.Naps.RemoveAll(x => x.Until <= g.Now);
        }

        public static void RelationsDrift(GameState g)
        {
            foreach (var k in g.Relations.Keys.ToList())
            {
                double v = g.Relations[k];
                if (Math.Abs(v) < 2) continue;
                var parts = k.Split('|');
                if (Q.AtWar(g, parts[0], parts[1])) continue;
                if (Q.SameFaction(g, parts[0], parts[1])) { if (v < 60) g.Relations[k] = v + 1; continue; }
                if (Rand.Next(g) < 0.15) g.Relations[k] = v - Math.Sign(v);
            }
        }
    }
}
