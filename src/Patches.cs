using HarmonyLib;

namespace DarkFogAscendant
{
    /// <summary>Prevents the Icarus tech queue from silently spending the hive's research.</summary>
    [HarmonyPatch(typeof(GameHistoryData), nameof(GameHistoryData.EnqueueTech))]
    internal static class ResearchPatch
    {
        private static bool Prefix(int techId)
        {
            if (!Plugin.Settings.Enabled.Value || !Plugin.Settings.BlockLegacyResearch.Value) return true;
            if (HiveDirector.State == null || !HiveDirector.State.initialized) return true;
            // Building/receiver technologies may still be granted by the AI's own progression.
            // Player-originated Icarus research is redirected to the hive tree.
            UI.Toast("伊卡洛斯研究协议已被巢脑覆盖，请使用黑雾科技树");
            Log.Info("Blocked legacy research enqueue: " + techId);
            return false;
        }
    }

    [HarmonyPatch(typeof(PlayerAction_Build), nameof(PlayerAction_Build.Open))]
    internal static class BuildOpenPatch
    {
        private static bool Prefix()
        {
            if (!Plugin.Settings.Enabled.Value || !Plugin.Settings.BlockLegacyBuilding.Value) return true;
            if (HiveDirector.State == null || !HiveDirector.State.initialized) return true;
            UI.Toast("伊卡洛斯建造协议已封锁；使用 F8 巢脑面板指挥扩张");
            UI.Visible = true;
            return false;
        }
    }

    [HarmonyPatch(typeof(GameSave), nameof(GameSave.SaveCurrentGame))]
    internal static class SavePatch
    {
        private static void Prefix(string saveName)
        {
            try
            {
                if (HiveDirector.State != null)
                {
                    HiveDirector.State.gameName = saveName;
                    HiveDirector.State.tick = GameMain.gameTick;
                    SaveStore.Save(HiveDirector.State);
                }
            }
            catch { }
        }
    }

    [HarmonyPatch(typeof(GameMain), nameof(GameMain.EndLogic))]
    internal static class GameEndPatch
    {
        private static void Prefix()
        {
            try
            {
                if (HiveDirector.State != null) SaveStore.Save(HiveDirector.State);
                HiveDirector.ResetSession();
            }
            catch { }
        }
    }

    /// <summary>Native hive retaliation still targets Icarus factories; keep this hook explicit for diagnostics.</summary>
    [HarmonyPatch(typeof(EnemyDFGroundSystem), nameof(EnemyDFGroundSystem.DecisionAI))]
    internal static class GroundAIPatch
    {
        private static void Postfix(EnemyDFGroundSystem __instance)
        {
            if (HiveDirector.State == null || GameMain.gameTick % 1800 != 0) return;
            // Native bases continue their normal combat behavior. This is deliberately observational;
            // strategic attacks and repairs are deterministic and independent of native AI throttling.
        }
    }
}
