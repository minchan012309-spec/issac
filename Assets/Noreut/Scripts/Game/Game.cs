using System.Collections.Generic;
using System.Linq;
using Noreut.Core;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Noreut
{
    public enum Phase { Title, Playing, Paused, Result }
    public enum HeldKind { None, Raw, Cooked, Brush, Topping, Sauce, Paper, Toast }

    /// <summary>게임 진행과 플레이어 조작. 규칙 판단은 전부 Noreut.Core에 맡긴다.</summary>
    public sealed class Game : MonoBehaviour
    {
        const string SaveKey = "noreut.career";
        static readonly Vector3 Eye = new Vector3(0, 1.56f, -.47f);

        sealed class Slot
        {
            public GrillItem Item; public FoodView View; public bool Butter; public GameObject Melt; public ParticleSystem Smoke; public bool Warned, Rang;
        }

        public Career Career { get; private set; }
        public Shift Shift { get; private set; }
        public Phase Phase { get; private set; } = Phase.Title;
        public HeldKind Held { get; private set; }

        Transform kitchen;
        Camera cam;
        Hands hands;
        Hud hud;
        readonly Slot[] slots = new Slot[8];
        readonly ToastView[] boards = new ToastView[2];
        readonly Dictionary<Order, CustomerView> customers = new Dictionary<Order, CustomerView>();
        readonly Dictionary<Ingredient, Target> sources = new Dictionary<Ingredient, Target>();
        readonly Dictionary<TargetKind, Target> stations = new Dictionary<TargetKind, Target>();
        HashSet<Ingredient> available;
        Ingredient heldKind;
        int heldCount;
        GrillItem heldItem;
        ToastView heldToast;
        Target hover;
        float yaw, pitch = 47, shake;
        bool rushAnnounced, closingAnnounced;
        ParticleSystem crumbs, stars;

        void Start()
        {
            Application.targetFrameRate = 120;
            Career = LoadCareer();
            var found = GameObject.Find(KitchenBuilder.RootName);
            kitchen = found ? found.transform : KitchenBuilder.Build();
            KitchenBuilder.EnsureVolume(kitchen);
            foreach (var t in FindObjectsByType<Target>(FindObjectsSortMode.None))
                if (t.Kind == TargetKind.Source) sources[t.Ingredient] = t; else if (t.Kind != TargetKind.Slot && t.Kind != TargetKind.Board) stations[t.Kind] = t;
            cam = Camera.main;
            if (!cam) { cam = new GameObject("Main Camera", typeof(AudioListener)).AddComponent<Camera>(); cam.tag = "MainCamera"; }
            SetupCamera(cam);
            hands = Hands.Create(cam.transform);
            Sfx.Create(transform);
            for (int i = 0; i < slots.Length; i++) slots[i] = new Slot { Smoke = Fx.Smoke(kitchen, KitchenBuilder.Slots[i]) };
            crumbs = Fx.Burst(transform, "FxCrumb", new Color(.85f, .55f, .25f), .006f, 1.2f);
            stars = Fx.Burst(transform, "FxGlow", new Color(1f, .8f, .3f), .03f, .15f);
            hud = Hud.Create(this);
            ShowIngredients(Recipe.IngredientsFor(Career.day));
            hud.ShowTitle();
        }

        public static void SetupCamera(Camera c)
        {
            c.fieldOfView = 60; c.nearClipPlane = .02f; c.farClipPlane = 40;
            c.allowHDR = true;
            c.clearFlags = CameraClearFlags.SolidColor;
            c.backgroundColor = new Color(.10f, .14f, .25f);
            c.transform.SetPositionAndRotation(Eye, Quaternion.Euler(47, 0, 0));
            var data = UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(c);
            data.renderPostProcessing = true;
            data.antialiasing = UnityEngine.Rendering.Universal.AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        }

        // ---------- 진행 ----------
        Career LoadCareer()
        {
            var c = JsonUtility.FromJson<Career>(PlayerPrefs.GetString(SaveKey, "{}")) ?? new Career();
            if (c.levels == null || c.levels.Length != 4) c.levels = new int[4];
            c.day = Mathf.Max(1, c.day);
            return c;
        }

        public void Save() { PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(Career)); PlayerPrefs.Save(); }

        public void ResetCareer() { Career = new Career(); Save(); ShowIngredients(Recipe.IngredientsFor(1)); hud.ShowTitle(); }

        void ShowIngredients(HashSet<Ingredient> set)
        {
            available = set;
            foreach (var s in sources) s.Value.gameObject.SetActive(set.Contains(s.Key));
        }

        public void StartDay()
        {
            Cleanup();
            Shift = new Shift(Career, Random.Range(1, int.MaxValue));
            Shift.OrderArrived += OnOrder;
            Shift.OrderLost += OnLost;
            ShowIngredients(Recipe.IngredientsFor(Shift.Day));
            hands.Speed = Career.HandSpeed;
            hands.SetDirt(0);
            rushAnnounced = closingAnnounced = false;
            Phase = Phase.Playing;
            Time.timeScale = 1;
            hud.ShowPlay();
            var fresh = Recipe.Menu.Where(r => r.UnlockDay == Shift.Day).Select(r => r.Name).ToArray();
            hud.Banner($"{Shift.Day}일차 영업 시작", fresh.Length > 0 && Shift.Day > 1 ? "새 메뉴: " + string.Join(", ", fresh) : "주문서를 보고 그대로 만들어 주세요");
            Sfx.Play("bell");
        }

        void Cleanup()
        {
            hands.Clear(); Drop();
            foreach (var s in slots) { if (s.View) Destroy(s.View.gameObject); if (s.Melt) Destroy(s.Melt); s.Item = null; s.View = null; s.Melt = null; s.Butter = false; Fx.Rate(s.Smoke, 0, Color.white); }
            for (int i = 0; i < boards.Length; i++) { if (boards[i]) Destroy(boards[i].gameObject); boards[i] = null; }
            foreach (var c in customers.Values) if (c) Destroy(c.gameObject);
            customers.Clear();
        }

        public void TogglePause()
        {
            if (Phase == Phase.Playing) { Phase = Phase.Paused; Time.timeScale = 0; hud.ShowPause(true); }
            else if (Phase == Phase.Paused) { Phase = Phase.Playing; Time.timeScale = 1; hud.ShowPause(false); }
        }

        public void QuitToTitle() { Time.timeScale = 1; Phase = Phase.Title; Cleanup(); Shift = null; Sfx.Sizzle(0); hud.ShowPause(false); hud.ShowTitle(); }

        void EndDay()
        {
            Phase = Phase.Result;
            Shift.Settle(); Save();
            Cleanup(); Sfx.Sizzle(0); Sfx.Play("cash");
            hud.ShowResult(Shift);
        }

        void OnOrder(Order o)
        {
            hud.AddTicket(o);
            Sfx.Play("printer", .4f);
            if (o.Delivery) { Sfx.Play("delivery", .5f, 1, 0); return; }
            var used = new HashSet<int>(customers.Values.Where(c => c).Select(c => c.Seat));
            int seat = new[] { 2, 1, 3, 0, 4 }.First(i => !used.Contains(i));
            customers[o] = CustomerView.Create(kitchen, o, seat);
        }

        void OnLost(Order o)
        {
            hud.RemoveTicket(o, false);
            hud.Pop(o.Delivery ? "배달 취소!" : "손님이 그냥 갔어요", Hud.Red);
            Sfx.Play("angry", .6f);
            if (customers.TryGetValue(o, out var c)) { c.Leave(false); customers.Remove(o); }
        }

        // ---------- 매 프레임 ----------
        void Update()
        {
            Look();
            if (Input.GetKeyDown(KeyCode.Escape) && !hud.BookOpen) TogglePause();
            if (Phase != Phase.Playing) return;
            Shift.Tick(Time.deltaTime);
            Cook();
            Point();
            Keys();
            if (Shift.Rush && !rushAnnounced) { rushAnnounced = true; hud.Banner("러시 타임!", "주문이 몰려옵니다"); Sfx.Play("delivery", .6f, 1.1f, 0); }
            if (Shift.Closing && !closingAnnounced) { closingAnnounced = true; if (Shift.Orders.Count > 0) hud.Banner("주문 마감", "남은 주문만 끝내면 퇴근!"); }
            hud.Refresh(Shift, Hint());
            if (Shift.Finished && !hands.Busy) EndDay();
        }

        void Look()
        {
            float nx = Mathf.Clamp(Input.mousePosition.x / Mathf.Max(1, Screen.width) * 2 - 1, -1, 1), ny = Mathf.Clamp(Input.mousePosition.y / Mathf.Max(1, Screen.height) * 2 - 1, -1, 1);
            float ty, tp;
            if (Phase == Phase.Title) { ty = Mathf.Sin(Time.unscaledTime * .25f) * 7 + nx * 3; tp = 17 - ny * 3; }
            else if (Phase == Phase.Playing)
            {
                ty = Mathf.Sign(nx) * Mathf.Pow(Mathf.Abs(nx), 1.7f) * 36;
                tp = ny > 0 ? Mathf.Lerp(46, 12, Mathf.Pow(ny, 2.2f)) : Mathf.Lerp(46, 52, -ny);
            }
            else return;
            float k = 1 - Mathf.Exp(-7 * Time.unscaledDeltaTime);
            yaw = Mathf.Lerp(yaw, ty, k); pitch = Mathf.Lerp(pitch, tp, k);
            shake = Mathf.MoveTowards(shake, 0, Time.deltaTime * 3);
            var j = new Vector3(Mathf.PerlinNoise(Time.time * 30, 0) - .5f, Mathf.PerlinNoise(0, Time.time * 30) - .5f, 0) * (shake * .012f);
            var breathe = new Vector3(0, Mathf.Sin(Time.time * 1.3f) * .0025f, 0);
            cam.transform.SetPositionAndRotation(Eye + breathe + j, Quaternion.Euler(pitch, yaw, -yaw * .03f));
        }

        void Cook()
        {
            int n = 0;
            for (int i = 0; i < slots.Length; i++)
            {
                var s = slots[i];
                if (s.Item == null) { hud.Gauge(i, Vector3.zero, null); continue; }
                n++;
                s.Item.Tick(Time.deltaTime, Career.Heat);
                float c = s.Item.DownCook;
                var g = Food.Grade(c);
                Fx.Rate(s.Smoke, g == Doneness.Burnt ? 16 : g == Doneness.Over ? 8 : 2.5f, g >= Doneness.Over ? new Color(.16f, .15f, .14f, .5f) : new Color(1, 1, 1, .13f));
                if (g == Doneness.Perfect && !s.Rang) { s.Rang = true; Sfx.Play("ding", .22f, 1.2f); }
                if (g == Doneness.Over && !s.Warned) { s.Warned = true; Sfx.Play("error", .35f); }
                hud.Gauge(i, KitchenBuilder.Slots[i] + new Vector3(0, .05f, .085f), s.Item);
            }
            Sfx.Sizzle(n);
        }

        void Point()
        {
            hover = null;
            if (EventSystem.current && EventSystem.current.IsPointerOverGameObject()) { hud.Cursor(null); return; }
            if (Physics.Raycast(cam.ScreenPointToRay(Input.mousePosition), out var hit, 10)) hover = hit.collider.GetComponentInParent<Target>();
            if (hover) hover.Hover();
            hud.Cursor(hover ? Describe(hover) : null);
            if (Input.GetMouseButtonDown(0) && hover) Click(hover, hit.point);
            if (Input.GetMouseButtonDown(1))
            {
                if (hover && (hover.Kind == TargetKind.Slot || hover.Kind == TargetKind.Board)) { var t = hover; hands.Reach(Aim(t, hit.point), () => PickUp(t)); }
                else PutDown();
            }
        }

        static readonly (KeyCode, Ingredient)[] Hotkeys =
        {
            (KeyCode.Alpha1, Ingredient.Bread), (KeyCode.Alpha2, Ingredient.Egg), (KeyCode.Alpha3, Ingredient.Ham), (KeyCode.Alpha4, Ingredient.Bacon), (KeyCode.Alpha5, Ingredient.Bulgogi),
            (KeyCode.Q, Ingredient.Cabbage), (KeyCode.W, Ingredient.Cheese), (KeyCode.E, Ingredient.Pickle), (KeyCode.R, Ingredient.Corn),
            (KeyCode.A, Ingredient.SweetSauce), (KeyCode.S, Ingredient.Ketchup), (KeyCode.D, Ingredient.Mayo), (KeyCode.F, Ingredient.SpicySauce), (KeyCode.G, Ingredient.Sugar),
        };

        void Keys()
        {
            foreach (var (key, ing) in Hotkeys)
                if (Input.GetKeyDown(key) && available.Contains(ing) && sources.TryGetValue(ing, out var t)) Click(t, t.transform.position);
            Station(KeyCode.B, TargetKind.Butter); Station(KeyCode.V, TargetKind.Paper); Station(KeyCode.C, TargetKind.Gloves); Station(KeyCode.X, TargetKind.Trash);
        }

        void Station(KeyCode key, TargetKind kind)
        {
            if (Input.GetKeyDown(key) && stations.TryGetValue(kind, out var t)) Click(t, t.transform.position);
        }

        static Vector3 Aim(Target t, Vector3 hit)
        {
            switch (t.Kind)
            {
                case TargetKind.Slot: return KitchenBuilder.Slots[t.Index];
                case TargetKind.Board: return KitchenBuilder.BoardSpots[t.Index] + Vector3.up * .03f;
                case TargetKind.Customer: return new Vector3(t.transform.position.x * .6f, 1.22f, .62f);
                case TargetKind.Trash: return new Vector3(.5f, .95f, -.2f);
                default: return t.transform.position + Vector3.up * .06f;
            }
        }

        void Click(Target t, Vector3 at)
        {
            if (t.Kind == TargetKind.Customer) { var o = Shift.Orders.FirstOrDefault(x => x.Number == t.Index); if (o != null) ServeTo(o); return; }
            hands.Reach(Aim(t, at), () => Act(t));
        }

        // ---------- 동작 ----------
        void Act(Target t)
        {
            if (Phase != Phase.Playing) return;
            switch (t.Kind)
            {
                case TargetKind.Source: Take(t.Ingredient); break;
                case TargetKind.Butter:
                    if (Locked()) return;
                    SetHeld(HeldKind.Brush, Lib.Spawn("brush", null), new Vector3(0, -.015f, .08f), Quaternion.Euler(22, 0, 0)); Sfx.Play("soft", .5f); break;
                case TargetKind.Paper:
                    if (Locked()) return;
                    var paper = Lib.Spawn("paperstack", null); paper.transform.localScale = Vector3.one * .7f;
                    SetHeld(HeldKind.Paper, paper, new Vector3(-.03f, -.01f, .04f)); Sfx.Play("wrap", .3f, 1.5f); break;
                case TargetKind.Gloves:
                    if (Locked()) return;
                    Drop(); Shift.ChangeGloves(); hands.SetDirt(0); Sfx.Play("glove"); hud.Pop("새 장갑!", Hud.Yolk); break;
                case TargetKind.Trash: Trash(); break;
                case TargetKind.Slot: OnSlot(t.Index); break;
                case TargetKind.Board: OnBoard(t.Index); break;
                case TargetKind.Delivery: Deliver(); break;
            }
        }

        bool Locked()
        {
            if (Held != HeldKind.Cooked && Held != HeldKind.Toast) return false;
            Deny("손에 든 것부터 내려놓으세요");
            return true;
        }

        void Deny(string why) { hud.Say(why); Sfx.Play("error", .4f); }

        void SetHeld(HeldKind k, GameObject go, Vector3 off = default, Quaternion? rot = null)
        {
            Held = k; heldItem = null; heldToast = null;
            if (go) go.transform.position = hands.transform.position + cam.transform.position + cam.transform.forward * .5f + Vector3.down * .15f;
            hands.Hold(go, off, rot);
        }

        void Drop() { Held = HeldKind.None; heldItem = null; heldToast = null; hands.Hold(null); }

        void PutDown()
        {
            if (Held == HeldKind.None) return;
            if (Held == HeldKind.Cooked || Held == HeldKind.Toast) { Deny("철판, 조립대, 쓰레기통 중에 놓을 곳을 고르세요"); return; }
            Drop(); Sfx.Play("soft", .4f);
        }

        void Take(Ingredient i)
        {
            if (Locked()) return;
            heldKind = i;
            if (Food.IsGrillable(i))
            {
                heldCount = i == Ingredient.Bread ? 2 : 1;
                SetHeld(HeldKind.Raw, i == Ingredient.Egg ? Lib.Spawn("eggshell", null) : Lib.Spawn(FoodView.Model(i), null), new Vector3(0, -.03f, .03f));
                Shift.TouchRaw(i); hands.SetDirt(1 - Shift.Hygiene);
                if (Shift.Hygiene < .35f) hud.Say("장갑이 더러워요! 장갑을 갈아 주세요 (C)");
            }
            else if (Food.IsSauce(i))
            {
                string m = i == Ingredient.Sugar ? "shaker" : i == Ingredient.SweetSauce ? "bottle_sweet" : i == Ingredient.Ketchup ? "bottle_ketchup" : i == Ingredient.Mayo ? "bottle_mayo" : "bottle_spicy";
                SetHeld(HeldKind.Sauce, Lib.Spawn(m, null), new Vector3(0, .07f, .04f), Quaternion.Euler(150, 0, 0));
            }
            else SetHeld(HeldKind.Topping, Lib.Spawn(FoodView.Model(i), null), new Vector3(0, -.03f, .03f));
            Sfx.Play(i == Ingredient.Cabbage || i == Ingredient.Pickle || i == Ingredient.Corn ? "crunch" : "soft", .45f);
        }

        void OnSlot(int i)
        {
            var s = slots[i];
            if (s.Item == null)
            {
                switch (Held)
                {
                    case HeldKind.Brush:
                        if (s.Butter) return;
                        s.Butter = true; s.Melt = Lib.Spawn("melt", kitchen); s.Melt.transform.localPosition = KitchenBuilder.Slots[i] - Vector3.up * .001f;
                        Sfx.Play("place", .35f, 1.2f); break;
                    case HeldKind.Raw:
                        Put(s, i, new GrillItem(heldKind), null);
                        if (heldKind == Ingredient.Egg) Sfx.Play("crack");
                        if (--heldCount <= 0) Drop();
                        break;
                    case HeldKind.Cooked:
                        hands.Release(); Put(s, i, heldItem, heldView); Held = HeldKind.None; heldItem = null; break;
                    case HeldKind.None: Deny("빈 철판이에요. 재료를 먼저 집으세요"); break;
                    case HeldKind.Toast: Deny("완성한 토스트는 조립대나 손님에게"); break;
                    default: Deny("이건 조립대 위 토스트에 올리세요"); break;
                }
                return;
            }
            if (Held == HeldKind.Brush && s.Item.Kind == Ingredient.Bread && !s.Item.Buttered) { s.Item.Buttered = true; Sfx.Play("place", .35f, 1.2f); return; }
            if (Held == HeldKind.Topping && heldKind == Ingredient.Cabbage && s.Item.Kind == Ingredient.Egg && !s.Item.WithCabbage)
            {
                if (Food.Grade(s.Item.UpCook) != Doneness.Raw) { Deny("양배추는 계란 윗면이 익기 전에 섞어야 해요"); return; }
                s.Item.WithCabbage = true; Sfx.Play("crunch"); Drop(); return;
            }
            s.Item.Flip(); s.View.PlayFlip(); s.Warned = s.Rang = false;
            Sfx.Play("scrape", .4f); Sfx.Play("flip", .6f);
            crumbs.transform.position = KitchenBuilder.Slots[i]; crumbs.Emit(7);
        }

        FoodView heldView;

        void Put(Slot s, int i, GrillItem item, FoodView view)
        {
            s.Item = item;
            if (item.Kind == Ingredient.Bread && s.Butter) item.Buttered = true;
            if (s.Butter) { s.Butter = false; if (s.Melt) Destroy(s.Melt); s.Melt = null; }
            s.View = view ? view : FoodView.Create(item, kitchen);
            s.View.transform.SetParent(kitchen, false);
            s.View.transform.localPosition = KitchenBuilder.Slots[i];
            s.View.transform.localRotation = Quaternion.Euler(0, Random.Range(-7f, 7f), 0);
            s.View.PlayDrop(); s.Warned = s.Rang = false;
            Sfx.Play("place", .65f);
        }

        void PickUp(Target t)
        {
            if (Phase != Phase.Playing || Locked()) return;
            if (t.Kind == TargetKind.Slot)
            {
                var s = slots[t.Index];
                if (s.Item == null) { PutDown(); return; }
                Drop();
                heldView = s.View; var item = s.Item;
                s.Item = null; s.View = null; Fx.Rate(s.Smoke, 0, Color.white);
                Held = HeldKind.Cooked; heldItem = item;
                hands.Hold(heldView.gameObject, new Vector3(0, -.03f, .05f));
                Sfx.Play("scrape", .5f);
            }
            else
            {
                var b = boards[t.Index];
                if (!b) { PutDown(); return; }
                Drop();
                boards[t.Index] = null; Held = HeldKind.Toast; heldToast = b;
                hands.Hold(b.gameObject, new Vector3(-.02f, -.05f, .06f));
                Sfx.Play("soft");
            }
        }

        void OnBoard(int i)
        {
            var b = boards[i];
            if (Held == HeldKind.Toast)
            {
                if (b) { Deny("자리에 이미 토스트가 있어요"); return; }
                hands.Release(); boards[i] = heldToast;
                heldToast.transform.SetParent(kitchen, false); heldToast.transform.localPosition = KitchenBuilder.BoardSpots[i]; heldToast.transform.localRotation = Quaternion.identity;
                Held = HeldKind.None; heldToast = null; Sfx.Play("soft"); return;
            }
            if (Held == HeldKind.None)
            {
                if (b && b.Toast.Wrapped) PickUp(new BoardRef(this, i).Target);
                else Deny(b ? "재료를 집어서 올리세요 (통째로 들기: 우클릭)" : "구운 식빵부터 올리세요");
                return;
            }
            if (Held == HeldKind.Paper)
            {
                if (!b || !b.Toast.Wrap()) { Deny("식빵을 덮은 다음에 포장하세요"); return; }
                b.Sync(); Sfx.Play("wrap"); Drop();
                stars.transform.position = KitchenBuilder.BoardSpots[i] + Vector3.up * .08f; stars.Emit(10);
                return;
            }
            if (Held == HeldKind.Brush) { Deny("버터는 철판이나 식빵에 바르세요"); return; }
            if (Held == HeldKind.Raw) { Deny("철판에 먼저 구워야 해요"); return; }

            var kind = Held == HeldKind.Cooked ? heldItem.Kind : heldKind;
            string why = (b ? b.Toast : new Toast()).WhyNot(kind);
            if (why != null) { Deny(why); return; }
            if (!b) b = boards[i] = ToastView.Create(kitchen, KitchenBuilder.BoardSpots[i]);
            if (Held == HeldKind.Cooked) { b.Toast.Add(kind, heldItem.Quality, heldItem); Drop(); Sfx.Play("soft"); }
            else
            {
                b.Toast.Add(kind);
                if (Held == HeldKind.Topping) { Drop(); Sfx.Play(kind == Ingredient.Cheese ? "soft" : "crunch"); }
                else Sfx.Play(kind == Ingredient.Sugar ? "sprinkle" : "squirt");
            }
            b.Sync();
        }

        /// <summary>조립대 번호로 클릭 대상을 찾는 작은 도우미.</summary>
        readonly struct BoardRef
        {
            public readonly Target Target;
            public BoardRef(Game g, int i) { Target = g.kitchen.Find("BoardSpot" + i).GetComponent<Target>(); }
        }

        void Trash()
        {
            if (Held == HeldKind.None) { Deny("버릴 게 없어요"); return; }
            Drop(); Sfx.Play("trash");
        }

        void Deliver()
        {
            if (Held != HeldKind.Toast) { Deny("포장한 토스트를 들고 오세요"); return; }
            Order best = null; Verdict bv = default;
            foreach (var o in Shift.Orders.Where(x => x.Delivery))
            {
                if (Judge.BestLine(o, heldToast.Toast, out var v) == null) continue;
                if (best == null || v.Score > bv.Score) { best = o; bv = v; }
            }
            if (best == null) { Deny("지금은 배달 주문이 없어요"); return; }
            Finish(best);
        }

        /// <summary>손님이나 주문서를 눌러 토스트를 건넨다. 맨손이면 포장된 토스트를 알아서 집어 간다.</summary>
        public void ServeTo(Order o)
        {
            if (Phase != Phase.Playing) return;
            Vector3 at = o.Delivery ? new Vector3(-.8f, 1.22f, .8f) : customers.TryGetValue(o, out var c) && c ? new Vector3(c.transform.position.x * .6f, 1.22f, .62f) : new Vector3(0, 1.2f, .62f);
            if (Held != HeldKind.Toast)
            {
                int pick = -1; float score = -1;
                for (int i = 0; i < boards.Length; i++)
                    if (boards[i] && boards[i].Toast.Wrapped && Judge.BestLine(o, boards[i].Toast, out var v) != null && v.Score > score) { pick = i; score = v.Score; }
                if (pick < 0) { Deny("포장한 토스트가 없어요"); return; }
                var t = new BoardRef(this, pick).Target;
                hands.Reach(Aim(t, default), () => PickUp(t));
            }
            hands.Reach(at, () => { if (Held == HeldKind.Toast) Finish(o); });
        }

        void Finish(Order o)
        {
            if (!heldToast.Toast.Wrapped) { Deny("포장부터 해 주세요 (V)"); return; }
            var r = Shift.Serve(o, heldToast.Toast);
            if (!r.Accepted) { Deny("이미 끝난 주문이에요"); return; }
            Drop();
            bool good = r.Verdict.Score >= 75 && !r.DirtyHands;
            hud.Served(r, Shift.Combo);
            Sfx.Play(r.Verdict.Score >= 95 ? "perfect" : good ? "cash" : "error", .6f);
            if (Shift.Combo > 1) Sfx.Play("combo", .4f, 1 + Mathf.Min(Shift.Combo, 12) * .05f, 0);
            shake = good ? .35f : 0;
            customers.TryGetValue(o, out var c);
            if (c) { stars.transform.position = c.transform.position + Vector3.up * 1.4f; if (good) stars.Emit(16); c.React(good); }
            if (!r.OrderComplete) return;
            hud.RemoveTicket(o, true);
            if (c) { c.Leave(good); customers.Remove(o); }
        }

        // ---------- 안내 ----------
        string Describe(Target t)
        {
            if (t.Kind == TargetKind.Slot)
            {
                var s = slots[t.Index];
                if (s.Item == null) return Held == HeldKind.Raw || Held == HeldKind.Cooked ? "올리기" : Held == HeldKind.Brush ? "버터 바르기" : s.Butter ? "버터 바른 자리" : null;
                return $"{Food.Name(s.Item.Kind)}{(s.Item.WithCabbage ? "+양배추" : "")}  좌클릭 뒤집기 · 우클릭 집기";
            }
            if (t.Kind == TargetKind.Board)
            {
                var b = boards[t.Index];
                return !b ? "조립대" : b.Toast.Wrapped ? "토스트 들기" : string.Join(" · ", b.Toast.Layers.Select(l => Food.Name(l.Kind)));
            }
            return t.Label;
        }

        /// <summary>1~2일차에만 나오는 상황별 도움말.</summary>
        string Hint()
        {
            if (Shift.Day > 2 || Shift.Orders.Count == 0) return null;
            if (boards.Any(b => b && b.Toast.Wrapped) || Held == HeldKind.Toast) return "완성! 위쪽 주문서나 손님을 클릭해서 건네세요";
            if (boards.Any(b => b && b.Toast.Closed)) return "포장지(V)를 집어 토스트를 클릭하세요";
            if (Held == HeldKind.Cooked) return "오른쪽 조립대에 올리세요";
            if (Held == HeldKind.Brush) return "빈 철판을 클릭해 버터를 바르세요. 다 바르면 우클릭으로 내려놓기";
            if (Held == HeldKind.Raw) return "철판 빈자리를 클릭해 올리세요";
            if (Held == HeldKind.Topping && heldKind == Ingredient.Cabbage) return "양배추는 익기 전 계란에 섞거나, 조립대 토스트에 올리세요";
            if (Held == HeldKind.Sauce || Held == HeldKind.Topping) return "조립대 위 토스트를 클릭하세요";
            var ready = slots.FirstOrDefault(s => s.Item != null && Food.Grade(s.Item.DownCook) >= Doneness.Good);
            if (ready != null) return Food.Grade(ready.Item.UpCook) >= Doneness.Good ? "양면이 다 익었어요! 우클릭으로 집어 조립대로" : "게이지가 초록이면 좌클릭으로 뒤집으세요";
            if (slots.All(s => s.Item == null)) return "버터(B)를 바르고 식빵(1)을 두 장 올려 보세요";
            if (!slots.Any(s => s.Item != null && s.Item.Kind == Ingredient.Egg) && !boards.Any(b => b)) return "빵이 구워지는 동안 계란(2)을 올리세요. 기본 메뉴는 양배추(Q)도 섞기";
            return null;
        }
    }

    /// <summary>파티클을 코드로 만든다.</summary>
    static class Fx
    {
        static ParticleSystem Make(Transform parent, string mat)
        {
            var go = new GameObject("Fx");
            go.SetActive(false);
            go.transform.SetParent(parent, false);
            var p = go.AddComponent<ParticleSystem>();
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = Lib.Mat(mat);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return p;
        }

        public static ParticleSystem Smoke(Transform parent, Vector3 pos)
        {
            var p = Make(parent, "FxSmoke");
            p.transform.localPosition = pos + Vector3.up * .02f;
            p.transform.localRotation = Quaternion.Euler(-90, 0, 0);
            var m = p.main; m.startLifetime = new ParticleSystem.MinMaxCurve(1.1f, 1.9f); m.startSpeed = new ParticleSystem.MinMaxCurve(.1f, .2f); m.startSize = new ParticleSystem.MinMaxCurve(.05f, .1f); m.startRotation = new ParticleSystem.MinMaxCurve(0, 6.28f); m.simulationSpace = ParticleSystemSimulationSpace.World; m.maxParticles = 60;
            var s = p.shape; s.shapeType = ParticleSystemShapeType.Circle; s.radius = .045f;
            var v = p.velocityOverLifetime; v.enabled = true; v.space = ParticleSystemSimulationSpace.World; v.x = new ParticleSystem.MinMaxCurve(0); v.z = new ParticleSystem.MinMaxCurve(0); v.y = new ParticleSystem.MinMaxCurve(.14f);
            var z = p.sizeOverLifetime; z.enabled = true; z.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, .5f, 1, 2.6f));
            Fade(p, .25f);
            var e = p.emission; e.rateOverTime = 0;
            p.gameObject.SetActive(true);
            return p;
        }

        public static void Rate(ParticleSystem p, float rate, Color c)
        {
            var e = p.emission; e.rateOverTime = rate;
            var m = p.main; m.startColor = c;
        }

        public static ParticleSystem Burst(Transform parent, string mat, Color c, float size, float gravity)
        {
            var p = Make(parent, mat);
            var m = p.main; m.startLifetime = new ParticleSystem.MinMaxCurve(.35f, .8f); m.startSpeed = new ParticleSystem.MinMaxCurve(.25f, .8f); m.startSize = new ParticleSystem.MinMaxCurve(size * .5f, size); m.startColor = c; m.gravityModifier = gravity * .3f; m.simulationSpace = ParticleSystemSimulationSpace.World;
            var s = p.shape; s.shapeType = ParticleSystemShapeType.Hemisphere; s.radius = .04f; s.rotation = new Vector3(-90, 0, 0);
            var e = p.emission; e.rateOverTime = 0;
            Fade(p, .02f);
            p.gameObject.SetActive(true);
            return p;
        }

        static void Fade(ParticleSystem p, float inTime)
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, inTime), new GradientAlphaKey(0, 1) });
            var c = p.colorOverLifetime; c.enabled = true; c.color = g;
        }
    }
}
