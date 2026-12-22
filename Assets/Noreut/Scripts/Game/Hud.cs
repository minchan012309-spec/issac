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
        public static readonly Color Cream = H("f7f5f0"), Navy = H("1d1c1b"), Yolk = H("f7c41c"), Red = H("be2018"), Green = H("3f9b46"), Ink = H("2b2a28"), Muted = H("8c8371");
        static Color H(string h) { ColorUtility.TryParseHtmlString("#" + h, out var c); return c; }
        static Color A(Color c, float a) { c.a = a; return c; }

        sealed class Ticket
        {
            public Order Order; public RectTransform Root; public Image Bar; public Text[] Names; public bool Dead; public float Age; public bool Good;
        }
        sealed class Floating { public RectTransform T; public Text Text; public float Age, Life; public Vector2 From; }

        Game game;
        Font display, body, black, brush, receipt;
        Sprite round, disc, ring;
        RectTransform root, play, title, result, pause, book, tickets, cursorTip, banner;
        Text clock, day, money, views, combo, cursorText, toast, hint, bannerTitle, bannerSub, rec, hygieneText;
        Image hygiene, dayBar;
        readonly List<Ticket> cards = new List<Ticket>();
        readonly List<Floating> floats = new List<Floating>();
        readonly (RectTransform t, Image down, Image up, Image back)[] gauges = new (RectTransform, Image, Image, Image)[8];
        float toastT, bannerT = 9, comboT, shownViews;

        // ---------- 만들기 도구 ----------
        public static Hud Create(Game g)
        {
            var go = new GameObject("HUD", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var c = go.GetComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay;
            var s = go.GetComponent<CanvasScaler>(); s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; s.referenceResolution = new Vector2(1920, 1080); s.matchWidthOrHeight = .5f;
            if (!EventSystem.current) new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            var h = go.AddComponent<Hud>();
            h.game = g; h.root = (RectTransform)go.transform;
            h.display = Lib.Load<Font>("Fonts/NanumGothicExtraBold"); h.body = Lib.Load<Font>("Fonts/NanumGothicBold"); h.black = h.display; h.brush = Lib.Load<Font>("Fonts/YeonSung"); h.receipt = Lib.Load<Font>("Fonts/NanumGothicCodingBold");
            h.round = Shape(32, 4, false); h.disc = Shape(128, 64, false); h.ring = Shape(128, 64, true);
            h.BuildPlay(); h.BuildPause();
            h.title = h.Panel(h.root, Color.clear); h.result = h.Panel(h.root, A(Navy, .93f)); h.book = h.Panel(h.root, A(Navy, .97f));
            h.title.gameObject.SetActive(false); h.result.gameObject.SetActive(false); h.book.gameObject.SetActive(false);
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
            i.sprite = round; i.type = Image.Type.Sliced; i.color = c; i.raycastTarget = block;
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
            b.onClick.AddListener(() => { Sfx.Play("click", .5f); act(); });
            Label(i.transform, s, font, fg, Vector2.one / 2, Vector2.one / 2, new Vector2(0, 2), size, TextAnchor.MiddleCenter, display);
            return b;
        }
        static readonly Vector2 TL = new Vector2(0, 1), TR = new Vector2(1, 1), TC = new Vector2(.5f, 1), BC = new Vector2(.5f, 0), BL = Vector2.zero, BR = new Vector2(1, 0), CC = Vector2.one / 2, CL = new Vector2(0, .5f), CR = new Vector2(1, .5f);

        static void Clear(Transform t) { for (int i = t.childCount - 1; i >= 0; i--) { t.GetChild(i).gameObject.SetActive(false); Destroy(t.GetChild(i).gameObject); } }

        // ---------- 플레이 화면 ----------
        void BuildPlay()
        {
            play = Panel(root, Color.clear);
            for (int i = 0; i < 8; i++)
            {
                var r = Rect(play, BL, CC, Vector2.zero, new Vector2(58, 58), "Gauge");
                Image Ring(Color c, float s, Sprite sp) { var im = Rect(r, CC, CC, Vector2.zero, Vector2.one * s).gameObject.AddComponent<Image>(); im.sprite = sp; im.color = c; im.raycastTarget = false; return im; }
                var back = Ring(A(Ink, .72f), 60, disc);
                var up = Ring(Color.white, 26, disc);
                var down = Ring(Color.white, 56, ring); down.type = Image.Type.Filled; down.fillMethod = Image.FillMethod.Radial360; down.fillOrigin = 2;
                gauges[i] = (r, down, up, back); r.gameObject.SetActive(false);
            }
            var left = Box(play, TL, TL, new Vector2(28, -28), new Vector2(236, 118), A(Navy, .88f));
            day = Label(left.transform, "", 24, Yolk, TL, TL, new Vector2(20, -12), new Vector2(200, 30), TextAnchor.UpperLeft);
            clock = Label(left.transform, "", 50, Cream, TL, TL, new Vector2(20, -40), new Vector2(200, 56), TextAnchor.UpperLeft, display);
            Box(left.transform, BL, BL, new Vector2(20, 12), new Vector2(196, 8), A(Cream, .2f));
            dayBar = Box(left.transform, BL, BL, new Vector2(20, 12), new Vector2(196, 8), Yolk);

            var right = Box(play, TR, TR, new Vector2(-28, -28), new Vector2(286, 118), A(Navy, .88f));
            money = Label(right.transform, "", 42, Yolk, TR, TR, new Vector2(-20, -14), new Vector2(240, 46), TextAnchor.UpperRight, display);
            views = Label(right.transform, "", 24, Cream, TR, TR, new Vector2(-20, -70), new Vector2(240, 30), TextAnchor.UpperRight);
            rec = Label(play, "<color=#e0443a>●</color> REC", 24, Cream, TR, TR, new Vector2(-34, -158), new Vector2(160, 30), TextAnchor.UpperRight);
            combo = Label(play, "", 74, Yolk, TR, TR, new Vector2(-40, -200), new Vector2(400, 90), TextAnchor.UpperRight, display); Outline(combo);
            tickets = Rect(play, TC, TC, new Vector2(0, -18), new Vector2(1300, 300), "Tickets");

            var hy = Box(play, BR, BR, new Vector2(-28, 28), new Vector2(300, 74), A(Navy, .88f));
            hygieneText = Label(hy.transform, "장갑 청결", 22, Cream, TL, TL, new Vector2(18, -9), new Vector2(260, 28), TextAnchor.UpperLeft);
            Box(hy.transform, BL, BL, new Vector2(18, 14), new Vector2(264, 16), A(Cream, .2f));
            hygiene = Box(hy.transform, BL, BL, new Vector2(18, 14), new Vector2(264, 16), Green);
            Btn(play, "메뉴판", BL, BL, new Vector2(28, 28), new Vector2(150, 60), A(Navy, .88f), Cream, () => { game.TogglePause(); }, 26);

            hint = Label(play, "", 30, Cream, BC, BC, new Vector2(0, 44), new Vector2(1100, 44), TextAnchor.MiddleCenter); Outline(hint);
            toast = Label(play, "", 34, Cream, BC, BC, new Vector2(0, 104), new Vector2(1100, 50), TextAnchor.MiddleCenter); Outline(toast);
            cursorTip = Box(play, BL, new Vector2(0, 0), Vector2.zero, new Vector2(200, 44), A(Ink, .85f)).rectTransform;
            cursorText = Label(cursorTip, "", 22, Cream, CC, CC, new Vector2(0, 1), new Vector2(200, 40), TextAnchor.MiddleCenter);
            banner = Rect(play, CC, CC, new Vector2(0, 90), new Vector2(1920, 190), "Banner");
            var strip = banner.gameObject.AddComponent<Image>(); strip.color = A(Navy, .9f); strip.raycastTarget = false;
            bannerTitle = Label(banner, "", 88, Yolk, CC, CC, new Vector2(0, 26), new Vector2(1600, 100), TextAnchor.MiddleCenter, display);
            bannerSub = Label(banner, "", 32, Cream, CC, CC, new Vector2(0, -54), new Vector2(1600, 40), TextAnchor.MiddleCenter);
            banner.gameObject.SetActive(false);
            play.gameObject.SetActive(false);
        }

        static void Outline(Text t) { var o = t.gameObject.AddComponent<Outline>(); o.effectColor = new Color(.05f, .1f, .13f, .85f); o.effectDistance = new Vector2(2.5f, -2.5f); }

        public void AddTicket(Order o)
        {
            float h = 62; var lines = new List<(string name, string detail)>();
            foreach (var l in o.Lines)
            {
                var parts = new List<string>();
                foreach (var kv in l.Required()) parts.Add(l.Extra == kv.Key ? $"<color=#c8401d><b>{Food.Name(kv.Key)} {kv.Value}개</b></color>" : Food.Name(kv.Key));
                var rows = new List<string>();
                for (int i = 0; i < parts.Count; i += 3) rows.Add(string.Join(" · ", parts.Skip(i).Take(3)));
                if (l.Without.HasValue) rows.Add($"<color=#c8401d><b>{Food.Name(l.Without.Value)} 빼고</b></color>");
                lines.Add((l.Recipe.Name, string.Join("\n", rows)));
                h += 42 + rows.Count * 26 + 6;
            }
            var box = Box(tickets, TC, TC, new Vector2(700, 0), new Vector2(238, h + 14), H("fdfdfb"), true);
            var t = new Ticket { Order = o, Root = box.rectTransform, Names = new Text[lines.Count] };
            var btn = box.gameObject.AddComponent<Button>(); btn.navigation = new Navigation { mode = Navigation.Mode.None }; btn.onClick.AddListener(() => game.ServeTo(o));
            var head = Box(box.transform, TC, TC, Vector2.zero, new Vector2(238, 44), o.Delivery ? H("1f62b5") : Navy);
            Label(head.transform, (o.Delivery ? "[배달] " : "[매장] ") + o.Number, 24, Cream, CC, CC, Vector2.zero, new Vector2(220, 40), TextAnchor.MiddleCenter, receipt);
            float y = -52;
            for (int i = 0; i < lines.Count; i++)
            {
                t.Names[i] = Label(box.transform, lines[i].name, 30, Ink, TL, TL, new Vector2(16, y), new Vector2(210, 36), TextAnchor.UpperLeft, display); y -= 40;
                int rows = lines[i].detail.Count(ch => ch == '\n') + 1;
                Label(box.transform, lines[i].detail, 20, Ink, TL, TL, new Vector2(16, y), new Vector2(210, rows * 26), TextAnchor.UpperLeft, receipt); y -= rows * 26 + 8;
            }
            Box(box.transform, BC, BC, new Vector2(0, 10), new Vector2(210, 10), A(Ink, .14f));
            t.Bar = Box(box.transform, BL, BL, new Vector2(14, 10), new Vector2(210, 10), Green);
            cards.Add(t);
        }

        public void RemoveTicket(Order o, bool good) { var t = cards.FirstOrDefault(c => c.Order == o); if (t != null) { t.Dead = true; t.Good = good; t.Age = 0; } }

        public void Refresh(Shift s, string hintText)
        {
            day.text = $"{s.Day}일차" + (s.Rush ? "  <color=#e0443a>러시!</color>" : "");
            int sec = Mathf.CeilToInt(s.TimeLeft); clock.text = s.Closing ? "마감" : $"{sec / 60}:{sec % 60:00}";
            dayBar.rectTransform.sizeDelta = new Vector2(196 * Mathf.Clamp01(s.TimeLeft / s.Duration), 8);
            money.text = $"{s.Sales + s.Tips:n0}원";
            shownViews = Mathf.Lerp(shownViews, s.Views, Ease.Damp(6)); views.text = $"조회수 {Korean((long)Mathf.Ceil(shownViews))}";
            rec.color = new Color(1, 1, 1, Mathf.Repeat(Time.time, 1.2f) < .75f ? 1 : .35f);
            combo.text = s.Combo > 1 ? $"{s.Combo} 콤보" : ""; comboT = Mathf.MoveTowards(comboT, 0, Time.deltaTime * 4); combo.transform.localScale = Vector3.one * (1 + comboT * .35f);
            hygiene.rectTransform.sizeDelta = new Vector2(Mathf.Max(16, 264 * s.Hygiene), 16); hygiene.color = s.Hygiene < .35f ? Red : s.Hygiene < .65f ? Yolk : Green;
            hygieneText.text = s.Hygiene < .35f ? "장갑이 더러워요! (C)" : "장갑 청결";
            hint.text = hintText ?? "";
        }

        public static string Korean(long v) => v >= 100000000 ? $"{v / 100000000f:0.##}억" : v >= 10000 ? $"{v / 10000f:0.#}만" : v.ToString("n0");

        static Color CookColor(float c)
        {
            switch (Food.Grade(c)) { case Doneness.Raw: return H("b9c4c9"); case Doneness.Under: return H("ffe08a"); case Doneness.Good: return H("b9d65a"); case Doneness.Perfect: return H("58c13f"); case Doneness.Over: return H("ff8a2b"); default: return H("d3301a"); }
        }

        /// <summary>바깥 고리 = 지금 굽는 면, 가운데 점 = 윗면.</summary>
        public void Gauge(int i, Vector3 world, GrillItem item)
        {
            var g = gauges[i];
            if (item == null) { if (g.t.gameObject.activeSelf) g.t.gameObject.SetActive(false); return; }
            var p = Camera.main.WorldToScreenPoint(world);
            if (!g.t.gameObject.activeSelf) g.t.gameObject.SetActive(true);
            g.t.anchoredPosition = Local(p);
            g.down.fillAmount = Mathf.Clamp01(item.DownCook); g.down.color = CookColor(item.DownCook); g.up.color = CookColor(item.UpCook);
            float pulse = Food.Grade(item.DownCook) >= Doneness.Over ? 1 + .12f * Mathf.Sin(Time.time * 18) : 1; g.t.localScale = Vector3.one * pulse;
        }

        Vector2 Local(Vector2 screen) => screen / root.localScale.x;

        public void Cursor(string s)
        {
            bool on = !string.IsNullOrEmpty(s);
            cursorTip.gameObject.SetActive(on);
            if (!on) return;
            if (cursorText.text != s) { cursorText.text = s; cursorTip.sizeDelta = new Vector2(cursorText.preferredWidth + 32, 44); }
            var p = Local(Input.mousePosition); float w = root.rect.width;
            cursorTip.anchoredPosition = new Vector2(Mathf.Min(p.x + 22, w - cursorTip.sizeDelta.x - 12), p.y + 20);
        }

        public void Say(string s) { toast.text = s; toastT = 1.8f; }
        public void Banner(string a, string b) { bannerTitle.text = a; bannerSub.text = b; bannerT = 0; banner.gameObject.SetActive(true); }
        public void Pop(string s, Color c, int size = 54, float y = 40, float life = 1.3f)
        {
            var t = Label(play, s, size, c, CC, CC, new Vector2(0, y), new Vector2(1000, 80), TextAnchor.MiddleCenter, display); Outline(t);
            floats.Add(new Floating { T = t.rectTransform, Text = t, From = new Vector2(0, y), Life = life });
        }

        public void Served(ServeResult r, int comboNow)
        {
            float s = r.Verdict.Score; comboT = 1;
            string word = s >= 95 ? "완벽!" : s >= 75 ? "좋아요!" : s >= 50 ? "음... 그럭저럭" : "이게 아닌데요?";
            Pop(word, s >= 95 ? Yolk : s >= 75 ? Cream : Red, 84, 120);
            string sub = $"+{r.Earned + r.Tip:n0}원" + (r.Tip > 0 ? " (팁 포함)" : "") + $"   조회수 +{Korean(r.Views)}"; Pop(sub, Cream, 38, 44, 1.7f);
            var notes = r.Verdict.Notes.Take(4).ToList(); if (r.DirtyHands) notes.Add("장갑 더러움"); if (notes.Count > 0) Pop(string.Join(" · ", notes), s >= 75 ? Yolk : Red, 30, -8, 2.1f);
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            float total = cards.Where(c => !c.Dead).Sum(c => 254f), x = -total / 2 + 127;
            for (int i = cards.Count - 1; i >= 0; i--) if (cards[i].Dead && (cards[i].Age += dt) > .35f) { Destroy(cards[i].Root.gameObject); cards.RemoveAt(i); }
            foreach (var c in cards)
            {
                var p = c.Root.anchoredPosition;
                if (c.Dead) { c.Root.anchoredPosition = p + new Vector2(0, (c.Good ? 1300 : -500) * dt); continue; }
                float left = c.Order.PatienceRatio, jitter = left < .25f ? Mathf.Sin(Time.time * 40) * 2 : 0;
                c.Root.anchoredPosition = Vector2.Lerp(p, new Vector2(x + jitter, 0), 1 - Mathf.Exp(-12 * dt)); x += 254;
                c.Bar.rectTransform.sizeDelta = new Vector2(Mathf.Max(10, 210 * left), 10); c.Bar.color = left > .5f ? Green : left > .25f ? Yolk : Red;
                for (int k = 0; k < c.Names.Length; k++) if (c.Order.Lines[k].Done) { c.Names[k].color = Green; if (!c.Names[k].text.EndsWith("완료")) c.Names[k].text += " 완료"; }
            }
            for (int i = floats.Count - 1; i >= 0; i--)
            {
                var f = floats[i]; f.Age += dt; float k = f.Age / f.Life;
                if (k >= 1) { Destroy(f.T.gameObject); floats.RemoveAt(i); continue; }
                f.T.anchoredPosition = f.From + new Vector2(0, 70 * k); f.T.localScale = Vector3.one * Ease.OutBack(f.Age / .22f);
                f.Text.color = A(f.Text.color, Mathf.Clamp01((1 - k) * 3));
            }
            toastT -= dt; toast.color = A(Cream, Mathf.Clamp01(toastT * 3));
            if (banner.gameObject.activeSelf)
            {
                bannerT += dt; float o = Mathf.Min(Ease.InOut(bannerT / .25f), Ease.InOut((2.4f - bannerT) / .25f)); banner.localScale = new Vector3(1, Mathf.Max(0, o), 1);
                if (bannerT > 2.4f) banner.gameObject.SetActive(false);
            }
        }

        // ---------- 메뉴 화면 ----------
        void Only(RectTransform r) { foreach (var p in new[] { play, title, result, book }) if (p) p.gameObject.SetActive(p == r); }

        public void ShowPlay()
        {
            foreach (var c in cards) Destroy(c.Root.gameObject); cards.Clear();
            foreach (var f in floats) Destroy(f.T.gameObject); floats.Clear();
            foreach (var g in gauges) g.t.gameObject.SetActive(false);
            shownViews = 0; toastT = 0; Only(play);
        }

        public void ShowTitle()
        {
            Clear(title); Only(title);
            var c = game.Career;
            var shade = Box(title, CL, CL, new Vector2(90, 0), new Vector2(720, 800), A(Navy, .9f));
            var s = shade.transform;
            Label(s, "노릇토스트", 150, Yolk, TL, TL, new Vector2(54, -70), new Vector2(620, 170), TextAnchor.UpperLeft, brush);
            Label(s, "1인칭 토스트 알바", 46, Cream, TL, TL, new Vector2(60, -252), new Vector2(620, 70), TextAnchor.UpperLeft, display);
            Label(s, $"{c.day}일차   ·   모은 돈 {c.money:n0}원\n누적 조회수 {Korean(c.views)}   ·   구독자 {Korean(c.Subscribers)}   ·   최고 {c.bestCombo}콤보", 25, A(Cream, .8f), TL, TL, new Vector2(60, -342), new Vector2(620, 80), TextAnchor.UpperLeft).lineSpacing = 1.25f;
            Btn(s, c.day > 1 ? $"{c.day}일차 출근" : "첫 출근", TL, TL, new Vector2(60, -450), new Vector2(600, 96), Yolk, Navy, game.StartDay, 48);
            Btn(s, "조작법과 레시피", TL, TL, new Vector2(60, -562), new Vector2(600, 72), Cream, Navy, () => ShowBook(ShowTitle), 32);
            Btn(s, Sfx.MusicOn ? "음악 끄기" : "음악 켜기", TL, TL, new Vector2(60, -650), new Vector2(292, 64), A(Cream, .16f), Cream, () => { Sfx.MusicOn = !Sfx.MusicOn; ShowTitle(); }, 26);
            Btn(s, "처음부터", TL, TL, new Vector2(368, -650), new Vector2(292, 64), A(Cream, .16f), Cream, () => ConfirmReset(s), 26);
            Label(s, "가게, 메뉴, 인물은 모두 창작입니다", 20, A(Cream, .5f), BL, BL, new Vector2(60, 28), new Vector2(600, 26), TextAnchor.LowerLeft);
        }

        void ConfirmReset(Transform s)
        {
            var b = Box(s, CC, CC, Vector2.zero, new Vector2(620, 300), Cream, true);
            Label(b.transform, "모은 돈과 기록을 전부 지울까요?", 34, Navy, TC, TC, new Vector2(0, -60), new Vector2(580, 40), TextAnchor.MiddleCenter, display);
            Btn(b.transform, "기록 지우기", BL, BL, new Vector2(30, 36), new Vector2(270, 80), Red, Cream, game.ResetCareer, 30);
            Btn(b.transform, "그대로 두기", BR, BR, new Vector2(-30, 36), new Vector2(270, 80), Navy, Cream, () => Destroy(b.gameObject), 30);
        }

        void BuildPause()
        {
            pause = Panel(root, A(Navy, .8f));
            var b = Box(pause, CC, CC, Vector2.zero, new Vector2(560, 470), Cream, true);
            Label(b.transform, "잠깐 쉬는 중", 60, Navy, TC, TC, new Vector2(0, -44), new Vector2(500, 70), TextAnchor.MiddleCenter, display);
            Btn(b.transform, "계속하기", TC, TC, new Vector2(0, -146), new Vector2(460, 82), Yolk, Navy, () => game.TogglePause(), 38);
            Btn(b.transform, "조작법과 레시피", TC, TC, new Vector2(0, -244), new Vector2(460, 70), Navy, Cream, () => ShowBook(() => { Only(play); pause.gameObject.SetActive(true); }), 30);
            Btn(b.transform, "오늘 장사 접기", TC, TC, new Vector2(0, -330), new Vector2(460, 70), A(Ink, .12f), Ink, () => game.QuitToTitle(), 30);
            pause.gameObject.SetActive(false);
        }

        public void ShowPause(bool on) => pause.gameObject.SetActive(on);

        public bool BookOpen => book.gameObject.activeSelf;

        void ShowBook(Action back)
        {
            pause.gameObject.SetActive(false); Clear(book); Only(book);
            Label(book, "조작법", 60, Yolk, TL, TL, new Vector2(110, -70), new Vector2(500, 70), TextAnchor.UpperLeft, display);
            string[,] keys = { { "좌클릭", "집기 · 올리기 · 뒤집기 · 바르기" }, { "우클릭", "구운 재료나 토스트 들기 · 도구 내려놓기" }, { "마우스 이동", "고개 돌리기" }, { "주문서 클릭", "포장한 토스트 바로 건네기" }, { "1 2 3 4 5", "식빵 계란 햄 베이컨 불고기" }, { "Q W E R", "양배추 치즈 피클 콘" }, { "A S D F G", "달콤 케첩 마요 매콤 설탕" }, { "B  V  C  X", "버터  포장지  장갑 교체  버리기" }, { "Esc", "잠깐 쉬기" } };
            for (int i = 0; i < keys.GetLength(0); i++)
            {
                var k = Box(book, TL, TL, new Vector2(110, -170 - i * 64), new Vector2(200, 50), Cream); Label(k.transform, keys[i, 0], 24, Navy, CC, CC, Vector2.zero, new Vector2(200, 50), TextAnchor.MiddleCenter, black);
                Label(book, keys[i, 1], 26, Cream, TL, TL, new Vector2(334, -178 - i * 64), new Vector2(560, 36), TextAnchor.UpperLeft);
            }
            Label(book, "고리가 <color=#58c13f>초록</color>일 때 뒤집으세요. 가운데 점은 윗면 상태입니다.\n날계란, 베이컨, 불고기를 만지면 장갑이 더러워집니다.", 25, A(Cream, .85f), TL, TL, new Vector2(110, -770), new Vector2(800, 80), TextAnchor.UpperLeft).lineSpacing = 1.3f;
            Label(book, "레시피", 60, Yolk, TL, TL, new Vector2(1010, -70), new Vector2(500, 70), TextAnchor.UpperLeft, display);
            for (int i = 0; i < Recipe.Menu.Length; i++)
            {
                var r = Recipe.Menu[i]; bool open = r.UnlockDay <= game.Career.day;
                Label(book, open ? r.Name : "???", 36, open ? Cream : A(Cream, .4f), TL, TL, new Vector2(1010, -170 - i * 88), new Vector2(400, 42), TextAnchor.UpperLeft, display);
                Label(book, open ? $"{r.Price:n0}원" : "", 28, Yolk, TL, TR, new Vector2(1810, -174 - i * 88), new Vector2(200, 36), TextAnchor.UpperRight, display);
                Label(book, open ? string.Join(" · ", r.Fillings.Select(Food.Name)) : $"{r.UnlockDay}일차에 열려요", 23, A(Cream, open ? .8f : .4f), TL, TL, new Vector2(1010, -214 - i * 88), new Vector2(800, 30), TextAnchor.UpperLeft);
            }
            Btn(book, "돌아가기", BC, BC, new Vector2(0, 46), new Vector2(360, 80), Yolk, Navy, back, 36);
        }

        static readonly string[] UpNames = { "화력 좋은 철판", "손에 붙는 장갑", "따뜻한 대기석", "액션캠" };
        static readonly string[] UpInfo = { "재료가 더 빨리 익어요", "손이 더 빨라져요", "손님이 더 오래 기다려요", "조회수가 더 올라요" };

        public void ShowResult(Shift s)
        {
            Clear(result); Only(result);
            var c = game.Career;
            Label(result, $"{s.Day}일차 퇴근", 84, Yolk, TL, TL, new Vector2(130, -90), new Vector2(800, 100), TextAnchor.UpperLeft, display);
            string[,] rows = { { "만든 토스트", $"{s.Served}개" }, { "놓친 주문", $"{s.Lost}건" }, { "매출", $"{s.Sales:n0}원" }, { "팁", $"{s.Tips:n0}원" }, { "최고 콤보", $"{s.BestCombo}" }, { "별점", s.StarAverage > 0 ? $"{s.StarAverage:0.0} / 5" : "-" }, { "오늘 영상 조회수", Korean(s.Views) }, { "구독자", Korean(c.Subscribers) } };
            for (int i = 0; i < rows.GetLength(0); i++)
            {
                Label(result, rows[i, 0], 32, A(Cream, .75f), TL, TL, new Vector2(134, -230 - i * 66), new Vector2(400, 40), TextAnchor.UpperLeft);
                Label(result, rows[i, 1], 42, Cream, TL, TR, new Vector2(820, -224 - i * 66), new Vector2(400, 48), TextAnchor.UpperRight, display);
            }
            string talk = s.Lost == 0 && s.BestCombo >= 5 ? "댓글: 손이 안 보이는데요?" : s.Lost > s.Served ? "댓글: 보는 내가 다 숨차다" : s.StarAverage >= 4 ? "댓글: 멍하니 끝까지 봤네" : "댓글: 내일은 더 잘할 듯";
            Label(result, talk, 30, Yolk, TL, TL, new Vector2(134, -790), new Vector2(700, 40), TextAnchor.UpperLeft);

            Label(result, "가게 꾸미기", 56, Yolk, TL, TL, new Vector2(1000, -104), new Vector2(500, 70), TextAnchor.UpperLeft, display);
            Label(result, $"{c.money:n0}원", 44, Cream, TL, TR, new Vector2(1790, -112), new Vector2(400, 50), TextAnchor.UpperRight, display);
            for (int i = 0; i < 4; i++)
            {
                var u = (Upgrade)i; int lv = c.Level(u);
                var b = Box(result, TL, TL, new Vector2(1000, -210 - i * 142), new Vector2(790, 124), A(Cream, .1f));
                Label(b.transform, UpNames[i], 36, Cream, TL, TL, new Vector2(26, -20), new Vector2(460, 42), TextAnchor.UpperLeft, display);
                Label(b.transform, $"{UpInfo[i]}   {lv}/{Career.MaxLevel}단계", 24, A(Cream, .75f), TL, TL, new Vector2(26, -72), new Vector2(500, 32), TextAnchor.UpperLeft);
                bool max = lv >= Career.MaxLevel;
                Btn(b.transform, max ? "완료" : $"{c.Cost(u):n0}원", CR, CR, new Vector2(-22, 0), new Vector2(210, 76), Yolk, Navy, () => { if (c.Buy(u)) { game.Save(); Sfx.Play("cash"); ShowResult(s); } }, 30).interactable = !max && c.money >= c.Cost(u);
            }
            Btn(result, $"{c.day}일차 출근", TL, TL, new Vector2(1000, -800), new Vector2(500, 100), Yolk, Navy, game.StartDay, 46);
            Btn(result, "처음 화면", TL, TL, new Vector2(1520, -800), new Vector2(270, 100), A(Cream, .16f), Cream, ShowTitleFromResult, 30);
        }

        void ShowTitleFromResult() => game.QuitToTitle();
    }
}
