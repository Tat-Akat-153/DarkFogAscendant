using BepInEx.Configuration;
using UnityEngine;

namespace DarkFogAscendant
{
    internal sealed class ModConfig
    {
        public readonly ConfigEntry<bool> Enabled;
        public readonly ConfigEntry<bool> BlockLegacyResearch;
        public readonly ConfigEntry<bool> BlockLegacyBuilding;
        public readonly ConfigEntry<KeyboardShortcut> TogglePanel;
        public readonly ConfigEntry<int> MinimumIcarusColonies;
        public readonly ConfigEntry<int> MaximumIcarusColonies;
        public readonly ConfigEntry<float> ResourceGainMultiplier;
        public readonly ConfigEntry<float> IcarusBuildIntervalSeconds;
        public readonly ConfigEntry<float> SimulationIntervalSeconds;
        public readonly ConfigEntry<bool> AutoSaveState;
        public readonly ConfigEntry<bool> VerboseLogging;

        public ModConfig(ConfigFile file)
        {
            Enabled = file.Bind("General", "Enabled", true, "Enable the Dark Fog Ascendant game mode.\n启用黑雾霸主游戏模式。");
            BlockLegacyResearch = file.Bind("Gameplay", "BlockLegacyResearch", true, "Redirect the vanilla research queue away from Icarus technologies while playing the hive.\n扮演黑雾时停用原版伊卡洛斯研究队列。");
            BlockLegacyBuilding = file.Bind("Gameplay", "BlockLegacyBuilding", true, "Close the legacy mecha build tool; use the hive strategy panel instead.\n关闭伊卡洛斯机甲建造工具，改用黑雾战略面板。");
            TogglePanel = file.Bind("Hotkeys", "TogglePanel", new KeyboardShortcut(KeyCode.F8), "Show or hide the hive strategy panel.\n显示或隐藏黑雾战略面板。");
            MinimumIcarusColonies = file.Bind("Galaxy", "MinimumIcarusColonies", 5, new ConfigDescription("Minimum number of Icarus AI planets (5-10).\n伊卡洛斯 AI 星球最小数量（5-10）。", new AcceptableValueRange<int>(5, 10)));
            MaximumIcarusColonies = file.Bind("Galaxy", "MaximumIcarusColonies", 10, new ConfigDescription("Maximum number of Icarus AI planets (5-10).\n伊卡洛斯 AI 星球最大数量（5-10）。", new AcceptableValueRange<int>(5, 10)));
            ResourceGainMultiplier = file.Bind("Balance", "ResourceGainMultiplier", 1f, new ConfigDescription("Multiplier for hive matter, energy and data income.", new AcceptableValueRange<float>(0.1f, 20f)));
            IcarusBuildIntervalSeconds = file.Bind("AI", "IcarusBuildIntervalSeconds", 8f, new ConfigDescription("Seconds between AI construction planning ticks.", new AcceptableValueRange<float>(1f, 120f)));
            SimulationIntervalSeconds = file.Bind("AI", "SimulationIntervalSeconds", 2f, new ConfigDescription("Seconds between offline colony simulation ticks.", new AcceptableValueRange<float>(0.5f, 30f)));
            AutoSaveState = file.Bind("Saving", "AutoSaveState", true, "Write a validated sidecar save next to BepInEx config when the game saves.\n游戏保存时写入带校验的 Mod 旁路存档。");
            VerboseLogging = file.Bind("Diagnostics", "VerboseLogging", false, "Log detailed one-time fallback and construction diagnostics.\n记录详细的一次性降级与建设诊断。");
        }

        public int ColonyMin => Mathf.Clamp(MinimumIcarusColonies.Value, 5, 10);
        public int ColonyMax => Mathf.Clamp(MaximumIcarusColonies.Value, ColonyMin, 10);
    }
}
