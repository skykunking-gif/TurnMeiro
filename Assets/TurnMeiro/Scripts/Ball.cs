using UnityEngine;

namespace TurnMeiro
{
    /// <summary>プレイヤーが導く玉。直接は操作できず、重力（＝部屋の向き）だけで転がる。</summary>
    public class Ball : MonoBehaviour
    {
        public const float Radius = 0.28f;
        public Rigidbody rb;
        public float maxSpeed = 10f;
        AudioSource rollSrc;
        float contactTimer;
        float hitCooldown;

        public static Ball Create(Transform parent)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "Ball";
            go.transform.SetParent(parent, false);
            go.transform.localScale = Vector3.one * Radius * 2f;
            go.GetComponent<Renderer>().sharedMaterial = Palette.Mat(new Color(0.85f, 0.87f, 0.92f), 0.92f, 1f);
            var col = go.GetComponent<SphereCollider>();
            col.sharedMaterial = Palette.BallPhys;
            var rb = go.AddComponent<Rigidbody>();
            rb.mass = 1f;
            rb.linearDamping = 0.05f;
            rb.angularDamping = 0.4f;
            rb.maxAngularVelocity = 60f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.sleepThreshold = 0f; // 重力の向きが変わったら必ず反応させる
            var b = go.AddComponent<Ball>();
            b.rb = rb;

            // 模様（回転が分かるように）
            var band = new GameObject("Band");
            band.transform.SetParent(go.transform, false);
            band.transform.localScale = Vector3.one * 0.5f;
            band.AddComponent<MeshFilter>().sharedMesh = MeshUtil.Torus(0.985f, 0.05f, 48, 6);
            band.AddComponent<MeshRenderer>().sharedMaterial = Palette.Mat(new Color(1f, 0.3f, 0.35f), 0.7f, 0.3f);

            var trail = go.AddComponent<TrailRenderer>();
            trail.time = 0.25f;
            trail.startWidth = Radius * 1.4f;
            trail.endWidth = 0f;
            trail.minVertexDistance = 0.05f;
            trail.sharedMaterial = Palette.Mat(new Color(0.6f, 0.85f, 1f), 0.2f, 0f, new Color(0.3f, 0.6f, 1f) * 1.2f);
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            b.rollSrc = go.AddComponent<AudioSource>();
            b.rollSrc.loop = true;
            b.rollSrc.volume = 0f;
            b.rollSrc.playOnAwake = false;
            return b;
        }

        void Start()
        {
            if (Sfx.I != null) { rollSrc.clip = Sfx.I.roll; rollSrc.Play(); }
        }

        void FixedUpdate()
        {
            var v = rb.linearVelocity;
            if (v.sqrMagnitude > maxSpeed * maxSpeed) rb.linearVelocity = v.normalized * maxSpeed;
            contactTimer -= Time.fixedDeltaTime;
        }

        void Update()
        {
            hitCooldown -= Time.deltaTime;
            float speed = rb.isKinematic ? 0f : rb.linearVelocity.magnitude;
            float target = contactTimer > 0 ? Mathf.Clamp01(speed / 6f) * 0.55f : 0f;
            rollSrc.volume = Mathf.MoveTowards(rollSrc.volume, target, Time.deltaTime * 3f);
            rollSrc.pitch = 0.6f + Mathf.Clamp(speed, 0, 10) * 0.09f;
        }

        void OnCollisionEnter(Collision c)
        {
            if (c.collider.GetComponentInParent<Hazard>() != null) { GameManager.I?.Kill(); return; }
            var bp = c.collider.GetComponent<Bumper>();
            if (bp != null)
            {
                var up = bp.transform.up;
                var d = Vector3.ProjectOnPlane(transform.position - bp.transform.position, up).normalized;
                rb.AddForce(d * 6.5f, ForceMode.VelocityChange);
                bp.Hit();
                Sfx.Play(Sfx.I?.bump, 0.8f);
                return;
            }
            float imp = c.relativeVelocity.magnitude;
            if (imp > 1.5f && hitCooldown <= 0)
            {
                hitCooldown = 0.06f;
                Sfx.Play(Sfx.I?.hit, Mathf.Clamp01((imp - 1.5f) / 6f) * 0.8f);
            }
        }

        void OnCollisionStay(Collision c) { contactTimer = 0.12f; }

        void OnTriggerEnter(Collider c)
        {
            if (c.GetComponentInParent<Hazard>() != null) GameManager.I?.Kill();
        }
    }
}
