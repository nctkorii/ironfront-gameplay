using System;
using System.Collections.Generic;
using System.Linq;
using IronFront.Core.Data;

namespace IronFront.Core.Sim
{
    /// <summary>The predicted (or actual) verdict of one institution on one policy.</summary>
    public sealed class Verdict
    {
        public string Body;
        public BodyRule Rule;
        public double Yes;
        public bool Pass;
        public List<string> Why = new List<string>();
    }

    /// <summary>
    /// Government and council. Each country is governed through its own institutions — a president and two houses of
    /// Congress, a cabinet answerable to the Commons, a Kaiser with a Bundesrat and a Reichstag that votes the budget,
    /// an autocrat and his ministers, a Politburo. Once a year the councils sit: the government lays up to three
    /// policies before them, and who may propose and who must approve follows the constitution. Councillors each have
    /// their ideology, traits, influence, loyalty, friends and rivals, and policies they champion or oppose; lobbying
    /// them costs political power. Enacted policies apply real modifiers until repealed.
    /// </summary>
    public static class Council
    {
        public const int MaxAgenda = 3;
        public const double LobbyPp = 10;

        public static bool Available(GameState g, Nation n, PolicyDef p, out string why)
        {
            why = null;
            if (p.Tech != null && !n.HasTech(p.Tech)) { why = "Requires " + (TechData.ById.TryGetValue(p.Tech, out var t) ? t.Name : p.Tech); return false; }
            if (p.WarOnly && !Q.IsAtWar(g, n.Tag)) { why = "Only in wartime"; return false; }
            if (p.PeaceOnly && Q.IsAtWar(g, n.Tag)) { why = "Not in wartime"; return false; }
            if (g.Date.Y < p.Year) { why = $"Not before {p.Year}"; return false; }
            return true;
        }

        // ---- councillors ---------------------------------------------------------------------------------------------

        static readonly string[] TraitKeys = CouncilData.CouncillorTraits.Keys.ToArray();

        /// <summary>Seat a council: ministers from the cabinet, members of each institution, the chiefs of the armed forces.</summary>
        public static void Init(GameState g, Nation n)
        {
            n.Council.Clear();
            var bodies = CouncilData.Bodies(g, n);
            int serial = 0;
            // the head of state (a sovereign, a president, a dictator) sits alone; the ministers in the cabinet
            int headBody = bodies.FindIndex(b => b.Seats == 0 && (b.Rule == BodyRule.Decide || b.Rule == BodyRule.Veto || b.Name.StartsWith("The ")));
            int cabinetBody = bodies.FindIndex(b => b.Seats == 0 && b.Rule == BodyRule.Advise && bodies.IndexOf(b) != headBody);
            if (cabinetBody < 0) cabinetBody = Math.Max(0, headBody);
            if (headBody >= 0 && headBody != cabinetBody)
            {
                string head = CouncilData.HeadOfState(n.Tag, g.Date.Y);
                var hg = n.Cabinet.TryGetValue("head", out var hid) ? Leaders.Get(hid) : null;
                // an elected president who also heads the government, or the dictator himself
                bool leaderIsHead = bodies[headBody].Rule == BodyRule.Veto && n.Tag == "USA" || n.Gov == Gov.Fascist || n.Gov == Gov.Communist && bodies[headBody].Proposes;
                string name = leaderIsHead && hg != null ? hg.Name : head ?? LeaderData.Generated(n.Tag, "monarch", g.Date.Y - g.Date.Y % 20, n.Ruling).Name;
                var m = Make(g, n, $"c{serial++}", name, headBody, bodies[headBody].Short, leaderIsHead && hg?.Party != null ? hg.Party.Value : n.Ruling, leaderIsHead ? hg?.Trait : null);
                m.Influence = 100;
                m.Loyalty = 100;
                n.Council.Add(m);
            }
            foreach (var kv in n.Cabinet)
            {
                var d = Leaders.Get(kv.Value);
                if (d == null) continue;
                if (headBody >= 0 && headBody != cabinetBody && n.Council.Any(c => c.Name == d.Name)) continue;
                n.Council.Add(Make(g, n, $"c{serial++}", d.Name, cabinetBody, LeaderData.OfficeNames.TryGetValue(kv.Key, out var on) ? on : kv.Key, d.Party ?? n.Ruling, d.Trait));
            }
            for (int b = 0; b < bodies.Count; b++)
            {
                if (b == cabinetBody || b == headBody) continue;
                int k = bodies[b].Rule == BodyRule.Decide ? 1 : bodies[b].Seats > 0 ? 3 : 2;
                for (int i = 0; i < k; i++)
                {
                    var ide = PickIdeology(g, n, bodies[b]);
                    var name = LeaderData.Generated(n.Tag, "c" + b + "_" + i, 1896 + (serial * 5 + g.Date.Y) % 40, ide).Name;
                    string office = bodies[b].Rule == BodyRule.Decide ? bodies[b].Short : bodies[b].Seats > 0 ? (i == 0 ? "Leader of the " + Names.IdeologyNames[(int)ide] + "s" : "Member") : "Member";
                    n.Council.Add(Make(g, n, $"c{serial++}", name, b, office, ide, null));
                }
            }
            // friendships and rivalries
            for (int i = 0; i < n.Council.Count; i++)
                for (int j = i + 1; j < n.Council.Count; j++)
                {
                    double r = Rand.Next(g);
                    var a = n.Council[i];
                    var c = n.Council[j];
                    if (a.Ideology == c.Ideology && r < 0.3) { a.Friends.Add(c.Id); c.Friends.Add(a.Id); }
                    else if (a.Ideology != c.Ideology && r < 0.2) { a.Rivals.Add(c.Id); c.Rivals.Add(a.Id); }
                }
            n.NextSession = NextSessionAfter(g, n, g.Now);
        }

        static Ideology PickIdeology(GameState g, Nation n, BodyDef b)
        {
            double r = Rand.Next(g) * 100;
            if (b.PartyBias > 0.5) return n.Ruling;
            if (b.ConBias > 0.2 && Rand.Next(g) < b.ConBias * 2) return Ideology.Con;
            for (int k = 0; k < 4; k++) { if (r < n.Pop[k]) return (Ideology)k; r -= n.Pop[k]; }
            return n.Ruling;
        }

        static Councillor Make(GameState g, Nation n, string id, string name, int body, string office, Ideology ide, string leaderTrait)
        {
            var c = new Councillor
            {
                Id = id, Name = name, Body = body, Office = office, Ideology = ide, Influence = Math.Round(Rand.Range(g, 15, 85)), Loyalty = Math.Round(Rand.Range(g, 40, 90)),
                Born = g.Date.Y - (int)Rand.Range(g, 38, 70),
            };
            string t1 = leaderTrait switch
            {
                "hawk" or "war_leader" or "offensive" or "autocrat" => "militarist",
                "dove" or "appeaser" => "pacifist",
                "reformer" or "liberal" => "reformer",
                "financier" or "economist" => "fiscal_hawk",
                "industrialist" or "planner" or "technocrat" => "industrialist",
                "populist" => "populist",
                "police_state" or "policeman" => "intriguer",
                "sea_power" or "carrier" or "submarine" => "navalist",
                _ => TraitKeys[(int)(Rand.Next(g) * TraitKeys.Length)],
            };
            c.Traits.Add(t1);
            if (Rand.Next(g) < 0.4) { var t2 = TraitKeys[(int)(Rand.Next(g) * TraitKeys.Length)]; if (t2 != t1) c.Traits.Add(t2); }
            foreach (var t in c.Traits)
                if (CouncilData.TraitPolicies.TryGetValue(t, out var tp))
                {
                    foreach (var f in tp.favour) if (!c.Favours.Contains(f)) c.Favours.Add(f);
                    foreach (var o in tp.oppose) if (!c.Opposes.Contains(o)) c.Opposes.Add(o);
                }
            // ideology adds a champion policy
            var best = CouncilData.Policies.OrderByDescending(p => p.Support[(int)ide] + Rand.Next(g) * 0.3).First();
            if (!c.Favours.Contains(best.Id) && !c.Opposes.Contains(best.Id)) c.Favours.Add(best.Id);
            if (c.Traits.Contains("loyalist")) c.Loyalty = Math.Min(100, c.Loyalty + 20);
            if (c.Traits.Contains("intriguer")) c.Loyalty = Math.Max(10, c.Loyalty - 20);
            if (c.Traits.Contains("orator")) c.Influence = Math.Min(100, c.Influence + 15);
            return c;
        }


        public static int NextSessionAfter(GameState g, Nation n, int now)
        {
            int m = CouncilData.SessionMonth(n);
            int y = 1900 + now / 12;
            int idx = (y - 1900) * 12 + (m - 1);
            return idx > now ? idx : idx + 12;
        }

        // ---- votes -------------------------------------------------------------------------------------------------------

        /// <summary>Seat shares by ideology in an institution (parliaments follow opinion; upper houses lean conservative).</summary>
        static double[] Seats(Nation n, BodyDef b)
        {
            var s = new double[4];
            for (int k = 0; k < 4; k++) s[k] = n.Pop[k] / 100;
            if (b.ConBias > 0) { for (int k = 0; k < 4; k++) s[k] *= 1 - b.ConBias; s[(int)Ideology.Con] += b.ConBias; }
            if (b.PartyBias > 0) { for (int k = 0; k < 4; k++) s[k] *= 1 - b.PartyBias; s[(int)n.Ruling] += b.PartyBias; }
            return s;
        }

        /// <summary>How each institution would vote on a policy (enact, or repeal) today.</summary>
        public static List<Verdict> Predict(GameState g, Nation n, string policyId, bool repeal = false)
        {
            var p = CouncilData.ById[policyId];
            var bodies = CouncilData.Bodies(g, n);
            var res = new List<Verdict>();
            double sign = repeal ? -1 : 1;
            for (int b = 0; b < bodies.Count; b++)
            {
                var body = bodies[b];
                var v = new Verdict { Body = body.Name, Rule = body.Rule };
                var members = n.Council.Where(c => c.Body == b).ToList();
                double yes;
                if (body.Rule == BodyRule.Decide || (body.Seats == 0 && members.Count > 0 && body.Rule != BodyRule.Majority))
                {
                    // a person, or a small council: its members' views, weighted by influence
                    double w = 0, sum = 0;
                    foreach (var c in members)
                    {
                        double view = Lean(c, p) * sign;
                        sum += view * (0.5 + c.Influence / 100);
                        w += 0.5 + c.Influence / 100;
                    }
                    double lean = w > 0 ? sum / w : p.Support[(int)n.Ruling] * sign;
                    yes = 0.5 + lean * 0.5;
                    if (members.Count > 0) v.Why.Add($"{string.Join(", ", members.Select(c => c.Name))}: {(lean > 0.1 ? "in favour" : lean < -0.1 ? "against" : "undecided")}");
                }
                else
                {
                    var seats = Seats(n, body);
                    yes = 0;
                    for (int k = 0; k < 4; k++) yes += seats[k] * (0.5 + 0.5 * p.Support[k] * sign);
                    // members of this institution sway their colleagues
                    foreach (var c in members)
                    {
                        double view = Lean(c, p) * sign;
                        yes += view * c.Influence / 1000;
                        if (Math.Abs(view) > 0.3) v.Why.Add($"{c.Name} ({CouncilData.CouncillorTraits[c.Traits[0]]}) {(view > 0 ? "whips support" : "leads the opposition")}");
                    }
                    // government discipline in parliamentary systems
                    if (body.PartyBias == 0 && Leaders.IsDemocracy(g, n)) yes += 0.05;
                    v.Why.Insert(0, string.Join(" · ", Enumerable.Range(0, 4).Where(k => seats[k] > 0.04).Select(k => $"{Names.IdeologyNames[k]} {Math.Round(seats[k] * 100)}% {(p.Support[k] * sign > 0.2 ? "for" : p.Support[k] * sign < -0.2 ? "against" : "split")}")));
                }
                // lobbying and the councils' mood
                yes += n.GetFlag("lobby:" + policyId + ":" + b) / 100;
                yes += (n.Stability - 50) / 500;
                v.Yes = Math.Max(0, Math.Min(1, yes));
                v.Pass = body.Rule == BodyRule.Advise || v.Yes > 0.5;
                res.Add(v);
            }
            return res;
        }

        /// <summary>A councillor's view of a policy: -1 .. 1.</summary>
        static double Lean(Councillor c, PolicyDef p)
        {
            double v = p.Support[(int)c.Ideology] * 0.7;
            if (c.Favours.Contains(p.Id)) v += 0.5;
            if (c.Opposes.Contains(p.Id)) v -= 0.6;
            if (c.Traits.Contains("loyalist")) v += 0.15;
            if (c.Loyalty < 30) v -= 0.2;
            return Math.Max(-1, Math.Min(1, v));
        }

        /// <summary>Would the policy pass the constitution's hurdles?</summary>
        public static bool Passes(GameState g, Nation n, List<Verdict> vs, out string why)
        {
            why = null;
            var bodies = CouncilData.Bodies(g, n);
            int decider = bodies.FindIndex(b => b.Rule == BodyRule.Decide);
            if (decider >= 0)
            {
                var d = vs[decider];
                if (d.Yes < 0.5) { why = $"{d.Body} refuses"; return false; }
                // majorities matter only for legislatures that vote the money (Reichstag, Diet)
                foreach (var v in vs.Where(v => v.Rule == BodyRule.Majority && !v.Pass)) { why = $"{v.Body} votes it down"; return false; }
                return true;
            }
            var veto = vs.FirstOrDefault(v => v.Rule == BodyRule.Veto);
            var chambers = vs.Where(v => v.Rule == BodyRule.Majority).ToList();
            foreach (var v in chambers) if (!v.Pass) { why = $"{v.Body} votes it down ({Math.Round(v.Yes * 100)}% in favour)"; return false; }
            if (veto != null && veto.Yes < 0.5 && !chambers.All(c => c.Yes >= 2.0 / 3)) { why = $"{veto.Body} vetoes it"; return false; }
            return true;
        }

        // ---- lobbying and the agenda ------------------------------------------------------------------------------------------

        /// <summary>Win over an institution for a policy before the session (political power).</summary>
        public static string Lobby(GameState g, string tag, string policyId, int body)
        {
            var n = g.Nations[tag];
            if (!CouncilData.ById.ContainsKey(policyId)) return "No such policy";
            if (n.Pp < LobbyPp) return $"Needs {LobbyPp} political power";
            string key = "lobby:" + policyId + ":" + body;
            if (n.GetFlag(key) >= 20) return "They can be swayed no further this year";
            n.Pp -= LobbyPp;
            n.Flags[key] = n.GetFlag(key) + 7;
            return null;
        }

        /// <summary>Check an agenda before the session sits (null = in order).</summary>
        public static string CheckAgenda(GameState g, string tag, List<string> enact, List<string> repeal)
        {
            var n = g.Nations[tag];
            if (enact.Count + repeal.Count > MaxAgenda) return $"At most {MaxAgenda} measures a session";
            foreach (var id in enact)
            {
                if (!CouncilData.ById.TryGetValue(id, out var p)) return "No such policy";
                if (n.Policies.Contains(id)) return $"{p.Name} is already law";
                if (!Available(g, n, p, out var why)) return $"{p.Name}: {why}";
            }
            foreach (var id in repeal) if (!n.Policies.Contains(id)) return "Only enacted policies can be repealed";
            double pp = enact.Sum(id => CouncilData.ById[id].Pp) + repeal.Count * 20;
            if (n.Pp < pp) return $"The agenda needs {pp} political power";
            return null;
        }

        /// <summary>The session sits: each measure goes through the institutions; results take effect at once.</summary>
        public static List<(string policy, bool repeal, bool passed, string why)> Convene(GameState g, string tag, List<string> enact, List<string> repeal)
        {
            var n = g.Nations[tag];
            var results = new List<(string, bool, bool, string)>();
            foreach (var (id, rep) in enact.Select(x => (x, false)).Concat(repeal.Select(x => (x, true))))
            {
                if (!CouncilData.ById.TryGetValue(id, out var p)) continue;
                n.Pp -= rep ? 20 : p.Pp;
                var vs = Predict(g, n, id, rep);
                bool ok = Passes(g, n, vs, out var why);
                if (ok)
                {
                    if (rep) n.Policies.Remove(id);
                    else if (!n.Policies.Contains(id)) n.Policies.Add(id);
                }
                // councillors remember
                foreach (var c in n.Council)
                {
                    double view = Lean(c, p) * (rep ? -1 : 1);
                    if (ok) c.Loyalty = Math.Max(0, Math.Min(100, c.Loyalty + view * 8));
                }
                // ignoring advisory institutions that opposed it costs stability
                int advisedAgainst = vs.Count(v => v.Rule == BodyRule.Advise && v.Yes < 0.35);
                if (ok && advisedAgainst > 0) n.Stability = Math.Max(0, n.Stability - 2 * advisedAgainst);
                results.Add((id, rep, ok, ok ? null : why));
                if (tag == g.Player || n.Major)
                    GameLog.Add(g, ok ? $"{n.Name}: the {p.Name} {(rep ? "is repealed" : "becomes law")}." : $"{n.Name}: the {p.Name} fails — {why}.", tag == g.Player ? (ok ? LogKind.Good : LogKind.Bad) : LogKind.Info, 0, tag);
            }
            foreach (var k in n.Flags.Keys.Where(k => k.StartsWith("lobby:")).ToList()) n.Flags.Remove(k);
            n.NextSession = NextSessionAfter(g, n, g.Now);
            Cache.TouchMods(g);
            return results;
        }

        /// <summary>Policies' combined modifiers (added to the nation's).</summary>
        public static Mods PolicyMods(Nation n)
        {
            var m = new Mods();
            foreach (var id in n.Policies) if (CouncilData.ById.TryGetValue(id, out var p)) m.Add(p.Effects);
            return m;
        }

        // ---- the month ------------------------------------------------------------------------------------------------------

        public static void Monthly(GameState g)
        {
            foreach (var n in Q.Alive(g).ToList())
            {
                // the great powers and the player keep full councils; lesser governments decide by their parties' weight
                bool full = n.Major || n.Tag == g.Player;
                if (!full) n.Council.Clear();
                else if (n.Council.Count == 0 || g.GetFlag("council_gov:" + n.Tag) != (int)n.Gov) { Init(g, n); g.Flags["council_gov:" + n.Tag] = (int)n.Gov; }
                // ageing: councillors retire and are replaced
                if (g.Now % 12 == 0)
                    foreach (var c in n.Council.ToList())
                        if (g.Date.Y - c.Born > 72 || Rand.Next(g) < 0.06)
                        {
                            var bodies = CouncilData.Bodies(g, n);
                            if (c.Body >= bodies.Count) { n.Council.Remove(c); continue; }
                            var nc = Make(g, n, c.Id + "x" + g.Date.Y % 100, LeaderData.Generated(n.Tag, "r" + c.Id + g.Date.Y, g.Date.Y, c.Ideology).Name, c.Body, c.Office, PickIdeology(g, n, bodies[c.Body]), null);
                            n.Council[n.Council.IndexOf(c)] = nc;
                        }
                // intrigue: influential malcontents undermine the government
                int plotters = n.Council.Count(c => c.Loyalty < 20 && c.Influence > 55);
                if (plotters > 0) n.Stability = Math.Max(0, n.Stability - plotters * 0.5);
                if (g.Now < n.NextSession) continue;
                if (n.Tag == g.Player)
                {
                    if (g.Pending.Any(p => p.Kind == PendingKind.Council)) continue;
                    g.Pending.Add(new Pending
                    {
                        Id = g.NextPendingId++, Kind = PendingKind.Council, Pic = "council", Title = "The Annual Session",
                        Desc = $"The {string.Join(", ", CouncilData.Bodies(g, n).Where(b => b.Rule != BodyRule.Advise).Select(b => b.Name).DefaultIfEmpty("government's councils"))} assemble. Lay up to {MaxAgenda} measures before them.",
                        Options = { new PendingOption { Label = "Open the council chamber" }, new PendingOption { Label = "No measures this year", Tooltip = "Let the session pass without new legislation" } },
                    });
                    n.NextSession = NextSessionAfter(g, n, g.Now);
                    continue;
                }
                AiSession(g, n);
            }
        }

        static void AiSession(GameState g, Nation n)
        {
            var want = new List<(string id, double score)>();
            bool war = Q.IsAtWar(g, n.Tag);
            foreach (var p in CouncilData.Policies)
            {
                if (n.Policies.Contains(p.Id) || !Available(g, n, p, out _)) continue;
                double s = p.Support[(int)n.Ruling];
                foreach (var c in n.Council) { if (c.Favours.Contains(p.Id)) s += c.Influence / 150; if (c.Opposes.Contains(p.Id)) s -= c.Influence / 150; }
                if (war && (p.Category == "Military" || p.WarOnly)) s += 0.6;
                if (!war && p.Id == "neutrality_act" && n.Aggression < 0.2) s += 0.3;
                if (n.Last.Net < 0 && (p.Id == "income_tax" || p.Id == "tariff_reform")) s += 0.5;
                if (n.Stability < 40 && (p.Id == "social_insurance" || p.Id == "press_censorship")) s += 0.4;
                want.Add((p.Id, s + Rand.Next(g) * 0.3));
            }
            var enact = want.Where(w => w.score > 0.35).OrderByDescending(w => w.score).Take(2).Select(w => w.id).Where(id => n.Pp >= CouncilData.ById[id].Pp + 20).Take(Math.Max(0, (int)(n.Pp / 60))).ToList();
            var repeal = n.Policies.Where(id => CouncilData.ById.TryGetValue(id, out var p) && (!Available(g, n, p, out _) || p.Support[(int)n.Ruling] < -0.5)).Take(1).ToList();
            Convene(g, n.Tag, enact, repeal);
        }
    }
}
