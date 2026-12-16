using System;
using System.Collections.Generic;
using UnityEngine;

namespace DarkFogAscendant
{
    internal static class HiveDirector
    {
        private static float _simTimer;
        private static float _aiTimer;
        private static float _saveTimer;
        private static float _logTimer;
        private static bool _initializedThisSession;
        private static int _lastDataStar = -1;

        public static HiveState State { get; private set; }

        public static void ResetSession()
        {
            State = null;
            _initializedThisSession = false;
            _simTimer = _aiTimer = _saveTimer = _logTimer = 0;
            _lastDataStar = -1;
            DysonDirector.ResetSession();
        }

        public static void Update(float dt)
        {
            if (!Plugin.Settings.Enabled.Value || !GameAdapter.Ready) return;
            try
            {
                if (!EnsureState()) return;
                if (GameMain.isPaused) return;
                dt = Mathf.Min(dt, 0.25f);
                _simTimer += dt;
                _aiTimer += dt;
                _saveTimer += dt;
                _logTimer += dt;

                if (_simTimer >= Plugin.Settings.SimulationIntervalSeconds.Value)
                {
                    double step = _simTimer;
                    _simTimer = 0;
                    Simulate(step);
                }
                if (_aiTimer >= Plugin.Settings.IcarusBuildIntervalSeconds.Value)
                {
                    _aiTimer = 0;
                    IcarusAI.Plan(State);
                }
                if (GameMain.gameTick % 120 == 0)
                {
                    GalaxyDirector.TickNative(State);
                    NativeHive.TryCreateMissingHive(State);
                    NativeHive.TryRealizeNextBase(State);
                    DysonDirector.Tick(State);
                }
                if (_saveTimer >= 60f)
                {
                    _saveTimer = 0;
                    if (Plugin.Settings.AutoSaveState.Value) SaveStore.Save(State);
                }
                if (_logTimer >= 300f && Plugin.Settings.VerboseLogging.Value)
                {
                    _logTimer = 0;
                    Log.Info("Heartbeat tick=" + State.tick + " matter=" + State.matter + " data=" + State.data + " colonies=" + State.colonies.Count);
                }
            }
            catch (Exception ex)
            {
                // A single bad optional system must not detach Unity's player loop.
                Log.Error("Director update recovered: " + ex);
            }
        }

        private static bool EnsureState()
        {
            var data = GameAdapter.Data;
            if (data == null || data.galaxy == null || data.gameDesc == null) return false;
            string game = GameAdapter.GameName;
            int seed = GameAdapter.Seed;
            if (!_initializedThisSession || State == null || State.galaxySeed != seed)
            {
                _initializedThisSession = true;
                GameAdapter.ScanPrototypes();
                State = SaveStore.Load(game, seed);
                bool newState = State == null;
                if (newState) State = new HiveState { gameName = game, galaxySeed = seed };
                State.gameName = game;
                State.galaxySeed = seed;
                GalaxyDirector.Initialize(State, newState);
                if (newState)
                {
                    State.data = 10;
                    State.AddEvent("提示：按 F8 打开巢脑战略面板。");
                    SaveStore.Save(State);
                }
                ApplyCombatPolicy();
                Log.Info("Hive mode active. Game='" + game + "' seed=" + seed + " tier=" + State.Tier);
            }
            return true;
        }

        public static void ApplyCombatPolicy()
        {
            // The hive is the protagonist. Vanilla hatred still exists for Icarus counterattacks,
            // but the player's core is not treated as the primary enemy by its own native hive.
            try
            {
                var settings = GameAdapter.Data.gameDesc.combatSettings;
                if (settings.aggressiveness < 0f) settings.aggressiveness = 3f;
                GameAdapter.Data.gameDesc.combatSettings = settings;
            }
            catch { }
        }

        private static void Simulate(double seconds)
        {
            State.tick = GameMain.gameTick;
            float mul = Plugin.Settings.ResourceGainMultiplier.Value;
            double matter = State.MatterIncome * seconds * mul;
            double energy = State.PowerIncome * seconds;
            double data = State.DataIncome * seconds;
            if (State.Has("supply_web")) matter *= 1.25;
            if (State.Has("galaxy_devourer"))
            {
                matter *= 1.5;
                data *= 1.5;
                energy *= 1.5;
            }
            State.matter += matter;
            State.energy += energy;
            State.data += data;
            State.biomass += seconds * (2.0 + State.bases.Count * 0.8);
            State.score += seconds * State.Tier * (1 + State.icarusKilled * 0.01);
            State.aiThreat = Math.Max(0, State.aiThreat - seconds * 0.02);

            ResearchTick(seconds);

            foreach (var b in State.bases)
            {
                if (b.destroyed || b.hp <= 0) continue;
                double max = b.maxHp * (1 + (State.Has("chitin") ? 0.1 : 0));
                if (b.repairing || b.hp < max * 0.35)
                {
                    double rate = (State.Has("regeneration") ? 14 : 6) * b.level;
                    double cost = rate * seconds * 0.8;
                    if (State.matter >= cost)
                    {
                        State.matter -= cost;
                        b.hp = Math.Min(max, b.hp + rate * seconds);
                        NativeHive.RepairNative(State, b, rate * seconds);
                        b.repairing = b.hp < max - 1;
                    }
                }
                if (b.level < State.hiveLevel && State.matter >= 300 * b.level && b.hp > max * 0.8)
                {
                    // Manual upgrades are offered in UI; passive growth only after war evolution.
                    if (State.Has("war_evolution") && GameMain.gameTick % 3600 == 0)
                        UpgradeBase(b, false);
                }
            }

            foreach (var c in State.colonies)
            {
                double powerFactor = Math.Min(2.0, 0.4 + c.power * 0.18);
                c.sugar += c.SugarRate * seconds;
                c.military += c.MilitaryRate * seconds;
                double resourceIncome = c.miners * (0.65 + c.stage * 0.08) + c.smelters * 0.16 + c.stations * 1.4;
                double upkeep = (0.18 + c.stage * 0.08) * (c.assemblers + c.labs + c.turrets * 0.4);
                c.resources = Math.Max(0, c.resources + seconds * Math.Max(-upkeep * 0.35, resourceIncome - upkeep));
                c.development += seconds * (0.08 + c.labs * 0.04) * powerFactor;
                c.threat = Math.Min(100, c.threat + seconds * (0.05 + c.stage * 0.02));
                c.attackCharge += seconds * (0.12 + c.threat * 0.008) * c.stage;
                State.aiThreat += seconds * c.stage * 0.002;
                if (c.development > c.stage * 180 && c.stage < 6)
                {
                    c.stage++;
                    c.assemblers++;
                    c.labs++;
                    c.power++;
                    if (c.stage % 2 == 0) c.turrets += 2;
                    if (c.stage >= 3) c.fighters += 2;
                    if (c.stage >= 5) c.ships++;
                    State.AddEvent(c.name + " 的伊卡洛斯工厂升级至 T" + c.stage + "。");
                }
                if (c.receivers > 0 && State.dysonGrossEnergy > 0)
                {
                    double steal = c.receivers * Math.Min(24, State.dysonGrossEnergy * 0.002) * seconds;
                    State.icarusSiphon += steal;
                    c.resources += steal * 0.08;
                }
                if (c.attackCharge >= 100 && c.stage >= 2)
                {
                    c.attackCharge = 0;
                    IcarusAI.LaunchCounterattack(State, c);
                }
            }

            for (int i = State.fleets.Count - 1; i >= 0; i--)
            {
                var f = State.fleets[i];
                if (f.resolved) { State.fleets.RemoveAt(i); continue; }
                double speed = State.Has("interstellar_spawn") ? 5.5 : 3.2;
                f.progress += seconds * speed;
                if (f.progress >= 100) ResolveFleet(f);
            }

            DysonDirector.Simulate(State, seconds);
            CheckDefeat();
        }

        private static void ResearchTick(double seconds)
        {
            if (string.IsNullOrEmpty(State.currentResearch))
            {
                if (State.researchQueue != null && State.researchQueue.Count > 0)
                {
                    string id = State.researchQueue[0];
                    var next = Technologies.Get(id);
                    if (next != null && State.data >= next.DataCost && State.matter >= next.MatterCost && Technologies.PrerequisitesMet(State, next))
                    {
                        State.researchQueue.RemoveAt(0);
                        StartResearch(id);
                    }
                }
                return;
            }
            var tech = Technologies.Get(State.currentResearch);
            if (tech == null) { State.currentResearch = ""; return; }
            int aliveBases = 0;
            for (int i = 0; i < State.bases.Count; i++) if (State.bases[i] != null && State.bases[i].hp > 0) aliveBases++;
            double speed = 1 + aliveBases * 0.12;
            if (State.Has("galaxy_devourer")) speed *= 1.5;
            State.researchProgress += seconds * speed;
            if (State.researchProgress >= State.researchDuration)
            {
                if (!State.researched.Contains(tech.Id)) State.researched.Add(tech.Id);
                State.AddEvent("研究完成：" + tech.Name);
                ApplyResearch(tech.Id);
                State.currentResearch = "";
                State.researchProgress = 0;
                State.score += 250 * tech.Tier;
            }
        }

        public static bool StartResearch(string id)
        {
            var tech = Technologies.Get(id);
            if (tech == null || State.Has(id)) return false;
            if (!Technologies.PrerequisitesMet(State, tech)) { UI.Toast("前置科技尚未完成"); return false; }
            if (!string.IsNullOrEmpty(State.currentResearch))
            {
                if (!State.researchQueue.Contains(id)) State.researchQueue.Add(id);
                UI.Toast("已加入研究队列");
                return true;
            }
            if (State.data < tech.DataCost || State.matter < tech.MatterCost)
            {
                UI.Toast("数据或生物质不足");
                return false;
            }
            State.data -= tech.DataCost;
            State.matter -= tech.MatterCost;
            State.currentResearch = id;
            State.researchProgress = 0;
            State.researchDuration = 24 + tech.Tier * 18 + tech.DataCost * 0.045;
            State.AddEvent("开始研究：" + tech.Name);
            return true;
        }

        private static void ApplyResearch(string id)
        {
            if (id == "hive_expansion")
            {
                State.maxHives = 2;
                State.hiveLevel = Math.Max(State.hiveLevel, 2);
            }
            else if (id == "relay_network") State.relayCapacity += 3;
            else if (id == "fire_seed") State.tinderCapacity += 2;
            else if (id == "dyson_program")
            {
                State.dysonRequested = true;
                try
                {
                    // Native Dyson construction and renderer gate on these Icarus era keys.
                    // They are unlocked directly (not queued) and do not bypass hive costs.
                    GameAdapter.Data.history.UnlockTechUnlimited(1503, true);
                    GameAdapter.Data.history.UnlockTechUnlimited(1522, true);
                }
                catch (Exception ex) { Log.Debug("Dyson era unlock: " + ex.Message); }
            }
            else if (id == "galaxy_devourer") State.maxHives = 4;
            GameAdapter.SetAggressive(true);
        }

        public static bool SpawnUnits(int count)
        {
            int actual = Math.Min(count, State.UnitCapacity - State.units);
            if (actual <= 0) { UI.Toast("单位容量已满，扩建巢都或建造中继站"); return false; }
            double cost = actual * (State.Has("chitin") ? 27 : 30);
            if (State.matter < cost) { UI.Toast("生物质不足：需要 " + Math.Ceiling(cost)); return false; }
            State.matter -= cost;
            State.units += actual;
            int proto = State.Has("raider_breeding") ? 8113 : 8113;
            for (int i = 0; i < Math.Min(actual, 3); i++)
            {
                int id;
                if (GameAdapter.TryCreateNativeUnit(State, proto, out id)) State.nativeUnits++;
            }
            State.AddEvent("孵化 " + actual + " 个攻击单位。");
            return true;
        }

        public static bool RepairAll()
        {
            int count = 0;
            foreach (var b in State.bases)
            {
                if (b.destroyed || b.hp >= b.maxHp * 0.99) continue;
                if (State.matter < 80) break;
                b.repairing = true;
                State.matter -= 40;
                b.hp = Math.Min(b.maxHp, b.hp + 100);
                count++;
            }
            if (count > 0) State.AddEvent(count + " 个基地开始修复。");
            else UI.Toast("没有需要修复的基地，或生物质不足");
            return count > 0;
        }

        public static bool UpgradeBase(HiveBase b, bool charge = true)
        {
            if (b == null || b.destroyed) return false;
            if (b.level >= 5 || b.level >= State.hiveLevel + 2) { UI.Toast("需要先研究巢都扩建"); return false; }
            double cost = 260 * b.level * b.level;
            if (charge && State.matter < cost) { UI.Toast("升级需要 " + cost + " 生物质"); return false; }
            if (charge) State.matter -= cost;
            b.level++;
            b.maxHp += 240;
            b.hp += 240;
            b.defense += 8;
            State.score += 100;
            return true;
        }

        public static bool ExpandHive()
        {
            if (!State.Has("hive_expansion")) { UI.Toast("需要研究：巢都扩建"); return false; }
            if (State.hiveLevel >= 5) { UI.Toast("巢都已达最高等级"); return false; }
            double cost = 1000 * State.hiveLevel;
            if (State.matter < cost || State.energy < cost * 0.5) { UI.Toast("扩建资源不足"); return false; }
            State.matter -= cost;
            State.energy -= cost * 0.5;
            State.hiveLevel++;
            State.maxHives = Math.Min(4, 1 + State.hiveLevel / 2);
            State.AddEvent("巢都扩建至 Lv." + State.hiveLevel + "，单位容量提升。");
            return true;
        }

        public static bool BuildRelay()
        {
            if (!State.Has("relay_network")) { UI.Toast("需要研究：中继网络"); return false; }
            if (State.relays >= State.relayCapacity) { UI.Toast("中继容量已满"); return false; }
            if (State.matter < 600 || State.energy < 300) { UI.Toast("中继站需要 600 生物质 / 300 能量"); return false; }
            State.matter -= 600; State.energy -= 300;
            State.relays++;
            State.AddEvent("新的中继站已进入轨道，跨星投送范围扩大。");
            return true;
        }

        public static bool BuildTinder()
        {
            if (!State.Has("fire_seed")) { UI.Toast("需要研究：火种"); return false; }
            if (State.tinders >= State.tinderCapacity) { UI.Toast("火种容量已满"); return false; }
            if (State.matter < 800 || State.energy < 500) { UI.Toast("火种需要 800 生物质 / 500 能量"); return false; }
            State.matter -= 800; State.energy -= 500;
            State.tinders++;
            State.AddEvent("一枚火种已装载。选择殖民地后可发射。");
            return true;
        }

        public static bool Attack(IcarusColony c, bool fireSeed)
        {
            if (c == null) { UI.Toast("请先选择目标殖民地"); return false; }
            if (c.stage <= 0) return false;
            if (fireSeed)
            {
                if (!State.Has("fire_seed")) { UI.Toast("尚未研究火种"); return false; }
                if (State.tinders <= 0) { UI.Toast("没有可用火种"); return false; }
                if (State.matter < 200) { UI.Toast("火种投射需要 200 生物质"); return false; }
                State.matter -= 200;
                State.tinders--;
                var fleet = new HiveFleet { id = Guid.NewGuid().ToString("N"), targetKey = c.key, units = 0, power = 250 + State.units, fireSeed = true };
                State.fleets.Add(fleet);
                State.AddEvent("火种已发射，目标：" + c.name);
                return true;
            }
            int count = Math.Min(24, State.units);
            if (count < 4) { UI.Toast("至少需要 4 个攻击单位"); return false; }
            if (State.matter < count * 8) { UI.Toast("出击补给不足"); return false; }
            State.matter -= count * 8;
            State.units -= count;
            State.fleets.Add(new HiveFleet
            {
                id = Guid.NewGuid().ToString("N"), targetKey = c.key, units = count,
                power = count * (State.Has("war_evolution") ? 3.2 : 2.3) * (1 + State.hiveLevel * 0.1)
            });
            State.AddEvent(count + " 个单位出击：" + c.name);
            return true;
        }

        private static void ResolveFleet(HiveFleet f)
        {
            var c = State.colonies.Find(x => x.key == f.targetKey);
            if (c == null) { f.resolved = true; return; }
            double attack = f.power * (0.85 + UnityEngine.Random.value * 0.3);
            double defense = c.DefensePower + c.stage * 10;
            if (f.fireSeed) attack *= 4.5;
            bool win = attack >= defense;
            if (win)
            {
                double damage = f.fireSeed ? 0.65 : 0.28;
                c.turrets = Math.Max(0, c.turrets - (int)Math.Ceiling(c.turrets * damage));
                c.fighters = Math.Max(0, c.fighters - (int)Math.Ceiling(c.fighters * damage));
                c.defense *= 1 - damage;
                c.stage = Math.Max(1, c.stage - (f.fireSeed && UnityEngine.Random.value < 0.45 ? 1 : 0));
                c.resources = Math.Max(0, c.resources - 500 * damage);
                c.sugar = Math.Max(0, c.sugar - 100 * damage);
                c.military = Math.Max(0, c.military - 80 * damage);
                State.icarusKilled += f.units > 0 ? Math.Max(1, (int)(defense / 10)) : c.turrets + 2;
                State.attacksWon++;
                State.data += 35 + c.stage * 12;
                State.matter += 180 + c.stage * 55;
                State.score += 200 * c.stage;
                State.AddEvent((f.fireSeed ? "火种命中" : "袭击胜利") + "：" + c.name + " 的防御被摧毁 " + Math.Round(damage * 100) + "%。");
                if (c.stage == 1 && c.turrets == 0 && c.fighters == 0 && c.defense < 1)
                {
                    c.resources = 0;
                    c.development = 0;
                    c.assemblers = Math.Max(1, c.assemblers / 2);
                    State.AddEvent(c.name + " 的殖民地生产陷入瘫痪。");
                }
            }
            else
            {
                State.attacksLost++;
                int losses = Math.Min(f.units, (int)Math.Ceiling(f.units * 0.7));
                State.unitsLost += losses;
                c.turrets = Math.Max(0, c.turrets - 1);
                c.threat = Math.Min(100, c.threat + 15);
                State.aiThreat += 2;
                State.AddEvent("进攻 " + c.name + " 失败，损失约 " + losses + " 个单位。");
            }
            f.resolved = true;
        }

        private static void CheckDefeat()
        {
            if (State.bases.Count == 0) return;
            bool any = false;
            foreach (var b in State.bases) if (!b.destroyed && b.hp > 0) any = true;
            if (!any && State.units <= 0 && GameMain.gameTick % 600 == 0)
            {
                // Soft defeat: the collective can regenerate from biomass, avoiding a hard lock
                // in a sandbox campaign. The score penalty makes the setback meaningful.
                State.units = 4;
                State.matter = Math.Max(State.matter, 300);
                State.bases[0].hp = 100;
                State.bases[0].destroyed = false;
                State.score = Math.Max(0, State.score * 0.8);
                State.AddEvent("巢脑从残余生物质中重生。");
            }
        }

        public static string StatusText()
        {
            if (State == null) return "正在连接巢脑…";
            return $"生物质 {State.matter:F0}   能量 {State.energy:F0}   数据 {State.data:F0}\n" +
                   $"单位 {State.units}/{State.UnitCapacity}   巢都 Lv.{State.hiveLevel}   阶段 T{State.Tier}   威胁 {State.aiThreat:F1}";
        }
    }
}
