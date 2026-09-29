using System;
using System.Collections.Generic;
using System.Linq;
using IronFront.Core.Data;

namespace IronFront.Core.Sim
{
    /// <summary>
    /// The chain of command: army groups, armies and corps above the divisions, and the division's own brigades,
    /// battalions and companies below. A corps is the force that moves on the map; its staff of up to three generals
    /// (the first in command) lends the commander's skill and traits to its divisions, with a share of the army's and
    /// army group's commanders on top.
    /// </summary>
    public static class Formations
    {
        public const int MaxDivisionsPerCorps = 6, MaxCorpsPerArmy = 6, MaxArmiesPerGroup = 5, MaxStaff = 3;

        public static readonly string[] LevelNames = { "Corps", "Army", "Army Group" };

        // ---- division establishment: brigades, battalions, companies -----------------------------------------------

        /// <summary>
        /// Brigades (or regiments) of a new division by arm and year. Each brigade holds battalions of one arm only, each
        /// battalion companies of one arm only: an infantry division has infantry brigades and an artillery brigade, never
        /// a tank battalion in a rifle brigade.
        /// </summary>
        public static List<string> Template(UnitType t, int year)
        {
            bool square = year < 1917;
            switch (t)
            {
                case UnitType.Inf: return square ? new List<string> { "inf", "inf", "art" } : new List<string> { "inf", "inf", "inf", "art" };
                case UnitType.Cav: return new List<string> { "cav", "cav", "hart" };
                case UnitType.Art: return new List<string> { "art", "art", "hart" };
                case UnitType.Tank: return new List<string> { "tank", "tank", "motinf", "art" };
                default: return new List<string> { "motinf", "motinf", "motinf", "art" };
            }
        }

        public static readonly Dictionary<string, string> ArmNames = new Dictionary<string, string>
        {
            ["inf"] = "Infantry", ["art"] = "Field Artillery", ["hart"] = "Horse Artillery", ["cav"] = "Cavalry", ["tank"] = "Armoured", ["motinf"] = "Motorised Infantry",
        };

        /// <summary>Battalions in a brigade (3–5) and companies in a battalion (4–6): fixed for each sub-unit.</summary>
        public static int Battalions(int unitId, int brigade) => 3 + Hash(unitId, brigade, 0) % 3;
        public static int Companies(int unitId, int brigade, int battalion) => 4 + Hash(unitId, brigade, battalion + 1) % 3;

        static int Hash(int a, int b, int c)
        {
            unchecked
            {
                int h = a * 73856093 ^ b * 19349663 ^ c * 83492791;
                return (h ^ (h >> 13)) & 0x7fffffff;
            }
        }

        /// <summary>A sub-unit's strength: the division's, varied a little between its parts.</summary>
        public static double SubStrength(Unit u, int brigade, int battalion = -1, int company = -1)
        {
            double j = (Hash(u.Id, brigade * 31 + battalion + 7, company + 3) % 1000) / 1000.0 - 0.5;
            return Math.Max(0, Math.Min(100, u.Str + j * (battalion < 0 ? 10 : company < 0 ? 16 : 24)));
        }

        static string Ord(int n)
        {
            int t = n % 100;
            string suf = t >= 11 && t <= 13 ? "th" : (n % 10) switch { 1 => "st", 2 => "nd", 3 => "rd", _ => "th" };
            return n + suf;
        }

        static readonly string[] Roman = { "", "I", "II", "III", "IV", "V", "VI", "VII", "VIII", "IX", "X", "XI", "XII", "XIII", "XIV", "XV", "XVI", "XVII", "XVIII", "XIX", "XX",
            "XXI", "XXII", "XXIII", "XXIV", "XXV", "XXVI", "XXVII", "XXVIII", "XXIX", "XXX" };

        public static string RomanOf(int n) => n > 0 && n < Roman.Length ? Roman[n] : n.ToString();

        /// <summary>A designation in the army's own style: "XII. Armeekorps", "3e Armée", "II Corps", "1st Army Group".</summary>
        public static string NameFor(GameState g, string tag, FormationLevel level)
        {
            var n = g.Nations[tag];
            string key = "form:" + level;
            n.Serial.TryGetValue(key, out int c);
            n.Serial[key] = ++c;
            switch (tag)
            {
                case "GER":
                case "AUS":
                case "AUH":
                    return level == FormationLevel.Corps ? $"{RomanOf(c)}. Armeekorps" : level == FormationLevel.Army ? $"{c}. Armee" : $"Heeresgruppe {c}";
                case "FRA":
                case "BEL":
                    return level == FormationLevel.Corps ? $"{RomanOf(c)}e Corps d'Armée" : level == FormationLevel.Army ? $"{c}{(c == 1 ? "re" : "e")} Armée" : $"Groupe d'Armées {c}";
                case "ITA":
                    return level == FormationLevel.Corps ? $"{RomanOf(c)} Corpo d'Armata" : level == FormationLevel.Army ? $"{c}ª Armata" : $"{c}° Gruppo d'Armate";
                case "RUS":
                    return level == FormationLevel.Corps ? $"{RomanOf(c)} Army Corps" : level == FormationLevel.Army ? $"{Ord(c)} Army" : $"{Ord(c)} Front";
                case "JAP":
                    return level == FormationLevel.Corps ? $"{Ord(c)} Corps" : level == FormationLevel.Army ? $"{Ord(c)} Army" : $"{Ord(c)} Area Army";
            }
            return level == FormationLevel.Corps ? $"{RomanOf(c)} Corps" : level == FormationLevel.Army ? $"{Ord(c)} Army" : $"{Ord(c)} Army Group";
        }

        // ---- queries ------------------------------------------------------------------------------------------------

        public static Formation Get(GameState g, int id) => id > 0 && g.Formations.TryGetValue(id, out var f) ? f : null;

        public static IEnumerable<Unit> Divisions(GameState g, int corps) => g.Units.Values.Where(u => u.Formation == corps);

        public static IEnumerable<Formation> Children(GameState g, int id) => g.Formations.Values.Where(f => f.Parent == id);

        /// <summary>Every division under a formation, at any depth.</summary>
        public static List<Unit> AllDivisions(GameState g, int id)
        {
            var f = Get(g, id);
            if (f == null) return new List<Unit>();
            if (f.Level == FormationLevel.Corps) return Divisions(g, id).ToList();
            return Children(g, id).SelectMany(c => AllDivisions(g, c.Id)).ToList();
        }

        /// <summary>The commander (first on the staff) of a formation, and of each formation above it.</summary>
        public static IEnumerable<(Formation f, string general)> Chain(GameState g, Unit u)
        {
            var f = Get(g, u.Formation);
            int guard = 0;
            while (f != null && guard++ < 4)
            {
                if (f.Commanders.Count > 0) yield return (f, f.Commanders[0]);
                f = Get(g, f.Parent);
            }
        }

        public static string CommanderOf(GameState g, Unit u) => Chain(g, u).Select(c => c.general).FirstOrDefault();

        // ---- organisation ----------------------------------------------------------------------------------------------

        public static Formation Create(GameState g, string tag, FormationLevel level, int parent = 0, string name = null)
        {
            var f = new Formation { Id = g.NextFormationId++, Owner = tag, Level = level, Parent = parent, Name = name ?? NameFor(g, tag, level) };
            g.Formations[f.Id] = f;
            return f;
        }

        /// <summary>Put divisions into a corps (creating one if none is given). Returns the corps.</summary>
        public static Formation Merge(GameState g, List<Unit> units, int corps)
        {
            if (units.Count == 0) return null;
            string tag = units[0].Owner;
            var f = Get(g, corps);
            if (f == null || f.Owner != tag || f.Level != FormationLevel.Corps)
            {
                // join the corps most of them already belong to, or raise a new one
                var major = units.Where(u => u.Formation > 0).GroupBy(u => u.Formation).OrderByDescending(x => x.Count()).FirstOrDefault();
                f = major != null ? Get(g, major.Key) : null;
                if (f == null) f = Create(g, tag, FormationLevel.Corps);
            }
            var old = new HashSet<int>(units.Select(u => u.Formation));
            foreach (var u in units) u.Formation = f.Id;
            foreach (int o in old) Prune(g, o);
            Cache.TouchUnits(g);
            return f;
        }

        /// <summary>Detach divisions into a new corps of their own (in the same place).</summary>
        public static Formation Detach(GameState g, List<Unit> units)
        {
            if (units.Count == 0) return null;
            var parent = Get(g, units[0].Formation);
            var f = Create(g, units[0].Owner, FormationLevel.Corps, parent?.Parent ?? 0);
            var old = new HashSet<int>(units.Select(u => u.Formation));
            foreach (var u in units) u.Formation = f.Id;
            foreach (int o in old) Prune(g, o);
            Cache.TouchUnits(g);
            return f;
        }

        /// <summary>Formations left without troops are disbanded (their generals return to the pool).</summary>
        public static void Prune(GameState g, int id)
        {
            var f = Get(g, id);
            if (f == null) return;
            bool empty = f.Level == FormationLevel.Corps ? !g.Units.Values.Any(u => u.Formation == id) : !Children(g, id).Any();
            if (!empty) return;
            g.Formations.Remove(id);
            foreach (var c in g.Formations.Values) if (c.Parent == id) c.Parent = 0;
            if (f.Parent > 0) Prune(g, f.Parent);
        }

        /// <summary>Place a corps under an army (or an army under an army group); 0 detaches it.</summary>
        public static string Attach(GameState g, int id, int parent)
        {
            var f = Get(g, id);
            if (f == null) return "No such formation";
            if (parent == 0) { int old = f.Parent; f.Parent = 0; Prune(g, old); return null; }
            var p = Get(g, parent);
            if (p == null || p.Owner != f.Owner) return "No such formation";
            if ((int)p.Level != (int)f.Level + 1) return $"A {LevelNames[(int)f.Level].ToLower()} belongs to a {LevelNames[(int)f.Level + 1].ToLower()}";
            int max = p.Level == FormationLevel.Army ? MaxCorpsPerArmy : MaxArmiesPerGroup;
            if (Children(g, parent).Count() >= max) return $"{p.Name} already has {max} {LevelNames[(int)f.Level].ToLower()}s";
            int prev = f.Parent;
            f.Parent = parent;
            if (prev > 0 && prev != parent) Prune(g, prev);
            return null;
        }

        /// <summary>Form an army from corps (or an army group from armies).</summary>
        public static Formation Raise(GameState g, string tag, List<int> members)
        {
            var fs = members.Select(id => Get(g, id)).Where(f => f != null && f.Owner == tag).ToList();
            if (fs.Count == 0) return null;
            var level = fs[0].Level;
            if (level == FormationLevel.ArmyGroup || fs.Any(f => f.Level != level)) return null;
            var p = Create(g, tag, level + 1);
            foreach (var f in fs.Take(level == FormationLevel.Corps ? MaxCorpsPerArmy : MaxArmiesPerGroup)) Attach(g, f.Id, p.Id);
            return p;
        }

        public static void Rename(GameState g, int id, string name)
        {
            var f = Get(g, id);
            if (f != null && !string.IsNullOrWhiteSpace(name)) f.Name = name.Trim();
        }

        // ---- the staff ---------------------------------------------------------------------------------------------------

        /// <summary>A general may serve on one staff at a time.</summary>
        public static Formation StaffOf(GameState g, string general) => g.Formations.Values.FirstOrDefault(f => f.Commanders.Contains(general));

        public static string AddCommander(GameState g, string tag, int id, string general)
        {
            var f = Get(g, id);
            if (f == null || f.Owner != tag) return "No such formation";
            var n = g.Nations[tag];
            if (!n.Generals.Contains(general)) return "Not one of our generals";
            if (f.Commanders.Contains(general)) return null;
            if (f.Commanders.Count >= MaxStaff) return "The staff is full (three generals)";
            var prev = StaffOf(g, general);
            prev?.Commanders.Remove(general);
            f.Commanders.Add(general);
            Cache.TouchUnits(g);
            return null;
        }

        public static void RemoveCommander(GameState g, int id, string general)
        {
            var f = Get(g, id);
            f?.Commanders.Remove(general);
            Cache.TouchUnits(g);
        }

        /// <summary>Give command to another general of the staff (the second in line by default): authority passes to them.</summary>
        public static string Appoint(GameState g, int id, string general = null)
        {
            var f = Get(g, id);
            if (f == null) return "No such formation";
            if (f.Commanders.Count < 2 && general == null) return "No second general on the staff";
            general ??= f.Commanders[1];
            if (!f.Commanders.Contains(general)) return "Not on this staff";
            f.Commanders.Remove(general);
            f.Commanders.Insert(0, general);
            Cache.TouchUnits(g);
            return null;
        }

        // ---- recall -------------------------------------------------------------------------------------------------------

        /// <summary>Stand divisions down: men return to the reserves and part of the equipment's value is recovered.</summary>
        public static string Recall(GameState g, string tag, List<Unit> units, out double refund)
        {
            refund = 0;
            var n = g.Nations[tag];
            int done = 0;
            foreach (var u in units)
            {
                if (u.Owner != tag) continue;
                if (u.Battle != 0) continue;
                if (u.Transit != null) continue;
                var p = g.Provinces[u.Prov];
                if (p.Controller != tag && p.Owner != tag) continue;
                var d = UnitData.Land[u.Type];
                double share = Math.Max(0, u.Str) / 100;
                double money = Economy.BuildCost(g, tag, d.Id) * 0.5 * share;
                n.Treasury += money;
                n.Manpower += d.Men * share * 0.95;
                refund += money;
                int f = u.Formation;
                g.Units.Remove(u.Id);
                Prune(g, f);
                done++;
            }
            Cache.TouchUnits(g);
            if (done == 0) return "Only divisions resting on our own soil (not fighting, not at sea) can be stood down";
            return null;
        }

        // ---- set-up and upkeep ------------------------------------------------------------------------------------------------

        /// <summary>
        /// Group divisions without a corps into corps where they stand (up to six to a corps), and — for nations with large
        /// armies — corps into armies by region. Used at the start, after loading old saves, and by the computer each month.
        /// </summary>
        public static void Organise(GameState g, string tag, bool armies)
        {
            var loose = g.Units.Values.Where(u => u.Owner == tag && u.Formation == 0 && u.Transit == null).GroupBy(u => u.Prov).ToList();
            foreach (var grp in loose)
            {
                var list = grp.ToList();
                // top up a corps already standing here
                var here = g.Units.Values.Where(u => u.Owner == tag && u.Prov == grp.Key && u.Formation > 0).GroupBy(u => u.Formation)
                    .Where(x => x.Count() < MaxDivisionsPerCorps).OrderByDescending(x => x.Count()).FirstOrDefault();
                if (here != null)
                {
                    int room = MaxDivisionsPerCorps - here.Count();
                    foreach (var u in list.Take(room)) u.Formation = here.Key;
                    list = list.Skip(room).ToList();
                }
                for (int i = 0; i < list.Count; i += 4)
                {
                    var f = Create(g, tag, FormationLevel.Corps);
                    foreach (var u in list.Skip(i).Take(4)) u.Formation = f.Id;
                }
            }
            if (!armies) return;
            var freeCorps = g.Formations.Values.Where(f => f.Owner == tag && f.Level == FormationLevel.Corps && f.Parent == 0).ToList();
            if (freeCorps.Count < 3) return;
            // gather corps by where their troops stand
            var pos = freeCorps.Select(f => (f, p: Divisions(g, f.Id).Select(u => g.Provinces[u.Prov]).FirstOrDefault())).Where(x => x.p != null).ToList();
            var armiesOf = g.Formations.Values.Where(f => f.Owner == tag && f.Level == FormationLevel.Army).ToList();
            foreach (var (f, p) in pos.OrderBy(x => x.p.X))
            {
                var army = armiesOf.Where(a => Children(g, a.Id).Count() < 4)
                    .Select(a => (a, d: Children(g, a.Id).SelectMany(c => Divisions(g, c.Id)).Select(u => Q.WrapDist(g.Provinces[u.Prov], p)).DefaultIfEmpty(9999).Min()))
                    .Where(x => x.d < 260).OrderBy(x => x.d).Select(x => x.a).FirstOrDefault();
                if (army == null)
                {
                    army = Create(g, tag, FormationLevel.Army);
                    armiesOf.Add(army);
                }
                f.Parent = army.Id;
            }
        }

        /// <summary>Remove references to vanished divisions and formations; hand over command when a general leaves.</summary>
        public static void Validate(GameState g)
        {
            foreach (var u in g.Units.Values)
            {
                if (u.Formation > 0 && !g.Formations.ContainsKey(u.Formation)) u.Formation = 0;
                if (u.Brigades == null || u.Brigades.Count == 0) u.Brigades = Template(u.Type, g.Date.Y);
            }
            foreach (var f in g.Formations.Values.ToList())
            {
                if (!g.Nations.TryGetValue(f.Owner, out var n) || !n.Alive) { g.Formations.Remove(f.Id); continue; }
                f.Commanders.RemoveAll(c => !n.Generals.Contains(c));
                if (f.Parent > 0 && !g.Formations.ContainsKey(f.Parent)) f.Parent = 0;
            }
            foreach (var f in g.Formations.Values.ToList()) Prune(g, f.Id);
        }

        /// <summary>Divisions raised in the field join the corps already standing where they assemble.</summary>
        public static void AssignNew(GameState g, Unit u)
        {
            if (u.Brigades == null || u.Brigades.Count == 0) u.Brigades = Template(u.Type, g.Date.Y);
            if (u.Owner == g.Player) return; // the player organises their own
            var here = g.Units.Values.Where(o => o.Owner == u.Owner && o.Prov == u.Prov && o.Formation > 0 && o.Id != u.Id).GroupBy(o => o.Formation)
                .Where(x => x.Count() < MaxDivisionsPerCorps).OrderByDescending(x => x.Count()).FirstOrDefault();
            if (here != null) u.Formation = here.Key;
        }

        // ---- command bonuses ---------------------------------------------------------------------------------------------------

        /// <summary>
        /// The command bonus for a division: its corps commander's skill and traits in full, the army commander's at half
        /// and the army group commander's at a quarter. Traits favour an arm, attack or defence.
        /// </summary>
        public static double CommandBonus(GameState g, Unit u, bool attacking)
        {
            double total = 0, weight = 1;
            var f = Get(g, u.Formation);
            int guard = 0;
            while (f != null && guard++ < 4)
            {
                if (f.Commanders.Count > 0) total += weight * GeneralBonus(Leaders.Get(f.Commanders[0]), u, attacking);
                weight *= 0.5;
                f = Get(g, f.Parent);
            }
            // the old per-division general (saves from before the chain of command)
            if (total == 0 && u.General != null) total = GeneralBonus(Leaders.Get(u.General), u, attacking);
            return total;
        }

        public static double GeneralBonus(LeaderDef d, Unit u, bool attacking)
        {
            if (d == null) return 0;
            double b = Math.Max(1, d.Skill) * 0.03;
            switch (d.Trait)
            {
                case "offensive": if (attacking) b += 0.05; break;
                case "defensive": if (!attacking) b += 0.05; break;
                case "armour": if (u.Type == UnitType.Tank || u.Type == UnitType.Mot) b += 0.06; break;
                case "cavalry": if (u.Type == UnitType.Cav) b += 0.06; break;
                case "siege": if (attacking && u.Type == UnitType.Art) b += 0.06; break;
                case "infantry": if (u.Type == UnitType.Inf) b += 0.03; break;
                case "mobile": if (attacking) b += 0.03; break;
            }
            return b;
        }

        /// <summary>Organisation recovery and supply use bonuses from the staff (organisers, logisticians).</summary>
        public static (double org, double supply) StaffBonus(GameState g, Unit u)
        {
            double org = 0, sup = 0;
            foreach (var (_, gen) in Chain(g, u))
            {
                var d = Leaders.Get(gen);
                if (d == null) continue;
                if (d.Trait == "organiser") org += 0.25;
                if (d.Trait == "logistics") sup += 0.2;
            }
            return (org, sup);
        }
    }
}
