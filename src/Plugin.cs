using System;
using System.Linq;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace DarkFogAscendant
{
    [BepInPlugin(GUID, NAME, VERSION)]
    [BepInDependency("starfi5h.plugin.DarkFogTweaks", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("nebula", BepInDependency.DependencyFlags.SoftDependency)]
    public sealed class Plugin : BaseUnityPlugin
    {
        public const string GUID = "tat.akat.darkfogascendant";
        public const string NAME = "Dark Fog Ascendant / 黑雾霸主";
        public const string VERSION = "1.0.0";
        public const string TARGET_GAME = "0.10.35.29659";
        internal static ModConfig Settings;
        internal static ManualLogSource LogSource;
        private Harmony _harmony;
        private GameObject _host;

        private void Awake()
        {
            LogSource = Logger;
            Log.Init(Logger);
            Settings = new ModConfig(base.Config);
            Log.Info("============================================================");
            Log.Info(NAME + " v" + VERSION + " by Tat-Akat-153");
            Log.Info("Target DSP assembly: " + TARGET_GAME + "; BepInEx 5.x / net472");
            try
            {
                _harmony = new Harmony(GUID);
                _harmony.PatchAll(typeof(Plugin).Assembly);
                Log.Info("Harmony patches applied: " + _harmony.GetPatchedMethods().Count());
            }
            catch (Exception ex)
            {
                Log.Error("Harmony patch failure; strategic mode still runs: " + ex);
            }
            _host = new GameObject("DarkFogAscendant-Lifecycle");
            UnityEngine.Object.DontDestroyOnLoad(_host);
            _host.hideFlags = HideFlags.HideAndDontSave;
            var behaviour = _host.AddComponent<HiveBehaviour>();
            _host.AddComponent<HiveVisuals>();
            Log.Info("Independent lifecycle host created: " + (behaviour != null) + "; procedural visuals attached.");
            Log.Info("Plugin Awake complete. F8 opens the hive panel after entering a save.");
        }

        private void Start()
        {
            Log.Info("Plugin Start reached; Unity callbacks are operational.");
        }

        private void OnDestroy()
        {
            try
            {
                if (HiveDirector.State != null && Settings.AutoSaveState.Value) SaveStore.Save(HiveDirector.State);
                _harmony?.UnpatchSelf();
            }
            catch (Exception ex) { Log.Warn("Plugin shutdown: " + ex.Message); }
        }
    }
}
