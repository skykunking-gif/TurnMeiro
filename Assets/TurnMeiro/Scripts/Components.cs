using System.Collections.Generic;
using UnityEngine;

namespace TurnMeiro
{
    /// <summary>触れると玉が壊れるトラップ。</summary>
    public class Hazard : MonoBehaviour { }

    /// <summary>触れると強く弾くバンパー。</summary>
    public class Bumper : MonoBehaviour
    {
        float flash;
        Renderer rend;
        Vector3 baseScale;
        void Awake() { rend = GetComponent<Renderer>(); baseScale = transform.localScale; }
        public void Hit() { flash = 1f; }
        void Update()
        {
            if (flash <= 0) return;
            flash = Mathf.Max(0, flash - Time.deltaTime * 5f);
            float s = 1f + flash * 0.25f;
            transform.localScale = new Vector3(baseScale.x * s, baseScale.y, baseScale.z * s);
        }
    }

    /// <summary>親の上方向を軸に回転するキネマティック物体。</summary>
    public class Spinner : MonoBehaviour
    {
        public float speed = 90f;
        public float angle;
        Rigidbody rb;
        void Awake() { rb = GetComponent<Rigidbody>(); }
        void FixedUpdate()
        {
            angle += speed * Time.fixedDeltaTime;
            var p = transform.parent;
            rb.MoveRotation(p.rotation * Quaternion.AngleAxis(angle, Vector3.up));
            rb.MovePosition(p.position);
        }
    }

    /// <summary>a→b を往復するキネマティック物体（親のローカル座標）。</summary>
    public class Pusher : MonoBehaviour
    {
        public Vector3 a, b;
        public float period = 3f, phase;
        Rigidbody rb;
        float t;
        void Awake() { rb = GetComponent<Rigidbody>(); }
        void FixedUpdate()
        {
            t += Time.fixedDeltaTime;
            // 押し出し → 少し待つ → 戻る
            float u = Mathf.Repeat(t / period + phase, 1f);
            float k = u < 0.35f ? Mathf.SmoothStep(0, 1, u / 0.35f) : u < 0.5f ? 1f : u < 0.85f ? 1f - Mathf.SmoothStep(0, 1, (u - 0.5f) / 0.35f) : 0f;
            var p = transform.parent;
            rb.MovePosition(p.TransformPoint(Vector3.Lerp(a, b, k)));
            rb.MoveRotation(p.rotation);
        }
    }

    public class Checkpoint : MonoBehaviour
    {
        public int index;
        public Frame frame;
        public Renderer rend;
        public bool reached;
        float pulse;

        void OnTriggerEnter(Collider c)
        {
            if (c.GetComponentInParent<Ball>() == null) return;
            if (GameManager.I != null) GameManager.I.OnCheckpoint(this);
        }

        public void MarkReached()
        {
            reached = true;
            pulse = 1f;
            rend.sharedMaterial = Palette.Mat(new Color(1f, 0.85f, 0.2f), 0.6f, 0.2f, new Color(1f, 0.7f, 0.1f) * 1.5f);
        }

        void Update()
        {
            if (pulse <= 0) return;
            pulse = Mathf.Max(0, pulse - Time.deltaTime * 2f);
            rend.transform.localScale = Vector3.one * (1f + pulse * 0.4f);
        }
    }

    public class Goal : MonoBehaviour
    {
        public Transform ring;
        void Update()
        {
            if (ring) ring.localRotation = Quaternion.AngleAxis(Time.time * 90f, Vector3.up) * Quaternion.Euler(90, 0, 0);
        }
        void OnTriggerEnter(Collider c)
        {
            if (c.GetComponentInParent<Ball>() == null) return;
            if (GameManager.I != null) GameManager.I.OnGoal();
        }
    }

    /// <summary>マテリアルのキャッシュ。シーンに置いたベースマテリアルを複製して色を変える。</summary>
    public static class Palette
    {
        public static Material opaqueBase, transparentBase;
        static Material emissiveBase;
        static readonly Dictionary<string, Material> cache = new Dictionary<string, Material>();
        static PhysicsMaterial trackPhys, ballPhys;

        public static readonly Color Yellow = new Color(1f, 0.78f, 0.12f);
        public static readonly Color Green = new Color(0.25f, 0.8f, 0.35f);
        public static readonly Color Blue = new Color(0.2f, 0.5f, 1f);
        public static readonly Color Red = new Color(1f, 0.35f, 0.25f);
        public static readonly Color Purple = new Color(0.62f, 0.4f, 1f);
        public static readonly Color Teal = new Color(0.15f, 0.8f, 0.75f);
        public static readonly Color White = new Color(0.9f, 0.92f, 0.95f);
        public static readonly Color Pink = new Color(1f, 0.45f, 0.7f);
        public static readonly Color Orange = new Color(1f, 0.55f, 0.15f);

        public static PhysicsMaterial TrackPhys
        {
            get
            {
                if (trackPhys == null)
                    trackPhys = new PhysicsMaterial("Track") { dynamicFriction = 0.35f, staticFriction = 0.4f, bounciness = 0.1f, bounceCombine = PhysicsMaterialCombine.Minimum };
                return trackPhys;
            }
        }

        public static PhysicsMaterial BallPhys
        {
            get
            {
                if (ballPhys == null)
                    ballPhys = new PhysicsMaterial("Ball") { dynamicFriction = 0.35f, staticFriction = 0.4f, bounciness = 0.15f, bounceCombine = PhysicsMaterialCombine.Average };
                return ballPhys;
            }
        }

        static Shader LitShader => Shader.Find("Universal Render Pipeline/Lit");

        public static Material Mat(Color c, float smooth = 0.5f, float metal = 0f, Color? emission = null)
        {
            string key = $"{c}{smooth}{metal}{emission}";
            if (cache.TryGetValue(key, out var m) && m != null) return m;
            // 発光する物は _EMISSION 付きのマテリアル（Resources に置いてビルドに必ず含める）から作る。
            // 実行中に EnableKeyword しただけだと、WebGL ビルドでそのシェーダーバリアントが削られて描画されない。
            if (emission.HasValue && emissiveBase == null) emissiveBase = Resources.Load<Material>("Materials/Emissive");
            var src = emission.HasValue && emissiveBase ? emissiveBase : opaqueBase;
            m = src ? new Material(src) : new Material(LitShader);
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", metal);
            if (emission.HasValue)
            {
                m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                m.SetColor("_EmissionColor", emission.Value);
            }
            cache[key] = m;
            return m;
        }

        public static Material Glass(Color c)
        {
            string key = "glass" + c;
            if (cache.TryGetValue(key, out var m) && m != null) return m;
            m = transparentBase ? new Material(transparentBase) : new Material(LitShader);
            m.SetColor("_BaseColor", c);
            cache[key] = m;
            return m;
        }
    }
}
