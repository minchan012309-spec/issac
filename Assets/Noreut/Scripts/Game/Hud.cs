using System;
using System.Collections.Generic;
using System.Linq;
using Noreut.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Noreut
{
    /// <summary>화면 UI 전부. 1920x1080 기준으로 코드에서 만든다.</summary>
    public sealed class Hud : MonoBehaviour
    {
        public static readonly Color Cream = H("fbf4e6"), Navy = H("211815"), Yolk = H("ffc845"), Red = H("d8402b"), Green = H("4fa257"), Ink = H("2b2a28"), Muted = H("8c8371");
        static Color H(string h) { ColorUtility.TryParseHtmlString("#" + h, out var c); return c; }
        static Color A(Color c, float a) { c.a = a; return c; }

        sealed class Ticket
        {
            public Order Order; public RectTransform Root; public Image Bar; public Text[] Names, Cups; public bool Dead; public float Age; public bool Good;
        }
        sealed class Floating { public RectTransform T; public Text Text; public float Age, Life; public Vector2 From; }

        sealed class Bubble { public Transform Who; public RectTransform T; public float Age; }
        readonly List<Bubble> talks = new List<Bubble>();

        Game game;
        Sprite logo;
        RectTransform arrow, tags; GameObject skipRow; Image cursorIcon; Sprite mouseLeft, mouseRight;
        Image arrowHead;
        readonly List<(Target target, RectTransform t)> labels = new List<(Target, RectTransform)>();
        Font display, body, black, slip, slipBold;  // slip은 주문서 전용
        Sprite round, small, fade, disc, ring, teeth, dash, pill;
        CanvasScaler scaler;
        RectTransform options;
        int optionTab;
        Action leave;          // 열려 있는 창에서 돌아갈 곳
        Vector2Int pickedSize; int pickedWindow;
        readonly List<Image> cross = new List<Image>();
        GameObject hygieneBox;
        Text fpsText; float fpsSmooth = 1 / 60f;
        RectTransform root, play, title, result, pause, book, tickets, cursorTip, banner;
        bool cursorCan; string cursorShown;
        Text goal, clock, day, money, tips, dayCount, eventText, combo, cursorText, toast, hint, bannerTitle, bannerSub, hygieneText;
        Image hygiene, dayBar;
        readonly List<Ticket> cards = new List<Ticket>();
        readonly List<Floating> floats = new List<Floating>();
        readonly (RectTransform t, Image down, Image up, Image back)[] gauges = new (RectTransform, Image, Image, Image)[8];
        readonly Text[] notes = new Text[8];
        RectTransform listBox; Text listTitle; readonly List<(Image dot, Text text)> listRows = new List<(Image, Text)>(); readonly HashSet<Ingredient> wanted = new HashSet<Ingredient>(); readonly HashSet<Drink> thirst = new HashSet<Drink>();
        float toastT, bannerT = 9, comboT;

        // ---------- 만들기 도구 ----------
        public static Hud Create(Game g)
        {
            var go = new GameObject("HUD", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var c = go.GetComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay;
            var s = go.GetComponent<CanvasScaler>(); s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; s.referenceResolution = new Vector2(1920, 1080); s.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            if (!EventSystem.current) new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            var h = go.AddComponent<Hud>();
            h.game = g; h.root = (RectTransform)go.transform; h.scaler = s;
            h.display = Lib.Load<Font>("Fonts/WantedSans-ExtraBlack"); h.body = Lib.Load<Font>("Fonts/WantedSans-SemiBold"); h.black = Lib.Load<Font>("Fonts/WantedSans-ExtraBold"); h.slip = Lib.Load<Font>("Fonts/IBMPlexSansKR-Medium"); h.slipBold = Lib.Load<Font>("Fonts/IBMPlexSansKR-Bold");
            h.round = Shape(48, 14, false); h.small = Shape(24, 5, false); h.fade = Fade(); h.disc = Shape(128, 64, false); h.ring = Shape(128, 64, true); h.teeth = Teeth(); h.pill = Shape(32, 5, false); h.mouseLeft = Mouse(true); h.mouseRight = Mouse(false); h.dash = Dashes();
            h.BuildPlay(); h.BuildPause();
            h.title = h.Panel(h.root, Color.clear); h.result = h.Panel(h.root, A(Navy, .93f)); h.book = h.Panel(h.root, A(Navy, .97f)); h.options = h.Panel(h.root, A(Navy, .97f));
            h.title.gameObject.SetActive(false); h.result.gameObject.SetActive(false); h.book.gameObject.SetActive(false); h.options.gameObject.SetActive(false);
            h.fpsText = h.Label(h.root, "", 20, Cream, TC, TC, new Vector2(0, -4), new Vector2(200, 26), TextAnchor.UpperCenter); Outline(h.fpsText);
            return h;
        }

        static Sprite Shape(int n, float r, bool hollow)
        {
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
            {
                float dx = Mathf.Max(0, Mathf.Abs(x + .5f - n / 2f) - (n / 2f - r)), dy = Mathf.Max(0, Mathf.Abs(y + .5f - n / 2f) - (n / 2f - r));
                float d = r - Mathf.Sqrt(dx * dx + dy * dy), a = Mathf.Clamp01(d);
                if (hollow) a *= Mathf.Clamp01(n * .13f - d);
                px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
            t.SetPixels32(px); t.Apply();
            return Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(.5f, .5f), 100, 0, SpriteMeshType.FullRect, Vector4.one * (hollow || r >= n / 2f ? 0 : r));
        }

        RectTransform Rect(Transform p, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, string name = "Rect")
        {
            var r = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            r.SetParent(p, false);
            r.anchorMin = r.anchorMax = anchor; r.pivot = pivot; r.anchoredPosition = pos; r.sizeDelta = size;
            return r;
        }
        RectTransform Panel(Transform p, Color c)
        {
            var r = Rect(p, Vector2.zero, Vector2.one / 2, Vector2.zero, Vector2.zero, "Panel");
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
            if (c.a > 0) r.gameObject.AddComponent<Image>().color = c;
            return r;
        }
        Image Box(Transform p, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, Color c, bool block = false)
        {
            var i = Rect(p, anchor, pivot, pos, size, "Box").gameObject.AddComponent<Image>();
            i.sprite = Mathf.Min(size.x, size.y) < 40 ? small : round; i.type = Image.Type.Sliced; i.color = c; i.raycastTarget = block;
            return i;
        }
        Text Label(Transform p, string s, int size, Color c, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 box, TextAnchor al, Font f = null)
        {
            var t = Rect(p, anchor, pivot, pos, box, "Text").gameObject.AddComponent<Text>();
            t.font = f ? f : body; t.fontSize = size; t.color = c; t.alignment = al; t.text = s; t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow; t.supportRichText = true;
            return t;
        }
        Button Btn(Transform p, string s, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, Color bg, Color fg, Action act, int font = 34)
        {
            var i = Box(p, anchor, pivot, pos, size, bg, true);
            var b = i.gameObject.AddComponent<Button>();
            var c = b.colors; c.highlightedColor = new Color(1, 1, 1, .86f); c.pressedColor = new Color(.8f, .8f, .8f); c.disabledColor = new Color(1, 1, 1, .35f); b.colors = c;
            b.navigation = new Navigation { mode = Navigation.Mode.None };
            i.gameObject.AddComponent<Springy>();
            b.onClick.AddListener(() => { Sfx.Play("click", .5f); act(); });
            Label(i.transform, s, font, fg, Vector2.one / 2, Vector2.one / 2, new Vector2(0, 2), size, TextAnchor.MiddleCenter, display);
            return b;
        }
        static readonly Color Glow = new Color(.16f, .62f, 1f, 1), Pale = H("a9dbff");
        static readonly Color Veil = new Color(.05f, .045f, .04f, .62f);
        /// <summary>누를 단추가 파란 마우스 그림.</summary>
        static Sprite Mouse(bool leftOn)
        {
            const int W = 36, H_ = 46;
            var t = new Texture2D(W, H_, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            Color body = new Color(.96f, .97f, .98f), on = new Color(.25f, .68f, 1f), gap = new Color(.1f, .12f, .14f);
            for (int y = 0; y < H_; y++) for (int x = 0; x < W; x++)
            {
                // 위아래가 둥근 몸통
                float cy = Mathf.Clamp(y + .5f, 17, H_ - 17), dx = x + .5f - W / 2f, dy = y + .5f - cy, a = Mathf.Clamp01(17 - Mathf.Sqrt(dx * dx + dy * dy) + .5f);
                bool top = y > 25; var c = top && dx < 0 == leftOn ? on : body;
                if (top && Mathf.Abs(dx) < 1.4f || y >= 24 && y <= 25 || Mathf.Abs(dx) < 3.6f && y > 28 && y < 39 && Mathf.Abs(dx) > 1.8f) c = gap;
                c.a = a; t.SetPixel(x, y, c);
            }
            t.Apply(); return Sprite.Create(t, new Rect(0, 0, W, H_), Vector2.one / 2);
        }

        /// <summary>안내 글씨 뒤에 까는 반투명 검정 바탕.</summary>
        Text Chip(Transform p, Vector2 anchor, Vector2 pivot, Vector2 pos, float height, int size)
        {
            var b = Box(p, anchor, pivot, pos, new Vector2(100, height), Veil); b.sprite = pill;
            return Label(b.transform, "", size, A(Cream, .92f), CC, CC, new Vector2(0, 1), new Vector2(600, height), TextAnchor.MiddleCenter);
        }
        /// <summary>글씨를 바꾸고 바탕을 글씨 폭에 맞춘다.</summary>
        static void Fit(Text t, string s)
        {
            if (t.text == s) return;
            t.text = s; var b = (RectTransform)t.transform.parent; b.sizeDelta = new Vector2(t.preferredWidth + b.sizeDelta.y * .8f, b.sizeDelta.y);
        }
        /// <summary>글자만 있는 메뉴 항목. 올리면 왼쪽 막대가 켜진다.</summary>
        void Item(Transform p, string s, float y, Action act)
        {
            var hit = Rect(p, TL, TL, new Vector2(84, y), new Vector2(520, 56), "Item").gameObject.AddComponent<Image>();
            hit.color = Color.clear;
            var mark = Box(hit.transform, CL, CL, new Vector2(0, 0), new Vector2(7, 34), Yolk);
            var t = Label(hit.transform, s, 36, Cream, CL, CL, new Vector2(24, 0), new Vector2(480, 50), TextAnchor.MiddleLeft, black); Shade(t);
            var b = hit.gameObject.AddComponent<Button>(); b.transition = Selectable.Transition.None; b.navigation = new Navigation { mode = Navigation.Mode.None };
            b.onClick.AddListener(() => { Sfx.Play("click", .5f); act(); });
            var sp = hit.gameObject.AddComponent<Springy>(); sp.Mark = mark; sp.Text = t;
        }

        /// <summary>화면 비율이 달라도 항상 가운데 놓이는 1920x1080 영역.</summary>
        RectTransform Stage(Transform p) => Rect(p, CC, CC, Vector2.zero, new Vector2(1920, 1080), "Stage");

        static Sprite Fade()
        {
            var t = new Texture2D(128, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int x = 0; x < 128; x++) t.SetPixel(x, 0, new Color(1, 1, 1, 1 - Ease.InOut(x / 127f)));
            t.Apply();
            return Sprite.Create(t, new Rect(0, 0, 128, 1), Vector2.one / 2);
        }

        /// <summary>뜯긴 종이 끝의 톱니 하나. 옆으로 이어 붙인다.</summary>
        static Sprite Teeth()
        {
            var t = new Texture2D(20, 20, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat };
            for (int y = 0; y < 20; y++) for (int x = 0; x < 20; x++) t.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(y + 1 - 2 * Mathf.Abs(x + .5f - 10))));
            t.Apply(); return Sprite.Create(t, new Rect(0, 0, 20, 20), Vector2.one / 2, 200);
        }
        static Sprite Dashes()
        {
            var t = new Texture2D(12, 2, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Point };
            for (int x = 0; x < 12; x++) for (int y = 0; y < 2; y++) t.SetPixel(x, y, new Color(1, 1, 1, x < 7 ? 1 : 0));
            t.Apply(); return Sprite.Create(t, new Rect(0, 0, 12, 2), Vector2.one / 2, 100);
        }

        static void Shade(Text t) { var o = t.gameObject.AddComponent<Shadow>(); o.effectColor = new Color(.08f, .04f, .02f, .7f); o.effectDistance = new Vector2(0, -3); }

        static readonly Vector2 TL = new Vector2(0, 1), TR = new Vector2(1, 1), TC = new Vector2(.5f, 1), BC = new Vector2(.5f, 0), BL = Vector2.zero, BR = new Vector2(1, 0), CC = Vector2.one / 2, CL = new Vector2(0, .5f), CR = new Vector2(1, .5f);

        static void Clear(Transform t) { for (int i = t.childCount - 1; i >= 0; i--) { t.GetChild(i).gameObject.SetActive(false); Destroy(t.GetChild(i).gameObject); } }

        // ---------- 플레이 화면 ----------
        void BuildPlay()
        {
            play = Panel(root, Color.clear);
            for (int i = 0; i < 8; i++)
            {
                var r = Rect(play, BL, CC, Vector2.zero, new Vector2(42, 42), "Gauge");
                Image Ring(Color c, float s, Sprite sp) { var im = Rect(r, CC, CC, Vector2.zero, Vector2.one * s).gameObject.AddComponent<Image>(); im.sprite = sp; im.color = c; im.raycastTarget = false; return im; }
                var back = Ring(A(Ink, .5f), 42, disc);
                var up = Ring(Color.white, 15, disc);
                var down = Ring(Color.white, 39, ring); down.type = Image.Type.Filled; down.fillMethod = Image.FillMethod.Radial360; down.fillOrigin = 2;
                gauges[i] = (r, down, up, back);
                notes[i] = Chip(r, CC, BC, new Vector2(0, 25), 29, 18);
                r.gameObject.SetActive(false);
            }
            var left = Box(play, TL, TL, new Vector2(28, -28), new Vector2(348, 168), A(Navy, .88f));
            day = Label(left.transform, "", 23, Yolk, TL, TL, new Vector2(20, -12), new Vector2(220, 30), TextAnchor.UpperLeft);
            dayCount = Label(left.transform, "", 23, A(Cream, .7f), TR, TR, new Vector2(-20, -12), new Vector2(100, 30), TextAnchor.UpperRight);
            clock = Label(left.transform, "", 38, Cream, TL, TL, new Vector2(20, -46), new Vector2(220, 48), TextAnchor.UpperLeft, display);
            goal = Label(left.transform, "", 27, Yolk, TR, TR, new Vector2(-20, -54), new Vector2(120, 40), TextAnchor.UpperRight, display);
            Box(left.transform, TL, TL, new Vector2(20, -106), new Vector2(308, 8), A(Cream, .2f));
            dayBar = Box(left.transform, TL, TL, new Vector2(20, -106), new Vector2(308, 8), Yolk);
            eventText = Label(left.transform, "", 21, A(Cream, .85f), BL, BL, new Vector2(20, 14), new Vector2(308, 28), TextAnchor.LowerLeft);

            var right = Box(play, TR, TR, new Vector2(-28, -28), new Vector2(270, 108), A(Navy, .88f));
            money = Label(right.transform, "", 40, Yolk, TR, TR, new Vector2(-20, -14), new Vector2(240, 46), TextAnchor.UpperRight, display);
            tips = Label(right.transform, "", 22, A(Cream, .8f), TR, TR, new Vector2(-20, -66), new Vector2(240, 28), TextAnchor.UpperRight);
            combo = Label(play, "", 34, Yolk, TR, TR, new Vector2(-40, -200), new Vector2(400, 90), TextAnchor.UpperRight, display); Outline(combo);
            tickets = Rect(play, TC, TC, new Vector2(0, -18), new Vector2(1300, 300), "Tickets");

            var hy = Box(play, BL, BL, new Vector2(28, 28), new Vector2(300, 74), A(Navy, .7f));
            hygieneBox = hy.gameObject;
            hygieneText = Label(hy.transform, "장갑 청결", 22, Cream, TL, TL, new Vector2(18, -9), new Vector2(260, 28), TextAnchor.UpperLeft);
            Box(hy.transform, BL, BL, new Vector2(18, 14), new Vector2(264, 16), A(Cream, .2f));
            hygiene = Box(hy.transform, BL, BL, new Vector2(18, 14), new Vector2(264, 16), Green);
            foreach (var (w, h, c) in new[] { (30f, 8f, A(Navy, .55f)), (8f, 30f, A(Navy, .55f)), (26f, 4f, Color.white), (4f, 26f, Color.white) })
            {
                var bar = Rect(play, CC, CC, Vector2.zero, new Vector2(w, h), "Crosshair").gameObject.AddComponent<Image>(); bar.color = c; bar.raycastTarget = false;
                if (c.a == 1) cross.Add(bar);
            }

            KeyRow(3, "집기, 놓기", mouseLeft, null); KeyRow(2, "되돌리기", mouseRight, null); KeyRow(1, "걷기", null, "WASD"); KeyRow(0, "메뉴", null, "Esc"); skipRow = KeyRow(4, "튜토리얼 건너뛰기", null, "Tab");
            BuildGuide();
            listBox = Box(play, TL, TL, new Vector2(28, -210), new Vector2(300, 400), Veil).rectTransform;
            listTitle = Label(listBox, "", 23, Cream, TL, TL, new Vector2(18, -14), new Vector2(300, 36), TextAnchor.UpperLeft, display);
            for (int i = 0; i < 16; i++)
            {
                var dot = Rect(listBox, TL, CC, new Vector2(26, -62 - i * 29), new Vector2(11, 11), "Dot").gameObject.AddComponent<Image>(); dot.sprite = disc; dot.raycastTarget = false;
                listRows.Add((dot, Label(listBox, "", 19, Cream, TL, TL, new Vector2(42, -48 - i * 29), new Vector2(250, 28), TextAnchor.MiddleLeft)));
            }
            listBox.gameObject.SetActive(false);
            hint = Chip(play, BC, BC, new Vector2(0, 196), 48, 26);
            toast = Chip(play, BC, BC, new Vector2(0, 138), 46, 24);
            cursorText = Chip(play, BC, BC, new Vector2(0, 196), 48, 26); cursorTip = (RectTransform)cursorText.transform.parent; cursorTip.gameObject.SetActive(false);
            cursorIcon = Rect(cursorTip, CL, CL, new Vector2(10, 0), new Vector2(21, 27), "Mouse").gameObject.AddComponent<Image>(); cursorIcon.sprite = mouseLeft; cursorIcon.raycastTarget = false;
            banner = Rect(play, CC, CC, new Vector2(0, 210), new Vector2(1920, 104), "Banner");
            var strip = banner.gameObject.AddComponent<Image>(); strip.color = A(Navy, .5f); strip.raycastTarget = false;
            bannerTitle = Label(banner, "", 42, Cream, CC, CC, new Vector2(0, 17), new Vector2(1600, 100), TextAnchor.MiddleCenter, display);
            bannerSub = Label(banner, "", 22, A(Cream, .8f), CC, CC, new Vector2(0, -26), new Vector2(1600, 40), TextAnchor.MiddleCenter);
            banner.gameObject.SetActive(false);
            play.gameObject.SetActive(false);
        }

        /// <summary>오른쪽 아래 조작키 목록 한 줄.</summary>
        GameObject KeyRow(int i, string what, Sprite mouse, string key)
        {
            var r = Rect(play, BR, BR, new Vector2(-30, 28 + i * 38), new Vector2(300, 32), "Key");
            float w = mouse ? 22 : key.Length * 10 + 16;
            if (mouse) { var m = Rect(r, CR, CC, new Vector2(-24, 0), new Vector2(21, 27), "Mouse").gameObject.AddComponent<Image>(); m.sprite = mouse; m.raycastTarget = false; w = 35; }
            else { var k = Box(r, CR, CR, Vector2.zero, new Vector2(w, 25), A(Cream, .95f)); Label(k.transform, key, 15, Navy, CC, CC, new Vector2(0, 1), new Vector2(w, 25), TextAnchor.MiddleCenter, black); }
            Shade(Label(r, what, 19, Cream, CR, CR, new Vector2(-w - 12, 1), new Vector2(200, 30), TextAnchor.MiddleRight));
            return r.gameObject;
        }

        /// <summary>"식빵 집기"를 "식빵 집으려면 클릭하세요."로 바꾼다.</summary>
        static readonly (string from, string to)[] Verbs = { ("버리기 취소", "버리기를 취소하려면"), ("뒤집기", "뒤집으려면"), ("집기", "집으려면"), ("내려놓기", "내려놓으려면"), ("놓기", "놓으려면"), ("올리기", "올리려면"), ("뿌리기", "뿌리려면"), ("버리기", "버리려면"), ("건네기", "건네려면"), ("포장하기", "포장하려면"), ("덮기", "덮으려면"), ("깔기", "깔려면"), ("섞기", "섞으려면"), ("따르기", "따르려면"), ("넣기", "넣으려면"), ("들기", "들려면"), ("끼기", "끼려면"), ("감싸기", "감싸려면"), ("찍기", "찍으려면"), ("켜기", "켜려면"), ("끄기", "끄려면"), ("바꾸기", "바꾸려면"), ("두기", "두려면"), ("바르기", "바르려면"), ("마감하기", "마감하려면") };
        public static string Ask(string s)
        {
            foreach (var (from, to) in Verbs) if (s.EndsWith(from)) return s.Substring(0, s.Length - from.Length) + to + " 클릭하세요.";
            return s;
        }

        void BuildGuide()
        {
            tags = Panel(play, Color.clear); tags.SetAsFirstSibling();
            arrow = Rect(play, BL, BC, Vector2.zero, new Vector2(10, 10), "Arrow");
            arrowHead = Rect(arrow, BC, BC, Vector2.zero, new Vector2(34, 24)).gameObject.AddComponent<Image>();
            arrowHead.sprite = Triangle(); arrowHead.color = Glow; arrowHead.raycastTarget = false;
            arrow.gameObject.SetActive(false);
        }

        static Sprite Triangle()
        {
            const int n = 64;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
                t.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(y * .5f - Mathf.Abs(x + .5f - n / 2f) + .5f)));
            t.Apply();
            return Sprite.Create(t, new Rect(0, 0, n, n), Vector2.one / 2);
        }

        public static Vector3 TopOf(Target t)
        {
            var b = t.GetComponent<BoxCollider>();
            return t.transform.TransformPoint(b.center + new Vector3(0, b.size.y / 2, 0));
        }

        /// <summary>재료와 도구 위에 이름을 띄운다.</summary>
        public void MakeLabels(Dictionary<Ingredient, Target> sources, Dictionary<TargetKind, Target> stations, Target[] taps)
        {
            foreach (var s in sources) Tag(s.Value, Food.Name(s.Key));
            foreach (var t in taps) Tag(t, Drinks.Name(Drinks.MakeTaps()[t.Index].Kind));
            foreach (var (kind, name) in new[] { (TargetKind.Paper, "포장지"), (TargetKind.Butter, "버터"), (TargetKind.Gloves, "장갑"), (TargetKind.Trash, "버리기"), (TargetKind.Cup, "컵"), (TargetKind.Can, "콜라") })
                if (stations.TryGetValue(kind, out var t)) Tag(t, name);
        }

        void Tag(Target target, string name)
        {
            var b = Box(tags, BL, BC, Vector2.zero, new Vector2(name.Length * 16 + 16, 25), Veil);
            Label(b.transform, name, 16, A(Cream, .75f), CC, CC, new Vector2(0, 1), new Vector2(120, 30), TextAnchor.MiddleCenter);
            labels.Add((target, b.rectTransform));
        }

        /// <summary>만드는 순서. 끝난 줄은 초록, 굽는 중은 노랑, 다음 할 줄은 밝게.</summary>
        public void Checklist(List<Row> rows, string name)
        {
            bool on = rows != null && rows.Count > 0;
            if (listBox.gameObject.activeSelf != on) listBox.gameObject.SetActive(on);
            wanted.Clear(); thirst.Clear();
            if (!on) return;
            listTitle.text = name; listBox.sizeDelta = new Vector2(300, 60 + rows.Count * 29);
            thirst.Clear(); bool next = true;
            for (int i = 0; i < listRows.Count; i++)
            {
                var (dot, text) = listRows[i]; bool use = i < rows.Count;
                if (dot.gameObject.activeSelf != use) { dot.gameObject.SetActive(use); text.gameObject.SetActive(use); }
                if (!use) continue;
                var r = rows[i]; bool now = next && r.State == RowState.Todo; if (now) next = false;
                if (r.State == RowState.Todo && r.Item.HasValue) wanted.Add(r.Item.Value);
                if (r.State == RowState.Todo && r.Drink.HasValue) thirst.Add(r.Drink.Value);
                if (text.text != r.Text) text.text = r.Text;
                text.color = r.State == RowState.Done ? A(Cream, .4f) : now ? Pale : A(Cream, .85f);
                dot.color = r.State == RowState.Done ? Green : r.State == RowState.Working ? H("ff9d1e") : A(Cream, now ? .9f : .3f);
            }
        }

        /// <summary>다음에 클릭할 곳. at이 없으면 문장만 보여 준다.</summary>
        public void ShowStep(Vector3? at, string text, bool tutorial)
        {
            bool has = !string.IsNullOrEmpty(text);
            if (skipRow.activeSelf != tutorial) skipRow.SetActive(tutorial);
            // 가리킨 물건이 있으면 그 안내만 띄운다.
            bool tell = has && !cursorTip.gameObject.activeSelf;
            var tip = hint.transform.parent.gameObject; if (tip.activeSelf != tell) tip.SetActive(tell);
            if (tell) Fit(hint, at.HasValue && !text.Contains("!") ? "다음: " + text : text);
            // 다음 물건은 파랗게 빛난다. 화면 밖에 있을 때만 가장자리에서 방향을 가리킨다.
            bool off = false;
            if (has && at.HasValue)
            {
                var sp = Camera.main.WorldToScreenPoint(at.Value); var p = Local(sp); float w = root.rect.width, h = root.rect.height;
                if (sp.z < 0) p = new Vector2(p.x > w / 2 ? -100 : w + 100, h / 2);
                bool left = p.x < 20, right = p.x > w - 20; off = left || right || p.y < 0 || p.y > h;
                if (off)
                {
                    arrowHead.rectTransform.localRotation = Quaternion.Euler(0, 0, left ? -90 : right ? 90 : p.y > h ? 180 : 0);
                    arrow.anchoredPosition = new Vector2(Mathf.Clamp(p.x, 44, w - 44), Mathf.Clamp(p.y, 60, h - 60)) + Vector2.one * (Mathf.Sin(Time.time * 3) * 2);
                }
            }
            if (arrow.gameObject.activeSelf != off) arrow.gameObject.SetActive(off);
        }

        static void Outline(Text t) { var o = t.gameObject.AddComponent<Outline>(); o.effectColor = new Color(.05f, .1f, .13f, .85f); o.effectDistance = new Vector2(2.5f, -2.5f); }

        const float Slip = 250;
        /// <summary>감열지 영수증처럼 만든 주문서. 집게에 물려 있고 아래가 톱니로 뜯겨 있다.</summary>
        public void AddTicket(Order o)
        {
            Color ink = H("2c2723"), soft = H("6f655a"), line = H("cfc6b6");
            var lines = new List<(string name, string detail, int rows)>(); float h = 104;
            foreach (var l in o.Lines)
            {
                var rows = new List<string>(); float used = 99;
                foreach (var kv in l.Required())
                {
                    // 글자 폭을 세어 주문서 밖으로 나가기 전에 줄을 바꾼다.
                    bool more = l.Extra == kv.Key; string name = Food.Name(kv.Key) + (more ? $" {kv.Value}개" : "");
                    float wide = name.Length + .9f; string shown = more ? $"<color=#c8321d>{name}</color>" : name;
                    if (used + wide > 11.2f) { rows.Add(shown); used = wide; } else { rows[rows.Count - 1] += ", " + shown; used += wide; }
                }
                if (l.Without.HasValue) rows.Add($"<color=#c8321d>{Food.Name(l.Without.Value)} 빼고</color>");
                lines.Add((l.Recipe.Name, string.Join("\n", rows), rows.Count)); h += 36 + rows.Count * 25 + 12;
            }
            if (o.Drinks.Count > 0) h += 14 + o.Drinks.Count * 34;
            h += 30;
            var box = Box(tickets, TC, TC, new Vector2(700, -10), new Vector2(Slip, h), H("fffdf6")); box.sprite = small;
            var sh = box.gameObject.AddComponent<Shadow>(); sh.effectColor = new Color(0, 0, 0, .28f); sh.effectDistance = new Vector2(3, -5);
            var t = new Ticket { Order = o, Root = box.rectTransform, Names = new Text[lines.Count], Cups = new Text[o.Drinks.Count] };
            var edge = Rect(box.transform, BC, TC, new Vector2(0, 2), new Vector2(Slip, 10), "Edge").gameObject.AddComponent<Image>(); edge.sprite = teeth; edge.type = Image.Type.Tiled; edge.color = H("fffdf6"); edge.raycastTarget = false;
            var clip = Box(box.transform, TC, TC, new Vector2(0, 12), new Vector2(74, 22), H("3a3d41")); Box(clip.transform, CC, CC, new Vector2(0, 2), new Vector2(50, 5), H("7d8288"));
            void Dash(float at) { var d = Rect(box.transform, TC, TC, new Vector2(0, at), new Vector2(Slip - 32, 2), "Dash").gameObject.AddComponent<Image>(); d.sprite = dash; d.type = Image.Type.Tiled; d.color = line; d.raycastTarget = false; }

            Label(box.transform, "주문번호", 16, soft, TL, TL, new Vector2(17, -20), new Vector2(100, 22), TextAnchor.UpperLeft, slip);
            Label(box.transform, o.Number.ToString(), 42, ink, TL, TL, new Vector2(16, -36), new Vector2(120, 50), TextAnchor.UpperLeft, slipBold);
            bool regular = o.Regular >= 0; string who = o.Delivery ? "배달" : regular ? "단골" : "매장"; var tone = o.Delivery ? H("2a65b0") : regular ? H("c8321d") : soft;
            Label(box.transform, who, 22, tone, TR, TR, new Vector2(-17, -20), new Vector2(110, 28), TextAnchor.UpperRight, slipBold);
            Label(box.transform, regular ? Regular.All[o.Regular].Name : Calendar.Time(game.Shift.Minutes), 18, soft, TR, TR, new Vector2(-17, -52), new Vector2(130, 26), TextAnchor.UpperRight, slip);
            float y = -90; Dash(y); y -= 12;
            for (int i = 0; i < lines.Count; i++)
            {
                t.Names[i] = Label(box.transform, lines[i].name, 27, ink, TL, TL, new Vector2(17, y), new Vector2(216, 34), TextAnchor.UpperLeft, slipBold); y -= 36;
                Label(box.transform, lines[i].detail, 19, soft, TL, TL, new Vector2(17, y), new Vector2(216, lines[i].rows * 25), TextAnchor.UpperLeft, slip).lineSpacing = 1.05f; y -= lines[i].rows * 25 + 12;
            }
            if (o.Drinks.Count > 0)
            {
                Dash(y + 2); y -= 10;
                for (int i = 0; i < o.Drinks.Count; i++)
                {
                    var dot = Rect(box.transform, TL, CL, new Vector2(18, y - 16), new Vector2(14, 14), "Dot").gameObject.AddComponent<Image>(); dot.sprite = disc; dot.color = DrinkColor(o.Drinks[i].Kind); dot.raycastTarget = false;
                    t.Cups[i] = Label(box.transform, Drinks.Name(o.Drinks[i].Kind), 24, ink, TL, TL, new Vector2(40, y + 2), new Vector2(190, 32), TextAnchor.UpperLeft, slipBold); y -= 34;
                }
            }
            Box(box.transform, BL, BL, new Vector2(16, 12), new Vector2(Slip - 32, 7), A(ink, .1f));
            t.Bar = Box(box.transform, BL, BL, new Vector2(16, 12), new Vector2(Slip - 32, 7), Green);
            cards.Add(t);
        }

        public static Color DrinkColor(Drink d) => d == Drink.Cola ? H("c4181c") : d == Drink.Coffee ? H("4a2c1c") : d == Drink.Orange ? H("ff9a1f") : H("c3a477");

        public void ClearTickets() { foreach (var c in cards) if (!c.Dead) { c.Dead = true; c.Good = false; c.Age = 0; } }

        /// <summary>손님 머리 위 말풍선.</summary>
        public void Talk(Transform who, string name, string text, float delay)
        {
            foreach (var old in talks.Where(k => k.Who == who).ToList()) { Destroy(old.T.gameObject); talks.Remove(old); }
            var b = Box(tags, BL, BC, Vector2.zero, new Vector2(100, 56), H("fffdf6"));
            var tail = Rect(b.transform, BC, TC, new Vector2(0, 2), new Vector2(22, 14), "Tail").gameObject.AddComponent<Image>(); tail.sprite = Triangle(); tail.color = H("fffdf6"); tail.raycastTarget = false;
            var words = Label(b.transform, (name != null ? $"<color=#c8321d>{name}</color>  " : "") + text, 25, Ink, CC, CC, new Vector2(0, 1), new Vector2(600, 40), TextAnchor.MiddleCenter);
            b.rectTransform.sizeDelta = new Vector2(words.preferredWidth + 40, 56); b.gameObject.SetActive(false);
            talks.Add(new Bubble { Who = who, T = b.rectTransform, Age = -delay });
        }

        public void RemoveTicket(Order o, bool good) { var t = cards.FirstOrDefault(c => c.Order == o); if (t != null) { t.Dead = true; t.Good = good; t.Age = 0; } }

        public void Refresh(Shift s)
        {
            day.text = Calendar.Text(s.Day); dayCount.text = $"{s.Day}일차"; clock.text = Calendar.Time(s.Minutes);
            goal.text = s.Stage == Core.Stage.Open ? $"손님 {s.Guests}/{s.Goal}" : s.Stage == Core.Stage.Prep ? "준비중" : "마감";
            dayBar.rectTransform.sizeDelta = new Vector2(Mathf.Max(8, 308 * Mathf.Clamp01(s.Elapsed / s.Duration)), 8);
            eventText.text = s.Rush ? "<color=#ff7a5c>러시 타임! 주문이 몰려요</color>" : s.Special != null ? "오늘의 메뉴: " + s.Special.Name : Calendar.Name(s.Event);
            if (s.CanClose) eventText.text = "<color=#ffc845>목표 달성! 불을 끄면 마감</color>";
            money.text = $"{s.Earned:n0}원"; tips.text = s.Wasted > 0 ? $"팁 {s.Tips:n0}  버림 -{s.Wasted:n0}" : $"그중 팁 {s.Tips:n0}원";
            combo.text = s.Combo > 1 ? $"{s.Combo} 콤보" : ""; comboT = Mathf.MoveTowards(comboT, 0, Time.deltaTime * 4); combo.transform.localScale = Vector3.one * (1 + comboT * .35f);
            hygiene.rectTransform.sizeDelta = new Vector2(Mathf.Max(16, 264 * s.Hygiene), 16); hygiene.color = s.Hygiene < .35f ? Red : s.Hygiene < .65f ? Yolk : Green;
            hygieneBox.SetActive(s.Hard);
            hygieneText.text = s.Hygiene < .35f ? "장갑이 더러워요!" : "장갑 청결";
        }

        static Color CookColor(float c)
        {
            if (Options.Now.colorSafe)
                switch (Food.Grade(c)) { case Doneness.Raw: return H("b9c4c9"); case Doneness.Under: return H("d9ecff"); case Doneness.Good: return H("6fb7f5"); case Doneness.Perfect: return H("1f7be0"); case Doneness.Over: return H("ff9d1e"); default: return H("5a2400"); }
            switch (Food.Grade(c)) { case Doneness.Raw: return H("b9c4c9"); case Doneness.Under: return H("ffe08a"); case Doneness.Good: return H("b9d65a"); case Doneness.Perfect: return H("58c13f"); case Doneness.Over: return H("ff8a2b"); default: return H("d3301a"); }
        }

        /// <summary>바깥 고리 = 지금 굽는 면, 가운데 점 = 윗면.</summary>
        public void Gauge(int i, Vector3 world, GrillItem item, string note)
        {
            var g = gauges[i];
            if (item == null) { if (g.t.gameObject.activeSelf) g.t.gameObject.SetActive(false); return; }
            var p = Camera.main.WorldToScreenPoint(world);
            if (g.t.gameObject.activeSelf != p.z > 0) g.t.gameObject.SetActive(p.z > 0);
            if (p.z <= 0) return;
            g.t.anchoredPosition = Local(p);
            var tag = notes[i].transform.parent.gameObject; if (tag.activeSelf != (note != null)) tag.SetActive(note != null);
            if (note != null) Fit(notes[i], note);
            g.down.fillAmount = Mathf.Clamp01(item.DownCook); g.down.color = CookColor(item.DownCook); g.up.color = CookColor(item.UpCook);
            float pulse = Food.Grade(item.DownCook) >= Doneness.Over ? 1 + .12f * Mathf.Sin(Time.time * 18) : 1; g.t.localScale = Vector3.one * pulse;
        }

        Vector2 Local(Vector2 screen) => screen / root.localScale.x;

        /// <summary>십자선 아래 안내. 할 수 있는 일이면 누를 버튼도 같이 보여 준다.</summary>
        public void Cursor(string s, bool can)
        {
            bool on = !string.IsNullOrEmpty(s);
            if (cursorTip.gameObject.activeSelf != on) cursorTip.gameObject.SetActive(on);
            foreach (var c in cross) c.color = on && can ? Pale : A(Color.white, .75f);
            if (!on || cursorShown == s && cursorCan == can) return;
            cursorCan = can; cursorShown = s; cursorText.text = can ? Ask(s) : s; cursorText.color = A(Cream, can ? .95f : .7f);
            cursorIcon.gameObject.SetActive(can); cursorText.rectTransform.anchoredPosition = new Vector2(can ? 14 : 0, 1);
            cursorTip.sizeDelta = new Vector2(cursorText.preferredWidth + (can ? 64 : 36), 48);
        }

        public void Say(string s, float seconds = 1.8f) { Fit(toast, s); toastT = seconds; }
        public void Banner(string a, string b) { bannerTitle.text = a; bannerSub.text = b; bannerT = 0; banner.gameObject.SetActive(true); }
        public void Pop(string s, Color c, int size = 34, float y = 40, float life = 1.3f)
        {
            var t = Label(play, s, size, c, CC, CC, new Vector2(0, y), new Vector2(1000, 80), TextAnchor.MiddleCenter, display); Outline(t);
            floats.Add(new Floating { T = t.rectTransform, Text = t, From = new Vector2(0, y), Life = life });
        }

        public void Served(ServeResult r)
        {
            string pay = $"+{r.Earned + r.Tip:n0}원" + (r.Tip > 0 ? " (팁 포함)" : "");
            if (r.Drink.HasValue) { Pop(Drinks.Name(r.Drink.Value) + "!", Cream, 34, 104); Pop(pay, Cream, 25, 64, 1.7f); return; }
            float s = r.Verdict.Score; comboT = 1;
            string word = s >= 95 ? "완벽!" : s >= 75 ? "좋아요!" : s >= 50 ? "음... 그럭저럭" : "이게 아닌데요?";
            Pop(word, s >= 95 ? Yolk : s >= 75 ? Cream : Red, 40, 104);
            Pop(pay, Cream, 25, 64, 1.7f);
            var notes = r.Verdict.Notes.Take(4).ToList(); if (r.DirtyHands) notes.Add("장갑 더러움"); if (notes.Count > 0) Pop(string.Join(" · ", notes), s >= 75 ? Yolk : Red, 21, 32, 2.1f);
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            foreach (var (target, tag) in labels)
            {
                var sp = Camera.main.WorldToScreenPoint(TopOf(target));
                bool on = Options.Now.labels && play.gameObject.activeSelf && target.gameObject.activeInHierarchy && sp.z > 0;
                if (tag.gameObject.activeSelf != on) tag.gameObject.SetActive(on);
                if (!on) continue;
                tag.anchoredPosition = Local(sp) + new Vector2(0, 4);
                bool want = target.Kind == TargetKind.Source && wanted.Contains(target.Ingredient) || target.Kind == TargetKind.Can && thirst.Contains(Drink.Cola) || target.Kind == TargetKind.Tap && thirst.Contains((Drink)(target.Index + 1)); // 지금 주문에 필요한 재료는 노란 이름표
                var ink = tag.GetComponentInChildren<Text>(); var c1 = want ? Pale : A(Cream, .7f);
                if (ink.color != c1) ink.color = c1;
            }
            fpsSmooth = Mathf.Lerp(fpsSmooth, dt, .05f); fpsText.text = Options.Now.fpsCounter ? $"{1 / Mathf.Max(.0001f, fpsSmooth):0} FPS" : "";
            float total = cards.Where(c => !c.Dead).Sum(c => 268f), x = -total / 2 + 134;
            tickets.localScale = Vector3.one * Mathf.Clamp((root.rect.width - 740) / Mathf.Max(1, total), .6f, 1); // 주문이 많으면 양쪽 상자를 가리지 않게 줄인다
            for (int i = cards.Count - 1; i >= 0; i--) if (cards[i].Dead && (cards[i].Age += dt) > .35f) { Destroy(cards[i].Root.gameObject); cards.RemoveAt(i); }
            var lead = cards.FirstOrDefault(c => !c.Dead);
            foreach (var c in cards)
            {
                var p = c.Root.anchoredPosition;
                if (c.Dead) { c.Root.anchoredPosition = p + new Vector2(0, (c.Good ? 1300 : -500) * dt); continue; }
                float left = c.Order.PatienceRatio, jitter = left < .25f && !game.Shift.Easy ? Mathf.Sin(Time.time * 40) * 2 : 0;
                c.Root.anchoredPosition = Vector2.Lerp(p, new Vector2(x + jitter, -10), 1 - Mathf.Exp(-12 * dt)); x += 268;
                c.Root.localScale = Vector3.one * Mathf.Lerp(c.Root.localScale.x, c == lead ? 1 : .88f, 1 - Mathf.Exp(-10 * dt)); // 지금 챙길 첫 주문이 제일 크다
                c.Bar.rectTransform.sizeDelta = new Vector2(Mathf.Max(8, (Slip - 32) * left), 7); c.Bar.color = left > .5f || game.Shift.Easy ? Green : left > .25f ? Yolk : Red;
                for (int k = 0; k < c.Names.Length; k++) if (c.Order.Lines[k].Done) { c.Names[k].color = Green; if (!c.Names[k].text.EndsWith("완료")) c.Names[k].text += " 완료"; }
                for (int k = 0; k < c.Cups.Length; k++) if (c.Order.Drinks[k].Done) { c.Cups[k].color = Green; if (!c.Cups[k].text.EndsWith("완료")) c.Cups[k].text += " 완료"; }
            }
            for (int i = talks.Count - 1; i >= 0; i--)
            {
                var k = talks[i]; k.Age += dt;
                if (!k.Who || k.Age > 4.5f) { Destroy(k.T.gameObject); talks.RemoveAt(i); continue; }
                var sp = Camera.main.WorldToScreenPoint(k.Who.position + Vector3.up * 1.86f); bool on = k.Age > 0 && sp.z > 0;
                if (k.T.gameObject.activeSelf != on) k.T.gameObject.SetActive(on);
                if (on) { k.T.anchoredPosition = Local(sp); k.T.localScale = Vector3.one * Ease.OutBack(k.Age / .22f); }
            }
            for (int i = floats.Count - 1; i >= 0; i--)
            {
                var f = floats[i]; f.Age += dt; float k = f.Age / f.Life;
                if (k >= 1) { Destroy(f.T.gameObject); floats.RemoveAt(i); continue; }
                f.T.anchoredPosition = f.From + new Vector2(0, 70 * k); f.T.localScale = Vector3.one * Ease.OutBack(f.Age / .22f);
                f.Text.color = A(f.Text.color, Mathf.Clamp01((1 - k) * 3));
            }
            toastT -= dt; float seen = Mathf.Clamp01(toastT * 3); toast.color = A(Cream, seen); toast.GetComponentInParent<Image>().color = A(Veil, Veil.a * seen);
            if (banner.gameObject.activeSelf)
            {
                bannerT += dt; float o = Mathf.Min(Ease.InOut(bannerT / .25f), Ease.InOut((2.4f - bannerT) / .25f)); banner.localScale = new Vector3(1, Mathf.Max(0, o), 1);
                if (bannerT > 2.4f) banner.gameObject.SetActive(false);
            }
        }

        // ---------- 메뉴 화면 ----------
        void Only(RectTransform r) { foreach (var p in new[] { play, title, result, book, options }) if (p) p.gameObject.SetActive(p == r); scaler.referenceResolution = new Vector2(1920, 1080) / (r == play ? Options.Now.uiScale : 1); }

        public void ShowPlay()
        {
            foreach (var c in cards) Destroy(c.Root.gameObject); cards.Clear(); foreach (var k in talks) Destroy(k.T.gameObject); talks.Clear();
            foreach (var f in floats) Destroy(f.T.gameObject); floats.Clear();
            foreach (var g in gauges) g.t.gameObject.SetActive(false);
            toastT = 0; Only(play);
        }

        public void ShowTitle()
        {
            Clear(title); Only(title);
            var c = game.Career;
            var scrim = Rect(title, CL, CL, Vector2.zero, new Vector2(1250, 4000), "Scrim").gameObject.AddComponent<Image>(); scrim.sprite = fade; scrim.color = A(Navy, .94f); scrim.raycastTarget = false;
            var s = Rect(title, CL, CL, Vector2.zero, new Vector2(800, 1080), "Left");
            var tex = Lib.Tex("logo");
            if (tex)
            {
                if (!logo) logo = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), Vector2.one / 2);
                var im = Rect(s, TL, TL, new Vector2(62, -14), new Vector2(622, 622f * tex.height / tex.width), "Logo").gameObject.AddComponent<Image>();
                im.sprite = logo; im.raycastTarget = false;
            }
            for (int i = 0; i < Levels.Length; i++)
            {
                int k = i; bool on = Options.Now.difficulty == k;
                Btn(s, Levels[i], TL, TL, new Vector2(84 + i * 178, -608), new Vector2(164, 58), on ? Cream : A(Cream, .16f), on ? Navy : Cream, () => { Options.Now.difficulty = k; Options.Save(); ShowTitle(); }, 28);
            }
            var info = Label(s, LevelInfo[Options.Now.difficulty], 24, Cream, TL, TL, new Vector2(88, -676), new Vector2(620, 32), TextAnchor.UpperLeft); Shade(info);
            Btn(s, c.day > 1 ? $"{c.day}일차 출근하기" : "첫 출근하기", TL, TL, new Vector2(84, -718), new Vector2(520, 96), Yolk, Navy, game.StartDay, 46);
            Item(s, "설정", -826, () => ShowOptions(ShowTitle));
            Item(s, "게임 방법", -884, () => ShowBook(ShowTitle));
            Item(s, "만든 재료들", -942, () => ShowCredits(ShowTitle));
            if (!Options.Booth) Item(s, "게임 종료", -1000, game.Quit); // 부스에서는 손님이 끄지 못하게 숨긴다. 운영자는 Alt+F4
            Shade(Label(title, $"{Calendar.Text(c.day)}, {Calendar.Name(Calendar.Event(c.day))}   모은 돈 {c.money:n0}원", 26, Cream, TR, TR, new Vector2(-32, -24), new Vector2(700, 34), TextAnchor.UpperRight));
            var note = Box(title, BR, BR, new Vector2(-20, 16), new Vector2(590, 44), A(Navy, .7f));
            Label(note.transform, "비공식 팬 게임입니다. 가게, 메뉴, 손님은 모두 가상입니다.", 20, Cream, CC, CC, new Vector2(0, 1), new Vector2(570, 30), TextAnchor.MiddleCenter);
            Label(title, "v" + Application.version + (Options.Booth ? " 부스용" : ""), 20, A(Cream, .8f), BR, BR, new Vector2(-28, 66), new Vector2(200, 28), TextAnchor.LowerRight);
        }

        void ConfirmReset(Transform s)
        {
            var veil = Panel(s, A(Navy, .7f));
            var b = Box(veil, CC, CC, Vector2.zero, new Vector2(660, 300), Cream, true);
            Label(b.transform, "모은 돈과 기록을 전부 지울까요?", 36, Navy, TC, TC, new Vector2(0, -54), new Vector2(600, 44), TextAnchor.MiddleCenter, display);
            Label(b.transform, "지우면 되돌릴 수 없어요", 26, Muted, TC, TC, new Vector2(0, -108), new Vector2(600, 34), TextAnchor.MiddleCenter);
            Btn(b.transform, "기록 지우기", BL, BL, new Vector2(30, 32), new Vector2(290, 80), Red, Cream, () => { leave = null; game.ResetCareer(); }, 30);
            Btn(b.transform, "그대로 두기", BR, BR, new Vector2(-30, 32), new Vector2(290, 80), Navy, Cream, () => Destroy(veil.gameObject), 30);
        }

        static readonly string[] Levels = { "쉬움", "보통", "어려움" };
        static readonly string[] QualityInfo = { "그림자와 빛 반사를 끄고 해상도를 낮춰요. 내장 그래픽용", "그림자를 하나만 남겨요. 저사양 노트북용", "그림자와 빛 반사를 켜요", "그림자를 부드럽게, 구석 음영까지 켜요", "가장 선명해요. 좋은 그래픽 카드용" };
        static readonly string[] LevelInfo = { "손님이 한 명씩 오고, 재료가 타지 않아요", "천천히 타고, 너무 늦으면 손님이 가요", "빨리 타고, 매장과 배달 주문이 몰려요" };

        // ---------- 설정 ----------
        static readonly string[] Tabs = { "화면", "그래픽", "소리", "게임", "접근성" };

        void ShowOptions(Action back)
        {
            leave = back; pickedSize = Options.Size; pickedWindow = Options.Now.window; optionTab = 0;
            DrawOptions();
        }

        void DrawOptions()
        {
            pause.gameObject.SetActive(false); Clear(options); Only(options);
            var st = Stage(options); var o = Options.Now;
            Label(st, "설정", 64, Yolk, TL, TL, new Vector2(110, -72), new Vector2(400, 76), TextAnchor.UpperLeft, display);
            for (int i = 0; i < Tabs.Length; i++)
            {
                int k = i; bool on = k == optionTab;
                Btn(st, Tabs[i], TL, TL, new Vector2(110, -190 - i * 88), new Vector2(300, 74), on ? Yolk : A(Cream, .08f), on ? Navy : Cream, () => { optionTab = k; DrawOptions(); }, 32);
            }
            Btn(st, "기본값으로", BL, BL, new Vector2(110, 160), new Vector2(300, 64), A(Cream, .08f), Cream, () => { Options.Reset(); pickedSize = Options.Size; pickedWindow = Options.Now.window; DrawOptions(); }, 26);
            Btn(st, "돌아가기", BL, BL, new Vector2(110, 70), new Vector2(300, 74), Cream, Navy, () => Back(), 32);
            var p = Box(st, TL, TL, new Vector2(460, -190), new Vector2(1350, 820), A(Cream, .06f)).transform;
            float y = -28;
            switch (optionTab)
            {
                case 0:
                    var sizes = Options.Resolutions(); int at = Mathf.Max(0, sizes.IndexOf(pickedSize));
                    Pick(p, ref y, "해상도", null, sizes.Select(v => $"{v.x} x {v.y}").ToArray(), at, i => pickedSize = sizes[i]);
                    Pick(p, ref y, "화면 모드", null, Options.Windows, pickedWindow, i => pickedWindow = i);
                    bool changed = pickedSize != Options.Size || pickedWindow != o.window;
                    Btn(p, changed ? "해상도와 화면 모드 적용" : "적용됨", TR, TR, new Vector2(-36, y), new Vector2(520, 66), Yolk, Navy, () => { o.width = pickedSize.x; o.height = pickedSize.y; o.window = pickedWindow; Options.ApplyWindow(); Options.Save(); DrawOptions(); }, 28).interactable = changed; y -= 96;
                    Toggle(p, ref y, "수직동기화", "화면이 찢어져 보이는 것을 막아요", o.vsync, v => o.vsync = v);
                    if (!o.vsync) Pick(p, ref y, "최대 프레임", null, Options.Fps.Select(f => f < 0 ? "제한 없음" : f + " FPS").ToArray(), o.fps, i => o.fps = i);
                    Slide(p, ref y, "밝기", null, -1, 1, o.brightness, v => o.brightness = v, v => $"{Mathf.RoundToInt(v * 50 + 50)}");
                    Toggle(p, ref y, "프레임 표시", null, o.fpsCounter, v => o.fpsCounter = v);
                    break;
                case 1:
                    Pick(p, ref y, "전체 품질", QualityInfo[o.quality], Options.Qualities, o.quality, i => o.quality = i);
                    Slide(p, ref y, "렌더링 해상도", "낮추면 느린 컴퓨터에서도 부드러워져요", .5f, 1.25f, o.renderScale, v => o.renderScale = Mathf.Round(v * 20) / 20, v => $"{Mathf.RoundToInt(v * 20) * 5}%");
                    Toggle(p, ref y, "느리면 자동으로 낮추기", "장사 중에 버벅이면 품질을 한 단계씩 내려요", o.autoQuality, v => o.autoQuality = v);
                    Slide(p, ref y, "시야각", null, 50, 90, o.fov, v => o.fov = Mathf.Round(v), v => $"{v:0}도");
                    break;
                case 2:
                    Slide(p, ref y, "전체 음량", null, 0, 1, o.master, v => o.master = v, Percent);
                    Slide(p, ref y, "음악", null, 0, 1, o.music, v => o.music = v, Percent);
                    Slide(p, ref y, "효과음", "지글지글 굽는 소리도 포함돼요", 0, 1, o.effects, v => o.effects = v, Percent);
                    Slide(p, ref y, "거리 소리", null, 0, 1, o.ambience, v => o.ambience = v, Percent);
                    Toggle(p, ref y, "다른 창을 볼 때 음소거", null, o.muteUnfocused, v => o.muteUnfocused = v);
                    break;
                case 3:
                    Pick(p, ref y, "난이도", LevelInfo[o.difficulty] + (game.Phase == Phase.Paused ? " (다음 출근부터)" : ""), Levels, o.difficulty, i => o.difficulty = i);
                    Slide(p, ref y, "마우스 감도", null, .1f, 3, o.look, v => o.look = v, Percent);
                    Toggle(p, ref y, "마우스 위아래 뒤집기", null, o.invertY, v => o.invertY = v);
                    Toggle(p, ref y, "도우미 고용", "다음에 할 일이 파랗게 빛나고 아래에 글씨로 떠요", o.guide, v => o.guide = v);
                    Toggle(p, ref y, "조준 보정", "십자선이 조금 빗나가도 가까운 물건을 잡아요", o.aimHelp, v => o.aimHelp = v);
                    Toggle(p, ref y, "재료 이름표", "이름을 재료 위에 띄워요", o.labels, v => o.labels = v);
                    Btn(p, "기록 지우고 처음부터", TL, TL, new Vector2(36, y - 24), new Vector2(400, 66), Red, Cream, () => ConfirmReset(options), 28).interactable = game.Phase == Phase.Title;
                    break;
                default:
                    Toggle(p, ref y, "색약 보정", "익힘 고리를 파랑과 주황으로 구분해요", o.colorSafe, v => o.colorSafe = v);
                    Toggle(p, ref y, "화면 흔들림", null, o.shake, v => o.shake = v);
                    Slide(p, ref y, "글자와 버튼 크기", "장사 중 화면에 적용돼요", .85f, 1.15f, o.uiScale, v => o.uiScale = Mathf.Round(v * 20) / 20, v => $"{Mathf.RoundToInt(v * 20) * 5}%");
                    break;
            }
        }

        static string Percent(float v) => $"{Mathf.RoundToInt(v * 100)}%";

        RectTransform Row(Transform p, ref float y, string name, string help)
        {
            var r = Rect(p, TL, TL, new Vector2(36, y), new Vector2(1278, 92), "Row"); y -= 104;
            Label(r, name, 32, Cream, TL, TL, new Vector2(0, help == null ? -26 : -10), new Vector2(700, 40), TextAnchor.UpperLeft, black);
            if (help != null) Label(r, help, 22, A(Cream, .65f), TL, TL, new Vector2(0, -54), new Vector2(740, 30), TextAnchor.UpperLeft);
            var line = Rect(r, BL, BL, new Vector2(0, -6), new Vector2(1278, 1), "Line").gameObject.AddComponent<Image>(); line.color = A(Cream, .12f); line.raycastTarget = false;
            return r;
        }

        void Pick(Transform p, ref float y, string name, string help, string[] names, int at, Action<int> set)
        {
            var r = Row(p, ref y, name, help);
            void Go(int i) { set((i + names.Length) % names.Length); Options.Apply(); Options.Save(); DrawOptions(); }
            Btn(r, "<", CR, CR, new Vector2(-456, 0), new Vector2(64, 64), A(Cream, .14f), Cream, () => Go(at - 1), 32);
            Label(r, names[at], 30, Cream, CR, CR, new Vector2(-64, 0), new Vector2(392, 60), TextAnchor.MiddleCenter, black);
            Btn(r, ">", CR, CR, Vector2.zero, new Vector2(64, 64), A(Cream, .14f), Cream, () => Go(at + 1), 32);
        }

        void Toggle(Transform p, ref float y, string name, string help, bool on, Action<bool> set)
        {
            var r = Row(p, ref y, name, help);
            var b = Btn(r, "", CR, CR, Vector2.zero, new Vector2(108, 56), on ? Yolk : A(Cream, .18f), Navy, () => { set(!on); Options.Apply(); Options.Save(); DrawOptions(); });
            var knob = Rect(b.transform, on ? CR : CL, on ? CR : CL, new Vector2(on ? -8 : 8, 0), new Vector2(40, 40), "Knob").gameObject.AddComponent<Image>(); knob.sprite = disc; knob.color = on ? Navy : Cream; knob.raycastTarget = false;
            Label(r, on ? "켜짐" : "꺼짐", 26, A(Cream, on ? 1 : .6f), CR, CR, new Vector2(-126, 0), new Vector2(120, 40), TextAnchor.MiddleRight);
        }

        void Slide(Transform p, ref float y, string name, string help, float min, float max, float value, Action<float> set, Func<float, string> show)
        {
            var r = Row(p, ref y, name, help);
            var text = Label(r, show(value), 28, Cream, CR, CR, Vector2.zero, new Vector2(110, 40), TextAnchor.MiddleRight, black);
            var hit = Rect(r, CR, CR, new Vector2(-130, 0), new Vector2(400, 56), "Slider").gameObject.AddComponent<Image>(); hit.color = Color.clear;
            var rail = Box(hit.transform, CC, CC, Vector2.zero, new Vector2(400, 12), A(Cream, .2f));
            var fill = Box(rail.transform, CL, CC, Vector2.zero, Vector2.zero, Yolk); fill.rectTransform.offsetMin = fill.rectTransform.offsetMax = Vector2.zero;
            var area = Rect(hit.transform, CC, CC, Vector2.zero, new Vector2(368, 56), "Handle area");
            var knob = Rect(area, CC, CC, Vector2.zero, new Vector2(34, -22), "Knob").gameObject.AddComponent<Image>(); knob.sprite = disc; knob.color = Cream;
            var s = hit.gameObject.AddComponent<Slider>(); s.navigation = new Navigation { mode = Navigation.Mode.None };
            s.targetGraphic = knob; s.fillRect = fill.rectTransform; s.handleRect = knob.rectTransform; s.minValue = min; s.maxValue = max; s.SetValueWithoutNotify(value);
            s.onValueChanged.AddListener(v => { set(v); text.text = show(v); Options.Apply(); });
        }

        void ShowCredits(Action back)
        {
            leave = back; pause.gameObject.SetActive(false); Clear(book); Only(book);
            var st = Stage(book);
            Label(st, "만든 재료들", 64, Yolk, TL, TL, new Vector2(110, -72), new Vector2(800, 76), TextAnchor.UpperLeft, display);
            string[,] c =
            {
                { "손님", "Microsoft Rocketbox Avatar Library\nCopyright (c) 2020 Microsoft Corporation, MIT License" },
                { "손 모델", "WebXR Input Profiles generic-hand\nCopyright (c) 2019 Amazon, MIT License" },
                { "소품, 재질, 거리 사진", "Poly Haven (polyhaven.com), CC0" },
                { "글꼴", "Wanted Sans, IBM Plex Sans KR\nSIL Open Font License 1.1" },
                { "매장, 음식, 소리, 로고", "이 게임을 위해 직접 만들었습니다" },
                { "엔진", "Unity" },
                { "알림", "개인이 만든 비공식 팬 게임입니다. 실제 브랜드나 인물이 만들거나 후원하지 않았습니다." },
            };
            for (int i = 0; i < c.GetLength(0); i++)
            {
                Label(st, c[i, 0], 34, Cream, TL, TL, new Vector2(110, -190 - i * 104), new Vector2(400, 42), TextAnchor.UpperLeft, black);
                Label(st, c[i, 1], 28, A(Cream, .8f), TL, TL, new Vector2(520, -193 - i * 104), new Vector2(1290, 80), TextAnchor.UpperLeft).lineSpacing = 1.2f;
            }
            Btn(st, "돌아가기", BL, BL, new Vector2(110, 60), new Vector2(300, 74), Cream, Navy, () => Back(), 32);
        }

        /// <summary>열린 창을 닫는다. 닫을 창이 없으면 false.</summary>
        public bool Back()
        {
            if (!book.gameObject.activeSelf && !options.gameObject.activeSelf) return false;
            Options.Save(); var to = leave; leave = null;
            if (to != null) to(); else ShowTitle();
            return true;
        }

        void BackToPause() { Only(play); pause.gameObject.SetActive(true); }

        void BuildPause()
        {
            pause = Panel(root, A(Navy, .8f));
            var b = Box(pause, CC, CC, Vector2.zero, new Vector2(560, 560), Cream, true);
            Label(b.transform, "잠깐 쉬는 중", 60, Navy, TC, TC, new Vector2(0, -44), new Vector2(500, 70), TextAnchor.MiddleCenter, display);
            Btn(b.transform, "계속하기", TC, TC, new Vector2(0, -146), new Vector2(460, 82), Yolk, Navy, () => game.TogglePause(), 38);
            Btn(b.transform, "게임 방법과 레시피", TC, TC, new Vector2(0, -244), new Vector2(460, 70), Navy, Cream, () => ShowBook(BackToPause), 30);
            Btn(b.transform, "설정", TC, TC, new Vector2(0, -330), new Vector2(460, 70), Navy, Cream, () => ShowOptions(BackToPause), 30);
            Btn(b.transform, "오늘은 여기까지", TC, TC, new Vector2(0, -430), new Vector2(460, 70), A(Ink, .12f), Ink, () => game.QuitToTitle(), 30);
            pause.gameObject.SetActive(false);
        }

        public void ShowPause(bool on) => pause.gameObject.SetActive(on);

        void ShowBook(Action back)
        {
            leave = back; pause.gameObject.SetActive(false); Clear(book); Only(book);
            var stage = Stage(book);
            Label(stage, "게임 방법", 60, Yolk, TL, TL, new Vector2(110, -70), new Vector2(500, 70), TextAnchor.UpperLeft, display);
            string[] steps = { "출근하면 카드 찍고, 철판 불을 켜고, 팻말을 영업중으로 바꿔요", "구울 재료는 여러 번 눌러 4개까지 집고, 철판에 한꺼번에 놓아요", "버터 솔을 집어 식빵에 바르고, 초록 고리가 다 차면 뒤집어요", "다 익은 것은 도마에 쌓아요. 바로 안 쓸 것은 옆 트레이에 둬요", "남은 식빵을 덮고 포장지를 집어서 토스트를 감싸요", "음료는 컵을 꼭지에 받치고, 다 차면 집어요", "토스트와 음료를 손님에게 건네요", "영업이 끝나면 불 끄고, 팻말 바꾸고, 카드 찍고 퇴근!" };
            for (int i = 0; i < steps.Length; i++)
            {
                var k = Box(stage, TL, TL, new Vector2(110, -170 - i * 72), new Vector2(50, 50), Yolk); Label(k.transform, (i + 1).ToString(), 28, Navy, CC, CC, Vector2.zero, new Vector2(50, 50), TextAnchor.MiddleCenter, black);
                Label(stage, steps[i], 28, Cream, TL, TL, new Vector2(184, -178 - i * 72), new Vector2(760, 38), TextAnchor.UpperLeft);
            }
            Label(stage, "왼쪽 클릭이나 E로 집고, 다시 눌러서 놓아요. 우클릭은 되돌리기, 빈손이면 맨 위 재료 빼기예요.\nWASD로 걷고, 음료와 출퇴근 기록기는 오른쪽 벽에 있어요.\n재료는 마음대로 골라요. 대신 버리거나 남기면 재료값이 빠져요.", 24, A(Cream, .85f), TL, TL, new Vector2(110, -768), new Vector2(860, 160), TextAnchor.UpperLeft).lineSpacing = 1.35f;
            Label(stage, "레시피", 60, Yolk, TL, TL, new Vector2(1010, -70), new Vector2(500, 70), TextAnchor.UpperLeft, display);
            for (int i = 0; i < Recipe.Menu.Length + Drinks.All.Length; i++)
            {
                bool cup = i >= Recipe.Menu.Length; var r = cup ? null : Recipe.Menu[i]; var d = cup ? Drinks.All[i - Recipe.Menu.Length] : default;
                int unlock = cup ? Drinks.UnlockDay(d) : r.UnlockDay; bool open = unlock <= game.Career.day; float y = -166 - i * 51;
                Label(stage, !open ? "???" : cup ? Drinks.Name(d) : r.Name, 27, open ? Cream : A(Cream, .4f), TL, TL, new Vector2(1010, y), new Vector2(220, 34), TextAnchor.UpperLeft, display);
                Label(stage, !open ? $"{unlock}일차에 팔아요" : cup ? Drinks.IsCan(d) ? "꺼내서 바로" : "컵에 따라서" : string.Join(", ", r.Fillings.Select(Food.Name)), 19, A(Cream, open ? .8f : .4f), TL, TL, new Vector2(1216, y - 6), new Vector2(480, 28), TextAnchor.UpperLeft);
                if (open) Label(stage, $"{(cup ? Drinks.Price(d) : r.Price):n0}", 25, Yolk, TL, TR, new Vector2(1830, y - 2), new Vector2(120, 34), TextAnchor.UpperRight, display);
            }
            Btn(stage, "돌아가기", BL, BL, new Vector2(110, 60), new Vector2(300, 74), Cream, Navy, () => Back(), 32);
        }

        static readonly string[] UpNames = { "화력 좋은 철판", "손에 붙는 장갑", "따뜻한 대기석", "새 음료 기계", "예쁜 매장" };
        static readonly string[] UpInfo = { "재료가 더 빨리 익어요", "손이 더 빨라져요", "손님이 더 느긋해져요", "음료가 더 빨리 나와요", "손님이 팁을 더 줘요" };

        public void ShowResult(Shift s)
        {
            Clear(result); Only(result);
            var stage = Stage(result);
            var c = game.Career;
            Label(stage, s.Cleared ? $"{s.Day}일차 클리어!" : $"{s.Day}일차 퇴근!", 84, Yolk, TL, TL, new Vector2(130, -90), new Vector2(800, 100), TextAnchor.UpperLeft, display);
            Label(stage, $"{Calendar.Text(s.Day)}, {Calendar.Name(s.Event)}", 28, A(Cream, .8f), TL, TL, new Vector2(136, -62), new Vector2(700, 36), TextAnchor.UpperLeft);
            string[,] rows = { { "챙긴 손님", $"{s.Guests}명" }, { "토스트와 음료", $"{s.Served}개, {s.DrinksSold}잔" }, { "놓친 주문", $"{s.Lost}건" }, { "매출", $"{s.Sales:n0}원" }, { "팁", $"{s.Tips:n0}원" }, { "버리고 남긴 재료", s.Wasted > 0 ? $"-{s.Wasted:n0}원" : "없음" }, { "사장님 보너스", s.Bonus > 0 ? $"{s.Bonus:n0}원" : "-" }, { "별점", s.StarAverage > 0 ? $"{s.StarAverage:0.0} / 5" : "-" }, { "퇴근 시각", Calendar.Time(s.Minutes) } };
            for (int i = 0; i < rows.GetLength(0); i++)
            {
                Label(stage, rows[i, 0], 32, A(Cream, .75f), TL, TL, new Vector2(134, -230 - i * 60), new Vector2(400, 40), TextAnchor.UpperLeft);
                Label(stage, rows[i, 1], 42, Cream, TL, TR, new Vector2(820, -224 - i * 60), new Vector2(400, 48), TextAnchor.UpperRight, display);
            }
            string talk = "사장님: " + (s.Lost == 0 && s.StarAverage >= 4.5f ? "손이 정말 빠르네요. 내일도 부탁해요" : s.Lost > s.Guests ? "많이 바빴죠? 내일은 같이 천천히 해 봐요" : s.StarAverage >= 4 ? "손님들이 맛있대요!" : "수고했어요. 조심히 들어가요");
            Label(stage, talk, 30, Yolk, TL, TL, new Vector2(134, -780), new Vector2(700, 40), TextAnchor.UpperLeft);

            Label(stage, "가게 꾸미기", 56, Yolk, TL, TL, new Vector2(1000, -104), new Vector2(500, 70), TextAnchor.UpperLeft, display);
            Label(stage, $"{c.money:n0}원", 44, Cream, TL, TR, new Vector2(1790, -112), new Vector2(400, 50), TextAnchor.UpperRight, display);
            for (int i = 0; i < Career.Kinds; i++)
            {
                var u = (Upgrade)i; int lv = c.Level(u);
                var b = Box(stage, TL, TL, new Vector2(1000, -200 - i * 116), new Vector2(790, 104), A(Cream, .1f));
                Label(b.transform, UpNames[i], 36, Cream, TL, TL, new Vector2(26, -12), new Vector2(460, 42), TextAnchor.UpperLeft, display);
                Label(b.transform, $"{UpInfo[i]}   {lv}/{Career.MaxLevel}단계", 24, A(Cream, .75f), TL, TL, new Vector2(26, -60), new Vector2(500, 32), TextAnchor.UpperLeft);
                bool max = lv >= Career.MaxLevel;
                Btn(b.transform, max ? "완료" : $"{c.Cost(u):n0}원", CR, CR, new Vector2(-22, 0), new Vector2(210, 68), Yolk, Navy, () => { if (c.Buy(u)) { game.Save(); Sfx.Play("cash"); ShowResult(s); } }, 30).interactable = !max && c.money >= c.Cost(u);
            }
            // 부스에서는 한 판씩 돌아가며 하므로 다음 사람에게 넘기는 것이 큰 버튼이다.
            Btn(stage, Options.Booth ? "다음 사람에게 넘기기" : $"{c.day}일차 출근", TL, TL, new Vector2(1000, -800), new Vector2(500, 100), Yolk, Navy, Options.Booth ? (Action)game.QuitToTitle : game.StartDay, Options.Booth ? 40 : 46);
            Label(stage, $"내일은 {Calendar.Text(c.day)}, {Calendar.Name(Calendar.Event(c.day))}: {Calendar.Info(Calendar.Event(c.day), c.day)}", 24, A(Cream, .8f), TL, TL, new Vector2(1000, -918), new Vector2(790, 32), TextAnchor.UpperLeft);
            Btn(stage, Options.Booth ? $"{c.day}일차 이어 하기" : "처음 화면", TL, TL, new Vector2(1520, -800), new Vector2(270, 100), A(Cream, .16f), Cream, Options.Booth ? (Action)game.StartDay : game.QuitToTitle, 30);
        }
    }
    /// <summary>마우스를 올리면 살짝 커지는 버튼 반응.</summary>
    sealed class Springy : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
    {
        public Image Mark; public Text Text;
        bool over, down; float t;

        public void OnPointerEnter(PointerEventData e) { over = true; if (!TryGetComponent<Button>(out var b) || b.interactable) Sfx.Play("click", .12f, 1.6f); }
        public void OnPointerExit(PointerEventData e) => over = down = false;
        public void OnPointerDown(PointerEventData e) => down = true;
        public void OnPointerUp(PointerEventData e) => down = false;
        void OnDisable() { over = down = false; t = 0; Show(); }

        void Update()
        {
            float to = down ? -.5f : over ? 1 : 0;
            if (Mathf.Abs(t - to) < .001f && t != 0) return;
            t = Mathf.Lerp(t, to, 1 - Mathf.Exp(-18 * Time.unscaledDeltaTime)); Show();
        }

        void Show()
        {
            if (!Text) { transform.localScale = Vector3.one * (1 + .025f * t); return; }
            Text.rectTransform.anchoredPosition = new Vector2(24 + 10 * Mathf.Max(0, t), 0);
            Text.color = Color.Lerp(Hud.Cream, Hud.Yolk, t); Mark.color = new Color(Hud.Yolk.r, Hud.Yolk.g, Hud.Yolk.b, Mathf.Clamp01(t));
        }
        void Start() => Show();
    }
}
