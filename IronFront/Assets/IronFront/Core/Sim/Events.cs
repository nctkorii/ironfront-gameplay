using System;
using System.Collections.Generic;
using System.Linq;
using IronFront.Core.Data;

namespace IronFront.Core.Sim
{
    public enum EventScope { Global, Nation, Repeat }

    public sealed class EventOption
    {
        public string Label, Tooltip;
        public Action<GameState, string> Effect;
        /// <summary>AI weight; the historical choice carries the highest weight.</summary>
        public double Ai = double.NaN;
    }

    public sealed class EventDef
    {
        public string Id, Title, Desc, Pic = "politics";
        public Func<GameState, string, string> DescFn;
        public string[] Who;
        public Func<GameState, IEnumerable<string>> WhoFn;
        public int FromY, FromM = 1, UntilY, UntilM = 12;
        public EventScope Scope = EventScope.Global;
        public int Cooldown = 24;
        public double Chance = 1;
        public Func<GameState, string, bool> Trigger;
        public List<EventOption> Options = new List<EventOption>();
        public bool News, Manual, AiRandom;

        public string Text(GameState g, string tag) => DescFn != null ? DescFn(g, tag) : Desc;
    }

    public static class Events
    {
        public static readonly List<EventDef> All = new List<EventDef>();
        public static readonly Dictionary<string, EventDef> ById = new Dictionary<string, EventDef>();

        public static void Register(IEnumerable<EventDef> list)
        {
            foreach (var e in list)
            {
                if (ById.ContainsKey(e.Id)) continue;
                All.Add(e);
                ById[e.Id] = e;
            }
        }

        static string FiredKey(EventDef e, string tag) => e.Scope == EventScope.Global ? e.Id : e.Id + ":" + tag;

        public static void Run(GameState g)
        {
            int now = g.Now;
            foreach (var e in All)
            {
                if (e.Manual) continue;
                if (e.FromY > 0 && now < new GameDate(e.FromY, e.FromM).Index) continue;
                if (e.UntilY > 0 && now > new GameDate(e.UntilY, e.UntilM).Index) continue;
                if (e.Scope == EventScope.Global && g.FiredEvents.ContainsKey(e.Id)) continue;
                var who = e.WhoFn != null ? e.WhoFn(g) : e.Who ?? (IEnumerable<string>)g.Nations.Keys.ToList();
                foreach (var tag in who.Distinct().ToList())
                {
                    if (!g.Nations.TryGetValue(tag, out var n) || !n.Alive) continue;
                    string key = FiredKey(e, tag);
                    if (g.FiredEvents.TryGetValue(key, out int last))
                    {
                        if (e.Scope != EventScope.Repeat) continue;
                        if (now - last < e.Cooldown) continue;
                    }
                    if (e.Trigger != null && !e.Trigger(g, tag)) continue;
                    if (e.Chance < 1 && Rand.Next(g) > e.Chance) continue;
                    Fire(g, e, tag);
                    if (e.Scope == EventScope.Global) break;
                }
            }
        }

        public static void Fire(GameState g, EventDef e, string tag)
        {
            g.FiredEvents[FiredKey(e, tag)] = g.Now;
            if (tag == g.Player)
            {
                var p = new Pending { Id = g.NextPendingId++, Kind = PendingKind.Event, EventId = e.Id, Title = e.Title, Desc = e.Text(g, tag), Pic = e.Pic, Subject = tag };
                foreach (var o in e.Options) p.Options.Add(new PendingOption { Label = o.Label, Tooltip = o.Tooltip });
                g.Pending.Add(p);
                return;
            }
            double W(int i) => double.IsNaN(e.Options[i].Ai) ? (i == 0 ? 10 : 1) : e.Options[i].Ai;
            int idx = 0;
            if (g.HistoricalAI && !e.AiRandom)
            {
                for (int i = 1; i < e.Options.Count; i++) if (W(i) > W(idx)) idx = i;
            }
            else
            {
                double total = 0;
                for (int i = 0; i < e.Options.Count; i++) total += W(i);
                double r = Rand.Next(g) * total;
                for (idx = 0; idx < e.Options.Count - 1; idx++) { r -= W(idx); if (r <= 0) break; }
            }
            ApplyAi(g, e, tag, idx);
        }

        static void ApplyAi(GameState g, EventDef e, string tag, int idx)
        {
            var opt = e.Options[idx];
            string text = e.Text(g, tag);
            opt.Effect?.Invoke(g, tag);
            var n = g.Nations[tag];
            if (e.News)
            {
                GameLog.Add(g, $"{e.Title}: {n.Name} — {opt.Label}", LogKind.Event, 0, tag);
                g.Pending.Add(new Pending
                {
                    Id = g.NextPendingId++, Kind = PendingKind.Notice, Title = e.Title, Pic = e.Pic, News = true, Subject = tag,
                    Desc = $"{text}\n\n{n.Name} chose: “{opt.Label}”",
                    Options = { new PendingOption { Label = "Interesting" } },
                });
            }
            else if (n.Major) GameLog.Add(g, $"{n.Name}: {e.Title}", LogKind.Event, 0, tag);
        }

        /// <summary>Fire a specific event right now (chained events, peace treaties).</summary>
        public static void Trigger(GameState g, string id, string tag)
        {
            if (!ById.TryGetValue(id, out var e) || !g.Nations.TryGetValue(tag, out var n) || !n.Alive) return;
            Fire(g, e, tag);
            Cache.TouchDiplo(g);
        }

        public static void Resolve(GameState g, string eventId, string tag, int option, int reference = 0)
        {
            if (eventId == Disasters.EventId) { Disasters.Resolve(g, reference, option); return; }
            if (!ById.TryGetValue(eventId, out var e) || option < 0 || option >= e.Options.Count) return;
            e.Options[option].Effect?.Invoke(g, tag);
            Cache.TouchDiplo(g);
            GameLog.Add(g, $"{e.Title}: {e.Options[option].Label}", LogKind.Event, 0, tag);
        }
    }

    /// <summary>Small helpers used by scripted events. Money amounts are in 1900 dollars unless stated.</summary>
    public static class Fx
    {
        public static int P(GameState g, string name)
        {
            var p = g.Provinces.FirstOrDefault(x => x != null && x.Name == name);
            if (p == null) throw new ArgumentException("No province named " + name);
            return p.Id;
        }

        public static bool Owns(GameState g, string tag, string name) => g.Provinces[P(g, name)].Owner == tag;
        public static bool Controls(GameState g, string tag, string name) => g.Provinces[P(g, name)].Controller == tag;
        public static bool Exists(GameState g, string tag) => g.Nations.TryGetValue(tag, out var n) && n.Alive;
        public static Nation N(GameState g, string tag) => g.Nations.TryGetValue(tag, out var n) ? n : null;

        /// <summary>Add money expressed in 1900 dollars (scaled to today's prices).</summary>
        public static void Money(GameState g, string tag, double dollars1900) { var n = N(g, tag); if (n != null) n.Treasury += dollars1900 * Economy.Cpi(g); }
        /// <summary>Add money expressed as months of government revenue.</summary>
        public static void MoneyMonths(GameState g, string tag, double months) { var n = N(g, tag); if (n != null) n.Treasury += n.Last.Revenue * months; }
        public static void Pp(GameState g, string tag, double v) { var n = N(g, tag); if (n != null) n.Pp += v; }
        public static void Manpower(GameState g, string tag, double men) { var n = N(g, tag); if (n != null) n.Manpower = Math.Max(0, n.Manpower + men); }
        public static void Stability(GameState g, string tag, double v) { var n = N(g, tag); if (n != null) n.Stability = Math.Max(0, Math.Min(100, n.Stability + v)); }
        public static void WarSupport(GameState g, string tag, double v) { var n = N(g, tag); if (n != null) n.WarSupport = Math.Max(0, Math.Min(100, n.WarSupport + v)); }
        public static void Pop(GameState g, string tag, Ideology ide, double v) { var n = N(g, tag); if (n != null) Politics.AddPopularity(n, ide, v); }
        public static void Rel(GameState g, string a, string b, double v) => Relations.Add(g, a, b, v);
        public static void AddModifier(GameState g, string tag, string id, string name, int months, Mods fx) => ModsCalc.AddModifier(g, tag, id, name, months, fx);
        public static void SetGov(GameState g, string tag, Gov gov) => Politics.SetGovernment(g, tag, gov);
        public static void Flag(GameState g, string key, double v = 1) => g.Flags[key] = v;
        public static void Inflation(GameState g, string tag, double factor) { var n = N(g, tag); if (n != null) n.PriceLevel *= factor; }

        public static void Rename(GameState g, string tag, string name, string color = null, string adj = null)
        {
            var n = N(g, tag);
            if (n == null) return;
            n.Name = name;
            if (color != null) n.Color = color;
            if (adj != null) n.Adj = adj;
            g.Flags["mapDirty"] = 1;
        }

        public static void Tech(GameState g, string tag, string id)
        {
            var n = N(g, tag);
            if (n != null && !n.Techs.Contains(id)) { n.Techs.Add(id); Cache.TouchMods(g); }
        }

        public static void Units(GameState g, string tag, string prov, UnitType type, int count, double str = 100)
        {
            int id = P(g, prov);
            for (int i = 0; i < count; i++)
            {
                int uid = g.NextUnitId++;
                g.Units[uid] = new Unit { Id = uid, Owner = tag, Type = type, Prov = id, Str = str, Exp = 0.1, Name = DivisionNames.Next(g, tag, type) };
                Formations.AssignNew(g, g.Units[uid]);
            }
            Cache.TouchUnits(g);
        }

        public static void Transfer(GameState g, IEnumerable<string> names, string to, Func<string, bool> cond = null)
        {
            foreach (var nm in names)
            {
                int id = P(g, nm);
                if (cond == null || cond(g.Provinces[id].Owner)) Diplomacy.TransferProvince(g, id, to);
            }
        }

        public static void CedeIfOwned(GameState g, IEnumerable<string> names, string from, string to)
        {
            if (!Exists(g, to)) return;
            Transfer(g, names, to, o => o == from);
        }

        public static void Control(GameState g, string name, string tag) => Military.SetControl(g, P(g, name), tag);
        public static bool Release(GameState g, string tag, string from = null, List<int> provs = null) => Diplomacy.ReleaseNation(g, tag, from, provs);
        public static void Annex(GameState g, string tag, string by) { if (Exists(g, tag)) Diplomacy.AnnexNation(g, tag, by); }

        public static War DeclareWar(GameState g, string a, string b, WarOptions o = null)
        {
            if (!Exists(g, a) || !Exists(g, b) || Q.AtWar(g, a, b)) return null;
            o = o ?? new WarOptions();
            o.NoPenalty = true;
            return Diplomacy.DeclareWar(g, a, b, o);
        }

        public static void Join(GameState g, War war, string tag, char side) { if (war != null && Exists(g, tag)) Diplomacy.JoinWar(g, war, tag, side); }
        public static void EndWar(GameState g, War war, PeaceTerms t = null) { if (war != null) Diplomacy.EndWar(g, war, t ?? new PeaceTerms()); }

        public static string CreateFaction(GameState g, string leader, string name, IEnumerable<string> members, string color = null)
        {
            if (!Exists(g, leader)) return null;
            if (g.Nations[leader].Faction != null) Diplomacy.LeaveFaction(g, leader);
            string id = Diplomacy.CreateFaction(g, leader, name, color);
            foreach (var m in members) if (m != leader && Exists(g, m)) Diplomacy.JoinFaction(g, id, m);
            return id;
        }

        public static void JoinFactionOf(GameState g, string tag, string of)
        {
            var f = N(g, of)?.Faction;
            if (f != null && Exists(g, tag)) Diplomacy.JoinFaction(g, f, tag);
        }

        public static void Guarantee(GameState g, string a, string b) { var n = N(g, a); if (n != null && !n.Guarantees.Contains(b)) n.Guarantees.Add(b); }
        public static void Access(GameState g, string a, string through) { var n = N(g, a); if (n != null && !n.Access.Contains(through)) n.Access.Add(through); }
        public static void RevokeAccess(GameState g, string a, string through) => N(g, a)?.Access.Remove(through);

        public static void NapPact(GameState g, string a, string b, int months)
        {
            N(g, a)?.Naps.Add(new Nap { Tag = b, Until = g.Now + months });
            N(g, b)?.Naps.Add(new Nap { Tag = a, Until = g.Now + months });
        }

        public static void AddReparations(GameState g, string from, string to, double share, int months)
        {
            var n = N(g, from);
            if (n == null || !Exists(g, to)) return;
            n.Reparations.Add(new Reparation { To = to, Share = share, Months = months });
            GameLog.Add(g, $"{n.Name} must pay {Math.Round(share * 100)}% of its revenue to {g.Nations[to].Name} for {Math.Round(months / 12.0)} years.", LogKind.Econ, 0, from, to);
        }

        public static void Claim(GameState g, string tag, IEnumerable<string> names)
        {
            foreach (var nm in names)
            {
                var p = g.Provinces[P(g, nm)];
                if (!p.Claims.Contains(tag) && !p.Cores.Contains(tag)) p.Claims.Add(tag);
            }
        }

        public static void AddCores(GameState g, string tag, IEnumerable<string> names)
        {
            foreach (var nm in names)
            {
                var p = g.Provinces[P(g, nm)];
                if (!p.Cores.Contains(tag)) p.Cores.Add(tag);
            }
        }

        public static void DisbandTo(GameState g, string tag, int keep)
        {
            foreach (var u in Q.UnitsOf(g, tag).OrderByDescending(u => u.Str).Skip(keep)) g.Units.Remove(u.Id);
            Cache.TouchUnits(g);
        }

        public static void News(GameState g, string title, string desc, string pic = "politics")
        {
            g.Pending.Add(new Pending { Id = g.NextPendingId++, Kind = PendingKind.Notice, Title = title, Desc = desc, Pic = pic, News = true, Options = { new PendingOption { Label = "Noted" } } });
        }

        /// <summary>Damage a province: economy, people, factories and railways.</summary>
        public static void Devastate(GameState g, string name, double share, double deaths, int factoriesLost = 0)
        {
            var p = g.Provinces[P(g, name)];
            p.Devastation = Math.Min(0.8, p.Devastation + share);
            p.Pop = Math.Max(1000, p.Pop - deaths);
            p.Ind = Math.Max(0, p.Ind - factoriesLost);
            Roads.Damage(g, p.Id, share * 0.6);
            g.Flags["mapDirty"] = 1;
        }

        public static War WarById(GameState g, double id) => g.Wars.FirstOrDefault(w => w.Id == (int)id);
        public static War WarNamed(GameState g, string name) => g.Wars.FirstOrDefault(w => w.Name == name);
        public static bool InWar(War w, string tag) => w != null && Q.SideOf(w, tag) != '\0';
    }
}
