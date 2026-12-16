using System;
using System.Collections.Generic;
using UnityEngine;

namespace DarkFogAscendant
{
    internal static class IcarusAI
    {
        private static readonly int[] MatrixItems = { 1202, 1203, 1204, 1205, 1206 };
        private static int _matrixItem;
        private static int _militaryItem;

        public static void Plan(HiveState state)
        {
            ResolveRecipeIds();
            foreach (var c in state.colonies)
            {
              try
              {
                if (c == null || c.resources < 80) continue;
                c.buildAttempts++;
                string role = ChooseRole(c);
                if (role == null) continue;
                int cost = Cost(role, c.stage);
                if (c.resources < cost) continue;

                var planet = GameAdapter.FindPlanet(c.planetId);
                bool loaded = planet != null && planet.factoryLoaded && planet.factory != null;
                bool real = false;
                if (loaded) real = TryConstruct(state, c, planet, role);
                if (real || !loaded || c.buildFailures % 3 == 2)
                {
                    c.resources -= cost;
                    if (real) c.resources -= cost / 2;
                    ApplyPlan(c, role);
                    c.lastBuildTick = (int)GameMain.gameTick;
                    if (Plugin.Settings.VerboseLogging.Value)
                        Log.Info("Icarus " + c.name + " expanded " + role + (real ? " (native entity)" : " (offline/strategy)"));
                }
                else c.buildFailures++;

                if (loaded) OperateRealFactory(state, c, planet.factory);
              }
              catch (Exception ex)
              {
                  if (c != null) c.buildFailures++;
                  Log.WarnOnce("icarus-colony-" + (c == null ? "null" : c.key), "Icarus colony planning recovered: " + ex.Message);
              }
            }
        }

        private static void ResolveRecipeIds()
        {
            if (_matrixItem == 0)
            {
                for (int i = 0; i < MatrixItems.Length; i++)
                {
                    if (GameAdapter.FindRecipe(MatrixItems[i]) > 0) { _matrixItem = MatrixItems[i]; break; }
                }
                if (_matrixItem == 0) _matrixItem = 1202;
            }
            if (_militaryItem == 0)
            {
                int[] candidates = { 5001, 5002, 1601, 1602, 1101, 1001 };
                for (int i = 0; i < candidates.Length; i++)
                {
                    if (GameAdapter.FindRecipe(candidates[i]) > 0) { _militaryItem = candidates[i]; break; }
                }
                if (_militaryItem == 0) _militaryItem = 1601;
            }
        }

        private static string ChooseRole(IcarusColony c)
        {
            if (c.power < c.miners + c.smelters + c.assemblers + c.labs) return "power";
            if (c.miners < 2 + c.stage) return "miner";
            if (c.smelters < c.miners * 2 && c.smelters < 4 + c.stage * 2) return "smelter";
            if (c.assemblers < 1 + c.stage && c.smelters >= c.miners) return "assembler";
            if (c.labs < 1 + c.stage / 2 && c.assemblers > 0) return "lab";
            if (c.turrets < 1 + c.stage * 2 && c.threat > 8 + c.turrets * 3) return "turret";
            if (c.stage >= 3 && c.fighters < c.stage * 3) return "military";
            if (c.stage >= 4 && c.stations < c.stage / 2) return "station";
            if (c.stage >= 3 && HiveDirector.State != null && HiveDirector.State.dysonNodes > 0 && c.receivers < c.stage) return "receiver";
            if (c.smelters < 3 + c.stage * 2) return "smelter";
            if (c.assemblers < 2 + c.stage * 2) return "assembler";
            if (c.turrets < 2 + c.stage) return "turret";
            return null;
        }

        private static int Cost(string role, int stage)
        {
            switch (role)
            {
                case "miner": return 110;
                case "smelter": return 100;
                case "assembler": return 150;
                case "lab": return 220;
                case "power": return 90;
                case "turret": return 180;
                case "military": return 170;
                case "station": return 420;
                case "receiver": return 500;
                default: return 200;
            }
        }

        private static void ApplyPlan(IcarusColony c, string role)
        {
            switch (role)
            {
                case "miner": c.miners++; break;
                case "smelter": c.smelters++; break;
                case "assembler": c.assemblers++; break;
                case "lab": c.labs++; break;
                case "power": c.power++; break;
                case "turret": c.turrets++; c.defense += 8; break;
                case "military": c.fighters += 2; c.military += 10; break;
                case "station": c.stations++; break;
                case "receiver": c.receivers++; break;
            }
            c.development += 4;
        }

        private static bool TryConstruct(HiveState state, IcarusColony c, PlanetData planet, string role)
        {
            try
            {
                int tier = Math.Min(3, c.stage / 2);
                int proto = GameAdapter.Item(role == "military" ? "assembler" : role, tier);
                if (proto <= 0) return false;
                Vector3 pos = GameAdapter.SurfacePosition(planet, c.seed, c.miners + c.smelters + c.assemblers + c.turrets, 2f + (c.buildAttempts % 8) * 2f);
                if (role == "miner")
                {
                    var ore = GameAdapter.BestOre(planet);
                    Vector3 vein;
                    if (GameAdapter.NearestVein(planet, planet.birthPoint, ore, out vein) > 0) pos = vein;
                }
                int recipe = 0;
                int result = 0;
                if (role == "assembler" || role == "military" || role == "lab")
                {
                    bool military = role == "military";
                    result = military ? _militaryItem : _matrixItem;
                    recipe = GameAdapter.FindRecipe(result, role == "lab" ? ERecipeType.Research : ERecipeType.Assemble);
                    if (recipe == 0 && military)
                    {
                        int[] militaryResults = { 1601, 1602, 1603, 5001, 5002 };
                        for (int m = 0; m < militaryResults.Length && recipe == 0; m++)
                        {
                            result = militaryResults[m];
                            recipe = GameAdapter.FindRecipe(result, ERecipeType.Assemble);
                        }
                    }
                    if (recipe == 0) recipe = GameAdapter.FindRecipe(result, ERecipeType.None);
                }
                else if (role == "smelter")
                {
                    int[] bars = { 1101, 1102, 1103, 1104, 1105, 1106 };
                    for (int i = 0; i < bars.Length && recipe == 0; i++) recipe = GameAdapter.FindRecipe(bars[i], ERecipeType.Smelt);
                    result = 1101;
                }
                bool built = false;
                for (int attempt = 0; attempt < 4 && !built; attempt++)
                {
                    Vector3 candidate = attempt == 0 ? pos : GameAdapter.SurfacePosition(planet, c.seed, c.buildAttempts * 5 + attempt, 6f + attempt * 5f);
                    built = GameAdapter.TryBuild(planet, proto, candidate, recipe);
                }
                if (!built) return false;
                int entityId = GameAdapter.LastBuiltEntityId;
                c.nativeEntities++;
                if (entityId > 0)
                {
                    c.buildings.Add(new ColonyBuilding { entityId = entityId, role = role, recipeId = recipe, resultItemId = result });
                    if (c.buildings.Count > 160) c.buildings.RemoveAt(0);
                }
                return true;
            }
            catch (Exception ex)
            {
                Log.Debug("Icarus construction failed: " + ex.Message);
                return false;
            }
        }

        private static void OperateRealFactory(HiveState state, IcarusColony c, PlanetFactory factory)
        {
            if (c.buildings == null || c.buildings.Count == 0) return;
            for (int i = c.buildings.Count - 1; i >= 0; i--)
            {
                var b = c.buildings[i];
                if (b.entityId <= 0 || b.entityId >= factory.entityPool.Length) { c.buildings.RemoveAt(i); continue; }
                ref var e = ref factory.entityPool[b.entityId];
                if (e.id != b.entityId) { c.buildings.RemoveAt(i); continue; }
                if (b.role == "lab" && e.labId > 0)
                {
                    ref var lab = ref factory.factorySystem.labPool[e.labId];
                    if (lab.id != e.labId) continue;
                    if (b.recipeId > 0 && (!lab.researchMode || lab.recipeId != b.recipeId))
                        lab.SetFunction(false, b.recipeId, 0, factory.entitySignPool);
                    if (lab.served != null)
                    {
                        var labRecipe = LDB.recipes.Select(b.recipeId);
                        if (labRecipe != null && labRecipe.Items != null)
                        {
                            for (int k = 0; k < labRecipe.Items.Length && k < lab.served.Length; k++)
                            {
                                if (lab.served[k] < 10 && c.resources > 5) { lab.served[k] += 5; c.resources -= 1.25; }
                            }
                        }
                    }
                    if (lab.produced != null)
                    {
                        for (int k = 0; k < lab.produced.Length; k++)
                        {
                            if (lab.produced[k] > 0)
                            {
                                c.sugar += lab.produced[k];
                                lab.produced[k] = 0;
                            }
                        }
                    }
                    continue;
                }
                if (b.role != "assembler" && b.role != "military" && b.role != "smelter") continue;
                if (e.assemblerId <= 0) continue;
                ref var a = ref factory.factorySystem.assemblerPool[e.assemblerId];
                if (a.id != e.assemblerId) continue;
                try
                {
                    if (b.recipeId > 0 && a.recipeId != b.recipeId) a.SetRecipe(b.recipeId, factory.entitySignPool);
                    var recipe = LDB.recipes.Select(b.recipeId);
                    if (recipe != null && recipe.Items != null && a.served != null)
                    {
                        for (int k = 0; k < recipe.Items.Length && k < a.served.Length; k++)
                        {
                            int need = Math.Min(20, recipe.ItemCounts[k] * 3);
                            if (a.served[k] < need && c.resources >= need * 0.25)
                            {
                                a.served[k] += need;
                                c.resources -= need * 0.25;
                            }
                        }
                    }
                    if (a.produced != null)
                    {
                        for (int k = 0; k < a.produced.Length; k++)
                        {
                            int count = a.produced[k];
                            if (count <= 0) continue;
                            bool matrix = b.resultItemId == _matrixItem || Array.IndexOf(MatrixItems, b.resultItemId) >= 0;
                            if (matrix) c.sugar += count;
                            else c.military += count;
                            a.produced[k] = 0;
                        }
                    }
                }
                catch (Exception ex) { Log.Debug("Icarus recipe operation: " + ex.Message); }
            }
        }

        public static void LaunchCounterattack(HiveState state, IcarusColony c)
        {
            if (state.bases.Count == 0) return;
            HiveBase target = null;
            double lowest = double.MaxValue;
            for (int i = 0; i < state.bases.Count; i++)
            {
                var b = state.bases[i];
                if (b.destroyed || b.hp <= 0) continue;
                double score = b.hp + UnityEngine.Random.value * 500;
                if (score < lowest) { lowest = score; target = b; }
            }
            if (target == null) return;
            double attack = 35 + c.stage * 24 + c.fighters * 5 + c.ships * 14 + c.military * 0.03;
            double defense = state.DefensePower * (0.8 + UnityEngine.Random.value * 0.4);
            double ratio = attack / Math.Max(20, defense);
            if (ratio > 0.85)
            {
                double damage = Math.Min(target.hp, attack * 1.8 / Math.Max(1, target.level));
                target.hp -= damage;
                target.repairing = true;
                state.aiThreat += 2 + c.stage;
                state.AddEvent("警报：" + c.name + " 的舰队攻击 " + target.name + "，造成 " + damage.ToString("F0") + " 伤害。");
                if (target.hp <= 0)
                {
                    target.destroyed = true;
                    state.AddEvent(target.name + " 被伊卡洛斯摧毁；可消耗生物质重建。");
                }
            }
            else
            {
                state.unitsLost += Math.Min(state.units, (int)(c.fighters * 0.2));
                c.fighters = Math.Max(0, c.fighters - 1);
                state.AddEvent(target.name + " 击退了来自 " + c.name + " 的反击。");
            }
        }

        public static void RebuildBase(HiveState state, HiveBase b)
        {
            if (b == null || !b.destroyed) return;
            if (state.matter < 500 || state.energy < 200) { UI.Toast("重建需要 500 生物质 / 200 能量"); return; }
            state.matter -= 500; state.energy -= 200;
            b.destroyed = false;
            b.hp = b.maxHp * 0.5;
            b.repairing = true;
            state.AddEvent(b.name + " 的巢体重新凝聚。");
        }
    }
}
