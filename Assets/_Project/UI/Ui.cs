using System;
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TerritoryIO.V2
{
    /// <summary>
    /// Builds version 2's UI in code, in the farm style of the PRD's style guide: chunky rounded shapes with a
    /// thick dark outline, wood frames with cream inside, bold rounded font with an outline. Portrait,
    /// reference 1080 x 1920, "Scale With Screen Size" match 0.5, safe-area aware.
    /// (The PRD names TextMeshPro; uGUI Text with an outline is used so nothing has to be imported in Unity.)
    /// </summary>
    public static class Ui
    {
        public static readonly Vector2 Center = new Vector2(0.5f, 0.5f);
        public static readonly Vector2 Top = new Vector2(0.5f, 1f);
        public static readonly Vector2 Bottom = new Vector2(0.5f, 0f);

        /// <summary>Style guide 4 and 6: the smallest text, and the smallest area a finger has to hit (about 48 dp).</summary>
        public const int MinText = 28;
        public const float MinTap = 132f;

        private static Font display, body;

        public static Font Display
        {
            get
            {
                if (display == null) display = Resources.Load<Font>("Fonts/" + Theme.DisplayFont);
                if (display == null) display = TerritoryIO.View.UiKit.Font;
                return display;
            }
        }

        public static Font Body
        {
            get
            {
                if (body == null) body = Resources.Load<Font>("Fonts/" + Theme.BodyFont);
                if (body == null) body = Display;
                return body;
            }
        }

        public static Canvas Canvas(string name, int order)
        {
            var go = new GameObject(name);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = order;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 1920);
            scaler.matchWidthOrHeight = 0.5f;
            go.AddComponent<GraphicRaycaster>();
            TerritoryIO.View.UiKit.EnsureEventSystem();
            return canvas;
        }

        /// <summary>A full-screen child that stays inside the phone's safe area (notch, rounded corners).</summary>
        public static RectTransform SafeArea(Transform canvas)
        {
            var go = new GameObject("SafeArea", typeof(RectTransform));
            go.transform.SetParent(canvas, false);
            var rt = (RectTransform)go.transform;
            Stretch(rt);
            go.AddComponent<SafeAreaFitter>();
            return rt;
        }

        /// <summary>The safe area in canvas units, worked out here because the canvas gets its scale one frame later.</summary>
        public static Vector2 SafeSize()
        {
            float byWidth = Mathf.Log(Mathf.Max(1, Screen.width) / 1080f, 2f), byHeight = Mathf.Log(Mathf.Max(1, Screen.height) / 1920f, 2f);
            return Screen.safeArea.size / Mathf.Pow(2f, (byWidth + byHeight) * 0.5f);
        }

        public static RectTransform Rect(GameObject go, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            go.transform.SetParent(parent, false);
            var rt = go.transform as RectTransform ?? go.AddComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        public static void Stretch(RectTransform rt, float inset = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = Center;
            rt.offsetMin = new Vector2(inset, inset);
            rt.offsetMax = new Vector2(-inset, -inset);
        }

        public static Image Image(Transform parent, string name, Color color, Sprite sprite = null)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = false;
            if (sprite != null && sprite.border != Vector4.zero) img.type = UnityEngine.UI.Image.Type.Sliced;
            return img;
        }

        /// <summary>A rounded box with the theme's dark outline.</summary>
        public static RectTransform Box(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, Color color, float outline = 5f, bool small = false)
        {
            var o = Image(parent, name, Theme.Outline, small ? Icons.RoundedSmall : Icons.Rounded);
            var rt = Rect(o.gameObject, parent, anchor, pos, size);
            if (outline <= 0f) { o.color = color; Gloss.On(o, 0.22f, 0.3f); return rt; }
            var face = Image(rt, "Face", color, small ? Icons.RoundedSmall : Icons.Rounded);
            Stretch(face.rectTransform, outline);
            Gloss.On(face, 0.22f, 0.3f);
            return rt;
        }

        /// <summary>Style guide 3: a drop shadow under something that floats, and a light line along its top edge.</summary>
        public static RectTransform Float(RectTransform box, bool shine = true, float drop = 8f)
        {
            var s = box.gameObject.AddComponent<Shadow>();
            var c = Theme.Outline; c.a = 0.35f;
            s.effectColor = c;
            s.effectDistance = new Vector2(0, -drop);
            if (!shine) return box;
            var line = Image(box, "Shine", new Color(1, 1, 1, 0.35f), Icons.RoundedSmall).rectTransform;
            line.anchorMin = new Vector2(0, 1); line.anchorMax = new Vector2(1, 1); line.pivot = new Vector2(0.5f, 1);
            line.offsetMin = new Vector2(24, -17); line.offsetMax = new Vector2(-24, -9);
            return box;
        }

        /// <summary>A pill of the round HUD: cream, floating; in a live event with a frame in the event's colour (style guide 10).</summary>
        public static RectTransform HudPill(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, Color? accent)
        {
            var box = Box(parent, name, anchor, pos, size, accent ?? Theme.Cream);
            Float(box, accent == null);
            if (accent != null) Stretch(Image(box, "Inner", Theme.Cream, Icons.Rounded).rectTransform, 13f);
            return box;
        }

        /// <summary>
        /// Makes the area that reacts to a finger at least MinTap wide and high, without changing how the button looks.
        /// The picture part of the button passes its taps up to the button, so this invisible child is enough.
        /// </summary>
        private static RectTransform HitArea(RectTransform button, Vector2 size)
        {
            float x = Mathf.Max(0, (MinTap - size.x) * 0.5f), y = Mathf.Max(0, (MinTap - size.y) * 0.5f);
            if (x <= 0 && y <= 0) return null;
            var hit = Image(button, "Hit", new Color(0, 0, 0, 0));
            hit.raycastTarget = true;
            Stretch(hit.rectTransform);
            hit.rectTransform.offsetMin = new Vector2(-x, -y);
            hit.rectTransform.offsetMax = new Vector2(x, y);
            return hit.rectTransform;
        }

        /// <summary>The same for a box that is made tappable by hand.</summary>
        public static void GrowTap(RectTransform box) => HitArea(box, box.sizeDelta);

        public static Color FaceColor(RectTransform box) => box.Find("Face") is Transform f ? f.GetComponent<Image>().color : box.GetComponent<Image>().color;

        public static void SetFace(RectTransform box, Color c)
        {
            var f = box.Find("Face");
            (f != null ? f.GetComponent<Image>() : box.GetComponent<Image>()).color = c;
        }

        public static Text Label(Transform parent, string text, int size, Color color, Vector2 anchor, Vector2 pos, Vector2 box,
            TextAnchor align = TextAnchor.MiddleCenter, bool bodyFont = false, bool outline = true)
        {
            var go = new GameObject("Text", typeof(RectTransform), typeof(Text));
            Rect(go, parent, anchor, pos, box);
            var t = go.GetComponent<Text>();
            t.font = bodyFont ? Body : Display;
            t.fontSize = size;
            t.alignment = align;
            t.color = color;
            t.text = text;
            t.raycastTarget = false;
            t.supportRichText = true;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            if (outline && color != Theme.Outline)
            {
                var o = go.AddComponent<Outline>();
                o.effectColor = Theme.Outline;
                o.effectDistance = new Vector2(3f, -3f);
                var s = go.AddComponent<Shadow>();
                s.effectColor = new Color(0, 0, 0, 0.3f);
                s.effectDistance = new Vector2(0, -5f);
            }
            return t;
        }

        /// <summary>Dark text for cream panels (style guide: text on cream uses the outline colour, no outline).</summary>
        public static Text Ink(Transform parent, string text, int size, Vector2 anchor, Vector2 pos, Vector2 box, TextAnchor align = TextAnchor.MiddleCenter, bool bodyFont = true)
            => Label(parent, text, size, Theme.Outline, anchor, pos, box, align, bodyFont, false);

        public static Image Icon(Transform parent, Sprite s, Vector2 anchor, Vector2 pos, float size)
        {
            var img = Image(parent, "Icon", Color.white, s);
            img.type = UnityEngine.UI.Image.Type.Simple;
            img.preserveAspect = true;
            Rect(img.gameObject, parent, anchor, pos, new Vector2(size, size));
            return img;
        }

        /// <summary>
        /// A chunky button: outline, darker bottom edge, face, label; presses scale to 0.92 and bounce back.
        /// </summary>
        public static UButton Button(Transform parent, string label, ButtonStyle style, Vector2 anchor, Vector2 pos, Vector2 size,
            Action onClick, int fontSize = 52, string icon = null)
        {
            Theme.ButtonColors(style, out var face, out var edge);
            var root = new GameObject("Button_" + label, typeof(RectTransform), typeof(Image), typeof(Button));
            var rt = Rect(root, parent, anchor, pos, size);
            var hit = root.GetComponent<Image>();
            hit.sprite = Icons.Rounded; hit.type = UnityEngine.UI.Image.Type.Sliced; hit.color = Theme.Outline;

            Float(rt, false, 7f);
            var hitArea = HitArea(rt, size);

            var edgeImg = Image(rt, "Edge", edge, Icons.Rounded);
            Stretch(edgeImg.rectTransform, 5f);
            var faceImg = Image(rt, "Face", face, Icons.Rounded);
            Stretch(faceImg.rectTransform, 5f);
            faceImg.rectTransform.offsetMin = new Vector2(5f, 14f);
            Gloss.On(faceImg, 0.3f, 0.5f);
            var shine = Image(faceImg.rectTransform, "Shine", new Color(1, 1, 1, 0.3f), Icons.Rounded);
            shine.rectTransform.anchorMin = new Vector2(0, 0.62f); shine.rectTransform.anchorMax = new Vector2(1, 1);
            shine.rectTransform.offsetMin = new Vector2(12, 0); shine.rectTransform.offsetMax = new Vector2(-12, -6);

            var b = root.GetComponent<Button>();
            b.targetGraphic = faceImg;
            b.transition = Selectable.Transition.ColorTint;
            var cb = b.colors; cb.pressedColor = new Color(0.85f, 0.85f, 0.85f); cb.disabledColor = new Color(0.75f, 0.75f, 0.75f, 1f); b.colors = cb;
            var ub = new UButton { Root = rt, Button = b, Face = faceImg, Edge = edgeImg, Style = style, Hit = hitArea };
            if (onClick != null) b.onClick.AddListener(() => { Sfx.Play(Sfx.Kind.Tap); onClick(); });
            root.AddComponent<PressPunch>();

            float iconSize = Mathf.Min(size.y - 40, 90);
            if (!string.IsNullOrEmpty(icon))
            {
                ub.IconImage = Icon(faceImg.rectTransform, Icons.Get(icon, Theme.IconColor(icon)), new Vector2(0, 0.5f), new Vector2(iconSize * 0.5f + 18, 0), iconSize);
                ub.IconImage.rectTransform.pivot = Center;
            }
            ub.Text = Label(faceImg.rectTransform, label, fontSize, Theme.White, Center, Vector2.zero, size);
            Stretch(ub.Text.rectTransform);
            if (!string.IsNullOrEmpty(icon)) ub.Text.rectTransform.offsetMin = new Vector2(iconSize + 20, 0);
            ub.Text.horizontalOverflow = HorizontalWrapMode.Wrap;
            ub.Text.resizeTextForBestFit = true;
            ub.Text.resizeTextMinSize = Mathf.Min(MinText, fontSize);
            ub.Text.resizeTextMaxSize = fontSize;
            return ub;
        }

        /// <summary>Makes a whole box one button with the press feedback (PRD Store GP-4: the whole container is tappable).</summary>
        public static void Tappable(RectTransform box, Action onTap)
        {
            var img = box.GetComponent<Image>();
            img.raycastTarget = true;
            var b = box.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            b.transition = Selectable.Transition.None;
            b.onClick.AddListener(() => { Sfx.Play(Sfx.Kind.Tap); onTap(); });
            box.gameObject.AddComponent<PressPunch>();
            GrowTap(box);
        }

        /// <summary>A round icon button (settings gear, close X).</summary>
        public static UButton IconButton(Transform parent, string icon, ButtonStyle style, Vector2 anchor, Vector2 pos, float size, Action onClick)
        {
            var b = Button(parent, "", style, anchor, pos, new Vector2(size, size), onClick, 40);
            var img = Icon(b.Face.rectTransform, Icons.Get(icon, Theme.White), Center, Vector2.zero, size * 0.62f);
            Stretch(img.rectTransform, size * 0.16f);
            b.IconImage = img;
            return b;
        }

        /// <summary>The red X of pop-ups.</summary>
        public static UButton CloseButton(Transform frame, Vector2 pos, Action onClose)
        {
            var b = IconButton(frame, "x", ButtonStyle.Danger, new Vector2(1, 1), pos, 110, onClose);
            b.Root.name = "Button_X";
            return b;
        }

        /// <summary>The red notification dot (white outline), top-right of a button.</summary>
        public static RectTransform Dot(Transform parent, float size = 44f)
        {
            var o = Image(parent, "Dot", Theme.White, Icons.CircleSprite);
            var rt = Rect(o.gameObject, parent, new Vector2(1, 1), new Vector2(-6, -6), new Vector2(size, size));
            var f = Image(rt, "Face", Theme.BarnRed, Icons.CircleSprite);
            Stretch(f.rectTransform, 5f);
            rt.gameObject.AddComponent<Wiggle>();
            o.gameObject.SetActive(false);
            return rt;
        }

        /// <summary>Shows how many things wait on a dot (style guide 5: "an optional number"); 0 hides it, -1 is a dot without a number.</summary>
        public static void SetDot(RectTransform dot, int count)
        {
            dot.gameObject.SetActive(count != 0);
            var t = dot.GetComponentInChildren<Text>(true);
            if (count > 0 && t == null)
            {
                dot.sizeDelta = new Vector2(56, 56);
                t = Label(dot, "", 34, Theme.White, Center, Vector2.zero, new Vector2(56, 56));
            }
            if (t != null) t.text = count > 9 ? "9+" : count > 0 ? count.ToString() : "";
        }

        /// <summary>The colour of a panel's ribbon title, with its darker folded ends.</summary>
        public static void SetRibbon(RectTransform panel, Color c)
        {
            foreach (Transform t in panel)
                if (t.name == "Ribbon") SetFace((RectTransform)t, c);
                else if (t.name == "RibbonEnd") SetFace((RectTransform)t, Color.Lerp(c, Theme.Outline, 0.35f));
        }

        /// <summary>A pop-up panel: wood frame, cream inside, ribbon title, red X (PRD component list).</summary>
        public static RectTransform Panel(Transform parent, string title, Vector2 size, Action onClose, out RectTransform inside)
        {
            var frame = Box(parent, "Panel_" + title, Center, Vector2.zero, size, Theme.Wood);
            Float(frame, true, 12f);
            inside = Box(frame, "Inside", Center, new Vector2(0, -20), size - new Vector2(56, 96), Theme.Cream, 4f);
            if (!string.IsNullOrEmpty(title))
            {
                float w = Mathf.Min(size.x - 300, 640);
                for (int side = -1; side <= 1; side += 2) // the folded ends, behind the ribbon
                    Box(frame, "RibbonEnd", Top, new Vector2(side * (w * 0.5f + 8), 8), new Vector2(90, 96), Theme.BarnRed, 5f, true);
                var ribbon = Box(frame, "Ribbon", Top, new Vector2(0, 30), new Vector2(w, 110), Theme.BarnRed);
                Float(ribbon, true, 6f);
                SetRibbon(frame, Theme.BarnRed);
                Label(ribbon, title, 58, Theme.White, Center, Vector2.zero, ribbon.sizeDelta);
            }
            if (onClose != null)
            {
                var x = CloseButton(frame, new Vector2(-10, -10), onClose);
                x.Root.pivot = new Vector2(0.7f, 0.7f);
            }
            return frame;
        }

        /// <summary>The sky background of a full screen (Store, Season Pass, Trading, Tiers): blocks taps on the lobby.</summary>
        public static Image ScreenBackground(Transform parent)
        {
            var bg = Image(parent, "Bg", Theme.Sky, Icons.White);
            Stretch(bg.rectTransform);
            Gloss.On(bg, 0f, 0f, Theme.SkyLight);
            bg.raycastTarget = true;
            return bg;
        }

        /// <summary>The back button at the top-left corner of a full screen (PRD BB-5).</summary>
        public static UButton BackButton(Transform frame, Action onBack)
        {
            var b = IconButton(frame, "back", ButtonStyle.Secondary, new Vector2(0, 1), new Vector2(10, -10), 110, onBack);
            b.Root.pivot = new Vector2(0.3f, 0.7f);
            b.Root.name = "Back";
            return b;
        }

        /// <summary>Full-screen dim (dark brown, about 45%) that closes the pop-up when tapped outside it.</summary>
        public static RectTransform Dim(Transform parent, Action onTap)
        {
            var c = Theme.Outline; c.a = Theme.Dim;
            var img = Image(parent, "Dim", c, Icons.White);
            img.raycastTarget = true;
            Stretch(img.rectTransform);
            if (onTap != null)
            {
                var b = img.gameObject.AddComponent<Button>();
                b.transition = Selectable.Transition.None;
                b.onClick.AddListener(() => onTap());
            }
            return img.rectTransform;
        }

        /// <summary>A vertical scroll area; returns the content (add children, they stack top-down).</summary>
        public static RectTransform ScrollList(Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, float spacing, out ScrollRect scroll, bool horizontal = false)
        {
            var go = new GameObject("Scroll", typeof(RectTransform), typeof(Image), typeof(ScrollRect), typeof(RectMask2D));
            var rt = Rect(go, parent, anchor, pos, size);
            go.GetComponent<Image>().color = new Color(1, 1, 1, 0.001f);
            go.GetComponent<Image>().raycastTarget = true;
            scroll = go.GetComponent<ScrollRect>();
            scroll.horizontal = horizontal;
            scroll.vertical = !horizontal;
            scroll.movementType = ScrollRect.MovementType.Elastic;
            scroll.inertia = true;
            scroll.scrollSensitivity = 40f;

            var content = new GameObject("Content", typeof(RectTransform));
            var crt = (RectTransform)content.transform;
            crt.SetParent(rt, false);
            if (horizontal)
            {
                crt.anchorMin = new Vector2(0, 0); crt.anchorMax = new Vector2(0, 1); crt.pivot = new Vector2(0, 0.5f);
                var lg = content.AddComponent<HorizontalLayoutGroup>();
                lg.spacing = spacing; lg.childAlignment = TextAnchor.MiddleLeft; lg.padding = new RectOffset(16, 16, 8, 8);
                lg.childControlWidth = false; lg.childControlHeight = false; lg.childForceExpandWidth = false; lg.childForceExpandHeight = false;
                content.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            }
            else
            {
                crt.anchorMin = new Vector2(0, 1); crt.anchorMax = new Vector2(1, 1); crt.pivot = new Vector2(0.5f, 1f);
                var lg = content.AddComponent<VerticalLayoutGroup>();
                lg.spacing = spacing; lg.childAlignment = TextAnchor.UpperCenter; lg.padding = new RectOffset(8, 8, 16, 24);
                lg.childControlWidth = false; lg.childControlHeight = false; lg.childForceExpandWidth = false; lg.childForceExpandHeight = false;
                content.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            }
            crt.sizeDelta = Vector2.zero;
            scroll.content = crt;
            scroll.viewport = rt;
            return crt;
        }

        /// <summary>An empty row for layout groups (children placed with anchors inside it).</summary>
        public static RectTransform Row(Transform parent, float width, float height, string name = "Row")
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = new Vector2(width, height);
            var le = go.GetComponent<LayoutElement>();
            le.preferredWidth = width; le.preferredHeight = height;
            return rt;
        }

        /// <summary>A progress bar (wooden trough, green or gold fill, moving shine). Returns the fill to size with SetBar.</summary>
        public static RectTransform Bar(Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, Color fill)
        {
            var trough = Box(parent, "Bar", anchor, pos, size, Theme.WoodDark, 4f, true);
            var f = Box(trough, "Fill", new Vector2(0, 0.5f), new Vector2(8, 0), new Vector2(0, size.y - 16), fill, 0f, true);
            f.pivot = new Vector2(0, 0.5f);
            f.anchoredPosition = new Vector2(8, 0);
            f.gameObject.AddComponent<Shine>();
            return f;
        }

        public static void SetBar(RectTransform fill, float t)
        {
            var trough = (RectTransform)fill.parent;
            float w = (trough.sizeDelta.x - 16) * Mathf.Clamp01(t);
            fill.sizeDelta = new Vector2(w, fill.sizeDelta.y);
            fill.gameObject.SetActive(w > 2f);
        }

        /// <summary>Reward chip: icon + amount.</summary>
        public static RectTransform RewardChip(Transform parent, Reward r, Vector2 anchor, Vector2 pos, float height = 80, bool ink = true)
        {
            var go = new GameObject("Reward", typeof(RectTransform));
            var rt = Rect(go, parent, anchor, pos, new Vector2(height * 2.6f, height));
            Icon(rt, Icons.ForReward(r), new Vector2(0, 0.5f), new Vector2(height * 0.5f, 0), height);
            string amount = "x" + Fmt.Num(r.amount);
            if (ink) Ink(rt, amount, (int)(height * 0.55f), new Vector2(0, 0.5f), new Vector2(height * 1.75f, 0), new Vector2(height * 1.5f, height), TextAnchor.MiddleLeft, false);
            else Label(rt, amount, (int)(height * 0.55f), Theme.White, new Vector2(0, 0.5f), new Vector2(height * 1.75f, 0), new Vector2(height * 1.5f, height), TextAnchor.MiddleLeft);
            return rt;
        }

        public static void Clear(Transform t)
        {
            for (int i = t.childCount - 1; i >= 0; i--) UnityEngine.Object.Destroy(t.GetChild(i).gameObject);
        }
    }

    /// <summary>A built button and its parts.</summary>
    public class UButton
    {
        public RectTransform Root;
        public Button Button;
        public Image Face, Edge, IconImage;
        public Text Text;
        public ButtonStyle Style;
        /// <summary>The invisible finger area, when the button looks smaller than MinTap (else null).</summary>
        public RectTransform Hit;

        /// <summary>For small buttons close to others: how far the finger area goes past each side.</summary>
        public void HitPad(float left, float right, float bottom, float top)
        {
            if (Hit == null) return;
            Hit.offsetMin = new Vector2(-left, -bottom);
            Hit.offsetMax = new Vector2(right, top);
        }

        /// <summary>Only a picture of a button: what is under it takes the taps.</summary>
        public void Passive()
        {
            Root.GetComponent<Image>().raycastTarget = false;
            if (Hit != null) Hit.GetComponent<Image>().raycastTarget = false;
        }

        public void SetLabel(string s) { if (Text != null) Text.text = s; }

        public void SetStyle(ButtonStyle s)
        {
            Style = s;
            Theme.ButtonColors(s, out var f, out var e);
            Face.color = f; Edge.color = e;
        }

        public void SetEnabled(bool on, ButtonStyle normal)
        {
            Button.interactable = on;
            SetStyle(on ? normal : ButtonStyle.Disabled);
        }

        public bool Active { set => Root.gameObject.SetActive(value); }
    }

    /// <summary>Formats numbers: 1234 -> 1,234; 25300 -> 25.3K.</summary>
    public static class Fmt
    {
        public static string Num(long n)
        {
            if (n >= 1000000) return (n / 1000000f).ToString("0.#") + "M";
            if (n >= 100000) return (n / 1000f).ToString("0") + "K";
            if (n >= 10000) return (n / 1000f).ToString("0.#") + "K";
            return n.ToString("#,0");
        }
    }

    // ------------------------------------------------------------------------------------------ small components
    /// <summary>Keeps a full-screen rect inside Screen.safeArea.</summary>
    public class SafeAreaFitter : MonoBehaviour
    {
        private Rect last;
        private void Update()
        {
            var sa = Screen.safeArea;
            if (sa == last || Screen.width == 0) return;
            last = sa;
            var rt = (RectTransform)transform;
            rt.anchorMin = new Vector2(sa.xMin / Screen.width, sa.yMin / Screen.height);
            rt.anchorMax = new Vector2(sa.xMax / Screen.width, sa.yMax / Screen.height);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }
    }

    /// <summary>
    /// Light from above on a flat picture: brighter towards the top, a deeper shade of its own colour towards the bottom.
    /// It follows the picture's colour, so changing Image.color still works. Strength: theme.gloss in the back office.
    /// </summary>
    public class Gloss : BaseMeshEffect
    {
        public float Light, Shade;
        /// <summary>When set: the picture blends into this colour at the bottom (skies).</summary>
        public Color? Into;

        public static void On(Graphic g, float light, float shade, Color? into = null)
        {
            if (into == null && Theme.Gloss <= 0f) return;
            var e = g.gameObject.AddComponent<Gloss>();
            e.Light = light * Theme.Gloss; e.Shade = shade * Theme.Gloss; e.Into = into;
            g.SetVerticesDirty();
        }

        /// <summary>The colour at height t (0 = bottom, 1 = top) of a picture in colour c.</summary>
        public Color At(Color c, float t)
        {
            var r = Into != null ? Color.Lerp(Into.Value, c, t)
                : t >= 0.5f ? Color.Lerp(c, Color.white, Light * (t * 2f - 1f))
                : Color.Lerp(c, c * c, Shade * (1f - t * 2f));
            r.a = c.a;
            return r;
        }

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive() || vh.currentVertCount == 0) return;
            var v = new UIVertex();
            float lo = float.MaxValue, hi = float.MinValue;
            for (int i = 0; i < vh.currentVertCount; i++)
            {
                vh.PopulateUIVertex(ref v, i);
                lo = Mathf.Min(lo, v.position.y); hi = Mathf.Max(hi, v.position.y);
            }
            if (hi <= lo) return;
            for (int i = 0; i < vh.currentVertCount; i++)
            {
                vh.PopulateUIVertex(ref v, i);
                v.color = At(v.color, (v.position.y - lo) / (hi - lo));
                vh.SetUIVertex(v, i);
            }
        }
    }

    /// <summary>Press: scale to 0.92, release: bounce back with a small overshoot (style guide).</summary>
    public class PressPunch : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        private Coroutine running;
        public void OnPointerDown(PointerEventData e) => Go(0.92f, 0.06f);
        public void OnPointerUp(PointerEventData e) { if (isActiveAndEnabled) running = StartCoroutine(Tween.Punch(transform, 1f, 0.18f)); }
        private void Go(float to, float t)
        {
            if (!isActiveAndEnabled) return;
            if (running != null) StopCoroutine(running);
            running = StartCoroutine(Tween.Scale(transform, to, t));
        }
        private void OnDisable() => transform.localScale = Vector3.one;
    }

    /// <summary>Claimable things idle with a gentle wiggle (style guide 7).</summary>
    public class Wiggle : MonoBehaviour
    {
        public float Amount = 6f, Speed = 5f;
        private void Update() => transform.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(Time.unscaledTime * Speed) * Amount);
    }

    /// <summary>A small shine moving across progress bar fills.</summary>
    public class Shine : MonoBehaviour
    {
        private RectTransform glint;
        private void Start()
        {
            var img = Ui.Image(transform, "Glint", new Color(1, 1, 1, 0.35f), Icons.RoundedSmall);
            glint = img.rectTransform;
            glint.anchorMin = new Vector2(0, 0.15f); glint.anchorMax = new Vector2(0, 0.85f);
            glint.pivot = new Vector2(0.5f, 0.5f);
            glint.sizeDelta = new Vector2(26, 0);
        }
        private void Update()
        {
            var rt = (RectTransform)transform;
            float w = rt.rect.width;
            glint.anchoredPosition = new Vector2(Mathf.Repeat(Time.unscaledTime * 260f, w + 400f) - 200f, 0);
            glint.gameObject.SetActive(glint.anchoredPosition.x > 10 && glint.anchoredPosition.x < w - 10);
        }
    }

    /// <summary>Coroutine tweens (PRD: a small shared tween helper, no DOTween). All use unscaled time.</summary>
    public static class Tween
    {
        public static float BackOut(float t) { const float s = 1.70158f; t -= 1f; return t * t * ((s + 1) * t + s) + 1f; }

        public static IEnumerator Scale(Transform tr, float to, float seconds, bool overshoot = false)
        {
            Vector3 from = tr.localScale, target = Vector3.one * to;
            for (float t = 0; t < seconds; t += Time.unscaledDeltaTime)
            {
                if (tr == null) yield break;
                float k = t / seconds;
                tr.localScale = Vector3.LerpUnclamped(from, target, overshoot ? BackOut(k) : k);
                yield return null;
            }
            if (tr != null) tr.localScale = target;
        }

        public static IEnumerator Punch(Transform tr, float to, float seconds) => Scale(tr, to, seconds, true);

        public static IEnumerator PopIn(Transform tr, float seconds = 0.25f)
        {
            tr.localScale = Vector3.one * 0.6f;
            yield return Scale(tr, 1f, seconds, true);
        }

        public static IEnumerator Fade(CanvasGroup g, float to, float seconds)
        {
            float from = g.alpha;
            for (float t = 0; t < seconds; t += Time.unscaledDeltaTime)
            {
                if (g == null) yield break;
                g.alpha = Mathf.Lerp(from, to, t / seconds);
                yield return null;
            }
            if (g != null) g.alpha = to;
        }

        public static IEnumerator Move(RectTransform rt, Vector2 to, float seconds)
        {
            Vector2 from = rt.anchoredPosition;
            for (float t = 0; t < seconds; t += Time.unscaledDeltaTime)
            {
                if (rt == null) yield break;
                float k = 1f - Mathf.Pow(1f - t / seconds, 3f);
                rt.anchoredPosition = Vector2.LerpUnclamped(from, to, k);
                yield return null;
            }
            if (rt != null) rt.anchoredPosition = to;
        }

        /// <summary>Flies an icon from one screen point to another (rewards fly to their counter).</summary>
        public static IEnumerator Fly(RectTransform rt, Vector3 fromWorld, Vector3 toWorld, float seconds, Action done)
        {
            Vector3 mid = (fromWorld + toWorld) * 0.5f + Vector3.up * 200f;
            for (float t = 0; t < seconds; t += Time.unscaledDeltaTime)
            {
                if (rt == null) yield break;
                float k = t / seconds;
                Vector3 a = Vector3.Lerp(fromWorld, mid, k), b = Vector3.Lerp(mid, toWorld, k);
                rt.position = Vector3.Lerp(a, b, k);
                rt.localScale = Vector3.one * Mathf.Lerp(1.1f, 0.6f, k);
                yield return null;
            }
            if (rt != null) UnityEngine.Object.Destroy(rt.gameObject);
            done?.Invoke();
        }
    }

    /// <summary>Counts a number up (or down) instead of jumping (PRD TB-3).</summary>
    public class CountUpText : MonoBehaviour
    {
        public Text Target;
        public string Suffix = "";
        private float shown, goal;
        private bool init;

        public void Set(int value, bool instant = false)
        {
            goal = value;
            if (!init || instant) { shown = value; init = true; Write(); return; }
            StopAllCoroutines();
            if (isActiveAndEnabled) StartCoroutine(Tween.Punch(transform, 1f, 0.25f));
        }

        private void Update()
        {
            if (Mathf.Approximately(shown, goal)) return;
            float step = Mathf.Max(1f, Mathf.Abs(goal - shown) * 6f * Time.unscaledDeltaTime);
            shown = Mathf.MoveTowards(shown, goal, step);
            Write();
        }

        private void Write() { if (Target != null) Target.text = Fmt.Num(Mathf.RoundToInt(shown)) + Suffix; }
    }
}
