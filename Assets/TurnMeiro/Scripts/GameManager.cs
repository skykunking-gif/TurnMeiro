using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace TurnMeiro
{
    /// <summary>ゲーム全体の進行・UI・ステージ生成。シーンにはこれを1つ置くだけで動く。</summary>
    public class GameManager : MonoBehaviour
    {
        public static GameManager I;

        [Header("マテリアル（URP Lit）")]
        public Material opaqueMaterial;
        public Material transparentMaterial;

        enum State { Title, Playing, Paused, Cleared }
        State state;

        StageView view;
        Camera cam;
        Light sun;
        GameObject levelRoot;
        TrackBuilder builder;
        Ball ball;
        float shellR = 10f;
        int levelIndex;
        float timer;
        int falls;
        Checkpoint lastCp;
        bool dying;
        float freezeTimer;
        float respawnTimer;

        // UI
        RectTransform titleRoot, hudRoot, pauseRoot, clearRoot;
        Text hudStage, hudTime, hintText, toastText, clearTitle, clearStars, clearInfo;
        Button snapBtn, tiltBtn, viewBtn, nextBtn;
        HoldButton holdL, holdR;
        readonly List<Text> stageLabels = new List<Text>();
        float toastTimer, hintTimer;

        void Awake()
        {
            I = this;
            Palette.opaqueBase = opaqueMaterial;
            Palette.transparentBase = transparentMaterial;

            Application.targetFrameRate = 60;
            Time.fixedDeltaTime = 1f / 120f;
            Physics.defaultSolverIterations = 12;
            Physics.defaultSolverVelocityIterations = 4;

            cam = Camera.main;
            if (cam == null)
            {
                var cgo = new GameObject("Main Camera") { tag = "MainCamera" };
                cam = cgo.AddComponent<Camera>();
                cgo.AddComponent<AudioListener>();
            }
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.06f, 0.07f, 0.12f);
            cam.fieldOfView = 42f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 200f;
            var camData = cam.GetUniversalAdditionalCameraData();
            if (camData != null) camData.renderPostProcessing = true;

            foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.type == LightType.Directional) { sun = l; break; }
            if (sun == null)
            {
                sun = new GameObject("Sun").AddComponent<Light>();
                sun.type = LightType.Directional;
            }
            sun.intensity = 1.25f;
            sun.color = new Color(1f, 0.96f, 0.9f);
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.6f;

            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.42f, 0.44f, 0.52f);

            gameObject.AddComponent<Sfx>();
            view = gameObject.AddComponent<StageView>();
            view.cam = cam;
            view.sun = sun;
            view.SetViewMode(PlayerPrefs.GetInt("viewMode", 0));

            ball = Ball.Create(null);
            SetFrozen(true);
            MigrateRecords();

            BuildUI();
        }

        void Start() { ShowTitle(); }

        /// <summary>5ステージ時代の記録（番号で保存）を、8ステージ版の新しい番号へ移す。1回だけ実行。</summary>
        static void MigrateRecords()
        {
            if (PlayerPrefs.GetInt("recordsVersion", 1) >= 2) return;
            int[] newIndexOf = { 0, 2, 4, 5, 7 };   // 旧ステージ1〜5の移動先
            var best = new float[newIndexOf.Length];
            var stars = new int[newIndexOf.Length];
            for (int i = 0; i < newIndexOf.Length; i++)
            {
                best[i] = PlayerPrefs.GetFloat("best_" + i, 0f);
                stars[i] = PlayerPrefs.GetInt("stars_" + i, 0);
                PlayerPrefs.DeleteKey("best_" + i);
                PlayerPrefs.DeleteKey("stars_" + i);
            }
            for (int i = 0; i < newIndexOf.Length; i++)
            {
                if (best[i] > 0f) PlayerPrefs.SetFloat("best_" + newIndexOf[i], best[i]);
                if (stars[i] > 0) PlayerPrefs.SetInt("stars_" + newIndexOf[i], stars[i]);
            }
            PlayerPrefs.SetInt("recordsVersion", 2);
            PlayerPrefs.Save();
        }

        // ================= ステージ生成 =================
        void BuildLevel(int i)
        {
            if (levelRoot) Destroy(levelRoot);
            levelRoot = new GameObject("Level");
            builder = new TrackBuilder(levelRoot.transform);
            Levels.All[i].build(builder);
            builder.Finish();

            // 中心合わせと外殻の大きさ
            var bounds = new Bounds(builder.samples[0], Vector3.zero);
            foreach (var s in builder.samples) bounds.Encapsulate(s);
            var c = bounds.center;
            float r = 0;
            foreach (var s in builder.samples) r = Mathf.Max(r, Vector3.Distance(s, c));
            shellR = r + 1.8f;
            levelRoot.transform.position = -c;

            var shell = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            shell.name = "Shell";
            DestroyImmediate(shell.GetComponent<Collider>());
            shell.transform.SetParent(levelRoot.transform, false);
            shell.transform.position = Vector3.zero;
            shell.transform.localScale = Vector3.one * shellR * 2f;
            var sr = shell.GetComponent<MeshRenderer>();
            sr.sharedMaterial = Palette.Glass(new Color(0.65f, 0.85f, 1f, 0.09f));
            sr.shadowCastingMode = ShadowCastingMode.Off;

            var ring = new GameObject("Equator");
            ring.transform.SetParent(levelRoot.transform, false);
            ring.transform.SetPositionAndRotation(Vector3.zero, builder.start.q);
            ring.AddComponent<MeshFilter>().sharedMesh = MeshUtil.Torus(shellR, 0.2f, 96, 10);
            var rr = ring.AddComponent<MeshRenderer>();
            rr.sharedMaterial = Palette.Mat(new Color(0.45f, 0.25f, 0.85f), 0.8f, 0.5f);
            rr.shadowCastingMode = ShadowCastingMode.Off;

            // 番号マーカー（チェックポイントの位置に小さな柱）
            view.center = Vector3.zero;
        }

        Frame WorldFrame(Frame local) => new Frame(levelRoot.transform.TransformPoint(local.p), local.q);

        void SetFrozen(bool frozen)
        {
            var rb = ball.rb;
            if (frozen)
            {
                if (!rb.isKinematic)
                {
                    rb.linearVelocity = Vector3.zero;
                    rb.angularVelocity = Vector3.zero;
                }
                rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                rb.isKinematic = true;
            }
            else
            {
                rb.isKinematic = false;
                rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }
        }

        void PlaceBall(Frame f, float freeze)
        {
            ball.gameObject.SetActive(true);
            SetFrozen(true);
            var p = f.p + f.Up * (Ball.Radius + 0.06f);
            ball.rb.position = p;
            ball.transform.position = p;
            ball.GetComponent<TrailRenderer>().Clear();
            freezeTimer = freeze;
        }

        // ================= 進行 =================
        void ShowTitle()
        {
            state = State.Title;
            Time.timeScale = 1f;
            BuildLevel(Mathf.Clamp(levelIndex, 0, Levels.All.Length - 1));
            PlaceBall(WorldFrame(builder.start), 9999f);
            view.attract = true;
            view.inputEnabled = false;
            view.follow = null;
            view.distTarget = shellR * 2.9f;
            view.SetView(Quaternion.Euler(25f, 30f, 0f), true);
            view.SnapFocus();
            RefreshStageLabels();
            titleRoot.gameObject.SetActive(true);
            hudRoot.gameObject.SetActive(false);
            pauseRoot.gameObject.SetActive(false);
            clearRoot.gameObject.SetActive(false);
        }

        public void StartLevel(int i)
        {
            levelIndex = i;
            BuildLevel(i);
            state = State.Playing;
            Time.timeScale = 1f;
            timer = 0;
            falls = 0;
            lastCp = null;
            dying = false;
            var st = WorldFrame(builder.start);
            PlaceBall(st, 0.8f);
            view.attract = false;
            view.inputEnabled = true;
            view.follow = ball.transform;
            view.distTarget = 15f;
            view.SetView(StageView.ViewFor(st.p, st.q, Vector3.zero), false);

            titleRoot.gameObject.SetActive(false);
            hudRoot.gameObject.SetActive(true);
            pauseRoot.gameObject.SetActive(false);
            clearRoot.gameObject.SetActive(false);
            hudStage.text = $"STAGE {i + 1}  {Levels.All[i].name}";
            hintText.text = Levels.All[i].hint;
            hintTimer = 9f;
            Toast($"STAGE {i + 1}", 1.6f);
        }

        /// <summary>玉が壊れた / 落ちた。最後のチェックポイントから再開。</summary>
        public void Kill(string msg = "アウト！")
        {
            if (state != State.Playing || dying || freezeTimer > 0) return;
            dying = true;
            falls++;
            Sfx.Play(Sfx.I?.fail, 0.8f);
            Burst(ball.transform.position, new Color(0.85f, 0.87f, 0.92f), 14, 4f, 1.2f);
            SetFrozen(true);
            ball.gameObject.SetActive(false);
            respawnTimer = 0.9f;
            Toast(msg, 1f);
        }

        void Respawn()
        {
            dying = false;
            var f = lastCp != null ? WorldFrame(lastCp.frame) : WorldFrame(builder.start);
            PlaceBall(f, 0.7f);
            view.SetView(StageView.ViewFor(f.p, f.q, Vector3.zero), false);
        }

        public void OnCheckpoint(Checkpoint cp)
        {
            if (state != State.Playing || dying || cp.reached) return;
            cp.MarkReached();
            if (lastCp == null || cp.index > lastCp.index) lastCp = cp;
            Sfx.Play(Sfx.I?.checkpoint, 0.7f);
            Burst(cp.transform.position + cp.transform.up * 0.5f, new Color(0.4f, 1f, 0.5f), 10, 2.5f, 0.15f);
            Toast($"チェックポイント {cp.index}", 1.3f);
        }

        public void OnGoal()
        {
            if (state != State.Playing || dying) return;
            state = State.Cleared;
            view.inputEnabled = false;
            Sfx.Play(Sfx.I?.goal, 0.9f);
            var gp = builder.goal.transform.position + builder.goal.transform.up * 0.55f;
            Burst(gp, Palette.Yellow, 30, 5f, 0.12f, true);
            SetFrozen(true);

            var def = Levels.All[levelIndex];
            int stars = falls == 0 && timer <= def.par ? 3 : (falls <= 2 && timer <= def.par * 1.6f ? 2 : 1);
            string kBest = "best_" + levelIndex, kStars = "stars_" + levelIndex;
            float best = PlayerPrefs.GetFloat(kBest, 0f);
            bool newRecord = best <= 0f || timer < best;
            if (newRecord) PlayerPrefs.SetFloat(kBest, timer);
            if (stars > PlayerPrefs.GetInt(kStars, 0)) PlayerPrefs.SetInt(kStars, stars);
            PlayerPrefs.Save();

            bool last = levelIndex >= Levels.All.Length - 1;
            clearTitle.text = last ? "全ステージ制覇！" : "STAGE CLEAR!";
            clearStars.text = new string('★', stars) + new string('☆', 3 - stars);
            clearInfo.text = $"タイム  {FormatTime(timer)}{(newRecord ? "  <color=#ffd84a>NEW RECORD!</color>" : "")}\n" +
                             $"落下  {falls} 回\n" +
                             $"<size=26><color=#aab>★3条件: 落下0回 & {FormatTime(def.par)} 以内</color></size>";
            nextBtn.gameObject.SetActive(!last);
            Invoke(nameof(ShowClearPanel), 1.0f);
        }

        void ShowClearPanel()
        {
            if (state != State.Cleared) return;
            clearRoot.gameObject.SetActive(true);
        }

        void SetPaused(bool p)
        {
            if (state != State.Playing && state != State.Paused) return;
            state = p ? State.Paused : State.Playing;
            Time.timeScale = p ? 0f : 1f;
            pauseRoot.gameObject.SetActive(p);
        }

        void BackToCheckpoint()
        {
            SetPaused(false);
            if (state == State.Playing && !dying) Kill("リトライ");
        }

        void Update()
        {
            var kb = Keyboard.current;
            float dt = Time.deltaTime;

            if (respawnTimer > 0)
            {
                respawnTimer -= dt;
                if (respawnTimer <= 0 && state == State.Playing) Respawn();
            }

            if (state == State.Playing)
            {
                if (freezeTimer > 0)
                {
                    freezeTimer -= dt;
                    if (freezeTimer <= 0) SetFrozen(false);
                }
                else if (!dying)
                {
                    timer += dt;
                    if (ball.transform.position.magnitude > shellR - 0.4f) Kill("落下…");
                }
                hudTime.text = $"TIME {FormatTime(timer)}    落下 {falls}" + (lastCp != null ? $"    CP {lastCp.index}/{builder.checkpoints.Count}" : "");

                if (kb != null)
                {
                    if (kb.escapeKey.wasPressedThisFrame || kb.pKey.wasPressedThisFrame) SetPaused(true);
                    else if (kb.rKey.wasPressedThisFrame) Kill("リトライ");
                    else if (kb.tabKey.wasPressedThisFrame) ToggleSnap();
                    else if (kb.vKey.wasPressedThisFrame) CycleViewMode();
                }
            }
            else if (state == State.Paused)
            {
                if (kb != null && (kb.escapeKey.wasPressedThisFrame || kb.pKey.wasPressedThisFrame)) SetPaused(false);
            }
            else if (state == State.Title)
            {
                if (kb != null)
                    for (int i = 0; i < Levels.All.Length && i < 9; i++)
                        if (kb[(Key)((int)Key.Digit1 + i)].wasPressedThisFrame) StartLevel(i);
            }
            else if (state == State.Cleared && kb != null)
            {
                if (clearRoot.gameObject.activeSelf && (kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame))
                {
                    if (levelIndex < Levels.All.Length - 1) StartLevel(levelIndex + 1); else ShowTitle();
                }
            }

            // 画面ボタンの回転
            StageView.uiRoll = (holdR != null && holdR.held ? 1f : 0f) - (holdL != null && holdL.held ? 1f : 0f);

            // トースト・ヒント
            toastTimer -= Time.unscaledDeltaTime;
            var tc = toastText.color; tc.a = Mathf.Clamp01(toastTimer * 2.5f); toastText.color = tc;
            hintTimer -= Time.unscaledDeltaTime;
            var hc = hintText.color; hc.a = Mathf.Clamp01(hintTimer); hintText.color = hc;
        }

        void ToggleSnap()
        {
            view.snapMode = !view.snapMode;
            UIKit.LabelOf(snapBtn).text = view.snapMode ? "90°モード: ON" : "90°モード: OFF";
            Toast(view.snapMode ? "90°ずつ回転" : "無段階回転", 1f);
        }

        void CycleViewMode()
        {
            int m = (view.viewMode + 1) % StageView.ViewModeNames.Length;
            view.SetViewMode(m);
            PlayerPrefs.SetInt("viewMode", m);
            PlayerPrefs.Save();
            UIKit.LabelOf(viewBtn).text = "視点: " + StageView.ViewModeNames[m];
            Toast("視点: " + StageView.ViewModeNames[m], 1f);
        }

        void ToggleTilt()
        {
            bool on = !view.tiltMode;
            if (!view.SetTilt(on)) { Toast("傾きセンサーがありません", 1.2f); return; }
            UIKit.LabelOf(tiltBtn).text = on ? "傾き: ON" : "傾き: OFF";
            Toast(on ? "本体を傾けて重力を操作（今の持ち方が基準）" : "傾き操作 OFF", 1.6f);
        }

        void Toast(string msg, float time)
        {
            toastText.text = msg;
            toastTimer = time;
        }

        static string FormatTime(float t)
        {
            int m = (int)(t / 60f);
            float s = t - m * 60;
            return $"{m:00}:{s:00.0}";
        }

        void Burst(Vector3 p, Color c, int n, float speed, float size, bool multiColor = false)
        {
            Color[] cols = { Palette.Yellow, Palette.Red, Palette.Blue, Palette.Green, Palette.Pink, Palette.Teal };
            for (int i = 0; i < n; i++)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.name = "Fx";
                var col = multiColor ? cols[i % cols.Length] : c;
                go.GetComponent<Renderer>().sharedMaterial = Palette.Mat(col, 0.6f, 0.3f, col * 0.6f);
                go.transform.position = p + Random.insideUnitSphere * 0.15f;
                go.transform.rotation = Random.rotation;
                go.transform.localScale = Vector3.one * size * Random.Range(0.6f, 1.2f);
                var bc = go.GetComponent<BoxCollider>();
                bc.size = Vector3.one * 0.5f;
                var rb = go.AddComponent<Rigidbody>();
                rb.mass = 0.05f;
                rb.linearVelocity = Random.insideUnitSphere * speed - Physics.gravity.normalized * speed * 0.4f;
                rb.angularVelocity = Random.insideUnitSphere * 15f;
                go.layer = 2; // Ignore Raycast
                Destroy(go, Random.Range(1.2f, 2.2f));
            }
        }

        // ================= UI =================
        void BuildUI()
        {
            var canvas = UIKit.MakeCanvas(transform);
            var root = canvas.transform;
            Color dim = new Color(0.02f, 0.03f, 0.08f, 0.72f);
            Color btn = new Color(0.22f, 0.25f, 0.42f, 0.92f);
            Color accent = new Color(0.95f, 0.62f, 0.12f, 0.95f);

            // ---------- タイトル ----------
            titleRoot = UIKit.Stretch(root, "Title");
            UIKit.Label(titleRoot, "Logo", "TURN MEIRO", 120, TextAnchor.MiddleCenter, new Color(1f, 0.85f, 0.3f),
                new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -90), new Vector2(1400, 150)).fontStyle = FontStyle.Bold;
            UIKit.Label(titleRoot, "Sub", "― 回 転 迷 宮 ―", 46, TextAnchor.MiddleCenter, Color.white,
                new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -235), new Vector2(1200, 70));
            UIKit.Label(titleRoot, "Desc", "玉には触れられない。部屋ごと回して、重力で玉をゴールへ導け！", 32, TextAnchor.MiddleCenter, new Color(0.85f, 0.9f, 1f),
                new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -305), new Vector2(1600, 60));

            // ステージ選択：4つずつ2段に並べる
            int n = Levels.All.Length;
            const int perRow = 4;
            int rows = (n + perRow - 1) / perRow;
            for (int i = 0; i < n; i++)
            {
                int idx = i;
                int row = i / perRow, colN = Mathf.Min(perRow, n - row * perRow);
                float x = (i % perRow - (colN - 1) * 0.5f) * 330f;
                float y = -25f - (row - (rows - 1) * 0.5f) * 185f;
                var rt = UIKit.Rect(titleRoot, "Stage" + i, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(x, y), new Vector2(305, 165));
                var b = UIKit.Button(rt, "", 30, () => StartLevel(idx), btn);
                var lab = UIKit.LabelOf(b);
                lab.lineSpacing = 1.1f;
                stageLabels.Add(lab);
            }

            var helpBg = UIKit.Rect(titleRoot, "HelpBg", new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 30), new Vector2(1700, 210));
            UIKit.Panel(helpBg, dim, false);
            UIKit.Label(UIKit.Stretch(helpBg, "Help"),
                "<b>PC</b>　左ドラッグ / WASD・矢印 = 部屋を傾ける　　Q・E / ホイール / 右ドラッグ = 回転　　Shift = ゆっくり\n" +
                "　　　Z・X / Ctrl+ホイール = ズーム　　Tab = 90°モード　　V = 視点切替（斜め45°など）　　R = やり直し　　Esc = ポーズ\n" +
                "<b>スマホ</b>　スワイプ = 傾ける　　2本指ひねり = 回転　　ピンチ = ズーム　　「傾き」ボタンで本体の傾きでも操作",
                26, TextAnchor.MiddleCenter, new Color(0.9f, 0.92f, 1f));

            // ---------- HUD ----------
            hudRoot = UIKit.Stretch(root, "HUD");
            var info = UIKit.Rect(hudRoot, "Info", new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(24, -24), new Vector2(720, 120));
            UIKit.Panel(info, dim, false);
            hudStage = UIKit.Label(info, "Stage", "", 36, TextAnchor.UpperLeft, new Color(1f, 0.85f, 0.35f),
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(0, -12), new Vector2(-40, -24));
            hudTime = UIKit.Label(info, "Time", "", 30, TextAnchor.LowerLeft, Color.white,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(0, 10), new Vector2(-40, -24));

            var menuRt = UIKit.Rect(hudRoot, "Menu", new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-24, -24), new Vector2(180, 76));
            UIKit.Button(menuRt, "メニュー", 30, () => SetPaused(true), btn);
            var snapRt = UIKit.Rect(hudRoot, "Snap", new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-24, -112), new Vector2(260, 70));
            snapBtn = UIKit.Button(snapRt, "90°モード: OFF", 28, ToggleSnap, btn);
            var tiltRt = UIKit.Rect(hudRoot, "Tilt", new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-24, -194), new Vector2(260, 70));
            tiltBtn = UIKit.Button(tiltRt, "傾き: OFF", 28, ToggleTilt, btn);
            tiltBtn.gameObject.SetActive(StageView.TiltAvailable);
            var viewRt = UIKit.Rect(hudRoot, "View", new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1),
                new Vector2(-24, StageView.TiltAvailable ? -276 : -194), new Vector2(260, 70));
            viewBtn = UIKit.Button(viewRt, "視点: " + StageView.ViewModeNames[view.viewMode], 28, CycleViewMode, btn);

            var lRt = UIKit.Rect(hudRoot, "RotL", new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, 0), new Vector2(30, 30), new Vector2(230, 150));
            UIKit.Panel(lRt, new Color(0.2f, 0.3f, 0.6f, 0.55f));
            UIKit.Label(UIKit.Stretch(lRt, "L"), "◀ 左回転\n<size=22>(Q)</size>", 34, TextAnchor.MiddleCenter, Color.white);
            holdL = lRt.gameObject.AddComponent<HoldButton>();
            holdL.onDown = () => { if (view.snapMode) { view.AddRoll(-90); Sfx.Play(Sfx.I?.rotate, 0.35f); } };
            var rRt = UIKit.Rect(hudRoot, "RotR", new Vector2(1, 0), new Vector2(1, 0), new Vector2(1, 0), new Vector2(-30, 30), new Vector2(230, 150));
            UIKit.Panel(rRt, new Color(0.2f, 0.3f, 0.6f, 0.55f));
            UIKit.Label(UIKit.Stretch(rRt, "R"), "右回転 ▶\n<size=22>(E)</size>", 34, TextAnchor.MiddleCenter, Color.white);
            holdR = rRt.gameObject.AddComponent<HoldButton>();
            holdR.onDown = () => { if (view.snapMode) { view.AddRoll(90); Sfx.Play(Sfx.I?.rotate, 0.35f); } };

            hintText = UIKit.Label(hudRoot, "Hint", "", 30, TextAnchor.LowerCenter, new Color(0.95f, 0.97f, 1f),
                new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 50), new Vector2(1150, 120));
            toastText = UIKit.Label(root, "Toast", "", 70, TextAnchor.MiddleCenter, new Color(1f, 0.95f, 0.6f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 220), new Vector2(1400, 120));
            toastText.fontStyle = FontStyle.Bold;

            // ---------- ポーズ ----------
            pauseRoot = UIKit.Stretch(root, "Pause");
            UIKit.Panel(pauseRoot, new Color(0, 0, 0, 0.6f));
            UIKit.Label(pauseRoot, "PT", "ポーズ", 72, TextAnchor.MiddleCenter, Color.white,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 280), new Vector2(800, 110));
            string[] labels = { "再開", "チェックポイントへ戻る", "最初からやり直す", "タイトルへ" };
            System.Action[] acts =
            {
                () => SetPaused(false),
                BackToCheckpoint,
                () => { Time.timeScale = 1f; StartLevel(levelIndex); },
                () => { Time.timeScale = 1f; ShowTitle(); },
            };
            for (int i = 0; i < labels.Length; i++)
            {
                var rt = UIKit.Rect(pauseRoot, "PB" + i, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(0, 140 - i * 120), new Vector2(560, 96));
                UIKit.Button(rt, labels[i], 36, acts[i], i == 0 ? accent : btn);
            }

            // ---------- クリア ----------
            clearRoot = UIKit.Stretch(root, "Clear");
            UIKit.Panel(clearRoot, new Color(0, 0, 0, 0.45f));
            var box = UIKit.Rect(clearRoot, "Box", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900, 680));
            UIKit.Panel(box, new Color(0.08f, 0.09f, 0.18f, 0.94f));
            clearTitle = UIKit.Label(box, "CT", "STAGE CLEAR!", 76, TextAnchor.MiddleCenter, new Color(1f, 0.85f, 0.3f),
                new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -30), new Vector2(860, 110));
            clearTitle.fontStyle = FontStyle.Bold;
            clearStars = UIKit.Label(box, "CS", "★★★", 96, TextAnchor.MiddleCenter, new Color(1f, 0.8f, 0.2f),
                new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -145), new Vector2(860, 120));
            clearInfo = UIKit.Label(box, "CI", "", 38, TextAnchor.UpperCenter, Color.white,
                new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -285), new Vector2(860, 200));
            var nRt = UIKit.Rect(box, "Next", new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-280, 40), new Vector2(260, 100));
            nextBtn = UIKit.Button(nRt, "次へ ▶", 38, () => StartLevel(levelIndex + 1), accent);
            var rtRt = UIKit.Rect(box, "Retry", new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 40), new Vector2(260, 100));
            UIKit.Button(rtRt, "もう一度", 38, () => StartLevel(levelIndex), btn);
            var tRt = UIKit.Rect(box, "ToTitle", new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(280, 40), new Vector2(260, 100));
            UIKit.Button(tRt, "タイトル", 38, ShowTitle, btn);
        }

        void RefreshStageLabels()
        {
            for (int i = 0; i < stageLabels.Count; i++)
            {
                int st = PlayerPrefs.GetInt("stars_" + i, 0);
                float best = PlayerPrefs.GetFloat("best_" + i, 0f);
                string stars = st > 0 ? "<color=#ffd040>" + new string('★', st) + new string('☆', 3 - st) + "</color>" : "<color=#8890a8>☆☆☆</color>";
                string bt = best > 0 ? FormatTime(best) : "--:--.-";
                stageLabels[i].text = $"<size=26><color=#9fb4ff>STAGE {i + 1}</color></size>\n<b>{Levels.All[i].name}</b>\n{stars}\n<size=24>BEST {bt}</size>";
            }
        }
    }
}
