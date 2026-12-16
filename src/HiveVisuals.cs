using System;
using System.Collections.Generic;
using UnityEngine;

namespace DarkFogAscendant
{
    /// <summary>
    /// Lightweight procedural surface markers. These are intentionally independent of the
    /// factory entity pool, so they cannot corrupt saves or collider/hash indexes.
    /// </summary>
    internal sealed class HiveVisuals : MonoBehaviour
    {
        private readonly Dictionary<int, PlanetVisual> _planets = new Dictionary<int, PlanetVisual>();
        private float _scanTimer;
        private Material _coreMat, _ringMat, _humanMat;

        private void Start()
        {
            _coreMat = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard") ?? Shader.Find("Diffuse"));
            _coreMat.color = new Color(0.08f, 0.42f, 0.31f, 0.88f);
            _coreMat.EnableKeyword("_EMISSION");
            _coreMat.SetColor("_EmissionColor", new Color(0.08f, 0.8f, 0.48f) * 1.8f);
            _ringMat = new Material(_coreMat);
            _ringMat.color = new Color(0.25f, 0.95f, 0.68f, 0.65f);
            _humanMat = new Material(_coreMat);
            _humanMat.color = new Color(0.95f, 0.58f, 0.16f, 0.8f);
        }

        private void Update()
        {
            _scanTimer += Time.unscaledDeltaTime;
            if (_scanTimer < 2f || HiveDirector.State == null || !GameAdapter.Ready) return;
            _scanTimer = 0;
            try
            {
                foreach (var b in HiveDirector.State.bases) EnsureBase(b);
                foreach (var c in HiveDirector.State.colonies) EnsureColony(c);
                Animate();
            }
            catch (Exception ex) { Log.Debug("Visual scan: " + ex.Message); }
        }

        private void EnsureBase(HiveBase b)
        {
            if (b == null) return;
            var planet = GameAdapter.FindPlanet(b.planetId);
            if (planet == null || !planet.loaded || planet.factoryModel == null) return;
            PlanetVisual pv;
            if (!_planets.TryGetValue(b.planetId, out pv) || pv.Root == null)
            {
                pv = new PlanetVisual();
                pv.Root = new GameObject("DFA-Surface-" + b.planetId);
                pv.Root.transform.SetParent(planet.factoryModel.transform, false);
                _planets[b.planetId] = pv;
            }
            if (pv.Bases.ContainsKey(b.key)) return;
            Vector3 pos = new Vector3((float)b.x, (float)b.y, (float)b.z);
            if (pos.sqrMagnitude < 10) pos = GameAdapter.SurfacePosition(planet, HiveDirector.State.galaxySeed, b.planetId + b.level, 4f);
            var root = new GameObject("HiveCore-" + b.key).transform;
            root.SetParent(pv.Root.transform, false);
            root.localPosition = pos;
            root.localRotation = Maths.SphericalRotation(pos, b.planetId * 31f);
            var core = CreatePrimitive(PrimitiveType.Sphere, "ChitinCore", root, new Vector3(0, 2.2f, 0), new Vector3(7.5f, 4.2f, 7.5f), _coreMat);
            var ring = CreateRing(root, 10.5f, 0.18f, _ringMat);
            ring.localPosition = new Vector3(0, 3.2f, 0);
            var crown = CreatePrimitive(PrimitiveType.Cylinder, "SpawnCrown", root, new Vector3(0, 7.2f, 0), new Vector3(2.2f, 2.8f, 2.2f), _ringMat);
            var drones = new Transform[5];
            for (int i = 0; i < drones.Length; i++)
            {
                var d = CreatePrimitive(PrimitiveType.Cube, "Drone", root, Vector3.zero, Vector3.one * 0.8f, _ringMat).transform;
                drones[i] = d;
            }
            pv.Bases[b.key] = new BaseVisual { Root = root, Core = core.transform, Ring = ring, Crown = crown.transform, Drones = drones, Phase = b.planetId * 0.7f };
        }

        private void EnsureColony(IcarusColony c)
        {
            if (c == null) return;
            var planet = GameAdapter.FindPlanet(c.planetId);
            if (planet == null || !planet.loaded || planet.factoryModel == null) return;
            PlanetVisual pv;
            if (!_planets.TryGetValue(c.planetId, out pv) || pv.Root == null)
            {
                pv = new PlanetVisual { Root = new GameObject("DFA-Surface-" + c.planetId) };
                pv.Root.transform.SetParent(planet.factoryModel.transform, false);
                _planets[c.planetId] = pv;
            }
            if (pv.Colonies.ContainsKey(c.key)) return;
            Vector3 pos = GameAdapter.SurfacePosition(planet, c.seed, 3, 10f);
            var root = new GameObject("IcarusBeacon-" + c.key).transform;
            root.SetParent(pv.Root.transform, false);
            root.localPosition = pos;
            root.localRotation = Maths.SphericalRotation(pos, c.planetId * 13f);
            var mast = CreatePrimitive(PrimitiveType.Cylinder, "FactorySpire", root, new Vector3(0, 8, 0), new Vector3(1.2f, 8, 1.2f), _humanMat);
            var tip = CreatePrimitive(PrimitiveType.Sphere, "WarningTip", root, new Vector3(0, 17, 0), Vector3.one * 2.2f, _humanMat);
            pv.Colonies[c.key] = new ColonyVisual { Root = root, Tip = tip.transform, Phase = c.planetId };
        }

        private void Animate()
        {
            float t = Time.time;
            foreach (var pair in _planets)
            {
                foreach (var bp in pair.Value.Bases.Values)
                {
                    if (bp.Root == null) continue;
                    float pulse = 1 + Mathf.Sin(t * 2.1f + bp.Phase) * 0.035f;
                    bp.Core.localScale = new Vector3(7.5f * pulse, 4.2f / pulse, 7.5f * pulse);
                    bp.Ring.Rotate(0, 32f * Time.deltaTime, 0, Space.Self);
                    bp.Crown.Rotate(0, -14f * Time.deltaTime, 0, Space.Self);
                    for (int i = 0; i < bp.Drones.Length; i++)
                    {
                        float a = t * 0.9f + i * Mathf.PI * 2f / bp.Drones.Length + bp.Phase;
                        bp.Drones[i].localPosition = new Vector3(Mathf.Cos(a) * 12f, 5f + Mathf.Sin(a * 2f) * 1.5f, Mathf.Sin(a) * 12f);
                        bp.Drones[i].rotation = Quaternion.LookRotation(new Vector3(-Mathf.Sin(a), 0.2f, Mathf.Cos(a)));
                    }
                }
                foreach (var cp in pair.Value.Colonies.Values)
                {
                    if (cp.Tip == null) continue;
                    cp.Tip.localScale = Vector3.one * (1.8f + Mathf.Sin(t * 4f + cp.Phase) * 0.5f);
                    cp.Tip.Rotate(0, 55f * Time.deltaTime, 0);
                }
            }
        }

        private static GameObject CreatePrimitive(PrimitiveType type, string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            var collider = go.GetComponent<Collider>();
            if (collider != null) Destroy(collider);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            var renderer = go.GetComponent<Renderer>();
            if (renderer != null) { renderer.sharedMaterial = mat; renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }
            return go;
        }

        private static Transform CreateRing(Transform parent, float radius, float thickness, Material mat)
        {
            var root = new GameObject("OrbitRing").transform;
            root.SetParent(parent, false);
            const int count = 24;
            for (int i = 0; i < count; i++)
            {
                float a = i / (float)count * Mathf.PI * 2;
                var segment = CreatePrimitive(PrimitiveType.Cube, "RingSegment", root,
                    new Vector3(Mathf.Cos(a) * radius, 0, Mathf.Sin(a) * radius),
                    new Vector3(radius * 0.28f, thickness, thickness), mat);
                segment.transform.localRotation = Quaternion.Euler(0, -a * Mathf.Rad2Deg + 90, 0);
            }
            return root;
        }

        private sealed class PlanetVisual
        {
            public GameObject Root;
            public readonly Dictionary<string, BaseVisual> Bases = new Dictionary<string, BaseVisual>();
            public readonly Dictionary<string, ColonyVisual> Colonies = new Dictionary<string, ColonyVisual>();
        }
        private sealed class BaseVisual
        {
            public Transform Root, Core, Ring, Crown;
            public Transform[] Drones;
            public float Phase;
        }
        private sealed class ColonyVisual { public Transform Root, Tip; public float Phase; }
    }
}
