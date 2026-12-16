using System;
using System.Collections.Generic;

namespace DarkFogAscendant
{
    [Serializable]
    public sealed class HiveState
    {
        public int schema = 1;
        public string gameName = "";
        public int galaxySeed;
        public int homeStarIndex = -1;
        public int homePlanetId = -1;
        public int hiveAstroId;
        public bool initialized;
        public bool nativeHiveKnown;
        public int hiveLevel = 1;
        public int maxHives = 1;
        public long tick;
        public double matter = 6500;
        public double energy = 6500;
        public double data;
        public double biomass = 1200;
        public int units = 12;
        public int nativeUnits;
        public int unitsLost;
        public int icarusKilled;
        public int attacksWon;
        public int attacksLost;
        public int relays;
        public int tinders;
        public int relayCapacity;
        public int tinderCapacity;
        public int dysonStage;
        public bool dysonRequested;
        public int dysonNodes;
        public int dysonFrames;
        public int dysonShells;
        public int receiversSighted;
        public double dysonEnergy;
        public double dysonGrossEnergy;
        public double icarusSiphon;
        public double aiThreat;
        public double score;
        public string selectedTarget = "";
        public List<string> researched = new List<string>();
        public List<string> researchQueue = new List<string>();
        public string currentResearch = "";
        public double researchProgress;
        public double researchDuration = 30;
        public List<HiveBase> bases = new List<HiveBase>();
        public List<IcarusColony> colonies = new List<IcarusColony>();
        public List<HiveFleet> fleets = new List<HiveFleet>();
        public List<string> events = new List<string>();

        public bool Has(string id) => researched != null && researched.Contains(id);
        public int Tier => Has("dyson_program") ? 3 : Has("hive_expansion") ? 2 : 1;
        public int UnitCapacity => 40 + hiveLevel * 35 + relays * 12;
        public double PowerIncome => 18 + hiveLevel * 12 + BaseSum(b => b.level * 5.0) + dysonEnergy * 0.08;
        public double MatterIncome => 8 + hiveLevel * 5 + BaseSum(b => 3.5 * b.level * b.hp / Math.Max(1, b.maxHp));
        public double DataIncome => 0.35 + BaseSum(b => b.level * 0.16) + colonies.Count * 0.03;
        public double DefensePower => BaseSum(b => b.level * 18 + b.defense * 2) + units * 1.8;

        private double BaseSum(Func<HiveBase, double> f)
        {
            double v = 0;
            if (bases == null) return 0;
            for (int i = 0; i < bases.Count; i++) if (bases[i] != null && bAlive(bases[i])) v += f(bases[i]);
            return v;
        }
        private static bool bAlive(HiveBase b) => b.hp > 0 && !b.destroyed;

        public HiveBase FindBase(int planetId)
        {
            if (bases == null) return null;
            for (int i = 0; i < bases.Count; i++) if (bases[i].planetId == planetId) return bases[i];
            return null;
        }

        public IcarusColony FindColony(int planetId)
        {
            if (colonies == null) return null;
            for (int i = 0; i < colonies.Count; i++) if (colonies[i].planetId == planetId) return colonies[i];
            return null;
        }

        public void AddEvent(string text)
        {
            if (events == null) events = new List<string>();
            events.Insert(0, text);
            if (events.Count > 30) events.RemoveAt(events.Count - 1);
        }

        public void Normalize()
        {
            if (researched == null) researched = new List<string>();
            if (researchQueue == null) researchQueue = new List<string>();
            if (bases == null) bases = new List<HiveBase>();
            if (colonies == null) colonies = new List<IcarusColony>();
            if (fleets == null) fleets = new List<HiveFleet>();
            if (events == null) events = new List<string>();
            for (int i = 0; i < colonies.Count; i++) if (colonies[i].buildings == null) colonies[i].buildings = new List<ColonyBuilding>();
            matter = Math.Max(0, matter);
            energy = Math.Max(0, energy);
            data = Math.Max(0, data);
            units = Math.Max(0, units);
        }
    }

    [Serializable]
    public sealed class HiveBase
    {
        public string key = "";
        public int planetId;
        public int starIndex;
        public int astroId;
        public string name = "Ground nest";
        public int nativeEnemyId;
        public bool nativeAttempted;
        public bool nativeValid;
        public int level = 1;
        public double hp = 600;
        public double maxHp = 600;
        public double defense;
        public double production;
        public bool repairing;
        public bool relayOrdered;
        public bool tinderOrdered;
        public bool destroyed;
        public double x;
        public double y;
        public double z;
        public int lastSeenTick;
    }

    [Serializable]
    public sealed class IcarusColony
    {
        public string key = "";
        public int planetId;
        public int starIndex;
        public string name = "Icarus colony";
        public int seed;
        public int stage = 1;
        public int core = 1;
        public int miners = 1;
        public int smelters;
        public int assemblers = 1;
        public int labs = 1;
        public int power = 1;
        public int turrets;
        public int receivers;
        public int stations;
        public int fighters;
        public int ships;
        public double sugar;
        public double military;
        public double defense;
        public double threat;
        public double resources = 500;
        public double development;
        public double attackCharge;
        public int nativeEntities;
        public int buildAttempts;
        public int buildFailures;
        public int lastBuildTick;
        public List<ColonyBuilding> buildings = new List<ColonyBuilding>();
        public double x;
        public double y;
        public double z;
        public bool discovered = true;

        public double SugarRate => labs * (0.35 + stage * 0.18) * Math.Min(2.0, power * 0.25 + 0.5);
        public double MilitaryRate => assemblers * (0.12 + stage * 0.08) * Math.Min(2.0, power * 0.2 + 0.6);
        public double DefensePower => turrets * (12 + stage * 5) + fighters * 8 + ships * 20 + defense;
    }

    [Serializable]
    public sealed class ColonyBuilding
    {
        public int entityId;
        public string role = "";
        public int recipeId;
        public int resultItemId;
        public int x;
        public int y;
        public int z;
    }

    [Serializable]
    public sealed class HiveFleet
    {
        public string id = "";
        public string targetKey = "";
        public int units;
        public double progress;
        public double power;
        public bool fireSeed;
        public bool resolved;
    }
}
