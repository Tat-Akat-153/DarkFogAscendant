using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace DarkFogAscendant
{
    /// <summary>
    /// All direct game-object mutations are isolated here. A failed optional native
    /// visualization never disables the strategy simulation or the save data.
    /// </summary>
    internal static class GameAdapter
    {
        private static readonly Dictionary<string, int> ItemIds = new Dictionary<string, int>();
        private static bool _prototypeScanned;
        private static bool _nativeHiveWarningShown;
        public static int LastBuiltEntityId { get; private set; }
        private static PlanetFactory _captureFactory;
        private static int _capturedEntityId;

        static GameAdapter()
        {
            try
            {
                PlanetFactory.onFactoryBuildEntity += (factory, prebuildId, entityId) =>
                {
                    if (factory == _captureFactory) _capturedEntityId = entityId;
                };
            }
            catch { }
        }

        public static GameData Data => GameMain.data;
        public static bool Ready
        {
            get
            {
                try
                {
                    return GameMain.instance != null && GameMain.data != null && GameMain.mainPlayer != null
                        && GameMain.data.galaxy != null && GameMain.data.history != null;
                }
                catch { return false; }
            }
        }

        public static int Seed
        {
            get { try { return Data.gameDesc.galaxySeed; } catch { return 0; } }
        }

        public static string GameName
        {
            get { try { return string.IsNullOrEmpty(Data.gameName) ? "LastExit" : Data.gameName; } catch { return "LastExit"; } }
        }

        public static void ScanPrototypes()
        {
            if (_prototypeScanned) return;
            _prototypeScanned = true;
            try
            {
                var items = LDB.items;
                if (items == null || items.dataArray == null) return;
                var found = new Dictionary<string, List<ItemProto>>();
                for (int i = 0; i < items.dataArray.Length; i++)
                {
                    var p = items.dataArray[i];
                    if (p == null || p.prefabDesc == null) continue;
                    var d = p.prefabDesc;
                    string role = null;
                    if (d.isLab) role = "lab";
                    else if (d.gammaRayReceiver) role = "receiver";
                    else if (d.isStellarStation) role = "station";
                    else if (d.isStation) role = "station";
                    else if (d.veinMiner) role = "miner";
                    else if (d.oilMiner) role = "oil";
                    else if (d.isAssembler && d.assemblerRecipeType == ERecipeType.Assemble) role = "assembler";
                    else if (d.isAssembler && d.assemblerRecipeType == ERecipeType.Smelt) role = "smelter";
                    else if (d.isPowerGen) role = "power";
                    else if (d.isTurret) role = "turret";
                    if (role != null)
                    {
                        if (!found.TryGetValue(role, out var list)) { list = new List<ItemProto>(); found[role] = list; }
                        list.Add(p);
                    }
                }
                foreach (var pair in found)
                {
                    pair.Value.Sort((a, b) => a.ID.CompareTo(b.ID));
                    // Prefer Mk I for early AI, but retain every alternative for later tiers.
                    ItemIds[pair.Key] = pair.Value[0].ID;
                    for (int i = 0; i < pair.Value.Count; i++)
                    {
                        string key = pair.Key + "_" + i;
                        ItemIds[key] = pair.Value[i].ID;
                    }
                }
                // Stable fallbacks for current DSP versions and partially loaded databases.
                SetFallback("miner", 2301); SetFallback("smelter", 2302); SetFallback("assembler", 2303);
                SetFallback("lab", 2901); SetFallback("power", 2211); SetFallback("turret", 2201);
                SetFallback("receiver", 2208); SetFallback("station", 2103);
                Log.Info("Prototype scan: " + string.Join(", ", new List<string>(ItemIds.Keys).ToArray()));
            }
            catch (Exception ex) { Log.Warn("Prototype scan used fixed IDs: " + ex.Message); }
        }

        private static void SetFallback(string key, int id)
        {
            if (!ItemIds.ContainsKey(key)) ItemIds[key] = id;
        }

        public static int Item(string role, int tier = 0)
        {
            int id;
            if (tier > 0 && ItemIds.TryGetValue(role + "_" + Math.Min(tier, 3), out id)) return id;
            return ItemIds.TryGetValue(role, out id) ? id : 0;
        }

        public static string PlanetName(PlanetData p)
        {
            try { return p.displayName; } catch { return "Planet " + p.id; }
        }

        public static Vector3 SurfacePosition(PlanetData p, int seed, int slot, float ringRadius = 0f)
        {
            try
            {
                Vector3 center = p.birthPoint;
                if (center.sqrMagnitude < 0.01f) center = Vector3.up * p.realRadius;
                center = center.normalized;
                var rng = new System.Random(seed * 397 + slot * 911);
                Vector3 dir = center;
                float spread = ringRadius > 0.1f ? ringRadius : 4f + Mathf.Abs(slot % 16) * 2.5f;
                Vector3 tangent = Vector3.Cross(center, Mathf.Abs(center.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
                tangent = Quaternion.AngleAxis(slot * 61f + rng.Next(0, 20), center) * tangent;
                dir = (center + tangent * spread / Mathf.Max(50f, p.realRadius)).normalized;
                return SnapDirection(p, dir);
            }
            catch
            {
                return (Quaternion.Euler(17, slot * 73, 0) * Vector3.up) * (p.realRadius + 0.4f);
            }
        }

        private static Vector3 SnapDirection(PlanetData p, Vector3 dir)
        {
            try
            {
                if (p.aux != null)
                {
                    var snapped = p.aux.Snap(dir.normalized * p.realRadius, true);
                    if (snapped.sqrMagnitude > 1f) return snapped.normalized * (snapped.magnitude + 0.15f);
                }
            }
            catch { }
            return dir.normalized * (p.realRadius + 0.35f);
        }

        public static Vector3 SnapSurface(PlanetData p, Vector3 pos)
        {
            if (p == null) return pos;
            if (pos.sqrMagnitude < 100f) return SurfacePosition(p, p.id, 1, 4f);
            return SnapDirection(p, pos.normalized);
        }

        public static bool AreaClear(PlanetFactory factory, Vector3 pos, float radius = 13f)
        {
            try
            {
                if (factory == null) return false;
                var ids = new int[48];
                int cursor = 0;
                int count = factory.GetEntitiesInArea(pos, radius, ref ids, ref cursor, true);
                return count == 0;
            }
            catch { return true; }
        }

        public static int NearestVein(PlanetData planet, Vector3 pos, EVeinType type, out Vector3 veinPos)
        {
            veinPos = pos;
            try
            {
                var groups = planet.runtimeVeinGroups;
                if (groups == null) return 0;
                float best = float.MaxValue;
                int amount = 0;
                for (int i = 0; i < groups.Length; i++)
                {
                    var g = groups[i];
                    if (g.isNull || g.isEmpty || g.type != type) continue;
                    float d = Vector3.SqrMagnitude(g.pos - pos);
                    if (d < best) { best = d; veinPos = g.pos; amount = (int)Math.Min(int.MaxValue, g.amount); }
                }
                return amount;
            }
            catch { return 0; }
        }

        public static EVeinType BestOre(PlanetData planet)
        {
            var priority = new[] { EVeinType.Iron, EVeinType.Copper, EVeinType.Silicium, EVeinType.Stone, EVeinType.Coal, EVeinType.Titanium };
            for (int i = 0; i < priority.Length; i++)
            {
                Vector3 ignored;
                if (NearestVein(planet, planet.birthPoint, priority[i], out ignored) > 0) return priority[i];
            }
            return EVeinType.Iron;
        }

        /// <summary>Creates a real completed building when the public game path permits it.</summary>
        public static bool TryBuild(PlanetData planet, int protoId, Vector3 pos, int recipeId = 0, bool flattenTerrain = false)
        {
            if (planet == null || protoId <= 0 || !planet.factoryLoaded || planet.factory == null) return false;
            var factory = planet.factory;
            int itemsBefore = -1;
            try
            {
                var proto = LDB.items.Select(protoId);
                if (proto == null || proto.prefabDesc == null) return false;
                pos = SnapSurface(planet, pos);
                if (!AreaClear(factory, pos, 7f)) return false;
                var rot = Maths.SphericalRotation(pos, UnityEngine.Random.Range(0f, 360f));
                var pre = new PrebuildData
                {
                    protoId = (short)protoId,
                    modelIndex = (short)proto.ModelIndex,
                    pos = pos,
                    rot = rot,
                    pos2 = pos,
                    rot2 = rot,
                    tilt = 0f,
                    itemRequired = 1,
                    grade = proto.Grade,
                    builderValue = 1f
                };
                LastBuiltEntityId = 0;
                int remainInc;
                itemsBefore = GameMain.mainPlayer.package.GetItemCount(protoId);
                int supplied = GameMain.mainPlayer.package.AddItem(protoId, 1, 0, out remainInc);
                if (supplied < 1)
                {
                    Log.WarnOnce("ai-item-" + protoId, "Could not stage AI building item " + protoId + "; strategic construction used.");
                    return false;
                }
                int id = factory.AddPrebuildDataWithComponents(pre);
                if (id <= 0)
                {
                    GameMain.mainPlayer.package.AddItem(protoId, 1, 0, out remainInc);
                    return false;
                }
                _captureFactory = factory;
                _capturedEntityId = 0;
                factory.BuildFinally(GameMain.mainPlayer, id, true, flattenTerrain);
                _captureFactory = null;
                LastBuiltEntityId = _capturedEntityId > 0 ? _capturedEntityId : FindCompletedEntity(factory, protoId, pos);
                if (LastBuiltEntityId > 0) ConfigureNewBuilding(factory, LastBuiltEntityId, recipeId);
                bool completed = LastBuiltEntityId > 0 || factory.prebuildPool[id].id == 0;
                ReconcileStagedItem(protoId, itemsBefore, !completed);
                return completed;
            }
            catch (Exception ex)
            {
                if (itemsBefore >= 0) { try { ReconcileStagedItem(protoId, itemsBefore, true); } catch { } }
                Log.Debug("Build fallback " + protoId + ": " + ex.Message);
                return false;
            }
        }

        private static void ReconcileStagedItem(int protoId, int before, bool refundIfConsumed)
        {
            var package = GameMain.mainPlayer.package;
            int after = package.GetItemCount(protoId);
            if (after > before)
            {
                // BuildFinally normally consumes the staged item. If this version does not,
                // remove exactly the one item we added instead of leaving it in the inventory.
                int inc;
                package.TakeItem(protoId, Math.Min(1, after - before), out inc);
            }
            else if (refundIfConsumed && after < before)
            {
                int inc;
                package.AddItem(protoId, 1, 0, out inc);
            }
        }

        private static int FindCompletedEntity(PlanetFactory factory, int protoId, Vector3 pos)
        {
            try
            {
                int best = 0;
                float bestDistance = 25f;
                for (int i = 1; i < factory.entityCursor; i++)
                {
                    ref var e = ref factory.entityPool[i];
                    if (e.id != i || e.protoId != protoId) continue;
                    float d = Vector3.Distance(e.pos, pos);
                    if (d < bestDistance) { bestDistance = d; best = i; }
                }
                return best;
            }
            catch { return 0; }
        }

        private static void ConfigureNewBuilding(PlanetFactory factory, int entityId, int recipeId)
        {
            if (recipeId <= 0) return;
            try
            {
                ref var e = ref factory.entityPool[entityId];
                var proto = LDB.items.Select(e.protoId);
                if (proto != null && proto.prefabDesc != null && proto.prefabDesc.isLab && e.labId > 0)
                {
                    ref var lab = ref factory.factorySystem.labPool[e.labId];
                    if (lab.id == e.labId) lab.SetFunction(false, recipeId, 0, factory.entitySignPool);
                }
                else if (e.assemblerId > 0)
                {
                    ref var a = ref factory.factorySystem.assemblerPool[e.assemblerId];
                    if (a.id == e.assemblerId) a.SetRecipe(recipeId, factory.entitySignPool);
                }
            }
            catch (Exception ex) { Log.Debug("Configure building recipe: " + ex.Message); }
        }

        public static int FindRecipe(int resultItemId, ERecipeType type = ERecipeType.Assemble)
        {
            try
            {
                var recipes = LDB.recipes.dataArray;
                if (recipes == null) return 0;
                for (int i = 0; i < recipes.Length; i++)
                {
                    var r = recipes[i];
                    if (r == null || r.Type != type || r.Results == null) continue;
                    for (int j = 0; j < r.Results.Length; j++) if (r.Results[j] == resultItemId) return r.ID;
                }
                for (int i = 0; i < recipes.Length; i++)
                {
                    var r = recipes[i];
                    if (r == null || r.Results == null) continue;
                    for (int j = 0; j < r.Results.Length; j++) if (r.Results[j] == resultItemId) return r.ID;
                }
            }
            catch { }
            return 0;
        }

        public static bool TryCreateNativeUnit(HiveState state, int protoId, out int enemyId)
        {
            enemyId = 0;
            try
            {
                var sector = GameMain.spaceSector;
                var hive = FindHive(state);
                if (sector == null || hive == null) return false;
                int astroId = hive.hiveAstroId;
                var planet = FindPlanetByAstro(astroId);
                Vector3 pos = planet != null ? SurfacePosition(planet, state.galaxySeed, state.units, 4f) : Vector3.zero;
                Quaternion rot = planet != null ? Maths.SphericalRotation(pos, 0) : Quaternion.identity;
                VectorLF3 local = pos;
                enemyId = sector.CreateEnemyFinal(hive, protoId, astroId, local, rot);
                return enemyId > 0;
            }
            catch (Exception ex)
            {
                if (!_nativeHiveWarningShown)
                {
                    _nativeHiveWarningShown = true;
                    Log.Warn("Native enemy visual creation unavailable; using persistent hive simulation. " + ex.Message);
                }
                return false;
            }
        }

        public static EnemyDFHiveSystem FindHive(HiveState state)
        {
            try
            {
                var sector = GameMain.spaceSector;
                if (sector == null) return null;
                if (state != null && state.hiveAstroId > 0)
                {
                    var h = sector.GetHiveByAstroId(state.hiveAstroId);
                    if (h != null) return h;
                }
                var hives = sector.dfHives;
                if (hives != null)
                {
                    for (int i = 0; i < hives.Length; i++) if (hives[i] != null && hives[i].isAlive) return hives[i];
                    for (int i = 0; i < hives.Length; i++) if (hives[i] != null && !hives[i].isEmpty) return hives[i];
                }
                var byAstro = sector.dfHivesByAstro;
                if (byAstro != null) for (int i = 0; i < byAstro.Length; i++) if (byAstro[i] != null) return byAstro[i];
            }
            catch { }
            return null;
        }

        public static PlanetData FindPlanet(int planetId)
        {
            try
            {
                var stars = Data.galaxy.stars;
                for (int s = 0; s < stars.Length; s++)
                {
                    var planets = stars[s].planets;
                    if (planets == null) continue;
                    for (int p = 0; p < planets.Length; p++) if (planets[p] != null && planets[p].id == planetId) return planets[p];
                }
            }
            catch { }
            return null;
        }

        public static PlanetData FindPlanetByAstro(int astroId)
        {
            try
            {
                var stars = Data.galaxy.stars;
                for (int s = 0; s < stars.Length; s++)
                {
                    var planets = stars[s].planets;
                    if (planets == null) continue;
                    for (int p = 0; p < planets.Length; p++)
                        if (planets[p] != null && planets[p].astroId == astroId) return planets[p];
                }
            }
            catch { }
            return null;
        }

        public static StarData HomeStar(HiveState state)
        {
            try
            {
                if (state.homeStarIndex >= 0 && state.homeStarIndex < Data.galaxy.stars.Length) return Data.galaxy.stars[state.homeStarIndex];
                if (Data.localStar != null) return Data.localStar;
                if (GameMain.mainPlayer.planetData != null) return GameMain.mainPlayer.planetData.star;
            }
            catch { }
            return Data.galaxy.stars[0];
        }

        public static void SetAggressive(bool hostile)
        {
            try
            {
                var settings = Data.gameDesc.combatSettings;
                settings.aggressiveness = hostile ? 3f : 0f;
                Data.gameDesc.combatSettings = settings;
                if (Data.history != null) Data.history.combatSettings = settings;
            }
            catch { }
        }
    }
}
