using System;
using System.Linq;
using System.Text.Json;
using System.Collections.Generic;
using DarkFogAscendant;

static class Program
{
    static int failures;
    static void Check(bool condition, string name)
    {
        if (!condition) { failures++; Console.WriteLine("FAIL " + name); }
        else Console.WriteLine("PASS " + name);
    }

    static void Main()
    {
        var state = new HiveState { gameName = "Test Galaxy", galaxySeed = 42, initialized = true };
        state.bases.Add(new HiveBase { key = "b1", planetId = 10, hp = 500, maxHp = 600, level = 2 });
        state.colonies.Add(new IcarusColony { key = "c1", planetId = 20, labs = 3, assemblers = 4, turrets = 5 });
        state.colonies[0].buildings.Add(new ColonyBuilding { entityId = 88, role = "lab", recipeId = 1202 });
        state.researched.Add("chitin");
        state.currentResearch = "regeneration";
        state.researchProgress = 12.5;
        state.dysonNodes = 14;
        state.dysonRequested = true;
        state.matter = 12345;

        var jsonOptions = new JsonSerializerOptions { IncludeFields = true };
        string json = JsonSerializer.Serialize(state, jsonOptions);
        var copy = JsonSerializer.Deserialize<HiveState>(json, jsonOptions);
        copy.Normalize();
        Check(copy.bases.Count == 1 && copy.colonies.Count == 1, "collection round-trip");
        Check(copy.bases[0].level == 2 && copy.bases[0].hp == 500, "base fields round-trip");
        Check(copy.colonies[0].buildings.Count == 1 && copy.colonies[0].buildings[0].entityId == 88, "AI building IDs round-trip");
        Check(copy.currentResearch == "regeneration" && copy.researchProgress == 12.5, "research progress round-trip");
        Check(copy.dysonNodes == 14 && copy.dysonRequested, "Dyson progress round-trip");
        Check(copy.Has("chitin") && !copy.Has("fire_seed"), "technology ownership");
        Check(copy.UnitCapacity > 40 && copy.PowerIncome > 0 && copy.MatterIncome > 0 && copy.DataIncome > 0, "resource formulas");
        Check(copy.colonies[0].SugarRate > 0 && copy.colonies[0].MilitaryRate > 0 && copy.colonies[0].DefensePower > 0, "AI production formulas");

        Check(Technologies.All.Count == 14, "14 technologies");
        var ids = Technologies.All.Select(t => t.Id).ToHashSet();
        Check(ids.Count == 14, "unique technology IDs");
        foreach (var tech in Technologies.All)
            if (tech.Prerequisites != null)
                Check(tech.Prerequisites.All(ids.Contains), "prerequisite " + tech.Id);
        Check(!Technologies.PrerequisitesMet(state, Technologies.Get("hive_expansion")), "locked tier-2 prerequisite");
        state.researched.Add("supply_web");
        state.researched.Add("raider_breeding");
        state.researched.Add("regeneration");
        Check(Technologies.PrerequisitesMet(state, Technologies.Get("hive_expansion")), "unlocked tier-2 prerequisite");

        var empty = new HiveState { matter = -5, data = -2 };
        empty.Normalize();
        Check(empty.bases != null && empty.colonies != null && empty.events != null && empty.researchQueue != null, "normalization initializes lists");
        Check(empty.matter == 0 && empty.data == 0, "normalization clamps negative resources");

        Console.WriteLine(failures == 0 ? "ALL MODEL TESTS PASSED" : failures + " TESTS FAILED");
        Environment.Exit(failures == 0 ? 0 : 1);
    }
}
