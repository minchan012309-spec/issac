using System.Collections.Generic;
using System.Linq;
using Noreut.Core;
using UnityEngine;

namespace Noreut
{
    public enum Phase { Title, Playing, Paused, Result }

    /// <summary>게임 진행과 플레이어 조작. 규칙 판단은 전부 Noreut.Core에 맡긴다.</summary>
    public sealed class Game : MonoBehaviour
    {
        const string SaveKey = "noreut.career";
        static readonly Vector3 Eye = new Vector3(0, 1.56f, -.47f);
        const float WalkSpeed = 1.7f;
        // 카운터 안쪽에서 걸어 다닐 수 있는 범위
        static readonly Vector2 WalkMin = new Vector2(-1.3f, -1.25f), WalkMax = new Vector2(1.3f, -.42f);

        sealed class Slot
        {
            public GrillItem Item; public FoodView View; public GameObject Melt; public ParticleSystem Smoke; public bool Warned, Rang;
        }

        public Career Career { get; private set; }
        public Shift Shift { get; private set; }
        public Phase Phase { get; private set; } = Phase.Title;
        /// <summary>다음에 누를 곳을 화살표로 알려줄지.</summary>
        public bool Guide => Options.Now.guide;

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
        int carrying;          // 집어서 옮기는 중인 재료 수 (안내 화살표가 앞서가지 않게)
        bool trashMode;
        Target hover;
        float yaw, pitch = 47, shake, stride;
        Vector3 spot = Eye, walk;
        float lookDelay;       // 마우스를 가둔 직후 튀는 값을 버린다
        bool rushAnnounced, closingAnnounced;
        ParticleSystem crumbs, stars;
        Outliner hoverLine, helpLine;
        GameObject nextObject;  // 도우미가 다음에 하라고 가리키는 물건

        void Start()
        {
            Career = LoadCareer();
            var found = GameObject.Find(KitchenBuilder.RootName);
            kitchen = found ? found.transform : KitchenBuilder.Build();
            KitchenBuilder.EnsureVolume(kitchen);
            foreach (var t in FindObjectsByType<Target>(FindObjectsSortMode.None))
                if (t.Kind == TargetKind.Source) sources[t.Ingredient] = t; else if (t.Kind != TargetKind.Slot && t.Kind != TargetKind.Board) stations[t.Kind] = t;
            cam = Camera.main;
            if (!cam) { cam = new GameObject("Main Camera", typeof(AudioListener)).AddComponent<Camera>(); cam.tag = "MainCamera"; }
            SetupCamera(cam);
            Options.Load();
            hands = Hands.Create(cam.transform);
            Sfx.Create(transform);
            for (int i = 0; i < slots.Length; i++) slots[i] = new Slot { Smoke = Fx.Smoke(kitchen, KitchenBuilder.Slots[i]) };
            crumbs = Fx.Burst(transform, "FxCrumb", new Color(.85f, .55f, .25f), .006f, 1.2f);
            stars = Fx.Burst(transform, "FxGlow", new Color(1f, .8f, .3f), .03f, .15f);
            hoverLine = new Outliner(); helpLine = new Outliner();
            hud = Hud.Create(this);
            hud.MakeLabels(sources, stations);
            ShowIngredients(Recipe.IngredientsFor(Career.day));
            hud.ShowTitle();
        }

        public static void SetupCamera(Camera c)
        {
            c.fieldOfView = 60; c.nearClipPlane = .02f; c.farClipPlane = 40;
            c.allowHDR = true;
            c.clearFlags = CameraClearFlags.Skybox;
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
            Shift = new Shift(Career, Random.Range(1, int.MaxValue), Career.day == 1, (Difficulty)Options.Now.difficulty);
            Shift.OrderArrived += OnOrder;
            Shift.OrderLost += OnLost;
            ShowIngredients(Recipe.IngredientsFor(Shift.Day));
            hands.Speed = Career.HandSpeed;
            hands.SetDirt(0);
            rushAnnounced = closingAnnounced = false;
            Phase = Phase.Playing;
            Time.timeScale = 1;
            spot = Eye; walk = Vector3.zero; yaw = 0; pitch = 40; lookDelay = .15f;
            hud.ShowPlay();
            var fresh = Recipe.Menu.Where(r => r.UnlockDay == Shift.Day).Select(r => r.Name).ToArray();
            hud.Banner($"{Shift.Day}일차 영업 시작", fresh.Length > 0 && Shift.Day > 1 ? "새 메뉴: " + string.Join(", ", fresh) : Shift.Tutorial ? "십자선을 노란 화살표에 맞추고 클릭하세요" : $"손님 {Shift.Goal}명만 챙기면 클리어!");
            Sfx.Play("bell");
        }

        void Cleanup()
        {
            hands.Clear(); hands.Hold(null); carrying = 0; trashMode = false;
            hoverLine.Show(null); helpLine.Show(null); hover = null; nextObject = null;
            foreach (var s in slots) { if (s.View) Destroy(s.View.gameObject); if (s.Melt) Destroy(s.Melt); s.Item = null; s.View = null; s.Melt = null; Fx.Rate(s.Smoke, 0, Color.white); }
            for (int i = 0; i < boards.Length; i++) { if (boards[i]) Destroy(boards[i].gameObject); boards[i] = null; }
            foreach (var c in customers.Values) if (c) Destroy(c.gameObject);
            customers.Clear();
        }

        public void SkipTutorial() { Shift?.EndTutorial(); hud.ShowStep(null, null, false); }

        public void TogglePause()
        {
            if (Phase == Phase.Playing) { Phase = Phase.Paused; Time.timeScale = 0; hud.ShowPause(true); }
            else if (Phase == Phase.Paused) { Phase = Phase.Playing; lookDelay = .15f; Time.timeScale = 1; hud.ShowPause(false); }
        }

        // 다른 창으로 넘어가면 손님이 기다리다 화내지 않게 멈춘다.
        void OnApplicationFocus(bool on) { if (!on && Phase == Phase.Playing && !Application.isEditor) TogglePause(); }

        public void Quit()
        {
            Save(); Options.Save();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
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
            LockMouse(Phase == Phase.Playing);
            Look();
            if (Input.GetKeyDown(KeyCode.Escape) && !hud.Back()) TogglePause();
            if (Phase != Phase.Playing) return;
            Shift.Tick(Time.deltaTime);
            Cook();
            Point();
            if (Shift.Tutorial && Input.GetKeyDown(KeyCode.Tab)) SkipTutorial();
            if (Shift.Rush && !rushAnnounced) { rushAnnounced = true; hud.Banner("러시 타임!", "주문이 몰려옵니다"); Sfx.Play("delivery", .6f, 1.1f, 0); }
            if (Shift.Closing && !closingAnnounced) { closingAnnounced = true; if (Shift.Orders.Count > 0) hud.Banner("주문 마감", "남은 주문만 끝내면 퇴근!"); }
            var step = Guide || Shift.Tutorial ? NextStep() : default;
            hud.Refresh(Shift);
            hud.ShowStep(step.at, step.text, Shift.Tutorial);
            // 도우미: 다음에 할 것이 노랗게 반짝인다. 지금 가리키는 물건이면 흰 윤곽선이 우선.
            float blink = .5f + .5f * Mathf.Sin(Time.time * 6);
            helpLine.Style(Color.Lerp(new Color(1f, .45f, .02f), new Color(2.4f, 1.7f, .35f), blink), 3 + 4 * blink);
            var pointing = hover ? Visible(hover) : null;
            helpLine.Show(step.at.HasValue && nextObject != pointing ? nextObject : null);
            if (Shift.Finished && !hands.Busy) EndDay();
        }

        static void LockMouse(bool on)
        {
            var want = on ? CursorLockMode.Locked : CursorLockMode.None;
            if (Cursor.lockState != want) Cursor.lockState = want;
            if (Cursor.visible == on) Cursor.visible = !on;
        }

        void Look()
        {
            if (Phase == Phase.Title)
            {
                float nx = Mathf.Clamp(Input.mousePosition.x / Mathf.Max(1, Screen.width) * 2 - 1, -1, 1), ny = Mathf.Clamp(Input.mousePosition.y / Mathf.Max(1, Screen.height) * 2 - 1, -1, 1);
                float k = 1 - Mathf.Exp(-4 * Time.unscaledDeltaTime);
                yaw = Mathf.LerpAngle(yaw, -9 + Mathf.Sin(Time.unscaledTime * .25f) * 4 + nx * 3, k); pitch = Mathf.Lerp(pitch, 17 - ny * 3, k);
                spot = Vector3.Lerp(spot, Eye, k);
            }
            else if (Phase == Phase.Playing)
            {
                lookDelay -= Time.unscaledDeltaTime;
                if (lookDelay <= 0)
                {
                    float speed = 2f * Options.Now.look;
                    yaw += Input.GetAxisRaw("Mouse X") * speed;
                    pitch = Mathf.Clamp(pitch - Input.GetAxisRaw("Mouse Y") * speed * (Options.Now.invertY ? -1 : 1), -60, 82);
                }
                Walk();
            }
            else return;
            shake = Options.Now.shake ? Mathf.MoveTowards(shake, 0, Time.deltaTime * 3) : 0;
            var j = new Vector3(Mathf.PerlinNoise(Time.time * 30, 0) - .5f, Mathf.PerlinNoise(0, Time.time * 30) - .5f, 0) * (shake * .012f);
            float step = Options.Now.shake ? Mathf.Sin(stride * 9) * .012f * Mathf.Clamp01(walk.magnitude / WalkSpeed) : 0;
            var breathe = new Vector3(0, Mathf.Sin(Time.time * 1.3f) * .0025f + step, 0);
            cam.transform.SetPositionAndRotation(spot + breathe + j, Quaternion.Euler(pitch, yaw, 0));
        }

        /// <summary>WASD나 방향키로 카운터 안쪽을 걷는다.</summary>
        void Walk()
        {
            float x = 0, z = 0;
            if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) x++;
            if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) x--;
            if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) z++;
            if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) z--;
            var want = Quaternion.Euler(0, yaw, 0) * Vector3.ClampMagnitude(new Vector3(x, 0, z), 1) * WalkSpeed;
            walk = Vector3.Lerp(walk, want, Ease.Damp(12));
            var next = spot + walk * Time.deltaTime;
            next.x = Mathf.Clamp(next.x, WalkMin.x, WalkMax.x); next.z = Mathf.Clamp(next.z, WalkMin.y, WalkMax.y); next.y = Eye.y;
            stride += (next - spot).magnitude;
            spot = next;
        }

        void Cook()
        {
            int n = 0;
            for (int i = 0; i < slots.Length; i++)
            {
                var s = slots[i];
                if (s.Item == null) { hud.Gauge(i, Vector3.zero, null); continue; }
                n++;
                if (Shift.Hard && !Shift.Tutorial) s.Item.Tick(Time.deltaTime, Career.Heat);
                else if (s.Item.TickAuto(Time.deltaTime, Career.Heat, !Shift.Easy && !Shift.Tutorial)) FlipFx(i);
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
            if (Physics.Raycast(new Ray(cam.transform.position, cam.transform.forward), out var hit, 10)) hover = hit.collider.GetComponentInParent<Target>();
            var info = hover ? Describe(hover) : default;
            hud.Cursor(info.text, info.can);
            var seen = hover && info.can ? Visible(hover) : null;
            hoverLine.Style(nextObject && nextObject == seen ? new Color(2.2f, 1.6f, .4f) : new Color(1.6f, 1.6f, 1.6f), 4);
            hoverLine.Show(seen);
            if (hover && lookDelay <= 0 && (Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.E))) Click(hover);
        }

        static Vector3 Aim(Target t)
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

        void Click(Target t)
        {
            if (t.Kind == TargetKind.Customer) { var o = Shift.Orders.FirstOrDefault(x => x.Number == t.Index); if (o != null) ServeTo(o); return; }
            if (!hands.Reach(Aim(t), () => Act(t))) hud.Say("손이 모자라요!");
        }

        // ---------- 동작: 전부 한 번 클릭으로 끝난다 ----------
        void Act(Target t)
        {
            if (Phase != Phase.Playing) return;
            if (trashMode && (t.Kind == TargetKind.Slot || t.Kind == TargetKind.Board)) { Discard(t); return; }
            if (t.Kind != TargetKind.Trash) trashMode = false;
            switch (t.Kind)
            {
                case TargetKind.Source: Use(t.Ingredient); break;
                case TargetKind.Butter: hud.Say("버터는 식빵을 구울 때 저절로 발라져요"); break;
                case TargetKind.Paper: Wrap(); break;
                case TargetKind.Gloves: Shift.ChangeGloves(); hands.SetDirt(0); Sfx.Play("glove"); hud.Pop("새 장갑!", Hud.Yolk); break;
                case TargetKind.Trash: trashMode = !trashMode; hud.Say(trashMode ? "버릴 재료나 토스트를 클릭하세요" : "버리기 취소"); Sfx.Play("click"); break;
                case TargetKind.Slot: OnSlot(t.Index); break;
                case TargetKind.Board: OnBoard(t.Index); break;
                case TargetKind.Delivery: Deliver(); break;
            }
        }

        void Deny(string why) { hud.Say(why); Sfx.Play("error", .4f); }

        int OpenBoard() => System.Array.FindIndex(boards, b => b && !b.Toast.Closed);
        int FreeBoard() => System.Array.FindIndex(boards, b => !b);
        int FreeSlot() => System.Array.FindIndex(slots, s => s.Item == null);

        /// <summary>집어서(from) 놓는(to) 두 동작을 잇는다.</summary>
        void Carry(GameObject go, Vector3 to, System.Action place, Vector3 offset, Quaternion? rot = null)
        {
            go.transform.position = hands.Tip;
            hands.Hold(go, offset, rot);
            carrying++;
            hands.Then(to, () => { carrying--; place(); });
        }

        void Use(Ingredient i)
        {
            if (Food.IsGrillable(i)) { Grill(i, i == Ingredient.Bread ? 2 : 1); return; }
            int b = OpenBoard();
            if (b < 0)
            {
                // 도마가 비었으면 양배추는 아직 안 익은 계란에 섞는다.
                int egg = i != Ingredient.Cabbage ? -1 : System.Array.FindIndex(slots, s => s.Item != null && s.Item.Kind == Ingredient.Egg && !s.Item.WithCabbage && Food.Grade(s.Item.UpCook) == Doneness.Raw);
                if (egg < 0) { Deny("구운 식빵부터 도마에 깔아 주세요"); return; }
                Sfx.Play("crunch", .45f);
                Carry(Lib.Spawn("cabbage", null), KitchenBuilder.Slots[egg], () =>
                {
                    hands.Hold(null);
                    if (slots[egg].Item != null && slots[egg].Item.Kind == Ingredient.Egg) slots[egg].Item.WithCabbage = true;
                    Sfx.Play("crunch");
                }, new Vector3(0, -.03f, .03f));
                return;
            }
            string why = boards[b].Toast.WhyNot(i);
            if (why != null) { Deny(why); return; }
            bool sauce = Food.IsSauce(i);
            string model = !sauce ? FoodView.Model(i) : i == Ingredient.Sugar ? "shaker" : i == Ingredient.SweetSauce ? "bottle_sweet" : i == Ingredient.Ketchup ? "bottle_ketchup" : i == Ingredient.Mayo ? "bottle_mayo" : "bottle_spicy";
            Sfx.Play(sauce || i == Ingredient.Cheese ? "soft" : "crunch", .45f);
            Carry(Lib.Spawn(model, null), KitchenBuilder.BoardSpots[b] + Vector3.up * (sauce ? .09f : .03f), () =>
            {
                hands.Hold(null);
                if (!boards[b] || !boards[b].Toast.Add(i)) return;
                boards[b].Sync();
                Sfx.Play(!sauce ? i == Ingredient.Cheese ? "soft" : "crunch" : i == Ingredient.Sugar ? "sprinkle" : "squirt");
            }, sauce ? new Vector3(0, .07f, .04f) : new Vector3(0, -.03f, .03f), sauce ? Quaternion.Euler(150, 0, 0) : (Quaternion?)null);
        }

        void Grill(Ingredient i, int count)
        {
            int n = FreeSlot();
            if (n < 0) { Deny("철판에 자리가 없어요"); return; }
            Shift.TouchRaw(i); hands.SetDirt(1 - Shift.Hygiene);
            if (Shift.Hygiene < .35f) hud.Say("장갑이 더러워요! 장갑 상자를 클릭하세요");
            Sfx.Play("soft", .45f);
            Carry(i == Ingredient.Egg ? Lib.Spawn("eggshell", null) : Lib.Spawn(FoodView.Model(i), null), KitchenBuilder.Slots[n], () =>
            {
                hands.Hold(null);
                if (slots[n].Item != null) return;
                Put(slots[n], n, new GrillItem(i));
                if (i == Ingredient.Egg) Sfx.Play("crack");
                if (count > 1 && FreeSlot() >= 0) Grill(i, count - 1);
            }, new Vector3(0, -.03f, .03f));
        }

        void Put(Slot s, int i, GrillItem item)
        {
            s.Item = item;
            item.Buttered = item.Kind == Ingredient.Bread; // 버터는 식빵을 올릴 때 같이 바른다
            if (item.Buttered)
            {
                if (s.Melt) Destroy(s.Melt);
                s.Melt = Lib.Spawn("melt", kitchen); s.Melt.transform.localPosition = KitchenBuilder.Slots[i] - Vector3.up * .001f;
            }
            s.View = FoodView.Create(item, kitchen);
            s.View.transform.localPosition = KitchenBuilder.Slots[i];
            s.View.transform.localRotation = Quaternion.Euler(0, Random.Range(-7f, 7f), 0);
            s.View.PlayDrop(); s.Warned = s.Rang = false;
            Sfx.Play("place", .65f);
        }

        void FlipFx(int i)
        {
            slots[i].View.PlayFlip(); slots[i].Warned = slots[i].Rang = false;
            Sfx.Play("scrape", .4f); Sfx.Play("flip", .6f);
            crumbs.transform.position = KitchenBuilder.Slots[i]; crumbs.Emit(7);
        }

        bool Ready(float cook) => Food.Grade(cook) >= (Shift.Hard ? Doneness.Good : Doneness.Perfect);

        /// <summary>안 익었으면 기다리라고 하고, 한 면이 익었으면 뒤집고, 다 익었으면 도마로 옮긴다.</summary>
        void OnSlot(int i)
        {
            var s = slots[i];
            if (s.Item == null) { hud.Say("재료를 클릭하면 여기에 올라가요"); return; }
            if (s.Item.IsBurnt) { Toss(s.View.gameObject); Empty(s); hud.Say("탄 건 버렸어요"); return; }
            if (!Ready(s.Item.DownCook)) { hud.Say("아직 익는 중이에요"); return; }
            if (!Ready(s.Item.UpCook))
            {
                s.Item.Flip(); FlipFx(i);
                return;
            }
            int b = OpenBoard();
            if (b < 0)
            {
                if (s.Item.Kind != Ingredient.Bread) { Deny("구운 식빵부터 도마에 깔아 주세요"); return; }
                b = FreeBoard();
                if (b < 0) { Deny("도마가 꽉 찼어요. 완성한 토스트부터 건네세요"); return; }
            }
            else
            {
                string why = boards[b].Toast.WhyNot(s.Item.Kind);
                if (why != null) { Deny(why); return; }
            }
            var item = s.Item; var view = s.View;
            s.View = null; Empty(s);
            Sfx.Play("scrape", .5f);
            Carry(view.gameObject, KitchenBuilder.BoardSpots[b] + Vector3.up * .03f, () =>
            {
                hands.Hold(null);
                if (!boards[b]) boards[b] = ToastView.Create(kitchen, KitchenBuilder.BoardSpots[b]);
                boards[b].Toast.Add(item.Kind, item.Quality, item);
                boards[b].Sync(); Sfx.Play("soft");
            }, new Vector3(0, -.03f, .05f));
        }

        void Empty(Slot s) { if (s.View) Destroy(s.View.gameObject); if (s.Melt) Destroy(s.Melt); s.Melt = null; s.View = null; s.Item = null; Fx.Rate(s.Smoke, 0, Color.white); }

        /// <summary>집어서 쓰레기통에 넣는다.</summary>
        void Toss(GameObject go)
        {
            foreach (var s in slots) if (s.View && s.View.gameObject == go) s.View = null;
            Carry(go, new Vector3(.5f, .95f, -.2f), () => { hands.Hold(null); Sfx.Play("trash"); }, new Vector3(0, -.03f, .05f));
        }

        void Discard(Target t)
        {
            if (t.Kind == TargetKind.Slot)
            {
                var s = slots[t.Index];
                if (s.Item == null) { hud.Say("빈자리예요"); return; }
                Toss(s.View.gameObject); Empty(s);
            }
            else
            {
                var b = boards[t.Index];
                if (!b) { hud.Say("빈 도마예요"); return; }
                boards[t.Index] = null; Toss(b.gameObject);
            }
            trashMode = false;
        }

        void OnBoard(int i)
        {
            var b = boards[i];
            if (!b) { hud.Say("구운 식빵을 클릭하면 여기로 와요"); return; }
            if (!b.Toast.Closed) { hud.Say("재료를 클릭해서 채우고, 마지막에 식빵을 덮으세요"); return; }
            if (!b.Toast.Wrapped) { Wrap(); return; }
            Order best = null; Verdict bv = default;
            foreach (var o in Shift.Orders)
                if (Judge.BestLine(o, b.Toast, out var v) != null && (best == null || v.Score > bv.Score)) { best = o; bv = v; }
            if (best == null) hud.Say("아직 받을 손님이 없어요"); else ServeTo(best);
        }

        void Wrap()
        {
            int i = System.Array.FindIndex(boards, b => b && b.Toast.CanWrap);
            if (i < 0) { Deny("식빵을 덮은 토스트가 있어야 포장해요"); return; }
            var paper = Lib.Spawn("paperstack", null); paper.transform.localScale = Vector3.one * .7f;
            Sfx.Play("wrap", .3f, 1.5f);
            Carry(paper, KitchenBuilder.BoardSpots[i] + Vector3.up * .05f, () =>
            {
                hands.Hold(null);
                if (!boards[i] || !boards[i].Toast.Wrap()) return;
                boards[i].Sync(); Sfx.Play("wrap");
                stars.transform.position = KitchenBuilder.BoardSpots[i] + Vector3.up * .08f; stars.Emit(10);
            }, new Vector3(-.03f, -.01f, .04f));
        }

        int WrappedFor(Order o)
        {
            int pick = -1; float score = -1;
            for (int i = 0; i < boards.Length; i++)
                if (boards[i] && boards[i].Toast.Wrapped && Judge.BestLine(o, boards[i].Toast, out var v) != null && v.Score > score) { pick = i; score = v.Score; }
            return pick;
        }

        void Deliver()
        {
            var o = Shift.Orders.Where(x => x.Delivery).OrderBy(x => x.Patience).FirstOrDefault();
            if (!Shift.Hard) return;
            if (o == null) Deny("지금은 배달 주문이 없어요"); else ServeTo(o);
        }

        /// <summary>손님이나 포장한 토스트를 누르면 여기로 온다.</summary>
        void ServeTo(Order o)
        {
            if (Phase != Phase.Playing) return;
            int now = WrappedFor(o);
            if (now < 0 && !hands.Busy) { Deny("포장한 토스트가 없어요"); return; }
            hands.Reach(KitchenBuilder.BoardSpots[Mathf.Max(0, now)] + Vector3.up * .03f, () =>
            {
                int pick = WrappedFor(o);
                if (pick < 0 || !Shift.Orders.Contains(o)) { Deny("포장한 토스트가 없어요"); return; }
                var toast = boards[pick]; boards[pick] = null;
                Vector3 at = o.Delivery ? new Vector3(-.8f, 1.22f, .8f) : customers.TryGetValue(o, out var c) && c ? new Vector3(c.transform.position.x * .6f, 1.22f, .62f) : new Vector3(0, 1.2f, .62f);
                Carry(toast.gameObject, at, () => Finish(o, toast), new Vector3(-.02f, -.05f, .06f));
            });
        }

        void Finish(Order o, ToastView toast)
        {
            var r = Shift.Serve(o, toast.Toast);
            if (!r.Accepted)
            {
                // 건네는 사이에 손님이 떠났으면 빈 도마로 되돌린다.
                int free = FreeBoard();
                if (free < 0) { hands.Hold(null); return; }
                hands.Release(); boards[free] = toast;
                toast.transform.SetParent(kitchen, false); toast.transform.localPosition = KitchenBuilder.BoardSpots[free]; toast.transform.localRotation = Quaternion.identity;
                Deny("그 손님은 이미 떠났어요"); return;
            }
            hands.Hold(null);
            bool good = r.Verdict.Score >= 75 && !r.DirtyHands;
            hud.Served(r, Shift.Combo);
            Sfx.Play(r.Verdict.Score >= 95 ? "perfect" : good ? "cash" : "error", .6f);
            if (Shift.Combo > 1) Sfx.Play("combo", .4f, 1 + Mathf.Min(Shift.Combo, 12) * .05f, 0);
            shake = good ? .35f : 0;
            customers.TryGetValue(o, out var c);
            if (c) { stars.transform.position = c.transform.position + new Vector3(0, 1.45f, -.25f); if (good) stars.Emit(16); c.React(good); }
            if (!r.OrderComplete) return;
            hud.RemoveTicket(o, true);
            if (c) { c.Leave(good); customers.Remove(o); }
        }

        // ---------- 안내 ----------
        /// <summary>윤곽선을 두를 실제 모양. 철판과 도마 자리는 그 위에 놓인 음식이다.</summary>
        GameObject Visible(Target t)
        {
            if (t.Kind == TargetKind.Slot) return slots[t.Index].View ? slots[t.Index].View.gameObject : null;
            if (t.Kind == TargetKind.Board) return boards[t.Index] ? boards[t.Index].gameObject : null;
            return t.gameObject;
        }

        /// <summary>십자선 아래에 띄울 말. can이면 클릭해서 할 수 있는 일이다.</summary>
        (string text, bool can) Describe(Target t)
        {
            switch (t.Kind)
            {
                case TargetKind.Source: return (Food.Name(t.Ingredient) + (Food.IsGrillable(t.Ingredient) ? " 굽기" : Food.IsSauce(t.Ingredient) ? " 뿌리기" : " 올리기"), true);
                case TargetKind.Paper: return ("토스트 포장하기", true);
                case TargetKind.Gloves: return ("새 장갑 끼기", true);
                case TargetKind.Trash: return (trashMode ? "버리기 취소" : "버리기", true);
                case TargetKind.Customer: return ("토스트 건네기", true);
                case TargetKind.Delivery: return Shift.Hard ? ("배달 토스트 건네기", true) : default;
                case TargetKind.Butter: return ("버터: 식빵을 구울 때 저절로 발라요", false);
                case TargetKind.Slot:
                    var it = slots[t.Index].Item;
                    if (it == null) return default;
                    string n = Food.Name(it.Kind) + (it.WithCabbage ? "+양배추" : "");
                    if (trashMode || it.IsBurnt) return (n + (it.IsBurnt ? " 탔어요! 버리기" : " 버리기"), true);
                    return !Ready(it.DownCook) ? (n + " 익는 중", false) : !Ready(it.UpCook) ? (n + " 뒤집기", true) : (n + " 도마로 옮기기", true);
                default:
                    var b = boards[t.Index];
                    if (!b) return default;
                    if (trashMode) return ("토스트 버리기", true);
                    return b.Toast.Wrapped ? ("손님에게 건네기", true) : b.Toast.Closed ? ("포장하기", true) : (string.Join(", ", b.Toast.Layers.Select(l => Food.Name(l.Kind))), false);
            }
        }

        /// <summary>지금 제일 급한 주문을 기준으로 다음에 클릭할 곳을 찾는다.</summary>
        (Vector3? at, string text) NextStep()
        {
            nextObject = null;
            if (carrying > 0 || hands.Busy) return default;
            var o = Shift.Orders.OrderBy(x => x.Patience).FirstOrDefault();
            if (o == null) return (null, "손님을 기다리는 중");
            for (int i = 0; i < boards.Length; i++)
                if (boards[i] && boards[i].Toast.Wrapped) return (Point(boards[i].gameObject, KitchenBuilder.BoardSpots[i] + Vector3.up * .09f), "완성! 토스트를 클릭해서 건네기");
            if (boards.Any(b => b && b.Toast.Closed)) return (Above(TargetKind.Paper), "포장지를 클릭해서 포장하기");

            for (int i = 0; i < slots.Length; i++)
            {
                var it = slots[i].Item;
                if (it == null) continue;
                if (it.IsBurnt) return (Over(i), "탔어요! 클릭해서 버리기");
                if (Food.Grade(it.DownCook) >= Doneness.Perfect && !Ready(it.UpCook) && Shift.Hard) return (Over(i), Food.Name(it.Kind) + " 뒤집기");
            }

            var need = o.Lines.First(l => !l.Done).Required();
            int open = OpenBoard();
            var toast = open >= 0 ? boards[open].Toast : null;
            int OnBoardCount(Ingredient k) => toast == null ? 0 : toast.Count(k);
            int OnGrill(Ingredient k) => slots.Count(s => s.Item != null && s.Item.Kind == k);
            int Done(Ingredient k) => System.Array.FindIndex(slots, s => s.Item != null && s.Item.Kind == k && Ready(s.Item.UpCook) && Food.Grade(s.Item.DownCook) >= Doneness.Perfect);

            if (toast == null && Done(Ingredient.Bread) >= 0) return (Over(Done(Ingredient.Bread)), "다 구운 식빵을 클릭해서 도마로");
            if (OnBoardCount(Ingredient.Bread) + OnGrill(Ingredient.Bread) < 2)
                return OnGrill(Ingredient.Bread) == 0 && toast == null
                    ? (Above(Ingredient.Bread), "식빵을 클릭해서 굽기") : (Above(Ingredient.Bread), "식빵을 한 번 더 클릭");
            foreach (var kv in need)
                if (Food.IsGrillable(kv.Key) && OnBoardCount(kv.Key) + OnGrill(kv.Key) < kv.Value) return (Above(kv.Key), Food.Name(kv.Key) + " 클릭해서 굽기");
            if (toast != null)
            {
                bool all = true;
                foreach (var kv in need)
                {
                    if (OnBoardCount(kv.Key) >= kv.Value) continue;
                    if (!Food.IsGrillable(kv.Key))
                    {
                        if (kv.Key == Ingredient.Cabbage && slots.Any(s => s.Item != null && s.Item.WithCabbage)) { all = false; continue; }
                        return (Above(kv.Key), Food.Name(kv.Key) + " 클릭해서 올리기");
                    }
                    all = false;
                    if (Done(kv.Key) >= 0) return (Over(Done(kv.Key)), "다 익은 " + Food.Name(kv.Key) + " 클릭해서 올리기");
                }
                if (all && Done(Ingredient.Bread) >= 0) return (Over(Done(Ingredient.Bread)), "마지막! 식빵을 클릭해서 덮기");
            }
            return (null, "익는 중... 다 익으면 화살표가 나와요");
        }

        Vector3 Point(GameObject go, Vector3 at) { nextObject = go; return at; }
        Vector3 Over(int slot) => Point(slots[slot].View ? slots[slot].View.gameObject : null, KitchenBuilder.Slots[slot] + new Vector3(0, .05f, .02f));
        Vector3? Above(Ingredient i) => sources.TryGetValue(i, out var t) ? Point(t.gameObject, Hud.TopOf(t)) : (Vector3?)null;
        Vector3? Above(TargetKind k) => stations.TryGetValue(k, out var t) ? Point(t.gameObject, Hud.TopOf(t)) : (Vector3?)null;
    }
}
