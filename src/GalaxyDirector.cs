using System;
using System.Collections.Generic;
using UnityEngine;

namespace DarkFogAscendant
{
    internal static class GalaxyDirector
    {
        public static void Initialize(HiveState state, bool force)
        {
            if (state == null) return;
            var data = GameAdapter.Data;
            var galaxy = data.galaxy;
            var home = GameAdapter.HomeStar(state);
            state.homeStarIndex = home.index;
            if (state.homePlanetId <= 0 && GameMain.mainPlayer.planetData != null)
                state.homePlanetId = GameMain.mainPlayer.planetData.id;

            if (force || state.bases.Count == 0)
            {
                state.bases.Clear();
                var candidates = new List<PlanetData>();
                for (int i = 0; i < home.planets.Length; i++)
                {
                    var p = home.planets[i];
                    if (p == null || p.type == EPlanetType.Gas) continue;
                    candidates.Add(p);
                }
                candidates.Sort((a, b) =>
                {
                    int ab = a.id == state.homePlanetId ? 0 : 1;
                    int bb = b.id == state.homePlanetId ? 0 : 1;
                    if (ab != bb) return ab.CompareTo(bb);
                    return a.index.CompareTo(b.index);
                });
                for (int i = 0; i < candidates.Count && state.bases.Count < 3; i++)
                {
                    var p = candidates[i];
                    state.bases.Add(new HiveBase
                    {
                        key = "base-" + p.id,
                        planetId = p.id,
                        starIndex = home.index,
                        astroId = p.astroId,
                        name = i == 0 ? "巢核 / Primary hive" : "地面基地 / Ground base " + i,
                        level = 1,
                        hp = 600 + i * 100,
                        maxHp = 600 + i * 100,
                        defense = 12 + i * 4,
                        x = p.birthPoint.x, y = p.birthPoint.y, z = p.birthPoint.z,
                        lastSeenTick = (int)GameMain.gameTick
                    });
                }
                // A weird modded star can expose fewer than three planets. Duplicate strategic
                // bastions only as a last resort so the requested opening still has three fronts.
                int fallback = 0;
                while (state.bases.Count < 3 && candidates.Count > 0)
                {
                    var p = candidates[fallback % candidates.Count];
                    state.bases.Add(new HiveBase
                    {
                        key = "base-extra-" + state.bases.Count,
                        planetId = p.id, starIndex = home.index, astroId = p.astroId,
                        name = "强化巢堡 / Bastion " + (state.bases.Count + 1),
                        level = 1, hp = 650, maxHp = 650, defense = 18,
                        x = p.birthPoint.x + (fallback + 1) * 4f,
                        y = p.birthPoint.y, z = p.birthPoint.z
                    });
                    fallback++;
                    if (fallback > 20) break;
                }
            }

            if (force || state.colonies.Count == 0)
            {
                state.colonies.Clear();
                var all = new List<PlanetData>();
                var stars = galaxy.stars;
                for (int s = 0; s < stars.Length; s++)
                {
                    if (stars[s] == null || stars[s].planets == null) continue;
                    for (int p = 0; p < stars[s].planets.Length; p++)
                    {
                        var planet = stars[s].planets[p];
                        if (planet == null || planet.type == EPlanetType.Gas) continue;
                        if (planet.star == home && state.FindBase(planet.id) != null) continue;
                        all.Add(planet);
                    }
                }
                var rng = new System.Random(state.galaxySeed ^ 0x1C4F0A);
                // Fisher-Yates gives a uniform selection rather than always picking the same nearest stars.
                for (int i = all.Count - 1; i > 0; i--)
                {
                    int j = rng.Next(i + 1);
                    var tmp = all[i]; all[i] = all[j]; all[j] = tmp;
                }
                int target = UnityEngine.Random.Range(Plugin.Settings.ColonyMin, Plugin.Settings.ColonyMax + 1);
                target = Math.Min(target, all.Count);
                for (int i = 0; i < target; i++)
                {
                    var p = all[i];
                    var colony = new IcarusColony
                    {
                        key = "icarus-" + p.id,
                        planetId = p.id,
                        starIndex = p.star.index,
                        name = GameAdapter.PlanetName(p),
                        seed = state.galaxySeed + p.id * 31,
                        stage = 1,
                        miners = 2,
                        assemblers = 1,
                        labs = 1,
                        power = 2,
                        turrets = 1,
                        resources = 900 + rng.Next(0, 500),
                        x = p.birthPoint.x, y = p.birthPoint.y, z = p.birthPoint.z
                    };
                    var ore = GameAdapter.BestOre(p);
                    colony.resources += ore == EVeinType.Iron ? 300 : 100;
                    state.colonies.Add(colony);
                }
                state.AddEvent("已侦测 " + state.colonies.Count + " 个伊卡洛斯自动化殖民地。");
            }

            EnsureSingleHive(state);
            state.initialized = true;
            state.AddEvent("巢意识已唤醒。三坐地面基地上线。");
            Log.Info("Galaxy initialized: " + state.bases.Count + " hive bases, " + state.colonies.Count + " Icarus colonies, home star " + state.homeStarIndex);
        }

        public static void EnsureSingleHive(HiveState state)
        {
            try
            {
                var sector = GameMain.spaceSector;
                if (sector == null) return;
                EnemyDFHiveSystem keep = GameAdapter.FindHive(state);
                if (keep == null) return;
                state.hiveAstroId = keep.hiveAstroId;
                state.nativeHiveKnown = true;
                var hives = sector.dfHives;
                if (hives == null) return;
                for (int i = 0; i < hives.Length; i++)
                {
                    var h = hives[i];
                    if (h == null || h == keep) continue;
                    // Expansion technology permits extra hives, but the opening guarantee remains one.
                    if (state.hiveLevel > 1 && state.Has("hive_expansion") && i < state.maxHives) continue;
                    if (h.isAlive || h.hasAnyStructureOrUnit) sector.RemoveHive(h);
                }
                state.hiveAstroId = keep.hiveAstroId;
            }
            catch (Exception ex) { Log.Debug("Hive calibration: " + ex.Message); }
        }

        public static void TickNative(HiveState state)
        {
            if (GameMain.gameTick % 600 != 0) return;
            EnsureSingleHive(state);
            var hive = GameAdapter.FindHive(state);
            if (hive != null)
            {
                state.hiveAstroId = hive.hiveAstroId;
                state.nativeHiveKnown = true;
                state.relays = Math.Max(state.relays, hive.relayCount);
                state.tinders = Math.Max(state.tinders, hive.tinderCount);
                state.nativeUnits = hive.currentReadyLancerCount;
            }
            foreach (var b in state.bases)
            {
                var p = GameAdapter.FindPlanet(b.planetId);
                if (p == null || !p.factoryLoaded || p.factory == null || p.factory.enemySystem == null) continue;
                b.lastSeenTick = (int)GameMain.gameTick;
                try
                {
                    var pool = p.factory.enemySystem.bases;
                    if (b.nativeEnemyId > 0 && b.nativeEnemyId < p.factory.enemyPool.Length)
                    {
                        ref var e = ref p.factory.enemyPool[b.nativeEnemyId];
                        b.nativeValid = e.id == b.nativeEnemyId;
                        if (b.nativeValid && e.dfGBaseId > 0 && e.dfGBaseId < pool.cursor)
                        {
                            var comp = pool.buffer[e.dfGBaseId];
                            if (comp != null && comp.id == e.dfGBaseId)
                            {
                                b.hp = Math.Max(b.hp, b.hp);
                                b.level = Math.Max(b.level, 1);
                            }
                        }
                    }
                }
                catch { b.nativeValid = false; }
            }
        }
    }
}
