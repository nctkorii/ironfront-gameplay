using System;
using System.Collections.Generic;
using System.Linq;
using IronFront.Core.Data;

namespace IronFront.Core.Sim
{
    /// <summary>One consideration in a government's assessment of a proposal.</summary>
    public sealed class Factor
    {
        public string Label;
        public double Value;
        /// <summary>Rests on the government's private knowledge (its finances, its exhaustion, its plans): hidden without political intelligence.</summary>
        public bool Private;
    }

    public sealed class Assessment
    {
        public double Score;
        public List<Factor> Factors = new List<Factor>();
        public bool Accept => Score >= 0;
    }

    /// <summary>
    /// Negotiation. Every agreement between governments is a proposal: one side offers, the other reviews and accepts,
    /// rejects or counters. Treaties of friendship and alliance, access and intelligence-sharing, guarantees, payments
    /// and spheres of influence; and the ways wars end — ceasefire, armistice, surrender (which the victor must accept)
    /// and the peace settlement: cessions, restoration of occupied lands, reparations, demilitarised zones, occupation,
    /// a change of government, the release of subject nations, subordination as a puppet, client, protectorate or
    /// autonomous dominion, or outright annexation. Each government weighs a proposal by what it gives and receives,
    /// its relations and trust, its ideology, its strategic situation and — in war — the military position.
    /// Signed treaties enter the diplomatic history.
    /// </summary>
    public static class Negotiation
    {
        public const double GoodwillPp = 15, TreatyPp = 10;

        public static readonly Dictionary<DealKind, string> KindNames = new Dictionary<DealKind, string>
        {
            [DealKind.Goodwill] = "State visit", [DealKind.NonAggression] = "Non-aggression pact", [DealKind.Alliance] = "Alliance",
            [DealKind.MilitaryAccess] = "Military access", [DealKind.IntelSharing] = "Share troop dispositions", [DealKind.Guarantee] = "Guarantee of independence",
            [DealKind.Payment] = "Payment", [DealKind.Tribute] = "Annual tribute", [DealKind.Sphere] = "Sphere of influence", [DealKind.JoinCoalition] = "Join coalition",
            [DealKind.Ceasefire] = "Ceasefire", [DealKind.Armistice] = "Armistice", [DealKind.WhitePeace] = "Peace (status quo)", [DealKind.Surrender] = "Surrender",
            [DealKind.CedeProvince] = "Cede province", [DealKind.Restore] = "Restore occupied lands", [DealKind.Release] = "Release nation",
            [DealKind.Reparations] = "Reparations", [DealKind.Demilitarize] = "Demilitarised zone", [DealKind.Occupation] = "Military occupation",
            [DealKind.GovernmentChange] = "Change of government", [DealKind.Subject] = "Become a subject", [DealKind.Annex] = "Annexation",
        };

        public static readonly string[] SubjectNames = { "Independent", "Puppet state", "Client state", "Protectorate", "Autonomous dominion" };

        /// <summary>Treaty clauses both parties enter alike (shown in the "common" column).</summary>
        public static bool Mutual(DealKind k) => k == DealKind.NonAggression || k == DealKind.Alliance || k == DealKind.Ceasefire || k == DealKind.Armistice || k == DealKind.WhitePeace;

        public static bool WarClause(DealKind k) => k >= DealKind.Ceasefire;

        // ---- relationships -------------------------------------------------------------------------------------------

        public static bool DirectsForeignPolicy(Nation n) => n.Overlord != null && (n.Subject == SubjectKind.Puppet || n.Subject == SubjectKind.Client || n.Subject == SubjectKind.Protectorate);

        public static War WarBetween(GameState g, string a, string b) =>
            g.Wars.FirstOrDefault(w => { char sa = Q.SideOf(w, a), sb = Q.SideOf(w, b); return sa != '\0' && sb != '\0' && sa != sb; });

        public static bool Truce(GameState g, string a, string b)
        {
            var w = WarBetween(g, a, b);
            return w != null && (w.Armistice || w.CeasefireUntil > g.Day);
        }

        static double Strength(GameState g, string tag) =>
            Q.ArmyStrength(g, tag) + Q.NavalPower(g, tag) * 0.5 + g.Nations[tag].Last.MilitaryCapacity / (350_000 * Economy.Cpi(g)) * 0.4 + 1;

        /// <summary>Broken treaties weigh on a government's word.</summary>
        static int Broken(GameState g, string tag) => g.Treaties.Count(t => t.Broken && t.Parties.FirstOrDefault() == tag && g.Day - t.Day < 3650);

        static double ProvinceWorth(GameState g, Province p, string forTag) =>
            p.Vp * 3.5 + p.Dev * 1.2 + p.Ind * 2 + Math.Min(8, p.Pop / 1e6) + (p.Cores.Contains(forTag) ? 22 : p.Claims.Contains(forTag) ? 10 : 3);

        // ---- validation ------------------------------------------------------------------------------------------------

        /// <summary>Why a clause cannot be part of a deal between these two (null = allowed).</summary>
        public static string CheckItem(GameState g, Proposal p, DealItem it)
        {
            if (!g.Nations.TryGetValue(it.Giver ?? "", out var giver) || !giver.Alive) return "Invalid party";
            if (!g.Nations.TryGetValue(it.Receiver ?? "", out var recv) || !recv.Alive) return "Invalid party";
            bool atWar = Q.AtWar(g, it.Giver, it.Receiver);
            var war = WarBetween(g, it.Giver, it.Receiver);
            switch (it.Kind)
            {
                case DealKind.Goodwill:
                    if (atWar) return "At war";
                    if (g.Nations[p.From].Cooldowns.TryGetValue("visit:" + p.To, out int cd) && cd > g.Now) return "A visit was paid recently";
                    return null;
                case DealKind.NonAggression:
                    if (atWar) return "At war";
                    return giver.Naps.Any(x => x.Tag == it.Receiver && x.Until > g.Now) ? "Already signed" : null;
                case DealKind.Alliance:
                    if (atWar) return "At war";
                    if (Q.SameFaction(g, it.Giver, it.Receiver)) return "Already allied";
                    if (giver.Faction != null && recv.Faction != null && giver.Faction != recv.Faction) return "They belong to rival alliances";
                    if (giver.GetFlag("neutral") > 0 || recv.GetFlag("neutral") > 0) return "A neutral power";
                    return null;
                case DealKind.MilitaryAccess:
                    if (atWar) return "At war";
                    return recv.Access.Contains(it.Giver) ? "Already granted" : null;
                case DealKind.IntelSharing:
                    if (!(Q.SameFaction(g, it.Giver, it.Receiver) || Q.WarAllies(g, it.Giver).Contains(it.Receiver) || giver.Overlord == it.Receiver || recv.Overlord == it.Giver))
                        return "Only allies share troop dispositions";
                    return giver.IntelShare.Contains(it.Receiver) ? "Already shared" : null;
                case DealKind.Guarantee:
                    if (atWar) return "At war";
                    return giver.Guarantees.Contains(it.Receiver) ? "Already guaranteed" : null;
                case DealKind.Payment:
                    if (it.Value <= 0) return "Name a sum";
                    return giver.Treasury < it.Value ? "Not enough in the treasury" : null;
                case DealKind.Tribute:
                    if (it.Value <= 0 || it.Value > 0.5) return "Tribute is a share of revenue (up to 50%)";
                    return null;
                case DealKind.Sphere:
                    if (atWar) return "At war";
                    if (giver.Major) return "A great power is no one's client";
                    return giver.Sphere == it.Receiver ? "Already in their sphere" : null;
                case DealKind.JoinCoalition:
                    if (it.Tag == null || !g.Nations.ContainsKey(it.Tag)) return "Against whom?";
                    if (it.Tag == it.Giver || it.Tag == it.Receiver) return "Invalid coalition";
                    return null;
                case DealKind.Ceasefire:
                    if (war == null) return "Not at war";
                    return war.CeasefireUntil > g.Day ? "A ceasefire is already in force" : null;
                case DealKind.Armistice:
                    if (war == null) return "Not at war";
                    return war.Armistice ? "An armistice is already in force" : null;
                case DealKind.WhitePeace:
                case DealKind.Surrender:
                    return war == null ? "Not at war" : null;
                case DealKind.CedeProvince:
                {
                    if (it.Prov <= 0 || it.Prov >= g.Provinces.Length) return "Choose a province";
                    var pr = g.Provinces[it.Prov];
                    if (pr.Owner != it.Giver) return $"{pr.Name} is not theirs to cede";
                    if (giver.Capital == it.Prov && Q.Owned(g, it.Giver).Count() > 1) return "No government cedes its capital (demand annexation instead)";
                    return null;
                }
                case DealKind.Restore:
                    return it.Provs.Count == 0 ? "No lands to restore" : it.Provs.Any(x => g.Provinces[x].Owner != it.Giver) ? "Not all those lands are theirs" : null;
                case DealKind.Release:
                    if (it.Tag == null || !g.Nations.ContainsKey(it.Tag)) return "Which nation?";
                    return g.Provinces.Any(q => q != null && q.Id > 0 && q.Owner == it.Giver && q.Cores.Contains(it.Tag)) ? null : "They hold none of its lands";
                case DealKind.Reparations:
                    return it.Value <= 0 || it.Value > 0.4 ? "Reparations are a share of revenue (up to 40%)" : null;
                case DealKind.Demilitarize:
                case DealKind.Occupation:
                    return it.Provs.Count == 0 ? "Choose provinces" : it.Provs.Any(x => g.Provinces[x].Owner != it.Giver) ? "Not all those provinces are theirs" : null;
                case DealKind.GovernmentChange:
                    return (int)it.Value == (int)giver.Gov ? "They already have that government" : null;
                case DealKind.Subject:
                    if (giver.Overlord == it.Receiver && (int)giver.Subject == (int)it.Value) return "Already so";
                    if (giver.Major && Q.Owned(g, it.Giver).Count() > 6 && !p.Type.Equals(ProposalType.Surrender) && p.Type != ProposalType.Peace) return "A great power does not submit outside a peace settlement";
                    return null;
                case DealKind.Annex:
                    return giver.Capital > 0 && g.Provinces[giver.Capital].Controller != it.Receiver && !(giver.Overlord == it.Receiver) ? "Annexation needs their capital occupied (or a subject of long standing)" : null;
            }
            return null;
        }

        public static string Validate(GameState g, Proposal p)
        {
            if (!g.Nations.TryGetValue(p.From, out var a) || !a.Alive || !g.Nations.TryGetValue(p.To, out var b) || !b.Alive) return "Invalid parties";
            if (p.From == p.To) return "Invalid parties";
            if (p.Items.Count == 0) return "The proposal is empty";
            // subjects conduct no foreign policy of their own (except with their overlord, and in making peace)
            bool warTalks = p.Items.Any(i => WarClause(i.Kind));
            foreach (var n in new[] { a, b })
            {
                string other = n == a ? p.To : p.From;
                if (DirectsForeignPolicy(n) && n.Overlord != other && !warTalks) return $"{n.Name}'s foreign policy is directed from {Names.Nation(g, n.Overlord)}";
            }
            foreach (var it in p.Items)
            {
                if (!((it.Giver == p.From && it.Receiver == p.To) || (it.Giver == p.To && it.Receiver == p.From))) return "Every clause must be between the two parties";
                var err = CheckItem(g, p, it);
                if (err != null) return $"{KindNames[it.Kind]}: {err}";
            }
            if (p.Items.Any(i => i.Kind == DealKind.Goodwill) && a.Pp < GoodwillPp) return $"A state visit needs {GoodwillPp} political power";
            bool peace = p.Items.Any(i => i.Kind == DealKind.WhitePeace || i.Kind == DealKind.Surrender) || p.Type == ProposalType.Peace;
            bool terms = p.Items.Any(i => i.Kind >= DealKind.CedeProvince);
            if (terms && !peace && p.Type != ProposalType.Surrender) return "Territorial and settlement clauses belong in a peace settlement (add Peace or Surrender)";
            return null;
        }

        // ---- assessment ------------------------------------------------------------------------------------------------

        /// <summary>How the evaluator weighs a proposal (positive = acceptable).</summary>
        public static Assessment Evaluate(GameState g, Proposal p, string ev)
        {
            var A = new Assessment();
            string other = ev == p.From ? p.To : p.From;
            var n = g.Nations[ev];
            var o = g.Nations[other];
            void F(string label, double v, bool priv = false) { if (Math.Abs(v) >= 0.5) A.Factors.Add(new Factor { Label = label, Value = Math.Round(v), Private = priv }); }
            double rel = Relations.Get(g, ev, other);
            bool warTalks = p.Items.Any(i => WarClause(i.Kind));
            var war = WarBetween(g, ev, other);
            F("Relations", rel * (warTalks ? 0.08 : 0.25));
            F("Their record of broken treaties", -Broken(g, other) * 10);
            if (!warTalks) F("Their aggressive expansion", -Math.Max(0, o.Infamy - 10) * 0.3);
            if (!warTalks && p.Items.Any(i => i.Kind == DealKind.Alliance || i.Kind == DealKind.Sphere || i.Kind == DealKind.IntelSharing))
            {
                double ideo = (n.Gov == o.Gov ? 10 : 0) - ((n.Gov == Gov.Communist) != (o.Gov == Gov.Communist) ? 30 : 0) - ((n.Gov == Gov.Fascist) != (o.Gov == Gov.Fascist) ? 15 : 0);
                F("Ideology", ideo);
            }
            if (!warTalks) F("Reluctance to change course", p.Items.All(i => i.Kind == DealKind.Goodwill) ? 0 : -8, true);
            // the war
            if (war != null && warTalks)
            {
                double score = Diplomacy.WarScore(g, war) * (Q.SideOf(war, ev) == 'A' ? 1 : -1);
                F("Military situation", -score * 0.7);
                F("War exhaustion", n.WarExhaustion * 0.45, true);
                F("War support at home", -(n.WarSupport - 40) * 0.25, true);
                double occ = OccupiedShare(g, ev);
                F("Territory under enemy occupation", occ * 60);
                if (n.Capital > 0 && g.Provinces[n.Capital].Controller != ev) F("The capital has fallen", 25);
                int months = g.Now - war.Started;
                if (months > 24) F("A long war", Math.Min(20, (months - 24) * 0.5), true);
                if (war.Goal != null && Q.SideOf(war, ev) == 'A' && !war.Goal.Fired) F("War aims not yet achieved", -12, true);
                if (war.Total) F("A total war (fight to the end)", -15);
            }
            // clauses
            foreach (var it in p.Items)
            {
                double v = ItemValue(g, ev, other, it, p, out bool priv);
                string who = it.Giver == ev ? "We give" : it.Receiver == ev ? "We receive" : "";
                if (Mutual(it.Kind)) who = "";
                F($"{KindNames[it.Kind]}{(it.Prov > 0 ? " — " + g.Provinces[it.Prov].Name : it.Tag != null ? " — " + Names.Nation(g, it.Tag) : "")}{(who != "" ? " (" + who.ToLower() + ")" : "")}", v, priv);
            }
            A.Score = A.Factors.Sum(f => f.Value);
            return A;
        }

        public static double OccupiedShare(GameState g, string tag)
        {
            double total = 0, lost = 0;
            for (int i = 1; i < g.Provinces.Length; i++)
            {
                var p = g.Provinces[i];
                if (p.Owner != tag) continue;
                double w = p.Vp + 0.5;
                total += w;
                if (p.Controller != tag) lost += w;
            }
            return total > 0 ? lost / total : 0;
        }

        static double ItemValue(GameState g, string ev, string other, DealItem it, Proposal p, out bool priv)
        {
            priv = false;
            var n = g.Nations[ev];
            var o = g.Nations[other];
            bool gives = it.Giver == ev;
            double rel = Relations.Get(g, ev, other);
            double myStr = Strength(g, ev), theirStr = Strength(g, other);
            var war = WarBetween(g, ev, other);
            double score = war == null ? 0 : Diplomacy.WarScore(g, war) * (Q.SideOf(war, ev) == 'A' ? 1 : -1);
            switch (it.Kind)
            {
                case DealKind.Goodwill:
                    return gives ? 0 : rel < -50 ? -8 : 10;
                case DealKind.NonAggression:
                {
                    priv = true;
                    double v = 6 + (theirStr > myStr ? 10 : -3) - n.Aggression * 12;
                    if (n.Wargoals.Contains(other) || Diplomacy.HasClaimOn(g, ev, other)) v -= 30;
                    return v;
                }
                case DealKind.Alliance:
                {
                    priv = true;
                    var mine = Q.EnemiesOf(g, ev);
                    var theirs = Q.EnemiesOf(g, other);
                    double v = rel * 0.3 - 28;
                    v += mine.Count(theirs.Contains) * 22;
                    if (o.Major && !n.Major && mine.Count > 0) v += 12;
                    if (Q.IsAtWar(g, other) && !theirs.All(mine.Contains)) v -= 25;
                    // a shared threat: a neighbour both fear
                    foreach (var t in g.Nations.Values)
                        if (t.Alive && t.Tag != ev && t.Tag != other && Relations.Get(g, ev, t.Tag) < -40 && Relations.Get(g, other, t.Tag) < -40) { v += 12; break; }
                    if (n.Faction != null && o.Faction == null) v += 5;
                    return v;
                }
                case DealKind.MilitaryAccess:
                    priv = gives;
                    return gives ? -8 + rel * 0.15 - Q.EnemiesOf(g, other).Count(e => Relations.Get(g, ev, e) > 30) * 12 : 8;
                case DealKind.IntelSharing:
                    return gives ? -4 + rel * 0.08 : 6;
                case DealKind.Guarantee:
                    priv = gives;
                    return gives ? -10 - Q.EnemiesOf(g, other).Count * 6 + rel * 0.2 : n.Major ? -5 : 14;
                case DealKind.Payment:
                {
                    double rev = Math.Max(1, n.Last.Revenue);
                    priv = true;
                    return Math.Min(45, it.Value / rev * 8) * (gives ? -1.25 : 1);
                }
                case DealKind.Tribute:
                    priv = true;
                    return it.Value * 100 * Math.Max(1, it.Months) / 60.0 * (gives ? -1.1 : 0.8);
                case DealKind.Sphere:
                {
                    if (!gives) return 15;
                    double v = -25 + rel * 0.2 + (theirStr > myStr * 4 ? 14 : 0);
                    foreach (var t in g.Nations.Values)
                        if (t.Alive && t.Tag != ev && t.Tag != other && Relations.Get(g, ev, t.Tag) < -40 && Strength(g, t.Tag) > myStr * 2) { v += 12; break; }
                    priv = true;
                    return v;
                }
                case DealKind.JoinCoalition:
                {
                    if (!gives) return 15;
                    var t = g.Nations.TryGetValue(it.Tag ?? "", out var tn) ? tn : null;
                    if (t == null) return -50;
                    return (t.Infamy - 35) * 0.7 - Relations.Get(g, ev, it.Tag) * 0.2;
                }
                case DealKind.Ceasefire:
                    priv = true;
                    return -score * 0.25 + n.WarExhaustion * 0.2 + 2;
                case DealKind.Armistice:
                    priv = true;
                    return -score * 0.3 + n.WarExhaustion * 0.3 - 8;
                case DealKind.WhitePeace:
                    return (score > 20 ? -score * 0.4 : 0) - 5;
                case DealKind.Surrender:
                    // receiving an enemy's surrender is victory; giving it is defeat (weighed by the military factors)
                    return gives ? -35 : 35;
                case DealKind.CedeProvince:
                {
                    var pr = g.Provinces[it.Prov];
                    double w = ProvinceWorth(g, pr, gives ? ev : ev);
                    if (gives) return -w * (pr.Controller == other ? 0.6 : 1.2);
                    return w * 0.7;
                }
                case DealKind.Restore:
                {
                    double w = it.Provs.Sum(x => ProvinceWorth(g, g.Provinces[x], ev));
                    return gives ? -w * 0.8 : w * 0.4;
                }
                case DealKind.Release:
                {
                    double w = g.Provinces.Where(q => q != null && q.Id > 0 && q.Owner == it.Giver && q.Cores.Contains(it.Tag)).Sum(q => ProvinceWorth(g, q, ev));
                    return gives ? -w * 0.7 : 8 + w * 0.15;
                }
                case DealKind.Reparations:
                    priv = gives;
                    return it.Value * 100 * Math.Max(12, it.Months) / 60.0 * (gives ? -0.9 : 0.6);
                case DealKind.Demilitarize:
                    return it.Provs.Count * (gives ? -5 : 3);
                case DealKind.Occupation:
                    return it.Provs.Count * (gives ? -4 : 2.5) * Math.Max(1, it.Months / 24.0);
                case DealKind.GovernmentChange:
                    return gives ? (n.Major ? -90 : -55) : 18;
                case DealKind.Subject:
                {
                    var kind = (SubjectKind)(int)it.Value;
                    if (!gives) return 30 + (kind == SubjectKind.Puppet ? 15 : 0);
                    double v = kind switch { SubjectKind.Puppet => -90, SubjectKind.Client => -70, SubjectKind.Protectorate => -50, _ => -30 };
                    if (theirStr > myStr * 6) v += 25;
                    if (n.Major) v -= 40;
                    return v;
                }
                case DealKind.Annex:
                    return gives ? -180 : 55;
            }
            return 0;
        }

        // ---- sending and answering --------------------------------------------------------------------------------------

        public static int ExpiryDays(Proposal p) => p.Type == ProposalType.Treaty ? 30 : 20;

        /// <summary>
        /// Send a proposal. A computer government answers at once (accepting, rejecting or countering); the player
        /// reviews one addressed to them. Returns the proposal (with its status) or null with an error.
        /// </summary>
        public static Proposal Send(GameState g, Proposal p, out string error)
        {
            error = Validate(g, p);
            if (error != null) return null;
            p.Id = g.NextProposalId++;
            p.Created = g.Day;
            p.Expires = g.Day + ExpiryDays(p);
            p.Status = ProposalStatus.Pending;
            if (p.Type == ProposalType.Treaty && p.Items.Any(i => WarClause(i.Kind)))
                p.Type = p.Items.Any(i => i.Kind == DealKind.Surrender) ? ProposalType.Surrender : p.Items.Any(i => i.Kind == DealKind.Armistice) ? ProposalType.Armistice
                    : p.Items.Any(i => i.Kind == DealKind.Ceasefire) && !p.Items.Any(i => i.Kind == DealKind.WhitePeace) ? ProposalType.Ceasefire : ProposalType.Peace;
            if (p.Items.Any(i => i.Kind == DealKind.WhitePeace && p.Items.Count(x => x.Kind >= DealKind.CedeProvince) > 0)) p.Type = ProposalType.Peace;
            p.WarId = WarBetween(g, p.From, p.To)?.Id ?? 0;
            g.Proposals.Add(p);
            if (g.Proposals.Count > 200) g.Proposals.RemoveRange(0, g.Proposals.Count - 200);
            if (p.To == g.Player)
            {
                g.Pending.Add(new Pending
                {
                    Id = g.NextPendingId++, Kind = PendingKind.Proposal, Ref = p.Id, Pic = WarClauseIn(p) ? "peace" : "diplo",
                    Title = Title(g, p), Desc = Describe(g, p),
                    Options = { new PendingOption { Label = "Review" } },
                });
                return p;
            }
            // the computer answers
            var a = Evaluate(g, p, p.To);
            if (a.Accept) Accept(g, p);
            else
            {
                var counter = CounterFor(g, p);
                if (counter != null)
                {
                    p.Status = ProposalStatus.Countered;
                    counter.CounterOf = p.Id;
                    var c = Send(g, counter, out _);
                    if (c != null && p.From == g.Player) p.Note = $"Countered — see their proposal";
                }
                else p.Status = ProposalStatus.Rejected;
            }
            return p;
        }

        static bool WarClauseIn(Proposal p) => p.Items.Any(i => WarClause(i.Kind));

        public static string Title(GameState g, Proposal p)
        {
            string from = Names.Nation(g, p.From);
            return p.Type switch
            {
                ProposalType.Surrender => $"{from} Offers Its Surrender",
                ProposalType.Ceasefire => $"{from} Proposes a Ceasefire",
                ProposalType.Armistice => $"{from} Proposes an Armistice",
                ProposalType.Peace => $"Peace Terms from {from}",
                _ => p.CounterOf > 0 ? $"Counter-proposal from {from}" : $"A Proposal from {from}",
            };
        }

        public static string Describe(GameState g, Proposal p)
        {
            var lines = new List<string>();
            foreach (var it in p.Items) lines.Add("• " + Line(g, it));
            return string.Join("\n", lines);
        }

        public static string Line(GameState g, DealItem it)
        {
            string gv = Names.Nation(g, it.Giver), rv = Names.Nation(g, it.Receiver);
            switch (it.Kind)
            {
                case DealKind.Goodwill: return $"{gv} pays a state visit to {rv}";
                case DealKind.NonAggression: return "A non-aggression pact for five years";
                case DealKind.Alliance: return "A military alliance";
                case DealKind.MilitaryAccess: return $"{gv} grants {rv} military access";
                case DealKind.IntelSharing: return $"{gv} shares its troop dispositions with {rv}";
                case DealKind.Guarantee: return $"{gv} guarantees the independence of {rv}";
                case DealKind.Payment: return $"{gv} pays {rv} {Util.Fmt.Money(it.Value)}";
                case DealKind.Tribute: return $"{gv} pays {rv} {Math.Round(it.Value * 100)}% of its revenue for {Math.Max(1, it.Months / 12)} years";
                case DealKind.Sphere: return $"{gv} enters the sphere of influence of {rv}";
                case DealKind.JoinCoalition: return $"{gv} joins {rv}'s coalition against {Names.Nation(g, it.Tag)}";
                case DealKind.Ceasefire: return $"A ceasefire for {Math.Max(1, (int)it.Value)} days";
                case DealKind.Armistice: return "An armistice: the fighting stops while peace is negotiated";
                case DealKind.WhitePeace: return "Peace on the basis of the status quo";
                case DealKind.Surrender: return $"{gv} surrenders to {rv}";
                case DealKind.CedeProvince: return $"{gv} cedes {g.Provinces[it.Prov].Name} to {rv}";
                case DealKind.Restore: return $"{gv} restores {it.Provs.Count} province{(it.Provs.Count == 1 ? "" : "s")} to {Names.Nation(g, it.Tag)}";
                case DealKind.Release: return $"{gv} releases {Names.Nation(g, it.Tag)} as an independent nation";
                case DealKind.Reparations: return $"{gv} pays {rv} {Math.Round(it.Value * 100)}% of its revenue in reparations for {Math.Max(1, it.Months / 12)} years";
                case DealKind.Demilitarize: return $"{gv} demilitarises {string.Join(", ", it.Provs.Take(4).Select(x => g.Provinces[x].Name))}{(it.Provs.Count > 4 ? $" and {it.Provs.Count - 4} more" : "")} for {Math.Max(1, it.Months / 12)} years";
                case DealKind.Occupation: return $"{rv} occupies {string.Join(", ", it.Provs.Take(4).Select(x => g.Provinces[x].Name))}{(it.Provs.Count > 4 ? $" and {it.Provs.Count - 4} more" : "")} for {Math.Max(1, it.Months / 12)} years";
                case DealKind.GovernmentChange: return $"{gv} adopts a new government: {Names.GovNames[(Gov)(int)it.Value]}";
                case DealKind.Subject: return $"{gv} becomes {Names.A(SubjectNames[(int)it.Value])} {SubjectNames[(int)it.Value].ToLower()} of {rv}";
                case DealKind.Annex: return $"{gv} is annexed by {rv}";
            }
            return it.Kind.ToString();
        }

        public static Proposal Find(GameState g, int id) => g.Proposals.FirstOrDefault(x => x.Id == id);

        /// <summary>Sign a settlement both governments have already agreed on (the historical wars of the computer powers).</summary>
        public static void Sign(GameState g, Proposal p)
        {
            p.Id = g.NextProposalId++;
            p.Created = g.Day;
            p.Expires = g.Day + 1;
            p.Status = ProposalStatus.Pending;
            p.WarId = WarBetween(g, p.From, p.To)?.Id ?? 0;
            g.Proposals.Add(p);
            if (Validate(g, p) != null) { p.Status = ProposalStatus.Expired; if (p.WarId > 0) { var w = g.Wars.FirstOrDefault(x => x.Id == p.WarId); if (w != null) Diplomacy.WhitePeace(g, w); } return; }
            Accept(g, p);
        }

        /// <summary>Accept a proposal: its clauses take effect and it is recorded as a treaty.</summary>
        public static string Accept(GameState g, Proposal p)
        {
            if (p.Status != ProposalStatus.Pending) return "No longer on the table";
            var err = Validate(g, p);
            if (err != null) { p.Status = ProposalStatus.Expired; return err; }
            p.Status = ProposalStatus.Accepted;
            Apply(g, p);
            g.Pending.RemoveAll(x => x.Kind == PendingKind.Proposal && x.Ref == p.Id);
            return null;
        }

        public static void Reject(GameState g, Proposal p, string by)
        {
            if (p.Status != ProposalStatus.Pending) return;
            p.Status = ProposalStatus.Rejected;
            g.Pending.RemoveAll(x => x.Kind == PendingKind.Proposal && x.Ref == p.Id);
            if (p.Type == ProposalType.Treaty) Relations.Add(g, p.From, p.To, -2);
            if (p.From == g.Player || p.To == g.Player)
                GameLog.Add(g, $"{Names.Nation(g, by)} rejects {(by == p.To ? "the proposal of " + Names.Nation(g, p.From) : "our proposal")}.", LogKind.Diplo, 0, p.From, p.To);
        }

        /// <summary>The player (or a computer government) answers a proposal with one of its own.</summary>
        public static Proposal Counter(GameState g, Proposal p, List<DealItem> items, out string error)
        {
            error = null;
            if (p.Status != ProposalStatus.Pending) { error = "No longer on the table"; return null; }
            var c = new Proposal { From = p.To, To = p.From, Type = p.Type, Items = items, CounterOf = p.Id };
            var res = Send(g, c, out error);
            if (res == null) return null;
            p.Status = ProposalStatus.Countered;
            g.Pending.RemoveAll(x => x.Kind == PendingKind.Proposal && x.Ref == p.Id);
            return res;
        }

        /// <summary>A computer government's counter-offer: what it would accept instead (null = a flat no).</summary>
        static Proposal CounterFor(GameState g, Proposal p)
        {
            if (p.CounterOf > 0) return null; // no endless haggling
            string me = p.To, them = p.From;
            // surrender offers: the victor names its own terms
            if (p.Type == ProposalType.Surrender)
            {
                var war = g.Wars.FirstOrDefault(w => w.Id == p.WarId);
                if (war == null) return null;
                var items = new List<DealItem> { new DealItem { Kind = DealKind.Surrender, Giver = them, Receiver = me } };
                items.AddRange(Demands(g, war, them, me, harsh: true));
                return new Proposal { From = me, To = them, Type = ProposalType.Surrender, Items = items };
            }
            if (p.Type == ProposalType.Peace)
            {
                var war = g.Wars.FirstOrDefault(w => w.Id == p.WarId);
                if (war == null) return null;
                double score = Diplomacy.WarScore(g, war) * (Q.SideOf(war, me) == 'A' ? 1 : -1);
                if (score > 25)
                {
                    var items = new List<DealItem> { new DealItem { Kind = DealKind.WhitePeace, Giver = me, Receiver = them } };
                    items.AddRange(Demands(g, war, them, me, harsh: false));
                    var c = new Proposal { From = me, To = them, Type = ProposalType.Peace, Items = items };
                    return Validate(g, c) == null ? c : null;
                }
                if (score > -10 && !p.Items.Any(i => i.Kind == DealKind.Ceasefire))
                    return new Proposal { From = me, To = them, Type = ProposalType.Ceasefire, Items = { new DealItem { Kind = DealKind.Ceasefire, Giver = me, Receiver = them, Value = 30 } } };
                return null;
            }
            // treaties: ask for a sweetener if the gap is small
            var a = Evaluate(g, p, me);
            if (a.Score > -25 && g.Nations[them].Treasury > 0)
            {
                double rev = Math.Max(1, g.Nations[me].Last.Revenue);
                double sum = Math.Min(g.Nations[them].Treasury * 0.5, -a.Score / 8 * rev * 1.3);
                if (sum <= 0) return null;
                var items = p.Items.Select(i => new DealItem { Kind = i.Kind, Giver = i.Giver == them ? them : me, Receiver = i.Receiver == them ? them : me, Prov = i.Prov, Tag = i.Tag, Value = i.Value, Months = i.Months, Provs = new List<int>(i.Provs) })
                    .Where(i => i.Kind != DealKind.Payment || i.Giver != them).ToList();
                items.Add(new DealItem { Kind = DealKind.Payment, Giver = them, Receiver = me, Value = Math.Round(sum / 1000) * 1000 });
                var c = new Proposal { From = me, To = them, Type = p.Type, Items = items };
                return Validate(g, c) == null && Evaluate(g, c, me).Accept ? c : null;
            }
            return null;
        }

        /// <summary>What a victor demands of a beaten enemy: lands it claims and occupies, freed nations, reparations —
        /// and from small nations crushed by an aggressive power, subordination.</summary>
        public static List<DealItem> Demands(GameState g, War war, string loser, string victor, bool harsh)
        {
            var items = new List<DealItem>();
            // a war fought for the whole country (every province claimed, the capital taken): nothing short of annexation
            var lnA = g.Nations[loser];
            var ownedA = Q.Owned(g, loser).ToList();
            if (ownedA.Count > 0 && ownedA.All(p => p.Claims.Contains(victor) || p.Cores.Contains(victor)) && lnA.Capital > 0 && g.Provinces[lnA.Capital].Controller == victor)
            {
                items.Add(new DealItem { Kind = DealKind.Annex, Giver = loser, Receiver = victor });
                return items;
            }
            var t = Diplomacy.DefaultCapitulationTerms(g, war, loser);
            var vn0 = g.Nations[victor];
            foreach (var (prov, to) in t.Cede)
            {
                var pr = g.Provinces[prov];
                // victors take what they claim; an aggressive one also keeps occupied border land in a harsh peace
                bool claimed = pr.Cores.Contains(victor) || pr.Claims.Contains(victor);
                bool grab = harsh && vn0.Aggression > 0.55 && pr.Neighbors.Any(x => g.Provinces[x].Owner == victor);
                if (to == victor && (claimed || grab)) items.Add(new DealItem { Kind = DealKind.CedeProvince, Giver = loser, Receiver = victor, Prov = prov });
            }
            t.Cede.RemoveAll(c => c.to == victor);
            foreach (var r in t.Release) items.Add(new DealItem { Kind = DealKind.Release, Giver = loser, Receiver = victor, Tag = r.Tag });
            // lands of the victor's allies go back to them
            var restore = t.Cede.Where(c => c.to != victor).GroupBy(c => c.to);
            foreach (var grp in restore) items.Add(new DealItem { Kind = DealKind.Restore, Giver = loser, Receiver = victor, Tag = grp.Key, Provs = grp.Select(c => c.prov).ToList() });
            items.Add(new DealItem { Kind = DealKind.Reparations, Giver = loser, Receiver = victor, Value = harsh ? 0.15 : 0.08, Months = harsh ? 120 : 60 });
            var vn = g.Nations[victor];
            var ln = g.Nations[loser];
            bool crushing = OccupiedShare(g, loser) > 0.7;
            if (harsh && crushing && !ln.Major && vn.Aggression > 0.45 && ln.Overlord == null)
                items.Add(new DealItem { Kind = DealKind.Subject, Giver = loser, Receiver = victor, Value = (int)(vn.Gov == Gov.Fascist ? SubjectKind.Puppet : SubjectKind.Client) });
            if (harsh && crushing && ln.Major)
            {
                var border = Q.Owned(g, loser).Where(p => p.Neighbors.Any(x => g.Provinces[x].Owner == victor)).Select(p => p.Id).Take(8).ToList();
                if (border.Count > 0) items.Add(new DealItem { Kind = DealKind.Demilitarize, Giver = loser, Receiver = victor, Provs = border, Months = 180 });
            }
            return items;
        }

        // ---- applying a treaty ---------------------------------------------------------------------------------------------

        static void Apply(GameState g, Proposal p)
        {
            Cache.TouchDiplo(g);
            var treaty = new Treaty { Id = g.NextTreatyId++, Day = g.Day, Date = g.Date, Type = p.Type, Name = TreatyName(g, p), Parties = { p.From, p.To }, Items = p.Items };
            g.Treaties.Add(treaty);
            var war = g.Wars.FirstOrDefault(w => w.Id == p.WarId) ?? WarBetween(g, p.From, p.To);
            // the historical settlements take over when their nations surrender
            string yielding = p.Items.FirstOrDefault(i => i.Kind == DealKind.Surrender)?.Giver;
            if (yielding != null) Diplomacy.ReleaseSubjectsOf(g, yielding);
            if (yielding != null && war != null && g.HistoricalAI)
            {
                war.Capitulated.Add(yielding);
                if (Diplomacy.RunCapitulationHooks(g, war, yielding))
                {
                    treaty.Name = "Historical settlement";
                    Cache.TouchMods(g);
                    Cache.TouchUnits(g);
                    return;
                }
                war.Capitulated.Remove(yielding);
            }
            bool ends = p.Items.Any(i => i.Kind == DealKind.WhitePeace || i.Kind == DealKind.Surrender) || p.Type == ProposalType.Peace && p.Items.Any(i => i.Kind >= DealKind.CedeProvince);
            var terms = new PeaceTerms();
            foreach (var it in p.Items)
            {
                var gv = g.Nations[it.Giver];
                var rv = g.Nations[it.Receiver];
                switch (it.Kind)
                {
                    case DealKind.Goodwill:
                        g.Nations[p.From].Pp -= GoodwillPp;
                        g.Nations[p.From].Cooldowns["visit:" + p.To] = g.Now + 6;
                        Relations.Add(g, p.From, p.To, 15);
                        break;
                    case DealKind.NonAggression:
                        gv.Naps.RemoveAll(x => x.Tag == it.Receiver);
                        rv.Naps.RemoveAll(x => x.Tag == it.Giver);
                        gv.Naps.Add(new Nap { Tag = it.Receiver, Until = g.Now + 60 });
                        rv.Naps.Add(new Nap { Tag = it.Giver, Until = g.Now + 60 });
                        Relations.Add(g, it.Giver, it.Receiver, 10);
                        break;
                    case DealKind.Alliance:
                        if (gv.Faction != null) Diplomacy.JoinFaction(g, gv.Faction, it.Receiver);
                        else if (rv.Faction != null) Diplomacy.JoinFaction(g, rv.Faction, it.Giver);
                        else Diplomacy.JoinFaction(g, Diplomacy.CreateFaction(g, it.Giver, $"{gv.Adj}–{rv.Adj} Alliance"), it.Receiver);
                        break;
                    case DealKind.MilitaryAccess: if (!rv.Access.Contains(it.Giver)) rv.Access.Add(it.Giver); break;
                    case DealKind.IntelSharing: if (!gv.IntelShare.Contains(it.Receiver)) gv.IntelShare.Add(it.Receiver); break;
                    case DealKind.Guarantee: if (!gv.Guarantees.Contains(it.Receiver)) gv.Guarantees.Add(it.Receiver); Relations.Add(g, it.Giver, it.Receiver, 15); break;
                    case DealKind.Payment:
                    {
                        double v = Math.Min(gv.Treasury, it.Value);
                        gv.Treasury -= v;
                        rv.Treasury += v;
                        break;
                    }
                    case DealKind.Tribute: gv.Reparations.Add(new Reparation { To = it.Receiver, Share = it.Value, Months = Math.Max(1, it.Months) }); break;
                    case DealKind.Sphere: gv.Sphere = it.Receiver; Relations.Add(g, it.Giver, it.Receiver, 15); break;
                    case DealKind.JoinCoalition: JoinCoalition(g, it.Giver, it.Receiver, it.Tag); break;
                    case DealKind.Ceasefire:
                        if (war != null) { war.CeasefireUntil = g.Day + Math.Max(7, (int)(it.Value > 0 ? it.Value : 30)); StopFighting(g, war); }
                        break;
                    case DealKind.Armistice:
                        if (war != null) { war.Armistice = true; war.ArmisticeDay = g.Day; StopFighting(g, war); }
                        break;
                    case DealKind.CedeProvince: terms.Cede.Add((it.Prov, it.Receiver)); break;
                    case DealKind.Restore: foreach (int x in it.Provs) terms.Cede.Add((x, it.Tag ?? it.Receiver)); break;
                    case DealKind.Release:
                        terms.Release.Add(new Release { Tag = it.Tag, From = it.Giver, Provs = g.Provinces.Where(q => q != null && q.Id > 0 && q.Owner == it.Giver && q.Cores.Contains(it.Tag)).Select(q => q.Id).ToList() });
                        break;
                    case DealKind.Reparations: terms.Reparations.Add(new Reparations { From = it.Giver, To = it.Receiver, Share = it.Value, Months = Math.Max(12, it.Months) }); break;
                    default: terms.Clauses.Add(it); break;
                }
            }
            if (war != null && ends)
            {
                // a surrender or a peace between side leaders ends the war; a lesser party only leaves it
                string loser = p.Items.FirstOrDefault(i => i.Kind == DealKind.Surrender)?.Giver;
                bool whole = SideDone(g, war, p.From, p.To, loser);
                if (loser != null)
                {
                    war.Capitulated.Add(loser);
                    g.Flags["capitulated:" + loser] = g.Now + 1;
                    var ln = g.Nations[loser];
                    ln.Stability = Math.Max(ln.Stability, 30);
                    ln.WarExhaustion *= 0.5;
                }
                if (whole) Diplomacy.EndWar(g, war, terms, terms.IsWhite ? "white" : "peace");
                else
                {
                    Diplomacy.ApplyTerms(g, terms);
                    string leaving = loser;
                    if (leaving == null)
                    {
                        string la = Diplomacy.SideLeader(g, war, Q.SideOf(war, p.From));
                        leaving = la == p.From ? p.To : p.From;
                    }
                    Diplomacy.LeaveWar(g, war, leaving);
                }
            }
            else if (!terms.IsWhite) Diplomacy.ApplyTerms(g, terms);
            // infamy: conquest and subjugation alarm the world
            foreach (var (prov, to) in terms.Cede)
            {
                var pr = g.Provinces[prov];
                if (g.Nations.TryGetValue(to, out var tn) && !pr.Cores.Contains(to)) tn.Infamy = Math.Min(100, tn.Infamy + 1 + pr.Vp * 0.8);
            }
            foreach (var c in terms.Clauses)
                if ((c.Kind == DealKind.Subject || c.Kind == DealKind.Annex) && g.Nations.TryGetValue(c.Receiver, out var rn)) rn.Infamy = Math.Min(100, rn.Infamy + (c.Kind == DealKind.Annex ? 30 : 12));
            bool player = p.From == g.Player || p.To == g.Player;
            Cache.TouchDiplo(g);
            GameLog.Add(g, $"{treaty.Name}: {string.Join("; ", p.Items.Take(4).Select(i => Line(g, i)))}{(p.Items.Count > 4 ? "…" : "")}.", player ? LogKind.Diplo : LogKind.Diplo, 0, p.From, p.To);
            Cache.TouchMods(g);
            Cache.TouchUnits(g);
        }

        /// <summary>
        /// Does the settlement end the whole war? A surrender ends it when the loser fights alone; a peace does when it is
        /// signed by the two side leaders. Otherwise the lesser party alone leaves the war.
        /// </summary>
        static bool SideDone(GameState g, War war, string a, string b, string loser)
        {
            if (loser != null)
            {
                var side = war.Attackers.Contains(loser) ? war.Attackers : war.Defenders;
                return side.Count(t => !war.Capitulated.Contains(t) || t == loser) <= 1;
            }
            string la = Diplomacy.SideLeader(g, war, Q.SideOf(war, a)), lb = Diplomacy.SideLeader(g, war, Q.SideOf(war, b));
            return (la == a && lb == b) || (war.Attackers.Count <= 1 && war.Defenders.Count <= 1);
        }

        static void StopFighting(GameState g, War war)
        {
            foreach (var b in g.Battles.ToList())
            {
                bool atk = b.AttackerTags.Any(t => war.Attackers.Contains(t) || war.Defenders.Contains(t));
                if (!atk) continue;
                foreach (var u in g.Units.Values.Where(u => u.Battle == b.Id)) { u.Battle = 0; u.Path.Clear(); u.EdgeKm = 0; u.Stance = Stance.Idle; }
                g.Battles.Remove(b);
            }
            Cache.TouchUnits(g);
        }

        static string TreatyName(GameState g, Proposal p)
        {
            var a = g.Nations[p.From];
            var b = g.Nations[p.To];
            string city(Nation n) => n.Capital > 0 ? g.Provinces[n.Capital].Name : n.Name;
            switch (p.Type)
            {
                case ProposalType.Peace:
                case ProposalType.Surrender:
                {
                    // settlements take the name of the victor's capital (or a neutral city for a white peace)
                    string loser = p.Items.FirstOrDefault(i => i.Kind == DealKind.Surrender)?.Giver;
                    var host = loser == p.From ? b : loser == p.To ? a : b;
                    return $"Treaty of {city(host)}";
                }
                case ProposalType.Armistice: return $"Armistice of {city(b)}";
                case ProposalType.Ceasefire: return $"{a.Adj}–{b.Adj} Ceasefire";
            }
            var k = p.Items.Select(i => i.Kind).ToList();
            if (k.Contains(DealKind.Alliance)) return $"{a.Adj}–{b.Adj} Alliance";
            if (k.Contains(DealKind.NonAggression)) return $"{a.Adj}–{b.Adj} Pact";
            if (k.Contains(DealKind.Sphere)) return $"{a.Adj}–{b.Adj} Accord";
            if (k.All(x => x == DealKind.Goodwill)) return $"State visit to {city(b)}";
            return $"{a.Adj}–{b.Adj} Agreement";
        }

        /// <summary>Clauses of a peace settlement beyond cessions, releases and reparations.</summary>
        public static void ApplyClauses(GameState g, PeaceTerms t)
        {
            foreach (var c in t.Clauses)
            {
                if (!g.Nations.TryGetValue(c.Giver, out var gv) || !gv.Alive) continue;
                switch (c.Kind)
                {
                    case DealKind.Demilitarize:
                        foreach (int x in c.Provs) { var p = g.Provinces[x]; p.Dmz = g.Now + Math.Max(12, c.Months); p.Fort = 0; }
                        break;
                    case DealKind.Occupation:
                        foreach (int x in c.Provs) { g.Provinces[x].Controller = c.Receiver; g.Flags["occupation:" + x] = g.Now + Math.Max(6, c.Months); }
                        g.Flags["mapDirty"] = 1;
                        break;
                    case DealKind.GovernmentChange:
                        Politics.SetGovernment(g, c.Giver, (Gov)(int)c.Value);
                        break;
                    case DealKind.Subject:
                        MakeSubject(g, c.Giver, c.Receiver, (SubjectKind)(int)c.Value);
                        break;
                    case DealKind.Annex:
                        Diplomacy.AnnexNation(g, c.Giver, c.Receiver);
                        break;
                }
            }
        }

        public static void MakeSubject(GameState g, string tag, string overlord, SubjectKind kind)
        {
            Cache.TouchDiplo(g);
            var n = g.Nations[tag];
            n.Reparations.RemoveAll(r => r.Months > 100000);
            n.Overlord = overlord;
            n.Subject = kind;
            double share = kind switch { SubjectKind.Puppet => 0.15, SubjectKind.Client => 0.1, SubjectKind.Protectorate => 0.05, _ => 0 };
            if (share > 0) n.Reparations.Add(new Reparation { To = overlord, Share = share, Months = 1_000_000 });
            if (n.Faction != null && kind != SubjectKind.Autonomous) Diplomacy.LeaveFaction(g, tag);
            if (!g.Nations[overlord].Access.Contains(tag)) g.Nations[overlord].Access.Add(tag);
            if (!n.IntelShare.Contains(overlord)) n.IntelShare.Add(overlord);
            GameLog.Add(g, $"{n.Name} becomes {Names.A(SubjectNames[(int)kind])} {SubjectNames[(int)kind].ToLower()} of {Names.Nation(g, overlord)}.", LogKind.Diplo, n.Capital, tag, overlord);
            g.Flags["mapDirty"] = 1;
        }

        public static void FreeSubject(GameState g, string tag)
        {
            Cache.TouchDiplo(g);
            var n = g.Nations[tag];
            if (n.Overlord == null) return;
            string o = n.Overlord;
            n.Reparations.RemoveAll(r => r.To == o && r.Months > 100000);
            g.Nations[o].Access.Remove(tag);
            n.Overlord = null;
            n.Subject = SubjectKind.None;
            GameLog.Add(g, $"{n.Name} is free of {Names.Nation(g, o)}'s control.", LogKind.Diplo, n.Capital, tag, o);
            g.Flags["mapDirty"] = 1;
        }

        // ---- coalitions -------------------------------------------------------------------------------------------------

        public static Faction CoalitionAgainst(GameState g, string target) => g.Factions.FirstOrDefault(f => f.Against == target);

        static void JoinCoalition(GameState g, string tag, string leader, string target)
        {
            Cache.TouchDiplo(g);
            var c = CoalitionAgainst(g, target);
            if (c == null)
            {
                c = new Faction { Id = $"coalition_{target}_{g.Now}", Name = $"Coalition against {Names.Nation(g, target)}", Leader = leader, Color = "#8a7f6a", Against = target };
                c.Members.Add(leader);
                g.Factions.Add(c);
            }
            if (!c.Members.Contains(tag)) c.Members.Add(tag);
            GameLog.Add(g, $"{Names.Nation(g, tag)} joins the {c.Name}.", LogKind.Diplo, 0, tag, target);
        }

        /// <summary>Nations alarmed by an aggressor band together (monthly).</summary>
        static void Coalitions(GameState g)
        {
            Cache.TouchDiplo(g);
            foreach (var f in g.Factions.Where(f => f.Against != null).ToList())
            {
                f.Members.RemoveAll(m => !g.Nations.TryGetValue(m, out var mn) || !mn.Alive);
                if (!g.Nations.TryGetValue(f.Against, out var t) || !t.Alive || t.Infamy < 25 || f.Members.Count == 0) g.Factions.Remove(f);
            }
            foreach (var agg in g.Nations.Values.Where(n => n.Alive && n.Infamy >= 50).ToList())
            {
                var c = CoalitionAgainst(g, agg.Tag);
                foreach (var n in g.Nations.Values)
                {
                    if (!n.Alive || n.Tag == agg.Tag || n.Tag == g.Player || n.Overlord == agg.Tag || Q.SameFaction(g, n.Tag, agg.Tag)) continue;
                    if (c != null && c.Members.Contains(n.Tag)) continue;
                    double rel = Relations.Get(g, n.Tag, agg.Tag);
                    bool near = Q.Owned(g, n.Tag).Any(p => p.Neighbors.Any(x => g.Provinces[x].Owner == agg.Tag)) || n.Major;
                    if (!near || rel > 0) continue;
                    double fear = agg.Infamy - 40 - rel * 0.3;
                    if (fear < 25 || Rand.Next(g) > 0.25) continue;
                    string leader = c?.Leader ?? n.Tag;
                    JoinCoalition(g, n.Tag, leader, agg.Tag);
                    c = CoalitionAgainst(g, agg.Tag);
                }
            }
        }

        // ---- surrender --------------------------------------------------------------------------------------------------

        /// <summary>
        /// Governments whose armies are broken, capitals lost or countries overrun seek terms: a computer government
        /// offers its surrender to the enemy's leader (who accepts, rejects or names its own terms); the player is warned
        /// and chooses whether to sue for peace or fight on.
        /// </summary>
        public static void CheckSurrenders(GameState g)
        {
            foreach (var war in g.Wars.ToList())
            {
                if (!g.Wars.Contains(war)) continue;
                foreach (var t in war.Attackers.Concat(war.Defenders).ToList())
                {
                    if (!g.Wars.Contains(war)) break;
                    if (!g.Nations.TryGetValue(t, out var n) || !n.Alive) continue;
                    double occ = OccupiedShare(g, t);
                    bool capLost = n.Capital <= 0 || g.Provinces[n.Capital].Controller != t;
                    bool broken = n.Stability < 12 && n.WarSupport < 15 && n.WarExhaustion > 55;
                    bool gone = !Q.Owned(g, t).Any(p => p.Controller == t);
                    // a determined government holds out until almost the whole country is lost; a people in arms (the Boer
                    // bittereinders) fights on even with every town taken, as a guerrilla, until occupation wears its will down
                    bool resolute = n.GetFlag("resolve") > 0 && n.WarSupport >= 45;
                    bool determined = resolute || (n.WarSupport >= 45 && n.Stability >= 30);
                    if (resolute && (capLost || gone) && n.GetFlag("fights_on:" + war.Id) == 0)
                    {
                        n.Flags["fights_on:" + war.Id] = 1;
                        GameLog.Add(g, gone ? $"{n.Name} has lost every town, but its people fight on: the war becomes a guerrilla." : $"{n.Name} has lost its capital, but its commandos fight on.", LogKind.War, n.Capital, t);
                    }
                    // (France in June 1940: Paris taken and three fifths of the country overrun, the government asks for an armistice)
                    bool beaten = resolute ? false : determined ? occ >= 0.9 || (occ >= 0.6 && capLost) || gone : occ >= 0.75 || (occ >= 0.5 && capLost) || gone;
                    if (!(beaten || broken)) continue;
                    char side = Q.SideOf(war, t);
                    string victor = Diplomacy.SideLeader(g, war, side == 'A' ? 'D' : 'A');
                    if (victor == null) continue;
                    if (gone && t != g.Player && victor != g.Player)
                    {
                        // nothing left to negotiate with: the victors dispose
                        var items = new List<DealItem> { new DealItem { Kind = DealKind.Surrender, Giver = t, Receiver = victor } };
                        items.AddRange(Demands(g, war, t, victor, harsh: true));
                        var forced = new Proposal { From = t, To = victor, Type = ProposalType.Surrender, Items = items.Where(i => CheckItem(g, new Proposal { Type = ProposalType.Surrender }, i) == null).ToList() };
                        forced.Id = g.NextProposalId++; forced.Status = ProposalStatus.Pending; forced.WarId = war.Id; forced.Created = g.Day;
                        g.Proposals.Add(forced);
                        Accept(g, forced);
                        continue;
                    }
                    if (t == g.Player)
                    {
                        string key = "collapse_warned:" + war.Id;
                        if (g.GetFlag(key) > g.Now) continue;
                        g.Flags[key] = g.Now + 6;
                        n.Stability = Math.Max(0, n.Stability - 3);
                        g.Pending.Add(new Pending
                        {
                            Id = g.NextPendingId++, Kind = PendingKind.Notice, Pic = "war", Title = "The Front Is Collapsing",
                            Desc = $"{(capLost ? "The capital has fallen. " : "")}{Math.Round(occ * 100)}% of our territory is under enemy occupation. The cabinet urges us to seek terms from {Names.Nation(g, victor)} — a surrender offer, an armistice or a ceasefire can be proposed from the diplomacy screen. We may fight on, but the country is at the end of its strength.",
                            Options = { new PendingOption { Label = "Understood" } }, Subject = victor, Ref = war.Id,
                        });
                        continue;
                    }
                    // one open offer at a time
                    if (g.Proposals.Any(x => x.From == t && x.Type == ProposalType.Surrender && x.Status == ProposalStatus.Pending && x.WarId == war.Id)) continue;
                    if (g.GetFlag("surrender_offer:" + t + ":" + war.Id) > g.Day) continue;
                    g.Flags["surrender_offer:" + t + ":" + war.Id] = g.Day + 30;
                    var offer = new List<DealItem> { new DealItem { Kind = DealKind.Surrender, Giver = t, Receiver = victor } };
                    offer.AddRange(Demands(g, war, t, victor, harsh: false).Where(i => i.Kind != DealKind.Subject));
                    var prop = new Proposal { From = t, To = victor, Type = ProposalType.Surrender, Items = offer.Where(i => CheckItem(g, new Proposal { Type = ProposalType.Surrender }, i) == null).ToList() };
                    GameLog.Add(g, $"{n.Name} sues for peace: its government offers to surrender to {Names.Nation(g, victor)} ({Math.Round(occ * 100)}% of the country occupied{(capLost ? ", the capital lost" : "")}{(broken ? ", the army and people exhausted" : "")}).", LogKind.Diplo, n.Capital, t, victor);
                    Send(g, prop, out _);
                }
            }
        }

        // ---- the month ------------------------------------------------------------------------------------------------------

        public static void Monthly(GameState g)
        {
            // lapsed offers, ceasefires and armistices
            foreach (var p in g.Proposals.Where(x => x.Status == ProposalStatus.Pending && x.Expires < g.Day).ToList())
            {
                p.Status = ProposalStatus.Expired;
                g.Pending.RemoveAll(x => x.Kind == PendingKind.Proposal && x.Ref == p.Id);
            }
            foreach (var w in g.Wars)
                if (w.Armistice && g.Day - w.ArmisticeDay > 365)
                {
                    // a year of armistice without a settlement: the status quo is made permanent
                    Diplomacy.EndWar(g, w, new PeaceTerms(), "white");
                    break;
                }
            // infamy fades
            foreach (var n in Q.Alive(g)) n.Infamy = Math.Max(0, n.Infamy - (Q.IsAtWar(g, n.Tag) ? 0.3 : 0.6));
            Coalitions(g);
            // occupation treaties expire
            foreach (var k in g.Flags.Keys.Where(k => k.StartsWith("occupation:")).ToList())
                if (g.Flags[k] <= g.Now)
                {
                    g.Flags.Remove(k);
                    if (int.TryParse(k.Substring(11), out int prov) && prov < g.Provinces.Length) { g.Provinces[prov].Controller = g.Provinces[prov].Owner; g.Flags["mapDirty"] = 1; }
                }
            // subjects: obligations and ambitions
            foreach (var n in Q.Alive(g).Where(n => n.Overlord != null).ToList())
            {
                if (!g.Nations.TryGetValue(n.Overlord, out var o) || !o.Alive) { FreeSubject(g, n.Tag); continue; }
                if (n.Tag == g.Player) continue;
                double rel = Relations.Get(g, n.Tag, o.Tag);
                // a strong, resentful subject breaks away
                if (rel < -40 && Strength(g, n.Tag) > Strength(g, o.Tag) * 0.6 && Rand.Next(g) < 0.05 && !Q.IsAtWar(g, n.Tag))
                {
                    FreeSubject(g, n.Tag);
                    if (o.Tag != g.Player || true) Diplomacy.DeclareWar(g, o.Tag, n.Tag, new WarOptions { Name = $"{n.Adj} War of Independence", NoPenalty = true });
                }
            }
        }

        // ---- the computer's diplomats ---------------------------------------------------------------------------------------

        /// <summary>Proposals a computer government may make this month (alliances, pacts, spheres, peace).</summary>
        public static void AiMonthly(GameState g, Nation n)
        {
            if (n.Tag == g.Player) return;
            if (DirectsForeignPolicy(n)) return;
            int slot = (g.Now + n.Tag[0] + n.Tag[1]) % 4;
            if (slot == 0) AiFriendship(g, n);
            if (slot == 1) AiPeace(g, n);
            if (slot == 2) AiSphere(g, n);
            if (slot == 3 && Q.IsAtWar(g, n.Tag)) AiPeace(g, n);
        }

        static void AiFriendship(GameState g, Nation n)
        {
            if (n.Pp > 80)
            {
                var friends = g.Nations.Values.Where(o => o.Alive && o.Tag != n.Tag && Relations.Get(g, n.Tag, o.Tag) > 10 && Relations.Get(g, n.Tag, o.Tag) < 70 && !Q.AtWar(g, n.Tag, o.Tag)).ToList();
                if (friends.Count > 0 && Rand.Next(g) < 0.3)
                {
                    var f = Rand.Pick(g, friends);
                    Send(g, new Proposal { From = n.Tag, To = f.Tag, Items = { new DealItem { Kind = DealKind.Goodwill, Giver = n.Tag, Receiver = f.Tag } } }, out _);
                }
            }
            // alliances are rare: only against a common enemy at war, or a feared aggressor
            var myEnemies = Q.EnemiesOf(g, n.Tag);
            var feared = g.Nations.Values.Where(t => t.Alive && t.Tag != n.Tag && t.Infamy >= 50 && Relations.Get(g, n.Tag, t.Tag) < -20).Select(t => t.Tag).ToList();
            if (myEnemies.Count == 0 && feared.Count == 0) return;
            if (g.HistoricalAI && n.Major && g.Date.Y < 1936 && myEnemies.Count == 0) return; // the great powers' alliances follow history
            foreach (var o in g.Nations.Values.Where(o => o.Alive && o.Tag != n.Tag && Relations.Get(g, n.Tag, o.Tag) > 40).OrderByDescending(o => Relations.Get(g, n.Tag, o.Tag)).Take(4))
            {
                if (Q.SameFaction(g, n.Tag, o.Tag) || (o.Tag == g.Player && Rand.Next(g) > 0.25)) continue;
                var theirs = Q.EnemiesOf(g, o.Tag);
                bool common = myEnemies.Any(theirs.Contains) || feared.Any(f => Relations.Get(g, o.Tag, f) < -20);
                if (!common) continue;
                var p = new Proposal { From = n.Tag, To = o.Tag, Items = { new DealItem { Kind = DealKind.Alliance, Giver = n.Tag, Receiver = o.Tag } } };
                if (Validate(g, p) != null || !Evaluate(g, p, n.Tag).Accept) continue;
                if (o.Tag == g.Player && g.GetFlag("ai_offer:" + n.Tag) > g.Now) continue;
                if (o.Tag == g.Player) g.Flags["ai_offer:" + n.Tag] = g.Now + 24;
                Send(g, p, out _);
                break;
            }
        }

        static void AiSphere(GameState g, Nation n)
        {
            if (!n.Major || Q.IsAtWar(g, n.Tag) || Rand.Next(g) > 0.06) return;
            // bring a small, friendly neighbour into our sphere
            var target = g.Nations.Values.Where(o => o.Alive && !o.Major && o.Sphere == null && o.Overlord == null && o.Faction == null && o.Tag != g.Player && Relations.Get(g, n.Tag, o.Tag) > 50
                && Q.Owned(g, o.Tag).Any(p => p.Neighbors.Any(x => g.Provinces[x].Owner == n.Tag))).OrderByDescending(o => Relations.Get(g, n.Tag, o.Tag)).FirstOrDefault();
            if (target == null) return;
            Send(g, new Proposal { From = n.Tag, To = target.Tag, Items = { new DealItem { Kind = DealKind.Sphere, Giver = target.Tag, Receiver = n.Tag } } }, out _);
        }

        /// <summary>Side leaders in a war look for a way out: ceasefire, armistice, white peace or dictated terms.</summary>
        static void AiPeace(GameState g, Nation n)
        {
            foreach (var war in Q.WarsOf(g, n.Tag).ToList())
            {
                char side = Q.SideOf(war, n.Tag);
                if (Diplomacy.SideLeader(g, war, side) != n.Tag) continue;
                string enemy = Diplomacy.SideLeader(g, war, side == 'A' ? 'D' : 'A');
                if (enemy == null || war.Total) continue;
                if (g.Proposals.Any(p => p.WarId == war.Id && p.Status == ProposalStatus.Pending && (p.From == n.Tag || p.To == n.Tag))) continue;
                if (war.Goal != null && war.Goal.EventOnWin != null && !war.Goal.Fired && side == 'A') continue;
                int months = g.Now - war.Started;
                if (months < 6) continue;
                if (enemy == g.Player && g.GetFlag("peace_offer:" + war.Id) > g.Now - 12) continue;
                double score = Diplomacy.WarScore(g, war) * (side == 'A' ? 1 : -1);
                Proposal p;
                if (score >= 40)
                {
                    var items = new List<DealItem> { new DealItem { Kind = DealKind.WhitePeace, Giver = n.Tag, Receiver = enemy } };
                    items.AddRange(Demands(g, war, enemy, n.Tag, harsh: false));
                    p = new Proposal { From = n.Tag, To = enemy, Type = ProposalType.Peace, Items = items };
                }
                else if (Math.Abs(score) < 20 && months >= 24)
                    p = new Proposal { From = n.Tag, To = enemy, Type = ProposalType.Peace, Items = { new DealItem { Kind = DealKind.WhitePeace, Giver = n.Tag, Receiver = enemy } } };
                else if (score < -25 && n.WarExhaustion > 25 && !war.Armistice)
                    p = new Proposal { From = n.Tag, To = enemy, Type = ProposalType.Armistice, Items = { new DealItem { Kind = DealKind.Armistice, Giver = n.Tag, Receiver = enemy } } };
                else if (war.Armistice)
                    p = new Proposal { From = n.Tag, To = enemy, Type = ProposalType.Peace, Items = { new DealItem { Kind = DealKind.WhitePeace, Giver = n.Tag, Receiver = enemy } } };
                else continue;
                p.Items = p.Items.Where(i => CheckItem(g, p, i) == null).ToList();
                if (p.Items.Count == 0) continue;
                if (enemy == g.Player) g.Flags["peace_offer:" + war.Id] = g.Now;
                Send(g, p, out _);
            }
        }
    }
}
