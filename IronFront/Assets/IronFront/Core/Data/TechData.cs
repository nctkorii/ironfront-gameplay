using System.Collections.Generic;
using IronFront.Core.Sim;

namespace IronFront.Core.Data
{
    public enum TechCategory { Industry, Infantry, Artillery, Armor, Air, Naval, Doctrine }

    public sealed class TechDef
    {
        public string Id, Name, Unlock, Desc;
        public TechCategory Cat;
        public int Year;
        public string[] Req;
        public Mods Effects;
    }

    public static class TechData
    {
        static TechDef T(string id, string name, TechCategory cat, int year, string[] req, Mods fx, string unlock, string desc)
            => new TechDef { Id = id, Name = name, Cat = cat, Year = year, Req = req, Effects = fx, Unlock = unlock, Desc = desc };

        public static readonly (TechCategory cat, string name)[] Categories =
        {
            (TechCategory.Industry, "Industry"),
            (TechCategory.Infantry, "Infantry"),
            (TechCategory.Artillery, "Artillery"),
            (TechCategory.Armor, "Armor & Motor"),
            (TechCategory.Air, "Aviation"),
            (TechCategory.Naval, "Naval"),
            (TechCategory.Doctrine, "Doctrine"),
        };

        public static readonly List<TechDef> All = new List<TechDef>
        {
            T("railways", "Railway Networks", TechCategory.Industry, 1890, new string[] {  }, new Mods { Construction = 0.1, Gdp = 0.03 }, null, "Faster construction and better logistics."),
            T("electrification", "Electrification", TechCategory.Industry, 1900, new string[] { "railways" }, new Mods { Industry = 0.1, Gdp = 0.04 }, null, "Electric power transforms the factory floor."),
            T("steel", "Open-Hearth Steel", TechCategory.Industry, 1905, new string[] { "electrification" }, new Mods { Industry = 0.1, Construction = 0.1, Gdp = 0.03 }, null, "Cheaper, stronger steel for every industry."),
            T("radio", "Wireless Telegraphy", TechCategory.Industry, 1910, new string[] { "electrification" }, new Mods { Research = 0.1, Def = 0.03, Gdp = 0.02 }, null, "Faster communication for scientists and generals alike."),
            T("assembly_line", "Assembly Lines", TechCategory.Industry, 1913, new string[] { "steel" }, new Mods { Industry = 0.15, Gdp = 0.05 }, null, "Mass production of standardised parts."),
            T("mass_production", "Mass Production", TechCategory.Industry, 1920, new string[] { "assembly_line" }, new Mods { Industry = 0.15, Gdp = 0.05 }, null, "Scientific management squeezes more from every factory."),
            T("mechanized_farming", "Mechanised Farming", TechCategory.Industry, 1925, new string[] { "assembly_line" }, new Mods { Money = 0.1, Manpower = 0.1, Gdp = 0.06 }, null, "Tractors free millions of farmhands for factories and armies."),
            T("synthetic_oil", "Synthetic Oil", TechCategory.Industry, 1932, new string[] { "mass_production" }, new Mods { Oil = 0.12 }, null, "Turn coal into fuel — oil production scales with industry."),
            T("modern_industry", "Modern Industry", TechCategory.Industry, 1938, new string[] { "mass_production" }, new Mods { Industry = 0.2, Gdp = 0.05 }, null, "Machine tools, alloys and electrical grids at national scale."),
            T("computing", "Electromechanical Computing", TechCategory.Industry, 1940, new string[] { "modern_industry", "radio" }, new Mods { Research = 0.15, Gdp = 0.02 }, null, "Calculating machines accelerate every field of research."),
            T("bolt_action", "Bolt-Action Rifles", TechCategory.Infantry, 1895, new string[] {  }, new Mods { AtkInf = 0.1, DefInf = 0.1 }, null, "Smokeless powder and magazine rifles."),
            T("machine_guns", "Machine Guns", TechCategory.Infantry, 1905, new string[] { "bolt_action" }, new Mods { DefInf = 0.2, Entrench = 0.15 }, null, "Defensive firepower that makes frontal assaults suicidal."),
            T("trench_warfare", "Trench Systems", TechCategory.Infantry, 1914, new string[] { "machine_guns" }, new Mods { Entrench = 0.15, DefInf = 0.1 }, null, "Deep trench lines, barbed wire and dugouts."),
            T("stormtroopers", "Infiltration Tactics", TechCategory.Infantry, 1917, new string[] { "trench_warfare" }, new Mods { AtkInf = 0.25, Breakthrough = 1 }, null, "Small assault groups bypass strongpoints. Ignores one level of enemy entrenchment."),
            T("semi_auto", "Semi-Automatic Rifles", TechCategory.Infantry, 1936, new string[] { "stormtroopers" }, new Mods { AtkInf = 0.2, DefInf = 0.2 }, null, "Every rifleman fires faster."),
            T("infantry_support", "Support Weapons", TechCategory.Infantry, 1940, new string[] { "semi_auto" }, new Mods { AtkInf = 0.1, DefInf = 0.15 }, null, "Mortars, anti-tank guns and submachine guns at company level."),
            T("quick_firing", "Quick-Firing Guns", TechCategory.Artillery, 1897, new string[] {  }, new Mods { AtkArt = 0.15 }, null, "Recoil mechanisms let field guns fire rapidly."),
            T("heavy_artillery", "Heavy Artillery", TechCategory.Artillery, 1908, new string[] { "quick_firing" }, new Mods { AtkArt = 0.25 }, null, "Siege howitzers that crack concrete forts."),
            T("indirect_fire", "Indirect Fire", TechCategory.Artillery, 1915, new string[] { "heavy_artillery" }, new Mods { AtkArt = 0.2, DefArt = 0.2 }, null, "Map-plotted barrages from beyond the horizon."),
            T("modern_artillery", "Modern Artillery", TechCategory.Artillery, 1935, new string[] { "indirect_fire" }, new Mods { AtkArt = 0.25, DefArt = 0.25 }, null, "Motor-towed guns with radio fire control."),
            T("internal_combustion", "Internal Combustion", TechCategory.Armor, 1905, new string[] {  }, new Mods { Industry = 0.05, Gdp = 0.03 }, null, "The petrol engine opens the age of motor vehicles."),
            T("tanks", "Landships", TechCategory.Armor, 1916, new string[] { "internal_combustion" }, new Mods {  }, "tank", "Armoured tracked vehicles. Unlocks Armor."),
            T("improved_tanks", "Improved Tanks", TechCategory.Armor, 1925, new string[] { "tanks" }, new Mods { AtkTank = 0.25, DefTank = 0.25 }, null, "Rotating turrets and reliable engines."),
            T("motorization", "Motorisation", TechCategory.Armor, 1930, new string[] { "improved_tanks" }, new Mods {  }, "mot", "Trucks for the infantry. Unlocks Motorized."),
            T("medium_tanks", "Medium Tanks", TechCategory.Armor, 1936, new string[] { "improved_tanks" }, new Mods { AtkTank = 0.3, DefTank = 0.3 }, null, "Balanced armour, gun and speed."),
            T("heavy_tanks", "Heavy Tanks", TechCategory.Armor, 1941, new string[] { "medium_tanks" }, new Mods { AtkTank = 0.3, DefTank = 0.4 }, null, "Monsters of steel."),
            T("aviation", "Powered Flight", TechCategory.Air, 1909, new string[] { "internal_combustion" }, new Mods {  }, null, "The aeroplane — for now a curiosity."),
            T("fighters", "Fighter Aircraft", TechCategory.Air, 1915, new string[] { "aviation" }, new Mods {  }, "ftr", "Synchronised machine guns. Unlocks Fighter Wings."),
            T("bombers", "Bombers", TechCategory.Air, 1917, new string[] { "fighters" }, new Mods {  }, "bmb", "Multi-engine aircraft. Unlocks Bomber Wings."),
            T("monoplanes", "Monoplane Fighters", TechCategory.Air, 1935, new string[] { "bombers" }, new Mods { AirFtr = 0.5 }, null, "All-metal monoplanes outclass every biplane."),
            T("strategic_bombing", "Strategic Bombing", TechCategory.Air, 1939, new string[] { "monoplanes" }, new Mods { AirBmb = 0.5 }, null, "Four-engine bombers that reach deep into enemy industry."),
            T("radar", "Radar", TechCategory.Air, 1939, new string[] { "monoplanes", "radio" }, new Mods { AirFtr = 0.25, Naval = 0.15 }, null, "See the enemy coming — by air and by sea."),
            T("submarines", "Submarines", TechCategory.Naval, 1904, new string[] {  }, new Mods {  }, "sub", "Unlocks Submarines."),
            T("dreadnought", "All-Big-Gun Battleships", TechCategory.Naval, 1906, new string[] { "steel" }, new Mods { NavalBB = 0.6 }, null, "HMS Dreadnought makes every older battleship obsolete."),
            T("super_dreadnought", "Super-Dreadnoughts", TechCategory.Naval, 1912, new string[] { "dreadnought" }, new Mods { NavalBB = 0.25 }, null, "Bigger guns, oil-fired boilers."),
            T("naval_aviation", "Naval Aviation", TechCategory.Naval, 1922, new string[] { "super_dreadnought", "fighters" }, new Mods {  }, "cv", "Unlocks Carriers."),
            T("fast_battleships", "Fast Battleships", TechCategory.Naval, 1936, new string[] { "super_dreadnought" }, new Mods { NavalBB = 0.3, Naval = 0.1 }, null, "Speed and firepower combined."),
            T("general_staff", "General Staff", TechCategory.Doctrine, 1890, new string[] {  }, new Mods { Atk = 0.05, Def = 0.05 }, null, "Professional planning of war."),
            T("mobilization_plans", "Mobilisation Plans", TechCategory.Doctrine, 1908, new string[] { "general_staff" }, new Mods { Manpower = 0.15 }, null, "Railway timetables that put millions in uniform within weeks."),
            T("combined_arms", "Combined Arms", TechCategory.Doctrine, 1918, new string[] { "mobilization_plans" }, new Mods { Atk = 0.1 }, null, "Infantry, artillery, tanks and aircraft fight as one."),
            T("mobile_defense", "Elastic Defence", TechCategory.Doctrine, 1928, new string[] { "combined_arms" }, new Mods { Def = 0.1 }, null, "Give ground, then counter-attack."),
            T("blitzkrieg", "Mobile Warfare", TechCategory.Doctrine, 1938, new string[] { "combined_arms", "motorization" }, new Mods { AtkTank = 0.25, AtkMot = 0.25, Breakthrough = 1 }, null, "Concentrated armour tears holes in any line."),
        };

        static Dictionary<string, TechDef> _byId;
        public static Dictionary<string, TechDef> ById
        {
            get
            {
                if (_byId != null) return _byId;
                _byId = new Dictionary<string, TechDef>();
                foreach (var t in All) _byId[t.Id] = t;
                return _byId;
            }
        }

        public static List<string> Starting(int tier)
        {
            var l = new List<string>();
            if (tier >= 1) { l.Add("railways"); l.Add("bolt_action"); }
            if (tier >= 2) { l.Add("quick_firing"); l.Add("general_staff"); }
            if (tier >= 3) l.Add("electrification");
            return l;
        }
    }
}
