using System;
using System.Collections.Generic;
using UnityEngine;

namespace DarkFogAscendant
{
    internal static class DysonDirector
    {
        private const int NodeProto = 1;
        private const int FrameProto = 2;
        private const int ShellProto = 3;
        private static float _timer;
        private static int _stageCursor;
        private static DysonSphereLayer _layer;

        public static void ResetSession()
        {
            _layer = null;
            _timer = 0;
            _stageCursor = 0;
        }

        public static bool Start(HiveState state)
        {
            if (!state.Has("dyson_program")) { UI.Toast("需要研究：戴森巢脑"); return false; }
            if (state.dysonRequested && state.dysonStage > 0) { UI.Toast("戴森工程已经启动"); return false; }
            if (state.matter < 5000 || state.energy < 3000) { UI.Toast("首期工程需要 5000 生物质 / 3000 能量"); return false; }
            state.matter -= 5000;
            state.energy -= 3000;
            state.dysonRequested = true;
            state.dysonStage = 1;
            _stageCursor = 0;
            try
            {
                var sphere = GetOrCreateSphere(state);
                if (sphere != null) EnsureLayer(state, sphere);
            }
            catch (Exception ex) { Log.Warn("Dyson sphere native initialization deferred: " + ex.Message); }
            state.AddEvent("戴森巢脑工程启动：以母星巢都为基站。");
            return true;
        }

        private static DysonSphere GetOrCreateSphere(HiveState state)
        {
            var data = GameAdapter.Data;
            var star = GameAdapter.HomeStar(state);
            if (data.dysonSpheres == null || data.dysonSpheres.Length <= star.index)
                Array.Resize(ref data.dysonSpheres, star.index + 1);
            var sphere = data.dysonSpheres[star.index];
            if (sphere == null)
            {
                var planet = GameAdapter.FindPlanet(state.homePlanetId);
                if (planet != null && planet.factoryLoaded && planet.factory != null)
                    sphere = planet.factory.CheckOrCreateDysonSphere();
            }
            if (sphere == null)
            {
                sphere = new DysonSphere();
                sphere.Init(data, star);
                data.dysonSpheres[star.index] = sphere;
            }
            return sphere;
        }

        private static void EnsureLayer(HiveState state, DysonSphere sphere)
        {
            if (_layer != null && _layer.dysonSphere == sphere) return;
            if (sphere.layersSorted != null)
            {
                for (int i = 0; i < sphere.layersSorted.Length; i++)
                    if (sphere.layersSorted[i] != null) { _layer = sphere.layersSorted[i]; return; }
            }
            float radius = sphere.defOrbitRadius;
            if (radius <= 0) radius = Mathf.Max(4000f, GameAdapter.HomeStar(state).radius * 12f);
            radius = Mathf.Clamp(radius, Mathf.Max(1200f, sphere.minOrbitRadius), sphere.maxOrbitRadius > 0 ? sphere.maxOrbitRadius : radius * 2f);
            _layer = sphere.AddLayer(radius, Quaternion.Euler(24f, 35f, 12f), 0.015f);
            state.dysonStage = Math.Max(1, state.dysonStage);
        }

        public static void Tick(HiveState state)
        {
            if (state == null || !state.dysonRequested || state.dysonStage <= 0) return;
            try
            {
                var sphere = GetOrCreateSphere(state);
                if (sphere == null) return;
                EnsureLayer(state, sphere);
                if (_layer == null) return;
                state.dysonNodes = CountValid(_layer.nodePool, _layer.nodeCursor);
                state.dysonFrames = CountValid(_layer.framePool, _layer.frameCursor);
                state.dysonShells = CountValid(_layer.shellPool, _layer.shellCursor);
                state.dysonGrossEnergy = Math.Max(0, sphere.energyGenOriginalCurrentTick);
                state.dysonEnergy = state.dysonGrossEnergy * (state.Has("energy_leech") ? 1.25 : 1.0);
                state.receiversSighted = 0;
                foreach (var c in state.colonies) state.receiversSighted += c.receivers;
            }
            catch (Exception ex) { Log.Debug("Dyson status: " + ex.Message); }
        }

        private static int CountValid<T>(T[] pool, int cursor) where T : class
        {
            int n = 0;
            if (pool == null) return 0;
            for (int i = 1; i < cursor && i < pool.Length; i++) if (pool[i] != null) n++;
            return n;
        }

        public static void Simulate(HiveState state, double seconds)
        {
            if (state == null || !state.dysonRequested || state.dysonStage <= 0) return;
            _timer += (float)seconds;
            if (_timer < 4f) return;
            _timer = 0;
            if (!state.Has("dyson_nodes")) return;
            try
            {
                var sphere = GetOrCreateSphere(state);
                if (sphere == null) return;
                EnsureLayer(state, sphere);
                if (_layer == null) return;

                if (state.dysonNodes < 14)
                {
                    if (state.matter < 260 || state.energy < 140) return;
                    if (AddNode(state, state.dysonNodes))
                    {
                        state.matter -= 260; state.energy -= 140;
                        state.dysonNodes++;
                        if (state.dysonNodes == 14) state.AddEvent("戴森球骨架节点完成，开始连接框架。");
                    }
                    return;
                }
                if (state.Has("dyson_nodes") && state.dysonFrames < 36)
                {
                    if (state.matter < 180 || state.energy < 100) return;
                    if (AddFrame(state, state.dysonFrames))
                    {
                        state.matter -= 180; state.energy -= 100;
                        state.dysonFrames++;
                        if (state.dysonFrames == 36) state.AddEvent("戴森球框架闭合，可浇筑三角壳面。");
                    }
                    return;
                }
                if (state.Has("dyson_shell") && state.dysonShells < 12)
                {
                    if (state.matter < 420 || state.energy < 260) return;
                    if (AddShell(state, state.dysonShells))
                    {
                        state.matter -= 420; state.energy -= 260;
                        state.dysonShells++;
                        if (state.dysonShells == 12)
                        {
                            state.dysonStage = 4;
                            state.AddEvent("戴森球第一壳层完成。伊卡洛斯接收器开始窃取能量。");
                        }
                    }
                }
            }
            catch (Exception ex) { Log.Debug("Dyson construction deferred: " + ex.Message); }
        }

        private static Vector3 NodeDirection(int index)
        {
            // 0 north pole, 1 south pole; 2..7 upper ring; 8..13 lower ring.
            if (index == 0) return Vector3.up;
            if (index == 1) return Vector3.down;
            int ring = index < 8 ? 0 : 1;
            int i = (index - 2) % 6;
            float lat = ring == 0 ? 32f : -32f;
            float angle = i * 60f + (ring == 1 ? 30f : 0f);
            var dir = Quaternion.Euler(lat, angle, 0f) * Vector3.up;
            return dir.normalized;
        }

        private static int FindNode(int orderedIndex)
        {
            // Nodes are created in deterministic order; recycle IDs can differ only after
            // external editor actions, so map nearest direction instead of assuming an ID.
            if (_layer == null) return 0;
            Vector3 wanted = NodeDirection(orderedIndex);
            float best = float.MaxValue;
            int result = 0;
            for (int id = 1; id < _layer.nodeCursor && id < _layer.nodePool.Length; id++)
            {
                var n = _layer.nodePool[id];
                if (n == null || !n.use) continue;
                Vector3 dir = n.pos.sqrMagnitude > 0.01f ? n.pos.normalized : Vector3.zero;
                float d = Vector3.SqrMagnitude(dir - wanted);
                if (d < best) { best = d; result = id; }
            }
            return best < 0.04f ? result : 0;
        }

        private static bool AddNode(HiveState state, int index)
        {
            if (FindNode(index) != 0) return true;
            float radius = _layer.orbitRadius;
            Vector3 pos = NodeDirection(index) * radius;
            int id = _layer.NewDysonNode(NodeProto, pos);
            if (id <= 0) return false;
            var node = _layer.nodePool[id];
            if (node != null)
            {
                node.sp = node.spMax;
                node.spOrdered = 0;
            }
            try { _layer.dysonSphere.UpdateProgress(node); } catch { }
            return true;
        }

        private static bool AddFrame(HiveState state, int index)
        {
            // 0..11: upper pole/ring and ring cycle; 12..23 lower; 24..35 cross links.
            int a, b;
            if (index < 12)
            {
                int i = index % 6;
                if (index < 6) { a = 0; b = 2 + i; }
                else { a = 2 + i; b = 2 + (i + 1) % 6; }
            }
            else if (index < 24)
            {
                int j = index - 12;
                int i = j % 6;
                if (j < 6) { a = 1; b = 8 + i; }
                else { a = 8 + i; b = 8 + (i + 1) % 6; }
            }
            else
            {
                int i = (index - 24) % 6;
                a = 2 + i;
                b = 8 + (i + ((index >= 30) ? 1 : 0)) % 6;
            }
            int na = FindNode(a), nb = FindNode(b);
            if (na == 0 || nb == 0 || na == nb) return false;
            if (Connected(na, nb)) return true;
            int id = _layer.NewDysonFrame(FrameProto, na, nb, false);
            if (id <= 0) return false;
            try
            {
                var frame = _layer.framePool[id];
                if (frame != null && frame.nodeA != null && frame.nodeB != null)
                {
                    frame.nodeA.RecalcSpReq();
                    frame.nodeB.RecalcSpReq();
                }
                _layer.dysonSphere.UpdateProgress(frame);
            }
            catch { }
            return true;
        }

        private static bool Connected(int na, int nb)
        {
            var a = _layer.nodePool[na];
            if (a == null || a.frames == null) return false;
            for (int i = 0; i < a.frames.Count; i++)
            {
                var f = a.frames[i];
                if (f != null && ((f.nodeA != null && f.nodeA.id == nb) || (f.nodeB != null && f.nodeB.id == nb))) return true;
            }
            return false;
        }

        private static bool AddShell(HiveState state, int index)
        {
            bool upper = index < 6;
            int i = index % 6;
            int pole = upper ? 0 : 1;
            int a = upper ? 2 + i : 8 + i;
            int b = upper ? 2 + (i + 1) % 6 : 8 + (i + 1) % 6;
            int na = FindNode(pole), nb = FindNode(a), nc = FindNode(b);
            if (na == 0 || nb == 0 || nc == 0) return false;
            var nodes = new List<int> { na, nb, nc };
            int id = _layer.NewDysonShell(ShellProto, nodes);
            if (id <= 0) return false;
            var shell = _layer.shellPool[id];
            if (shell != null)
            {
                try
                {
                    for (int k = 0; k < shell.nodes.Count; k++)
                    {
                        int guard = 0;
                        while (shell.Construct(k) && ++guard < 4096) { }
                    }
                }
                catch { }
            }
            try { _layer.dysonSphere.UpdateStates(shell, 1, true, false); } catch { }
            return true;
        }

        public static string Status(HiveState s)
        {
            if (s == null || s.dysonStage == 0) return "未启动。需要 T3 科技「戴森巢脑」。";
            return $"阶段 {s.dysonStage}/4  节点 {s.dysonNodes}/14  框架 {s.dysonFrames}/36  壳面 {s.dysonShells}/12\n" +
                   $"巢脑汲取 {s.dysonEnergy:F0}  伊卡洛斯接收器 {s.receiversSighted}  被窃能量 {s.icarusSiphon:F0}";
        }
    }
}
