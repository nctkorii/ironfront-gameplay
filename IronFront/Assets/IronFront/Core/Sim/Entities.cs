using System;
using System.Collections.Generic;

namespace IronFront.Core.Sim
{
    // ---- the chain of command ------------------------------------------------------------------------

    /// <summary>Levels above the division: corps, armies and army groups.</summary>
    public enum FormationLevel { Corps, Army, ArmyGroup }

    /// <summary>
    /// A field formation. Divisions belong to a corps; corps may be grouped into an army, armies into an army group.
    /// Up to three generals serve on its staff: the first holds command, the others stand ready to take over.
    /// </summary>
    public sealed class Formation
    {
        public int Id;
        public string Owner, Name;
        public FormationLevel Level;
        /// <summary>The army (for a corps) or army group (for an army) it belongs to (0 = none).</summary>
        public int Parent;
        /// <summary>Generals on the staff, in order of seniority (the first commands).</summary>
        public List<string> Commanders = new List<string>();
    }

    // ---- navies ---------------------------------------------------------------------------------------

    public enum FleetMission { Port, Patrol, Intercept, Escort, Raid, Bombard, Blockade }

    /// <summary>A squadron or battle fleet at sea or in harbour, sent on a mission to an area.</summary>
    public sealed class Fleet
    {
        public int Id;
        public string Owner, Name;
        /// <summary>Ships by class (index = <see cref="ShipType"/>; transports are pooled nationally, not in fleets).</summary>
        public int[] Ships = new int[5];
        /// <summary>0..100 condition of the ships (battle damage) and 0..100 readiness of the crews (falls at sea).</summary>
        public double Str = 100, Org = 100;
        /// <summary>Home port (a province with a harbour).</summary>
        public int Base;
        /// <summary>Position in map pixels.</summary>
        public float X, Y;
        /// <summary>The course being steamed (x, y pairs in map pixels) and kilometres along it.</summary>
        public float[] Route;
        public double Km, Done;
        public FleetMission Mission;
        /// <summary>The mission area's centre (map pixels) and radius (km), or the province to bombard or blockade.</summary>
        public float TX, TY;
        public double Radius = 450;
        public int Target;
        /// <summary>The admiral in command (a leader id), if any.</summary>
        public string Admiral;
        public int DaysAtSea;
        /// <summary>Steaming home for repairs and coal (the mission resumes once refitted).</summary>
        public bool Returning;
    }

    // ---- air forces -------------------------------------------------------------------------------------

    public enum AirMission { Idle, Superiority, Intercept, Recon, Bombing, Support, NavalPatrol, Airlift }

    /// <summary>A wing of aircraft on an airfield, flying a mission over a target area within range.</summary>
    public sealed class AirWing
    {
        public int Id;
        public string Owner, Name;
        public AirType Type;
        public int Planes, MaxPlanes;
        /// <summary>0..100 readiness (falls with sorties and losses, recovers on the ground).</summary>
        public double Org = 100;
        /// <summary>The airfield the wing flies from.</summary>
        public int Base;
        public AirMission Mission;
        /// <summary>Target province, and the centre of the patrol area in map pixels.</summary>
        public int Target;
        public float TX, TY;
        /// <summary>Sorties flown today (for the map's animation) and kills and losses this month.</summary>
        public int Sorties;
        public int Kills, Losses;
    }

    // ---- diplomacy ---------------------------------------------------------------------------------------

    public enum SubjectKind { None, Puppet, Client, Protectorate, Autonomous }

    public enum OccupationPolicy { Military, Civil, Harsh, Lenient }

    /// <summary>What a clause of a treaty does. The giver concedes it to the receiver.</summary>
    public enum DealKind
    {
        // gestures and treaties of peace-time
        Goodwill, NonAggression, Alliance, MilitaryAccess, IntelSharing, Guarantee, Payment, Tribute, Sphere, JoinCoalition,
        // ending wars
        Ceasefire, Armistice, WhitePeace, Surrender, CedeProvince, Restore, Release, Reparations, Demilitarize, Occupation,
        GovernmentChange, Subject, Annex,
    }

    public sealed class DealItem
    {
        public DealKind Kind;
        public string Giver, Receiver;
        public int Prov;
        /// <summary>A nation the clause is about (the nation released, the power a coalition is formed against…).</summary>
        public string Tag;
        /// <summary>Money (current dollars), a share of revenue, days of ceasefire, the kind of subject or government…</summary>
        public double Value;
        public int Months;
        public List<int> Provs = new List<int>();
    }

    public enum ProposalType { Treaty, Ceasefire, Armistice, Surrender, Peace }
    public enum ProposalStatus { Pending, Accepted, Rejected, Countered, Expired, Withdrawn }

    /// <summary>A diplomatic proposal: sent by one government, reviewed by another, which accepts, rejects or counters.</summary>
    public sealed class Proposal
    {
        public int Id;
        public string From, To;
        public ProposalType Type;
        public int WarId;
        public List<DealItem> Items = new List<DealItem>();
        /// <summary>Days (the military clock) when sent and when the offer lapses.</summary>
        public int Created, Expires;
        public ProposalStatus Status;
        /// <summary>The proposal this one answers (a counter-offer), 0 if none.</summary>
        public int CounterOf;
        public string Note;
    }

    /// <summary>A signed treaty or settlement, kept for the diplomatic history.</summary>
    public sealed class Treaty
    {
        public int Id;
        public string Name;
        public int Day;
        public GameDate Date;
        public ProposalType Type;
        public List<string> Parties = new List<string>();
        public List<DealItem> Items = new List<DealItem>();
        /// <summary>Broken (a pact violated, an armistice denounced).</summary>
        public bool Broken;
    }

    // ---- espionage -----------------------------------------------------------------------------------------

    public enum SpyStatus { Training, Travelling, Infiltrating, Active, Captured, Expelled, Dead, Retired }

    public enum SpyMission
    {
        None, BuildNetwork, MilitaryIntel, PoliticalIntel, IndustrialIntel, TechTheft, InfrastructureRecon,
        Sabotage, SupportResistance, Propaganda, Infiltrate, CounterIntel, HuntSpies,
    }

    /// <summary>An agent of the intelligence service.</summary>
    public sealed class Spy
    {
        public int Id;
        public string Owner, Name, Codename;
        /// <summary>1..10 tradecraft, 0..100 loyalty, experience in missions completed.</summary>
        public int Skill;
        public double Loyalty, Exp;
        /// <summary>military, political, industrial or counterintelligence.</summary>
        public string Specialty;
        public List<string> Traits = new List<string>();
        /// <summary>Cover identity: "journalist", "diplomat", "businessman"… and its quality 0..100.</summary>
        public string CoverStory;
        public double Cover;
        public double Cost;
        public SpyStatus Status;
        public string Target;
        /// <summary>Where the agent has been placed in the target's institutions, and how high (0 none .. 3 the inner circle).</summary>
        public string Position;
        public int Level;
        /// <summary>Informants recruited around the agent.</summary>
        public int Network;
        public SpyMission Mission;
        public double Days, TotalDays;
        /// <summary>Target of a sabotage or intelligence mission (province, or a tech).</summary>
        public int Prov;
        public string Arg;
        /// <summary>Secretly working for the target (feeding false information).</summary>
        public bool Turned;
        /// <summary>The agent's own nation (for turned agents discovered by their masters).</summary>
        public string Log;
    }

    // ---- councils -------------------------------------------------------------------------------------------

    /// <summary>A member of the government's councils: minister, deputy, party chief, courtier or general.</summary>
    public sealed class Councillor
    {
        public string Id, Name;
        /// <summary>The institution (index into the nation's institutions) and the office held there.</summary>
        public int Body;
        public string Office;
        public Data.Ideology Ideology;
        /// <summary>0..100 influence in the councils, and 0..100 loyalty to the government.</summary>
        public double Influence, Loyalty;
        public List<string> Traits = new List<string>();
        /// <summary>Policies the councillor champions, and those opposed.</summary>
        public List<string> Favours = new List<string>(), Opposes = new List<string>();
        /// <summary>Allies and rivals among the other councillors.</summary>
        public List<string> Friends = new List<string>(), Rivals = new List<string>();
        public int Born;
    }

    // ---- the intelligence picture ------------------------------------------------------------------------------

    /// <summary>What the player knows about a province: when it was last observed, and what was there.</summary>
    public sealed class ProvIntel
    {
        /// <summary>Day of the last confirmed observation (-1 = never).</summary>
        public int Seen = -1;
        /// <summary>Best source then: "own", "contact", "recon", "spy", "naval", "radar", "ally", "occupation".</summary>
        public string Source;
        /// <summary>Last known troops: owner, division count, dominant arm.</summary>
        public List<GhostStack> Troops = new List<GhostStack>();
        /// <summary>Last known installations (-1 = unknown).</summary>
        public int Ind = -1, Fort = -1, Port = -1, Airfield = -1;
        /// <summary>Installations seen close up by reconnaissance (a full survey of the city).</summary>
        public int Surveyed = -1;
    }

    public sealed class GhostStack
    {
        public string Owner, Type, Name;
        public int Count;
        public double Str;
    }
}
