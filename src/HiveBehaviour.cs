using BepInEx.Logging;
using UnityEngine;

namespace DarkFogAscendant
{
    internal sealed class HiveBehaviour : MonoBehaviour
    {
        private float _heartbeat;
        private bool _loggedFirstUpdate;
        private bool _panelOpen;
        private bool _previousCursorVisible;
        private CursorLockMode _previousCursorLock;

        private void Awake()
        {
            Log.Info("Lifecycle: independent HiveBehaviour.Awake; GameObject active=" + gameObject.activeSelf + ", enabled=" + enabled);
        }

        private void Start()
        {
            Log.Info("Lifecycle: HiveBehaviour.Start. Press " + Plugin.Settings.TogglePanel.Value + " to open the hive panel.");
            UI.Toast("黑雾巢脑已加载 · 按 F8 打开战略面板");
        }

        private void Update()
        {
            if (!_loggedFirstUpdate)
            {
                _loggedFirstUpdate = true;
                Log.Info("Lifecycle: first Update reached. Unity player loop is active.");
            }
            if (Plugin.Settings.TogglePanel.Value.IsDown())
            {
                UI.Visible = !UI.Visible;
                Log.Info("Hive panel visible=" + UI.Visible);
            }
            if (UI.Visible != _panelOpen)
            {
                _panelOpen = UI.Visible;
                if (_panelOpen)
                {
                    _previousCursorVisible = Cursor.visible;
                    _previousCursorLock = Cursor.lockState;
                }
                else
                {
                    Cursor.visible = _previousCursorVisible;
                    Cursor.lockState = _previousCursorLock;
                }
            }
            if (_panelOpen)
            {
                Cursor.visible = true;
                Cursor.lockState = CursorLockMode.None;
            }
            UI.Update();
            HiveDirector.Update(Time.unscaledDeltaTime);
            _heartbeat += Time.unscaledDeltaTime;
            if (_heartbeat > 60f)
            {
                _heartbeat = 0;
                if (Plugin.Settings.VerboseLogging.Value) Log.Info("Lifecycle heartbeat; GameMain.data=" + (GameMain.data != null));
            }
        }

        private void OnGUI()
        {
            UI.OnGUI();
        }

        private void OnDestroy()
        {
            if (HiveDirector.State != null && Plugin.Settings != null && Plugin.Settings.AutoSaveState.Value)
                SaveStore.Save(HiveDirector.State);
            Log.Info("Lifecycle: HiveBehaviour.OnDestroy; state saved.");
        }
    }
}
