using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using ETouch = UnityEngine.InputSystem.EnhancedTouch;

namespace TurnMeiro
{
    /// <summary>
    /// 「部屋の回転」を担当。
    /// 実際にはステージは動かさず、カメラ（＝見ている人）と重力をまとめて回転させることで、
    /// ステージ全体が回転しているのと同じ見え方・物理挙動を作る（高速回転でも玉がすり抜けない）。
    /// 重力は常に「画面の下方向」。
    /// </summary>
    public class StageView : MonoBehaviour
    {
        public Camera cam;
        public Light sun;
        public Transform follow;
        public Vector3 center;

        /// <summary>ビュー空間→ワールドの回転。ステージの回転はこの逆。</summary>
        public Quaternion V = Quaternion.identity;
        public float dist = 15f, distTarget = 15f, minDist = 7f, maxDist = 34f;
        public float followAmount = 0.8f;
        public float gravity = 12f;
        public bool inputEnabled;
        public bool snapMode;     // Q/E 等が 90° ずつ
        public bool attract;      // タイトル画面のデモ回転
        public float rollSpeed = 130f, tiltSpeed = 100f;

        /// <summary>画面のボタンからの入力（-1..1）。</summary>
        public static float uiRoll;

        // 視点モード。カメラだけを部屋に対して傾ける（重力は部屋の下＝V の下のまま）。
        // 0: 正面 / 1: 斜め45°見下ろし / 2: クォータービュー（見下ろし45°＋横に45°回り込み）
        public static readonly string[] ViewModeNames = { "正面", "斜め45°", "クォーター" };
        static readonly float[] ModePitch = { 0f, 45f, 45f };
        static readonly float[] ModeYaw = { 0f, 0f, 45f };
        public int viewMode;
        float camPitch;   // 現在のカメラの見下ろし角（なめらかに追従）

        public void SetViewMode(int m)
        {
            m = Mathf.Clamp(m, 0, ModeYaw.Length - 1);
            // 横の回り込みは部屋の上下軸まわりの回転なので、V に足しても重力は変わらない
            float dy = ModeYaw[m] - ModeYaw[viewMode];
            if (hasTransition) transitionTarget *= Quaternion.AngleAxis(dy, Vector3.up);
            else pYaw += dy;
            viewMode = m;
        }

        float pYaw, pPitch, pRoll;        // まだ適用していない回転量（度）
        Vector3 focus, focusVel;
        bool mouseDragL, mouseDragR;
        float wheelCooldown;
        bool hasTransition;
        Quaternion transitionTarget;
        readonly HashSet<int> uiFingers = new HashSet<int>();

        // 傾きセンサー
        public bool tiltMode;
        bool needCalib;
        Quaternion tiltCalib = Quaternion.identity;
        Vector3 viewGravity = Vector3.down;

        void OnEnable() { ETouch.EnhancedTouchSupport.Enable(); }

        public void SnapFocus()
        {
            focus = Target();
            focusVel = Vector3.zero;
            dist = distTarget;
        }

        public void SetView(Quaternion v, bool instant)
        {
            pYaw = pPitch = pRoll = 0;
            if (!attract) v *= Quaternion.AngleAxis(ModeYaw[viewMode], Vector3.up);
            if (instant) { V = v; hasTransition = false; }
            else { transitionTarget = v; hasTransition = true; }
        }

        /// <summary>コース上のフレームに対して「床が下」になり、進行方向が画面右になる視点。</summary>
        public static Quaternion ViewFor(Vector3 p, Quaternion q, Vector3 c)
        {
            var up = q * Vector3.up;
            var fwd = -(q * Vector3.right);
            // カメラが球の外側から見る向きを優先
            if (Vector3.Dot(p - c, -fwd) < -0.5f) fwd = -fwd;
            return Quaternion.LookRotation(fwd, up);
        }

        public void AddRoll(float deg) { pRoll += deg; }

        Vector3 Target() => follow ? Vector3.Lerp(center, follow.position, followAmount) : center;

        public static bool TiltAvailable => GravitySensor.current != null || Accelerometer.current != null;

        public bool SetTilt(bool on)
        {
            if (on)
            {
                if (GravitySensor.current != null) InputSystem.EnableDevice(GravitySensor.current);
                else if (Accelerometer.current != null) InputSystem.EnableDevice(Accelerometer.current);
                else return false;
                needCalib = true;
            }
            tiltMode = on;
            return true;
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            bool live = Time.timeScale > 0f;
            wheelCooldown -= dt;

            if (inputEnabled && live) ReadInput(dt);
            if (attract)
            {
                pYaw += 14f * dt;
                pPitch += Mathf.Sin(Time.unscaledTime * 0.4f) * 6f * dt;
            }

            if (hasTransition)
            {
                V = Quaternion.Slerp(V, transitionTarget, 1f - Mathf.Exp(-dt * 7f));
                if (Quaternion.Angle(V, transitionTarget) < 0.3f) { V = transitionTarget; hasTransition = false; }
            }
            else if (live || attract)
            {
                float k = 1f - Mathf.Exp(-dt * 16f);
                float y = pYaw * k, p = pPitch * k, r = pRoll * k;
                if (Mathf.Abs(pYaw) < 0.01f) y = pYaw;
                if (Mathf.Abs(pPitch) < 0.01f) p = pPitch;
                if (Mathf.Abs(pRoll) < 0.01f) r = pRoll;
                pYaw -= y; pPitch -= p; pRoll -= r;
                V = Quaternion.Normalize(V * Quaternion.AngleAxis(y, Vector3.up) * Quaternion.AngleAxis(p, Vector3.right) * Quaternion.AngleAxis(r, Vector3.forward));
            }

            // 傾きセンサー → 画面空間の重力
            Vector3 vgTarget = Vector3.down;
            if (tiltMode && TryReadDeviceGravity(out var vg))
            {
                if (needCalib) { tiltCalib = Quaternion.FromToRotation(vg, Vector3.down); needCalib = false; }
                vgTarget = tiltCalib * vg;
            }
            viewGravity = Vector3.Slerp(viewGravity, vgTarget, 1f - Mathf.Exp(-dt * 10f)).normalized;
            Physics.gravity = V * viewGravity * gravity;

            // カメラ
            dist = Mathf.Lerp(dist, distTarget, 1f - Mathf.Exp(-dt * 8f));
            focus = Vector3.SmoothDamp(focus, Target(), ref focusVel, 0.22f, Mathf.Infinity, dt);
            camPitch = Mathf.Lerp(camPitch, attract ? 0f : ModePitch[viewMode], 1f - Mathf.Exp(-dt * 6f));
            var camRot = V * Quaternion.AngleAxis(camPitch, Vector3.right);
            cam.transform.SetPositionAndRotation(focus - camRot * Vector3.forward * dist, camRot);
            if (sun) sun.transform.rotation = V * Quaternion.Euler(48f, -35f, 0f);
        }

        static bool TryReadDeviceGravity(out Vector3 vg)
        {
            Vector3 g;
            if (GravitySensor.current != null && GravitySensor.current.enabled) g = GravitySensor.current.gravity.ReadValue();
            else if (Accelerometer.current != null && Accelerometer.current.enabled) g = Accelerometer.current.acceleration.ReadValue();
            else { vg = Vector3.down; return false; }
            // デバイス座標（z が画面手前向き）→ ビュー空間（z が画面奥向き）
            vg = new Vector3(g.x, g.y, -g.z);
            if (vg.sqrMagnitude < 0.01f) { vg = Vector3.down; return false; }
            vg.Normalize();
            return true;
        }

        void ReadInput(float dt)
        {
            var kb = Keyboard.current;
            float sens = 220f / Mathf.Max(200f, Screen.height);

            if (kb != null)
            {
                if (snapMode)
                {
                    if (kb.qKey.wasPressedThisFrame) Snap(ref pRoll, -90);
                    if (kb.eKey.wasPressedThisFrame) Snap(ref pRoll, 90);
                    if (kb.aKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame) Snap(ref pYaw, -90);
                    if (kb.dKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame) Snap(ref pYaw, 90);
                    if (kb.wKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame) Snap(ref pPitch, -90);
                    if (kb.sKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame) Snap(ref pPitch, 90);
                }
                else
                {
                    float r = 0, y = 0, p = 0;
                    if (kb.qKey.isPressed) r -= 1;
                    if (kb.eKey.isPressed) r += 1;
                    if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) y -= 1;
                    if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) y += 1;
                    if (kb.wKey.isPressed || kb.upArrowKey.isPressed) p -= 1;
                    if (kb.sKey.isPressed || kb.downArrowKey.isPressed) p += 1;
                    float boost = kb.leftShiftKey.isPressed ? 0.4f : 1f; // Shift で微調整
                    pRoll += r * rollSpeed * boost * dt;
                    pYaw += y * tiltSpeed * boost * dt;
                    pPitch += p * tiltSpeed * boost * dt;
                }
                if (kb.zKey.isPressed || kb.minusKey.isPressed) distTarget += 12f * dt;
                if (kb.xKey.isPressed || kb.equalsKey.isPressed) distTarget -= 12f * dt;
            }

            if (!snapMode) pRoll += uiRoll * rollSpeed * dt;

            // タッチ
            var touches = ETouch.Touch.activeTouches;
            var valid = new List<ETouch.Touch>();
            foreach (var t in touches)
            {
                if (t.phase == UnityEngine.InputSystem.TouchPhase.Began && UIKit.IsOverUI(t.screenPosition)) uiFingers.Add(t.finger.index);
                if (t.phase == UnityEngine.InputSystem.TouchPhase.Ended || t.phase == UnityEngine.InputSystem.TouchPhase.Canceled) { uiFingers.Remove(t.finger.index); continue; }
                if (!uiFingers.Contains(t.finger.index)) valid.Add(t);
            }
            bool touching = touches.Count > 0;
            if (valid.Count == 1)
            {
                var d = valid[0].delta;
                pYaw += d.x * sens;
                pPitch -= d.y * sens;
            }
            else if (valid.Count >= 2)
            {
                var a = valid[0]; var b = valid[1];
                Vector2 now = b.screenPosition - a.screenPosition;
                Vector2 prev = (b.screenPosition - b.delta) - (a.screenPosition - a.delta);
                if (prev.sqrMagnitude > 100f && now.sqrMagnitude > 100f)
                {
                    pRoll -= Vector2.SignedAngle(prev, now);
                    distTarget *= prev.magnitude / now.magnitude;
                }
            }

            // マウス
            var mouse = Mouse.current;
            if (mouse != null && !touching)
            {
                Vector2 mp = mouse.position.ReadValue();
                if (mouse.leftButton.wasPressedThisFrame) mouseDragL = !UIKit.IsOverUI(mp);
                if (mouse.rightButton.wasPressedThisFrame) mouseDragR = !UIKit.IsOverUI(mp);
                if (!mouse.leftButton.isPressed) mouseDragL = false;
                if (!mouse.rightButton.isPressed) mouseDragR = false;
                var md = mouse.delta.ReadValue();
                if (mouseDragL) { pYaw += md.x * sens; pPitch -= md.y * sens; }
                if (mouseDragR) { pRoll += md.x * sens; } // 右ドラッグ左右で回転

                float sc = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(sc) > 0.001f && !UIKit.IsOverUI(mp))
                {
                    float notches = Mathf.Abs(sc) >= 20f ? sc / 120f : sc;
                    bool ctrl = kb != null && (kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed);
                    if (ctrl) distTarget -= notches * 1.5f;
                    else if (snapMode) { if (wheelCooldown <= 0) { Snap(ref pRoll, notches > 0 ? -90 : 90); wheelCooldown = 0.25f; } }
                    else pRoll -= notches * 15f; // ホイール1ノッチ=15°、なめらかに回る
                }
            }
            distTarget = Mathf.Clamp(distTarget, minDist, maxDist);
        }

        void Snap(ref float pending, float deg)
        {
            pending += deg;
            Sfx.Play(Sfx.I?.rotate, 0.35f);
        }
    }
}
