using System.Collections.Generic;
using UnityEngine;

namespace TurnMeiro
{
    /// <summary>手続き的メッシュ生成のユーティリティ。</summary>
    public static class MeshUtil
    {
        public static void AddTri(List<int> tris, List<Vector3> v, int a, int b, int c, Vector3 n)
        {
            // Unity は時計回りが表面。外積の向きと望む法線が逆なら入れ替える
            if (Vector3.Dot(Vector3.Cross(v[b] - v[a], v[c] - v[a]), n) < 0f) { int t = b; b = c; c = t; }
            tris.Add(a); tris.Add(b); tris.Add(c);
        }

        public static Mesh Build(List<Vector3> v, List<Vector3> n, List<int> t, string name)
        {
            var m = new Mesh { name = name };
            if (v.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(v);
            m.SetNormals(n);
            m.SetTriangles(t, 0);
            m.RecalculateBounds();
            return m;
        }

        /// <summary>Y軸まわりのトーラス（XZ平面のリング）。</summary>
        public static Mesh Torus(float R, float r, int seg = 64, int side = 14, float arcDeg = 360f)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var t = new List<int>();
            bool full = arcDeg >= 359.9f;
            int segCount = seg;
            for (int i = 0; i <= segCount; i++)
            {
                float a = Mathf.Deg2Rad * arcDeg * i / segCount;
                var c = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                for (int j = 0; j <= side; j++)
                {
                    float b = Mathf.PI * 2f * j / side;
                    var dir = c * Mathf.Cos(b) + Vector3.up * Mathf.Sin(b);
                    v.Add(c * R + dir * r); n.Add(dir);
                }
            }
            int row = side + 1;
            for (int i = 0; i < segCount; i++)
                for (int j = 0; j < side; j++)
                {
                    int a0 = i * row + j, a1 = a0 + 1, b0 = a0 + row, b1 = b0 + 1;
                    var nn = (n[a0] + n[b1]).normalized;
                    AddTri(t, v, a0, b0, b1, nn); AddTri(t, v, a0, b1, a1, nn);
                }
            if (!full)
            {
                // 端のキャップ（簡易）
                for (int e = 0; e < 2; e++)
                {
                    int ring = e == 0 ? 0 : segCount;
                    float a = Mathf.Deg2Rad * arcDeg * ring / segCount;
                    var tan = new Vector3(-Mathf.Sin(a), 0, Mathf.Cos(a)) * (e == 0 ? -1 : 1);
                    int ci = v.Count; v.Add(new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * R); n.Add(tan);
                    int bi = v.Count;
                    for (int j = 0; j <= side; j++) { v.Add(v[ring * row + j]); n.Add(tan); }
                    for (int j = 0; j < side; j++) AddTri(t, v, ci, bi + j, bi + j + 1, tan);
                }
            }
            return Build(v, n, t, "Torus");
        }

        /// <summary>底面が y=0、頂点が y=h の円錐。</summary>
        public static Mesh Cone(float radius, float h, int seg = 10)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var t = new List<int>();
            var apex = new Vector3(0, h, 0);
            for (int i = 0; i < seg; i++)
            {
                float a0 = Mathf.PI * 2f * i / seg, a1 = Mathf.PI * 2f * (i + 1) / seg;
                var p0 = new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)) * radius;
                var p1 = new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1)) * radius;
                var fn = Vector3.Cross(p1 - p0, apex - p0).normalized;
                if (Vector3.Dot(fn, (p0 + p1) * 0.5f) < 0) fn = -fn;
                int b = v.Count;
                v.Add(p0); v.Add(p1); v.Add(apex);
                var n0 = (new Vector3(p0.x, radius * radius / h, p0.z)).normalized;
                var n1 = (new Vector3(p1.x, radius * radius / h, p1.z)).normalized;
                n.Add(n0); n.Add(n1); n.Add(fn);
                AddTri(t, v, b, b + 1, b + 2, fn);
                int c = v.Count;
                v.Add(Vector3.zero); v.Add(p0); v.Add(p1);
                n.Add(Vector3.down); n.Add(Vector3.down); n.Add(Vector3.down);
                AddTri(t, v, c, c + 1, c + 2, Vector3.down);
            }
            return Build(v, n, t, "Cone");
        }

        public static float SignedArea(IList<Vector2> p)
        {
            float a = 0;
            for (int i = 0; i < p.Count; i++)
            {
                var q0 = p[i]; var q1 = p[(i + 1) % p.Count];
                a += q0.x * q1.y - q1.x * q0.y;
            }
            return a * 0.5f;
        }

        static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

        static bool PointInTri(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            float d1 = Cross(b - a, p - a), d2 = Cross(c - b, p - b), d3 = Cross(a - c, p - c);
            bool neg = d1 < 0 || d2 < 0 || d3 < 0;
            bool pos = d1 > 0 || d2 > 0 || d3 > 0;
            return !(neg && pos);
        }

        /// <summary>単純多角形の耳切り三角形分割。</summary>
        public static List<int> Triangulate(IList<Vector2> pts)
        {
            var res = new List<int>();
            int n = pts.Count;
            if (n < 3) return res;
            var idx = new List<int>();
            bool ccw = SignedArea(pts) > 0;
            for (int i = 0; i < n; i++) idx.Add(ccw ? i : n - 1 - i);
            int guard = 0;
            while (idx.Count > 3 && guard++ < 10000)
            {
                bool clipped = false;
                for (int i = 0; i < idx.Count; i++)
                {
                    int a = idx[(i + idx.Count - 1) % idx.Count], b = idx[i], c = idx[(i + 1) % idx.Count];
                    Vector2 A = pts[a], B = pts[b], C = pts[c];
                    if (Cross(B - A, C - B) <= 1e-7f) continue;
                    bool inside = false;
                    foreach (var j in idx)
                    {
                        if (j == a || j == b || j == c) continue;
                        if (PointInTri(pts[j], A, B, C)) { inside = true; break; }
                    }
                    if (inside) continue;
                    res.Add(a); res.Add(b); res.Add(c);
                    idx.RemoveAt(i);
                    clipped = true;
                    break;
                }
                if (!clipped) break;
            }
            if (idx.Count == 3) { res.Add(idx[0]); res.Add(idx[1]); res.Add(idx[2]); }
            return res;
        }
    }
}
