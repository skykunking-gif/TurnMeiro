using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace TurnMeiro
{
    /// <summary>uGUI をコードから組み立てるための小さなヘルパー。</summary>
    public static class UIKit
    {
        public static Font font;
        static readonly List<RaycastResult> hits = new List<RaycastResult>();

        public static Canvas MakeCanvas(Transform parent)
        {
            // 同梱フォント（Resources/Fonts）。WebGL では OS のフォントを使えないため必須。
            // ゲームで使う文字だけに絞ってあるので、新しい漢字を使ったら Tools/make_font_subset.py で作り直す。
            font = Resources.Load<Font>("Fonts/NotoSansJP-Medium");
            if (font == null)
                font = Font.CreateDynamicFontFromOSFont(new[]
                {
                    "Yu Gothic UI", "Meiryo UI", "Meiryo", "MS Gothic", "Hiragino Sans", "Hiragino Kaku Gothic ProN",
                    "Noto Sans CJK JP", "Noto Sans JP", "Droid Sans Fallback", "Arial"
                }, 32);

            var go = new GameObject("Canvas");
            go.transform.SetParent(parent, false);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            go.AddComponent<GraphicRaycaster>();

            if (EventSystem.current == null)
            {
                var es = new GameObject("EventSystem");
                es.transform.SetParent(parent, false);
                es.AddComponent<EventSystem>();
                es.AddComponent<InputSystemUIInputModule>();
            }
            return canvas;
        }

        public static bool IsOverUI(Vector2 screenPos)
        {
            if (EventSystem.current == null) return false;
            var ped = new PointerEventData(EventSystem.current) { position = screenPos };
            hits.Clear();
            EventSystem.current.RaycastAll(ped, hits);
            return hits.Count > 0;
        }

        public static RectTransform Rect(Transform parent, string name, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = aMin; rt.anchorMax = aMax; rt.pivot = pivot;
            rt.anchoredPosition = pos; rt.sizeDelta = size;
            return rt;
        }

        public static RectTransform Stretch(Transform parent, string name)
        {
            return Rect(parent, name, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        }

        public static Image Panel(RectTransform rt, Color c, bool raycast = true)
        {
            var img = rt.gameObject.AddComponent<Image>();
            img.color = c;
            img.raycastTarget = raycast;
            return img;
        }

        public static Text Label(RectTransform rt, string text, int size, TextAnchor align, Color c, bool shadow = true)
        {
            var t = rt.gameObject.AddComponent<Text>();
            t.font = font;
            t.text = text;
            t.fontSize = size;
            t.alignment = align;
            t.color = c;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.supportRichText = true;
            if (shadow)
            {
                var s = rt.gameObject.AddComponent<Shadow>();
                s.effectColor = new Color(0, 0, 0, 0.6f);
                s.effectDistance = new Vector2(2, -2);
            }
            return t;
        }

        public static Text Label(Transform parent, string name, string text, int size, TextAnchor align, Color c,
            Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 sizeDelta)
        {
            return Label(Rect(parent, name, aMin, aMax, pivot, pos, sizeDelta), text, size, align, c);
        }

        public static Button Button(RectTransform rt, string text, int size, Action onClick, Color bg, Color? fg = null)
        {
            var img = Panel(rt, bg);
            var b = rt.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            var cb = b.colors;
            cb.highlightedColor = new Color(1.15f, 1.15f, 1.15f, 1f);
            cb.pressedColor = new Color(0.75f, 0.75f, 0.75f, 1f);
            cb.fadeDuration = 0.06f;
            b.colors = cb;
            var outline = rt.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(1, 1, 1, 0.25f);
            outline.effectDistance = new Vector2(2, -2);
            var lab = Label(Stretch(rt, "Label"), text, size, TextAnchor.MiddleCenter, fg ?? Color.white);
            b.onClick.AddListener(() => { Sfx.Play(Sfx.I?.click, 0.5f); onClick?.Invoke(); });
            return b;
        }

        public static Text LabelOf(Button b) => b.GetComponentInChildren<Text>();
    }

    /// <summary>押している間だけ有効なボタン（スマホの回転ボタン用）。</summary>
    public class HoldButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        public bool held;
        public Action onDown;
        Image img;
        Color baseColor;

        void Awake() { img = GetComponent<Image>(); if (img) baseColor = img.color; }

        public void OnPointerDown(PointerEventData e)
        {
            held = true;
            onDown?.Invoke();
            if (img) img.color = baseColor * 1.4f;
        }

        public void OnPointerUp(PointerEventData e)
        {
            held = false;
            if (img) img.color = baseColor;
        }

        void OnDisable() { held = false; if (img) img.color = baseColor; }
    }
}
