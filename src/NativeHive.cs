using System;
using UnityEngine;

namespace DarkFogAscendant
{
    internal static class NativeHive
    {
        private static int _lastAttemptTick;
        private static int _createHiveAttemptTick = -10000;

        public static void TryCreateMissingHive(HiveState state)
        {
            if (GameMain.gameTick - _createHiveAttemptTick < 1200) return;
            if (GameAdapter.FindHive(state) != null) return;
            _createHiveAttemptTick = (int)GameMain.gameTick;
            try
            {
                var sector = GameMain.spaceSector;
                var star = GameAdapter.HomeStar(state);
                if (sector == null || star == null) return;
                var hive = sector.TryCreateNewHive(star);
                if (hive != null)
                {
                    state.hiveAstroId = hive.hiveAstroId;
                    state.nativeHiveKnown = true;
                    Log.Info("Created the sole native hive in home system, astro=" + hive.hiveAstroId);
                }
            }
            catch (Exception ex) { Log.Warn("Native hive creation unavailable; strategy hive remains active: " + ex.Message); }
        }

        public static void TryRealizeNextBase(HiveState state)
        {
            if (GameMain.gameTick - _lastAttemptTick < 300) return;
            _lastAttemptTick = (int)GameMain.gameTick;
            foreach (var b in state.bases)
            {
                if (b.nativeAttempted || b.destroyed) continue;
                var planet = GameAdapter.FindPlanet(b.planetId);
                if (planet == null || !planet.factoryLoaded || planet.factory == null) continue;
                b.nativeAttempted = true;
                try
                {
                    var hive = GameAdapter.FindHive(state);
                    var factory = planet.factory;
                    var ground = factory.enemySystem;
                    if (hive == null || ground == null) continue;
                    Vector3 pos = new Vector3((float)b.x, (float)b.y, (float)b.z);
                    if (pos.sqrMagnitude < 1) pos = GameAdapter.SurfacePosition(planet, state.galaxySeed, b.planetId, 3f);
                    Quaternion rot = Maths.SphericalRotation(pos, b.planetId * 37f);
                    VectorLF3 lpos = pos;
                    int enemyId = GameMain.spaceSector.CreateEnemyFinal(hive, 8116, hive.hiveAstroId, lpos, rot);
                    if (enemyId <= 0) continue;
                    ref var enemy = ref GameMain.spaceSector.enemyPool[enemyId];
                    int relayId = enemy.dfRelayId;
                    if (relayId <= 0 || relayId >= hive.relays.buffer.Length) continue;
                    var relay = hive.relays.buffer[relayId];
                    if (relay == null || relay.id != relayId) continue;
                    relay.targetAstroId = planet.astroId;
                    relay.targetLPos = pos;
                    relay.targetYaw = b.planetId * 37f;
                    relay.stage = 2;
                    relay.baseState = 1;
                    relay.baseTicks = 0;
                    relay.hive = hive;
                    relay.hiveAstroId = hive.hiveAstroId;
                    relay.RealizePlanetBase(GameMain.spaceSector);
                    if (relay.baseId > 0 && relay.baseId < ground.bases.buffer.Length)
                    {
                        var comp = ground.bases.buffer[relay.baseId];
                        if (comp != null)
                        {
                            b.nativeEnemyId = comp.enemyId;
                            b.nativeValid = comp.enemyId > 0;
                            b.relayOrdered = true;
                            Log.Info("Native ground base realized on planet " + planet.id + ", baseId=" + relay.baseId);
                        }
                    }
                }
                catch (Exception ex)
                {
                    Log.WarnOnce("native-base-" + b.planetId, "Native base realization unavailable on planet " + b.planetId + "; animated strategic bastion used. " + ex.Message);
                }
                return; // one expensive attempt per interval
            }
        }

        public static void RepairNative(HiveState state, HiveBase b, double amount)
        {
            if (!b.nativeValid) return;
            try
            {
                var planet = GameAdapter.FindPlanet(b.planetId);
                if (planet == null || !planet.factoryLoaded || planet.factory == null) return;
                var factory = planet.factory;
                if (b.nativeEnemyId <= 0 || b.nativeEnemyId >= factory.enemyPool.Length) return;
                ref var enemy = ref factory.enemyPool[b.nativeEnemyId];
                if (enemy.id != b.nativeEnemyId || enemy.combatStatId <= 0) return;
                ref var stat = ref factory.skillSystem.combatStats.buffer[enemy.combatStatId];
                if (stat.id == enemy.combatStatId && stat.hp > 0)
                    stat.hp = Math.Min(stat.hpMax, stat.hp + (int)amount);
            }
            catch { b.nativeValid = false; }
        }
    }
}
