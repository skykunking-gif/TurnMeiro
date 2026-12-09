using System.Collections.Generic;
using UnityEngine;

namespace TurnMeiro
{
    /// <summary>コースの断面形状。</summary>
    public enum Prof { Channel, Flat, Beam, HalfPipe, Tube, Rails }

    public struct Frame
    {
        public Vector3 p;
        public Quaternion q;
        public Frame(Vector3 p, Quaternion q) { this.p = p; this.q = q; }
        public Vector3 Up => q * Vector3.up;
        public Vector3 Right => q * Vector3.right;
        public Vector3 Fwd => q * Vector3.forward;
        public Vector3 Local(float x, float y, float z) => p + q * new Vector3(x, y, z);
    }

    public class ProfileShape
    {
        public readonly List<Vector2[]> loops = new List<Vector2[]>();
        public float halfWidth;   // 床の半幅（罠の配置用）
        public float wallHeight;  // 壁の高さ
    }

    public static class Profiles
    {
        public const float T = 0.14f; // 板厚
        static readonly Dictionary<Prof, ProfileShape> cache = new Dictionary<Prof, ProfileShape>();

        public static ProfileShape Get(Prof p)
        {
            if (cache.TryGetValue(p, out var s)) return s;
            s = new ProfileShape();
            switch (p)
            {
                case Prof.Channel:
                {
                    float hw = 0.7f, h = 0.42f;
                    s.loops.Add(Ccw(new[]
                    {
                        new Vector2(-hw - T, -T), new Vector2(hw + T, -T), new Vector2(hw + T, h), new Vector2(hw, h),
                        new Vector2(hw, 0), new Vector2(-hw, 0), new Vector2(-hw, h), new Vector2(-hw - T, h)
                    }));
                    s.halfWidth = hw; s.wallHeight = h;
                    break;
                }
                case Prof.Flat:
                    s.loops.Add(Rect(-0.65f, -T, 0.65f, 0)); s.halfWidth = 0.65f; break;
                case Prof.Beam:
                    s.loops.Add(Rect(-0.23f, -T, 0.23f, 0)); s.halfWidth = 0.23f; break;
                case Prof.HalfPipe:
                    s.loops.Add(ThickArc(new Vector2(0, 0.75f), 0.75f, T, 180f, 360f, 20)); s.halfWidth = 0.75f; s.wallHeight = 0.75f; break;
                case Prof.Tube:
                    s.loops.Add(ThickArc(new Vector2(0, 0.55f), 0.55f, T, 115f, 425f, 32)); s.halfWidth = 0.55f; s.wallHeight = 1.1f; break;
                case Prof.Rails:
                    s.loops.Add(Rect(-0.29f, -0.06f, -0.15f, 0.04f));
                    s.loops.Add(Rect(0.15f, -0.06f, 0.29f, 0.04f));
                    s.halfWidth = 0.29f; break;
            }
            cache[p] = s;
            return s;
        }

        static Vector2[] Ccw(Vector2[] p)
        {
            if (MeshUtil.SignedArea(p) < 0) System.Array.Reverse(p);
            return p;
        }

        static Vector2[] Rect(float x0, float y0, float x1, float y1) =>
            Ccw(new[] { new Vector2(x0, y0), new Vector2(x1, y0), new Vector2(x1, y1), new Vector2(x0, y1) });

        static Vector2[] ThickArc(Vector2 c, float r, float t, float a0, float a1, int seg)
        {
            var list = new List<Vector2>();
            for (int i = 0; i <= seg; i++)
            {
                float a = Mathf.Deg2Rad * Mathf.Lerp(a0, a1, (float)i / seg);
                list.Add(c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r);
            }
            for (int i = seg; i >= 0; i--)
            {
                float a = Mathf.Deg2Rad * Mathf.Lerp(a0, a1, (float)i / seg);
                list.Add(c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (r + t));
            }
            return Ccw(list.ToArray());
        }

        /// <summary>断面をフレーム列に沿って押し出したメッシュ。</summary>
        public static Mesh Extrude(ProfileShape s, List<Frame> f)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var t = new List<int>();
            foreach (var L in s.loops)
            {
                int m = L.Length;
                var en = new Vector2[m];
                for (int k = 0; k < m; k++)
                {
                    var d = L[(k + 1) % m] - L[k];
                    en[k] = new Vector2(d.y, -d.x).normalized;
                }
                for (int k = 0; k < m; k++)
                {
                    Vector2 a = L[k], b = L[(k + 1) % m];
                    Vector2 na = SmoothN(en[(k + m - 1) % m], en[k]);
                    Vector2 nb = SmoothN(en[k], en[(k + 1) % m]);
                    int baseI = v.Count;
                    for (int i = 0; i < f.Count; i++)
                    {
                        var q = f[i].q; var p = f[i].p;
                        v.Add(p + q * new Vector3(a.x, a.y, 0)); n.Add(q * new Vector3(na.x, na.y, 0));
                        v.Add(p + q * new Vector3(b.x, b.y, 0)); n.Add(q * new Vector3(nb.x, nb.y, 0));
                    }
                    for (int i = 0; i < f.Count - 1; i++)
                    {
                        int a0 = baseI + 2 * i, b0 = a0 + 1, a1 = a0 + 2, b1 = a0 + 3;
                        var fn = Quaternion.Slerp(f[i].q, f[i + 1].q, 0.5f) * new Vector3(en[k].x, en[k].y, 0);
                        MeshUtil.AddTri(t, v, a0, a1, b1, fn);
                        MeshUtil.AddTri(t, v, a0, b1, b0, fn);
                    }
                }
                // 両端キャップ
                var tri = MeshUtil.Triangulate(L);
                for (int e = 0; e < 2; e++)
                {
                    var fr = e == 0 ? f[0] : f[f.Count - 1];
                    var cn = e == 0 ? -fr.Fwd : fr.Fwd;
                    int bi = v.Count;
                    foreach (var pt in L) { v.Add(fr.p + fr.q * new Vector3(pt.x, pt.y, 0)); n.Add(cn); }
                    for (int i = 0; i + 2 < tri.Count; i += 3) MeshUtil.AddTri(t, v, bi + tri[i], bi + tri[i + 1], bi + tri[i + 2], cn);
                }
            }
            return MeshUtil.Build(v, n, t, "Track");
        }

        static Vector2 SmoothN(Vector2 a, Vector2 b) => Vector2.Dot(a, b) > 0.8f ? (a + b).normalized : b;
    }

    public class Piece
    {
        public Prof prof;
        public Color col;
        public readonly List<Frame> frames = new List<Frame>();
    }

    /// <summary>
    /// タートル方式のコース生成器。現在位置・向きから前進・旋回・ひねりながら断面を押し出していく。
    /// </summary>
    public class TrackBuilder
    {
        public readonly Transform root;
        public Vector3 pos;
        public Quaternion rot = Quaternion.identity;
        public readonly List<Piece> pieces = new List<Piece>();
        public readonly List<Vector3> samples = new List<Vector3>();
        public readonly List<float> sampleDist = new List<float>();
        public readonly List<Checkpoint> checkpoints = new List<Checkpoint>();
        public Frame start;
        public Goal goal;
        public readonly List<string> trace = new List<string>();
        void Trace(string what) { trace.Add($"{what,-10} -> pos ({pos.x:F1}, {pos.y:F1}, {pos.z:F1}) fwd {(rot * Vector3.forward).ToString("F1")} up {(rot * Vector3.up).ToString("F1")}"); }
        float pathLen;
        Piece cur;
        Prof prof = Prof.Channel;
        Color col = Color.white;
        readonly Stack<(Vector3, Quaternion, Prof, Color, float)> stack = new Stack<(Vector3, Quaternion, Prof, Color, float)>();

        public TrackBuilder(Transform root) { this.root = root; }

        public Frame Cur => new Frame(pos, rot);
        ProfileShape Shape => Profiles.Get(prof);

        // ---------------- 断面・色 ----------------
        public TrackBuilder P(Prof p, Color c) { prof = p; col = c; cur = null; return this; }

        void Ensure()
        {
            if (cur != null) return;
            cur = new Piece { prof = prof, col = col };
            cur.frames.Add(Cur);
            pieces.Add(cur);
            AddSample();
        }

        void AddSample() { samples.Add(pos); sampleDist.Add(pathLen); }

        // ---------------- 移動 ----------------
        /// <summary>汎用移動。yaw=右旋回, pitch=上昇, roll=ひねり, rise=局所上方向へのずれ, side=局所右へのずれ</summary>
        public TrackBuilder Move(float len, float yaw = 0, float pitch = 0, float roll = 0, float rise = 0, float side = 0)
        {
            Ensure();
            float maxAng = Mathf.Max(Mathf.Abs(yaw), Mathf.Max(Mathf.Abs(pitch), Mathf.Abs(roll)));
            int n = Mathf.Max(1, Mathf.CeilToInt(Mathf.Max(len / 0.45f, maxAng / 5f)));
            var half = Quaternion.AngleAxis(yaw / n * 0.5f, Vector3.up)
                     * Quaternion.AngleAxis(-pitch / n * 0.5f, Vector3.right)
                     * Quaternion.AngleAxis(roll / n * 0.5f, Vector3.forward);
            float ds = len / n;
            for (int i = 0; i < n; i++)
            {
                rot = rot * half;
                pos += rot * new Vector3(side / n, rise / n, ds);
                rot = rot * half;
                rot = Quaternion.Normalize(rot);
                pathLen += ds;
                cur.frames.Add(Cur);
                AddSample();
            }
            Trace($"{prof}");
            return this;
        }

        public TrackBuilder S(float len) => Move(len);
        /// <summary>水平旋回（+で右）。</summary>
        public TrackBuilder T(float deg, float r) => Move(r * Mathf.Abs(deg) * Mathf.Deg2Rad, yaw: deg);
        /// <summary>縦方向のカーブ（+で上り）。</summary>
        public TrackBuilder Pt(float deg, float r) => Move(r * Mathf.Abs(deg) * Mathf.Deg2Rad, pitch: deg);
        /// <summary>ひねり（+で左に傾く）。</summary>
        public TrackBuilder Tw(float len, float deg) => Move(len, roll: deg);
        /// <summary>らせん（旋回しながら上下する）。</summary>
        public TrackBuilder Helix(float deg, float r, float rise) => Move(r * Mathf.Abs(deg) * Mathf.Deg2Rad, yaw: deg, rise: rise);
        /// <summary>縦ループ（横にずらしながら一回転）。</summary>
        public TrackBuilder Loop(float r, float side) => Move(2f * Mathf.PI * r, pitch: 360f, side: side);

        /// <summary>コースを切って空中を移動（玉は落下して次のコースへ）。</summary>
        public TrackBuilder Gap(float x, float y, float z)
        {
            cur = null;
            pos += rot * new Vector3(x, y, z);
            pathLen += new Vector3(x, y, z).magnitude;
            Trace("Gap");
            return this;
        }

        public TrackBuilder Rot(float yaw, float pitch = 0, float roll = 0)
        {
            cur = null;
            rot = rot * Quaternion.AngleAxis(yaw, Vector3.up) * Quaternion.AngleAxis(-pitch, Vector3.right) * Quaternion.AngleAxis(roll, Vector3.forward);
            return this;
        }

        public TrackBuilder Push() { stack.Push((pos, rot, prof, col, pathLen)); return this; }
        public TrackBuilder Pop()
        {
            var s = stack.Pop();
            pos = s.Item1; rot = s.Item2; prof = s.Item3; col = s.Item4; pathLen = s.Item5; cur = null;
            return this;
        }

        // ---------------- 部品 ----------------
        GameObject Obj(string name, Vector3 localPos, Quaternion localRot, Transform parent = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent ? parent : root, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            return go;
        }

        GameObject Prim(PrimitiveType t, string name, Transform parent, Vector3 lp, Quaternion lr, Vector3 scale, Material m)
        {
            var go = GameObject.CreatePrimitive(t);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = lp; go.transform.localRotation = lr; go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = m;
            return go;
        }

        /// <summary>現在位置に止め板。back=true なら後ろ側（スタート用）。</summary>
        public TrackBuilder Stopper(bool back = false)
        {
            var sh = Shape;
            float w = sh.halfWidth * 2f + 0.5f;
            float h = Mathf.Max(0.6f, sh.wallHeight + 0.15f);
            var go = Prim(PrimitiveType.Cube, "Stopper", root, pos + rot * new Vector3(0, h * 0.5f - Profiles.T, back ? -0.1f : 0.1f), rot,
                new Vector3(w, h + Profiles.T, 0.2f), Palette.Mat(col * 0.8f));
            go.isStatic = true;
            return this;
        }

        /// <summary>スタート地点（後ろに止め板を置き、開始位置を記録）。</summary>
        public TrackBuilder Start(float ahead = 0.7f)
        {
            Stopper(true);
            start = new Frame(pos + rot * new Vector3(0, 0, ahead), rot);
            return this;
        }

        /// <summary>前方 len の範囲に、横位置 x を中心に幅 w のトゲ地帯を置く（直線区間用）。</summary>
        public TrackBuilder Spikes(float along, float len, float x, float w)
        {
            var parent = Obj("Spikes", pos, rot).transform;
            parent.gameObject.AddComponent<Hazard>();
            int nz = Mathf.Max(1, Mathf.RoundToInt(len / 0.32f)), nx = Mathf.Max(1, Mathf.RoundToInt(w / 0.32f));
            var mesh = MeshUtil.Cone(0.13f, 0.38f, 8);
            var mat = Palette.Mat(new Color(0.95f, 0.15f, 0.2f), 0.6f, 0.4f);
            var baseMat = Palette.Mat(new Color(0.35f, 0.05f, 0.08f));
            for (int i = 0; i < nz; i++)
                for (int j = 0; j < nx; j++)
                {
                    var c = new GameObject("Spike");
                    c.transform.SetParent(parent, false);
                    c.transform.localPosition = new Vector3(x - w * 0.5f + (j + 0.5f) * w / nx, 0, along + (i + 0.5f) * len / nz);
                    c.AddComponent<MeshFilter>().sharedMesh = mesh;
                    c.AddComponent<MeshRenderer>().sharedMaterial = mat;
                }
            var plate = Prim(PrimitiveType.Cube, "SpikePlate", parent, new Vector3(x, 0.01f, along + len * 0.5f), Quaternion.identity, new Vector3(w, 0.02f, len), baseMat);
            Object.DestroyImmediate(plate.GetComponent<Collider>());
            var bc = parent.gameObject.AddComponent<BoxCollider>();
            bc.isTrigger = true;
            bc.center = new Vector3(x, 0.17f, along + len * 0.5f);
            bc.size = new Vector3(w - 0.06f, 0.3f, len - 0.06f);
            return this;
        }

        /// <summary>回転するバー。pivotX: 軸の横位置, arm: 腕の長さ, speed: 度/秒, deadly: 触れたらアウト</summary>
        public TrackBuilder Sweeper(float along, float pivotX, float arm, float speed, bool deadly, float phase = 0)
        {
            var baseT = Obj("Sweeper", pos + rot * new Vector3(pivotX, 0, along), rot).transform;
            var postMat = Palette.Mat(new Color(0.25f, 0.25f, 0.3f), 0.5f, 0.6f);
            var post = Prim(PrimitiveType.Cylinder, "Post", baseT, new Vector3(0, 0.3f, 0), Quaternion.identity, new Vector3(0.22f, 0.32f, 0.22f), postMat);
            post.isStatic = true;
            var spin = new GameObject("Arm");
            spin.transform.SetParent(baseT, false);
            var rb = spin.AddComponent<Rigidbody>();
            rb.isKinematic = true; rb.interpolation = RigidbodyInterpolation.Interpolate;
            var sp = spin.AddComponent<Spinner>();
            sp.speed = speed; sp.angle = phase;
            var armMat = deadly ? Palette.Mat(new Color(1f, 0.15f, 0.2f), 0.6f, 0.5f) : Palette.Mat(new Color(1f, 0.55f, 0.1f), 0.5f);
            float sign = pivotX > 0 ? -1 : 1;
            if (Mathf.Abs(pivotX) < 0.01f)
            {
                Prim(PrimitiveType.Cube, "Bar", spin.transform, new Vector3(0, 0.24f, 0), Quaternion.identity, new Vector3(arm * 2f, 0.2f, 0.16f), armMat);
            }
            else
            {
                Prim(PrimitiveType.Cube, "Bar", spin.transform, new Vector3(sign * arm * 0.5f, 0.24f, 0), Quaternion.identity, new Vector3(arm, 0.2f, 0.16f), armMat);
            }
            if (deadly) spin.AddComponent<Hazard>();
            return this;
        }

        /// <summary>横から押し出してくるブロック（壁のない区間用）。</summary>
        public TrackBuilder Pusher(float along, float fromX, float toX, float period, float phase = 0, float depth = 0.6f)
        {
            var baseT = Obj("Pusher", pos + rot * new Vector3(0, 0, along), rot).transform;
            var blk = Prim(PrimitiveType.Cube, "Block", baseT, new Vector3(fromX, 0.25f, 0), Quaternion.identity, new Vector3(0.5f, 0.5f, depth),
                Palette.Mat(new Color(0.55f, 0.35f, 1f), 0.5f));
            var rb = blk.AddComponent<Rigidbody>();
            rb.isKinematic = true; rb.interpolation = RigidbodyInterpolation.Interpolate;
            var pu = blk.AddComponent<Pusher>();
            pu.a = new Vector3(fromX, 0.25f, 0); pu.b = new Vector3(toX, 0.25f, 0); pu.period = period; pu.phase = phase;
            // レール（見た目）
            var rail = Prim(PrimitiveType.Cube, "Guide", baseT, new Vector3((fromX + toX) * 0.5f, -0.2f, 0), Quaternion.identity,
                new Vector3(Mathf.Abs(toX - fromX) + 0.5f, 0.06f, 0.12f), Palette.Mat(new Color(0.2f, 0.2f, 0.25f)));
            Object.DestroyImmediate(rail.GetComponent<Collider>());
            return this;
        }

        /// <summary>弾き飛ばすバンパー。</summary>
        public TrackBuilder Bumper(float along, float x, float radius = 0.22f)
        {
            var go = Prim(PrimitiveType.Cylinder, "Bumper", root, pos + rot * new Vector3(x, 0.2f, along), rot,
                new Vector3(radius * 2f, 0.2f, radius * 2f), Palette.Mat(new Color(0.1f, 0.9f, 1f), 0.8f, 0.8f));
            go.AddComponent<Bumper>();
            return this;
        }

        public TrackBuilder Checkpoint(float along = 0.3f)
        {
            var sh = Shape;
            var fr = new Frame(pos + rot * new Vector3(0, 0, along), rot);
            var go = Obj("Checkpoint", fr.p, rot);
            float w = sh.halfWidth + 0.25f;
            var arch = new GameObject("Arch");
            arch.transform.SetParent(go.transform, false);
            arch.transform.localRotation = Quaternion.Euler(90, 0, 0);
            arch.transform.localPosition = new Vector3(0, 0, 0);
            arch.AddComponent<MeshFilter>().sharedMesh = MeshUtil.Torus(w, 0.06f, 32, 8, 180f);
            var mr = arch.AddComponent<MeshRenderer>();
            mr.sharedMaterial = Palette.Mat(new Color(0.3f, 1f, 0.5f), 0.5f, 0.0f, new Color(0.2f, 0.9f, 0.4f) * 1.5f);
            // 円弧は XZ 平面で 0..180°。X軸90°回転で上向きのアーチになる（-Z方向が上）
            arch.transform.localRotation = Quaternion.Euler(-90, 0, 0);
            var bc = go.AddComponent<BoxCollider>();
            bc.isTrigger = true; bc.center = new Vector3(0, 0.4f, 0); bc.size = new Vector3(w * 2f, 1.0f, 0.3f);
            var cp = go.AddComponent<Checkpoint>();
            cp.frame = new Frame(fr.p, rot);
            cp.rend = mr;
            cp.index = checkpoints.Count + 1;
            checkpoints.Add(cp);
            return this;
        }

        /// <summary>ゴール（終点）。</summary>
        public TrackBuilder Goal(float along = 0.7f)
        {
            Stopper();
            var go = Obj("Goal", pos + rot * new Vector3(0, 0, -along), rot);
            var ring = new GameObject("Ring");
            ring.transform.SetParent(go.transform, false);
            ring.transform.localPosition = new Vector3(0, 0.55f, 0);
            ring.transform.localRotation = Quaternion.Euler(90, 0, 0);
            ring.AddComponent<MeshFilter>().sharedMesh = MeshUtil.Torus(0.5f, 0.07f, 40, 10);
            ring.AddComponent<MeshRenderer>().sharedMaterial = Palette.Mat(new Color(1f, 0.85f, 0.2f), 0.9f, 0.9f, new Color(1f, 0.7f, 0.1f) * 2.5f);
            var orb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.DestroyImmediate(orb.GetComponent<Collider>());
            orb.transform.SetParent(go.transform, false);
            orb.transform.localPosition = new Vector3(0, 0.55f, 0);
            orb.transform.localScale = Vector3.one * 0.3f;
            orb.GetComponent<Renderer>().sharedMaterial = Palette.Mat(Color.white, 0.9f, 0, new Color(1f, 0.9f, 0.5f) * 3f);
            var sc = go.AddComponent<SphereCollider>();
            sc.isTrigger = true; sc.center = new Vector3(0, 0.3f, 0); sc.radius = 0.45f;
            goal = go.AddComponent<Goal>();
            goal.ring = ring.transform;
            return this;
        }

        /// <summary>分岐用の正方形の足場。現在位置から前方 size の範囲を占め、タートルは中心へ移動。</summary>
        public TrackBuilder Pad(float size)
        {
            cur = null;
            var center = pos + rot * new Vector3(0, 0, size * 0.5f);
            var go = Prim(PrimitiveType.Cube, "Pad", root, center + rot * new Vector3(0, -Profiles.T * 0.5f, 0), rot,
                new Vector3(size, Profiles.T, size), Palette.Mat(col));
            go.isStatic = true;
            samples.Add(center); sampleDist.Add(pathLen + size * 0.5f);
            pos = center;
            pathLen += size * 0.5f;
            Trace("Pad");
            return this;
        }

        /// <summary>足場の中心から yaw 方向の縁へ出る。</summary>
        public TrackBuilder Exit(float yaw, float size)
        {
            cur = null;
            rot = rot * Quaternion.AngleAxis(yaw, Vector3.up);
            pos += rot * new Vector3(0, 0, size * 0.5f);
            pathLen += size * 0.5f;
            return this;
        }

        /// <summary>トラックのメッシュを生成する。</summary>
        public void Finish()
        {
            foreach (var pc in pieces)
            {
                if (pc.frames.Count < 2) continue;
                var go = new GameObject("Track_" + pc.prof);
                go.transform.SetParent(root, false);
                var mesh = Profiles.Extrude(Profiles.Get(pc.prof), pc.frames);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = Palette.Mat(pc.col, 0.55f);
                var mc = go.AddComponent<MeshCollider>();
                mc.sharedMesh = mesh;
                mc.sharedMaterial = Palette.TrackPhys;
                go.isStatic = true;
            }
        }

        /// <summary>コース同士の近すぎる箇所を報告（デバッグ用）。</summary>
        public List<string> Validate(float minClear = 1.7f, float minPath = 4f)
        {
            var res = new List<string>();
            for (int i = 0; i < samples.Count; i++)
                for (int j = i + 1; j < samples.Count; j++)
                {
                    if (sampleDist[j] - sampleDist[i] < minPath) continue;
                    float d = Vector3.Distance(samples[i], samples[j]);
                    if (d < minClear) res.Add($"close {d:F2} at path {sampleDist[i]:F1} vs {sampleDist[j]:F1}  pos {samples[i]} / {samples[j]}");
                }
            return res;
        }
    }
}
