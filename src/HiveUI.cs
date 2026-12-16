using System;
using System.Collections.Generic;
using UnityEngine;

namespace DarkFogAscendant
{
    internal static class UI
    {
        private static readonly List<ToastNotice> Toasts = new List<ToastNotice>();
        private static Texture2D _pixel;
        private static Texture2D _icon;
        private static Texture2D _glow;
        private static GUIStyle _title, _heading, _body, _small, _button, _active, _box, _resource;
        private static bool _styles;
        private static Vector2 _scroll;
        private static int _tab;
        private static string _target = "";
        private static double _lastClick;
        private static readonly float[] History = new float[80];
        private static int _historyIndex;
        private static float _historyTimer;

        public static bool Visible { get; set; }

        public static void Toast(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            Toasts.Add(new ToastNotice { Text = text, Life = 4f });
            if (Toasts.Count > 4) Toasts.RemoveAt(0);
            Log.Info("UI: " + text);
        }

        public static void Update()
        {
            for (int i = Toasts.Count - 1; i >= 0; i--)
            {
                Toasts[i].Life -= Time.unscaledDeltaTime;
                if (Toasts[i].Life <= 0) Toasts.RemoveAt(i);
            }
            _historyTimer += Time.unscaledDeltaTime;
            if (_historyTimer > 0.5f && HiveDirector.State != null)
            {
                _historyTimer = 0;
                History[_historyIndex++ % History.Length] = (float)HiveDirector.State.DefensePower;
            }
        }

        public static void OnGUI()
        {
            EnsureStyles();
            DrawToasts();
            if (!Visible) return;
            var state = HiveDirector.State;
            if (state == null) return;

            float w = Mathf.Min(1040, Screen.width - 40);
            float h = Mathf.Min(700, Screen.height - 40);
            var rect = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h);
            GUI.color = new Color(0.018f, 0.027f, 0.032f, 0.975f);
            GUI.DrawTexture(rect, _pixel);
            GUI.color = new Color(0.12f, 0.78f, 0.61f, 0.8f);
            GUI.DrawTexture(new Rect(rect.x, rect.y, 3, rect.height), _pixel);
            GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width, 1), _pixel);
            GUI.color = Color.white;

            GUI.DrawTexture(new Rect(rect.x + 20, rect.y + 16, 54, 54), _icon);
            GUI.Label(new Rect(rect.x + 88, rect.y + 13, 650, 32), "黑雾霸主  DARK FOG ASCENDANT", _title);
            GUI.Label(new Rect(rect.x + 90, rect.y + 46, 700, 22), "巢意识战略接口  /  HIVE MIND STRATEGIC INTERFACE  /  v1.0.0", _small);
            if (GUI.Button(new Rect(rect.xMax - 48, rect.y + 16, 30, 28), "×", _button)) Visible = false;

            GUI.color = new Color(0.04f, 0.09f, 0.095f, 1f);
            GUI.DrawTexture(new Rect(rect.x + 18, rect.y + 82, rect.width - 36, 58), _pixel);
            GUI.color = Color.white;
            GUI.Label(new Rect(rect.x + 32, rect.y + 90, rect.width - 64, 44), HiveDirector.StatusText(), _resource);

            string[] tabs = { "总览", "科技", "伊卡洛斯", "巢都", "戴森球" };
            float tabW = 120;
            for (int i = 0; i < tabs.Length; i++)
            {
                var r = new Rect(rect.x + 20 + i * (tabW + 6), rect.y + 151, tabW, 30);
                if (GUI.Button(r, tabs[i], i == _tab ? _active : _button)) { _tab = i; _scroll = Vector2.zero; }
            }

            var body = new Rect(rect.x + 20, rect.y + 192, rect.width - 40, rect.height - 240);
            GUI.color = new Color(1, 1, 1, 0.035f);
            GUI.DrawTexture(body, _pixel);
            GUI.color = Color.white;
            _scroll = GUI.BeginScrollView(body, _scroll, new Rect(0, 0, body.width - 18, ContentHeight(state, body.width)), false, true);
            var content = new Rect(10, 10, body.width - 42, ContentHeight(state, body.width) - 16);
            GUILayout.BeginArea(content);
            switch (_tab)
            {
                case 0: DrawOverview(state, content.width); break;
                case 1: DrawTech(state, content.width); break;
                case 2: DrawColonies(state, content.width); break;
                case 3: DrawBases(state, content.width); break;
                case 4: DrawDyson(state, content.width); break;
            }
            GUILayout.EndArea();
            GUI.EndScrollView();

            GUI.Label(new Rect(rect.x + 22, rect.yMax - 36, rect.width - 44, 22),
                "F8 开关面板   •   自动模拟已加载/未加载星系   •   存档写入 BepInEx/config/DarkFogAscendant/saves", _small);
            DrawPulse(rect.xMax - 150, rect.y + 26, 20);
        }

        private static float ContentHeight(HiveState s, float width)
        {
            switch (_tab)
            {
                case 1: return 120 + Technologies.All.Count * 82;
                case 2: return 110 + Math.Max(1, s.colonies.Count) * 104;
                case 3: return 170 + s.bases.Count * 118;
                case 4: return 470;
                default: return 470;
            }
        }

        private static void DrawOverview(HiveState s, float width)
        {
            GUILayout.Label("群体状态 / SWARM OVERVIEW", _heading);
            GUILayout.Space(8);
            GUILayout.BeginHorizontal();
            Metric("巢都等级", s.hiveLevel + " / " + s.maxHives, width * 0.23f);
            Metric("地面基地", AliveBases(s) + " / " + s.bases.Count, width * 0.23f);
            Metric("击杀伊卡洛斯", s.icarusKilled.ToString(), width * 0.23f);
            Metric("巢脑积分", s.score.ToString("F0"), width * 0.23f);
            GUILayout.EndHorizontal();
            GUILayout.Space(14);

            GUILayout.Label("防御力量曲线 / DEFENSE RESONANCE", _heading);
            DrawGraph(width - 30, 92);
            GUILayout.Space(12);

            GUILayout.Label("当前研究", _heading);
            if (string.IsNullOrEmpty(s.currentResearch))
                GUILayout.Label("空闲。前往「科技」页面选择研究；队列中还有 " + s.researchQueue.Count + " 项。", _body);
            else
            {
                var tech = Technologies.Get(s.currentResearch);
                GUILayout.Label((tech == null ? s.currentResearch : tech.Name) + "  " + s.researchProgress.ToString("F1") + " / " + s.researchDuration.ToString("F0"), _body);
                Bar((float)(s.researchProgress / Math.Max(1, s.researchDuration)), new Color(0.25f, 0.85f, 0.95f), width - 30, 12);
            }
            GUILayout.Space(14);
            GUILayout.Label("快速指令", _heading);
            GUILayout.BeginHorizontal();
            if (ActionButton("孵化 12 单位", 170)) HiveDirector.SpawnUnits(12);
            if (ActionButton("修复全部基地", 170)) HiveDirector.RepairAll();
            if (ActionButton("扩建巢都", 150)) HiveDirector.ExpandHive();
            if (ActionButton("立即保存", 130)) { SaveStore.Save(s); Toast("巢脑状态已保存"); }
            GUILayout.EndHorizontal();
            GUILayout.Space(16);
            GUILayout.Label("最近事件", _heading);
            for (int i = 0; i < Math.Min(8, s.events.Count); i++) GUILayout.Label("› " + s.events[i], _small);
        }

        private static void DrawTech(HiveState s, float width)
        {
            GUILayout.Label("黑雾演化树 / TECHNOLOGY  —  数据由基地与战斗获取", _heading);
            GUILayout.Label("当前数据 " + s.data.ToString("F0") + "   •   研究需要消耗数据与生物质；研究需要时间。", _small);
            GUILayout.Space(8);
            for (int i = 0; i < Technologies.All.Count; i++)
            {
                var t = Technologies.All[i];
                bool owned = s.Has(t.Id);
                bool pre = Technologies.PrerequisitesMet(s, t);
                GUI.color = owned ? new Color(0.08f, 0.22f, 0.17f) : new Color(0.055f, 0.075f, 0.08f);
                GUILayout.BeginVertical(_box, GUILayout.Height(70));
                GUI.color = Color.white;
                GUILayout.BeginHorizontal();
                GUILayout.Label("T" + t.Tier + "  " + t.Name, _heading, GUILayout.Width(width * 0.48f));
                GUILayout.FlexibleSpace();
                string status = owned ? "已完成" : (!pre ? "前置未满足" : $"数据 {t.DataCost:F0}  生物质 {t.MatterCost:F0}");
                GUILayout.Label(status, _body, GUILayout.Width(260));
                GUI.enabled = !owned && pre;
                if (GUILayout.Button(owned ? "已解锁" : "研究", _active, GUILayout.Width(92), GUILayout.Height(28)))
                    HiveDirector.StartResearch(t.Id);
                GUI.enabled = true;
                GUILayout.EndHorizontal();
                GUILayout.Label(t.Description, _small);
                GUILayout.EndVertical();
                GUILayout.Space(6);
            }
        }

        private static void DrawColonies(HiveState s, float width)
        {
            GUILayout.Label("伊卡洛斯自动化殖民地 / TARGETS", _heading);
            GUILayout.Label("AI 会按资源、电力和威胁自动修建糖产线、军工厂与防线。选择目标后可派遣虫群或火种。", _small);
            GUILayout.Space(8);
            if (s.colonies.Count == 0) GUILayout.Label("未发现陆地殖民地。", _body);
            for (int i = 0; i < s.colonies.Count; i++)
            {
                var c = s.colonies[i];
                bool selected = _target == c.key;
                GUI.color = selected ? new Color(0.12f, 0.17f, 0.12f) : new Color(0.055f, 0.075f, 0.08f);
                GUILayout.BeginVertical(_box, GUILayout.Height(92));
                GUI.color = Color.white;
                GUILayout.BeginHorizontal();
                if (GUILayout.Button(selected ? "●" : "○", _button, GUILayout.Width(30), GUILayout.Height(26))) _target = c.key;
                GUILayout.Label(c.name + "   T" + c.stage, _heading, GUILayout.Width(Math.Min(300, width * 0.33f)));
                GUILayout.Label($"矿 {c.miners}  冶炼 {c.smelters}  组装 {c.assemblers}  实验 {c.labs}  炮塔 {c.turrets}  战机 {c.fighters}", _small);
                GUILayout.FlexibleSpace();
                GUILayout.Label("威胁 " + c.threat.ToString("F0"), _resource, GUILayout.Width(90));
                GUILayout.EndHorizontal();
                GUILayout.Label($"糖 {c.sugar:F0} (+{c.SugarRate:F1}/s)   军工 {c.military:F0} (+{c.MilitaryRate:F1}/s)   防御 {c.DefensePower:F0}   资源 {c.resources:F0}   接收器 {c.receivers}", _small);
                GUILayout.BeginHorizontal();
                GUILayout.Label("反击充能", _small, GUILayout.Width(65));
                Bar((float)(c.attackCharge / 100.0), new Color(0.9f, 0.35f, 0.2f), Math.Max(120, width - 430), 8);
                GUILayout.FlexibleSpace();
                if (GUILayout.Button("虫群袭击", _button, GUILayout.Width(100))) { _target = c.key; HiveDirector.Attack(c, false); }
                GUI.enabled = s.Has("fire_seed");
                if (GUILayout.Button("火种", _active, GUILayout.Width(70))) { _target = c.key; HiveDirector.Attack(c, true); }
                GUI.enabled = true;
                GUILayout.EndHorizontal();
                GUILayout.EndVertical();
                GUILayout.Space(6);
            }
        }

        private static void DrawBases(HiveState s, float width)
        {
            GUILayout.Label("巢都与地面基地 / HIVE NETWORK", _heading);
            GUILayout.BeginHorizontal();
            if (ActionButton("扩建巢都", 140)) HiveDirector.ExpandHive();
            if (ActionButton("制造中继站", 150)) HiveDirector.BuildRelay();
            if (ActionButton("制造火种", 140)) HiveDirector.BuildTinder();
            if (ActionButton("全军出击 selected", 180))
            {
                var c = s.colonies.Find(x => x.key == _target) ?? (s.colonies.Count > 0 ? s.colonies[0] : null);
                HiveDirector.Attack(c, false);
            }
            GUILayout.EndHorizontal();
            GUILayout.Label($"中继 {s.relays}/{s.relayCapacity}   火种 {s.tinders}/{s.tinderCapacity}   舰队 {s.fleets.Count}   原生单位 {s.nativeUnits}（战略单位 {s.units}）", _small);
            GUILayout.Space(10);
            for (int i = 0; i < s.bases.Count; i++)
            {
                var b = s.bases[i];
                GUILayout.BeginVertical(_box, GUILayout.Height(104));
                GUILayout.Label(b.name + "   Lv." + b.level + (b.nativeValid ? "   [原生实体已连接]" : "   [战略模拟]"), _heading);
                double ratio = b.maxHp > 0 ? Mathf.Clamp01((float)(b.hp / b.maxHp)) : 0;
                Bar((float)ratio, ratio > 0.45 ? new Color(0.2f, 0.8f, 0.48f) : new Color(0.95f, 0.25f, 0.16f), width - 40, 12);
                GUILayout.Label($"HP {Math.Max(0, b.hp):F0}/{b.maxHp:F0}   防御 {b.defense:F0}   星球 #{b.planetId}   " + (b.destroyed ? "已摧毁" : b.repairing ? "修复中" : "在线"), _small);
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("修复 (+100)", _button, GUILayout.Width(120))) { b.repairing = true; if (s.matter >= 40) { s.matter -= 40; b.hp = Math.Min(b.maxHp, b.hp + 100); } else Toast("生物质不足"); }
                if (GUILayout.Button("升级 Lv." + (b.level + 1), _active, GUILayout.Width(150))) HiveDirector.UpgradeBase(b);
                if (b.destroyed && GUILayout.Button("重建", _active, GUILayout.Width(100))) IcarusAI.RebuildBase(s, b);
                GUILayout.EndHorizontal();
                GUILayout.EndVertical();
                GUILayout.Space(7);
            }
        }

        private static void DrawDyson(HiveState s, float width)
        {
            GUILayout.Label("以巢穴为基站的戴森球 / DYSON SWARM", _heading);
            GUILayout.Label(DysonDirector.Status(s), _body);
            GUILayout.Space(12);
            if (s.dysonStage == 0)
            {
                GUILayout.Label("需要 T3 科技。工程将依次创建：14 个轨道节点 → 36 条框架 → 12 个壳面。", _body);
                if (ActionButton("启动戴森工程（5000 生物质 / 3000 能量）", 390)) DysonDirector.Start(s);
            }
            else
            {
                GUILayout.Label("节点", _small); Bar(s.dysonNodes / 14f, new Color(0.2f, 0.85f, 0.8f), width - 40, 14);
                GUILayout.Label("框架", _small); Bar(s.dysonFrames / 36f, new Color(0.25f, 0.65f, 0.95f), width - 40, 14);
                GUILayout.Label("壳面", _small); Bar(s.dysonShells / 12f, new Color(0.75f, 0.4f, 0.95f), width - 40, 14);
                GUILayout.Space(16);
                GUILayout.Label("建造由战略资源自动供料。保持生物质与能量为正；完成科技「奇点节点」和「暗物质壳面」后才会推进对应阶段。", _body);
            }
            GUILayout.Space(20);
            GUILayout.Label("伊卡洛斯能量窃取", _heading);
            GUILayout.Label("已部署接收器：" + s.receiversSighted + "   累计回流巢脑：" + s.icarusSiphon.ToString("F0"), _body);
            GUILayout.Label("AI 在发现戴森节点后会自动建造射线接收器；「能量汲取」科技会将部分接收能量导回巢脑。", _small);
            DrawDysonDiagram(width - 40, 170);
        }

        private static void Metric(string label, object value, float width)
        {
            GUILayout.BeginVertical(_box, GUILayout.Width(width), GUILayout.Height(66));
            GUILayout.Label(label, _small);
            GUILayout.Label(value.ToString(), _heading);
            GUILayout.EndVertical();
        }

        private static bool ActionButton(string text, float width)
        {
            return GUILayout.Button(text, _active, GUILayout.Width(width), GUILayout.Height(32));
        }

        private static int AliveBases(HiveState s)
        {
            int n = 0;
            for (int i = 0; i < s.bases.Count; i++) if (!s.bases[i].destroyed && s.bases[i].hp > 0) n++;
            return n;
        }

        private static void Bar(float value, Color color, float width, float height)
        {
            value = Mathf.Clamp01(value);
            var r = GUILayoutUtility.GetRect(width, height, GUILayout.Width(width), GUILayout.Height(height));
            GUI.color = new Color(1, 1, 1, 0.09f); GUI.DrawTexture(r, _pixel);
            GUI.color = color;
            GUI.DrawTexture(new Rect(r.x, r.y, r.width * value, r.height), _pixel);
            GUI.color = Color.white;
        }

        private static void DrawGraph(float width, float height)
        {
            var r = GUILayoutUtility.GetRect(width, height, GUILayout.Width(width), GUILayout.Height(height));
            GUI.color = new Color(1, 1, 1, 0.06f);
            for (int i = 0; i < 5; i++) GUI.DrawTexture(new Rect(r.x, r.y + i * height / 4, r.width, 1), _pixel);
            GUI.color = new Color(0.15f, 0.85f, 0.62f, 0.9f);
            float max = 50;
            for (int i = 0; i < History.Length; i++) max = Mathf.Max(max, History[i]);
            for (int i = 1; i < History.Length; i++)
            {
                float x0 = r.x + (i - 1) / (float)(History.Length - 1) * r.width;
                float x1 = r.x + i / (float)(History.Length - 1) * r.width;
                float y0 = r.yMax - Mathf.Clamp(History[i - 1] / max, 0, 1) * r.height;
                float y1 = r.yMax - Mathf.Clamp(History[i] / max, 0, 1) * r.height;
                DrawLine(new Vector2(x0, y0), new Vector2(x1, y1), new Color(0.18f, 0.9f, 0.68f, 0.75f), 1.5f);
            }
            GUI.color = Color.white;
        }

        private static void DrawDysonDiagram(float width, float height)
        {
            var r = GUILayoutUtility.GetRect(width, height, GUILayout.Width(width), GUILayout.Height(height));
            Vector2 c = r.center;
            float radius = Mathf.Min(width, height) * 0.34f;
            float t = Time.unscaledTime;
            GUI.color = new Color(0.2f, 0.8f, 0.7f, 0.35f);
            for (int ring = 0; ring < 3; ring++)
            {
                float rr = radius * (0.55f + ring * 0.22f);
                for (int i = 0; i < 48; i++)
                {
                    float a0 = i / 48f * Mathf.PI * 2 + t * (0.04f + ring * 0.015f);
                    float a1 = (i + 1) / 48f * Mathf.PI * 2 + t * (0.04f + ring * 0.015f);
                    DrawLine(c + new Vector2(Mathf.Cos(a0), Mathf.Sin(a0) * 0.42f) * rr,
                             c + new Vector2(Mathf.Cos(a1), Mathf.Sin(a1) * 0.42f) * rr,
                             new Color(0.2f, 0.8f, 0.7f, 0.25f), 1);
                }
            }
            for (int i = 0; i < 14; i++)
            {
                float a = i / 14f * Mathf.PI * 2 + t * 0.08f;
                var p = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a) * 0.42f) * radius;
                GUI.color = i < HiveDirector.State.dysonNodes ? Color.cyan : new Color(0.2f, 0.35f, 0.35f);
                GUI.DrawTexture(new Rect(p.x - 2, p.y - 2, 4, 4), _pixel);
            }
            GUI.color = Color.white;
        }

        private static void DrawPulse(float x, float y, float radius)
        {
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 3f);
            GUI.color = new Color(0.2f, 1f, 0.72f, 0.2f + pulse * 0.5f);
            for (int i = 0; i < 3; i++)
            {
                float r = radius + i * 5 + pulse * 4;
                GUI.DrawTexture(new Rect(x - r, y - r, r * 2, 1), _pixel);
                GUI.DrawTexture(new Rect(x - r, y + r, r * 2, 1), _pixel);
                GUI.DrawTexture(new Rect(x - r, y - r, 1, r * 2), _pixel);
                GUI.DrawTexture(new Rect(x + r, y - r, 1, r * 2), _pixel);
            }
            GUI.color = Color.white;
        }

        private static void DrawToasts()
        {
            for (int i = 0; i < Toasts.Count; i++)
            {
                var t = Toasts[i];
                float alpha = Mathf.Clamp01(t.Life);
                var r = new Rect(Screen.width * 0.5f - 240, Screen.height - 130 - i * 38, 480, 30);
                GUI.color = new Color(0.02f, 0.06f, 0.055f, 0.9f * alpha);
                GUI.DrawTexture(r, _pixel);
                GUI.color = new Color(0.45f, 1f, 0.8f, alpha);
                GUI.Label(r, "  " + t.Text, _body);
            }
            GUI.color = Color.white;
        }

        private static void DrawLine(Vector2 p1, Vector2 p2, Color color, float width)
        {
            if (_pixel == null) return;
            Matrix4x4 old = GUI.matrix;
            Color oldColor = GUI.color;
            GUI.color = color;
            float angle = Mathf.Atan2(p2.y - p1.y, p2.x - p1.x) * Mathf.Rad2Deg;
            GUIUtility.RotateAroundPivot(angle, p1);
            GUI.DrawTexture(new Rect(p1.x, p1.y, (p2 - p1).magnitude, width), _pixel);
            GUI.matrix = old;
            GUI.color = oldColor;
        }

        private static void EnsureStyles()
        {
            if (_styles) return;
            _styles = true;
            _pixel = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            _pixel.SetPixels(new[] { Color.white, Color.white, Color.white, Color.white });
            _pixel.Apply();
            _pixel.wrapMode = TextureWrapMode.Repeat;
            _icon = IconFactory.CreateHiveIcon(128);
            _glow = IconFactory.CreateGlow(128);
            _title = new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold };
            _title.normal.textColor = new Color(0.64f, 1f, 0.87f);
            _heading = new GUIStyle(GUI.skin.label) { fontSize = 14, fontStyle = FontStyle.Bold };
            _heading.normal.textColor = new Color(0.76f, 0.93f, 0.88f);
            _body = new GUIStyle(GUI.skin.label) { fontSize = 12, wordWrap = true, alignment = TextAnchor.MiddleLeft };
            _body.normal.textColor = new Color(0.82f, 0.88f, 0.86f);
            _small = new GUIStyle(GUI.skin.label) { fontSize = 11, wordWrap = true };
            _small.normal.textColor = new Color(0.53f, 0.67f, 0.64f);
            _resource = new GUIStyle(GUI.skin.label) { fontSize = 13, fontStyle = FontStyle.Bold };
            _resource.normal.textColor = new Color(0.55f, 0.95f, 0.78f);
            _button = new GUIStyle(GUI.skin.button) { fontSize = 11 };
            _active = new GUIStyle(GUI.skin.button) { fontSize = 11, fontStyle = FontStyle.Bold };
            _active.normal.textColor = new Color(0.48f, 1f, 0.77f);
            _box = new GUIStyle(GUI.skin.box) { padding = new RectOffset(10, 10, 6, 6), margin = new RectOffset(2, 2, 2, 2) };
        }

        private sealed class ToastNotice { public string Text; public float Life; }
    }

    internal static class IconFactory
    {
        public static Texture2D CreateHiveIcon(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color32[size * size];
            Vector2 c = new Vector2(size * 0.5f, size * 0.52f);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    var p = new Vector2(x, y);
                    float d = Vector2.Distance(p, c) / size;
                    float angle = Mathf.Atan2(y - c.y, x - c.x);
                    float hex = Mathf.Abs(Mathf.Repeat(angle * 3f / Mathf.PI, 1f) - 0.5f);
                    float ring = Mathf.Abs(d - 0.32f) < 0.018f ? 1 : 0;
                    float core = d < 0.13f ? 1 - d / 0.13f : 0;
                    float spokes = Mathf.Abs(Mathf.Sin(angle * 6f)) > 0.94f && d > 0.15f && d < 0.31f ? 0.65f : 0;
                    float alpha = Mathf.Clamp01(ring + core + spokes) * Mathf.Clamp01((0.48f - d) * 8);
                    pixels[y * size + x] = new Color(0.16f + core * 0.35f, 0.75f + core * 0.25f, 0.56f + ring * 0.25f, alpha);
                }
            tex.SetPixels32(pixels); tex.Apply(); tex.filterMode = FilterMode.Bilinear;
            return tex;
        }

        public static Texture2D CreateGlow(int size)
        {
            var tex = new Texture2D(size, size);
            var colors = new Color[size * size];
            for (int y = 0; y < size; y++) for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), Vector2.one * size * 0.5f) / size;
                colors[y * size + x] = new Color(0.2f, 1f, 0.7f, Mathf.Clamp01(0.3f - d) * 0.4f);
            }
            tex.SetPixels(colors); tex.Apply(); return tex;
        }

        public static Texture2D CreateModIcon(int size)
        {
            return CreateHiveIcon(size);
        }
    }
}
