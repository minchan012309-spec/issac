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
        static readonly Vector2 WalkMin = new Vector2(-1.3f, -1.25f), WalkMax = new Vector2(1.02f, -.42f);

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
        readonly ToastView[] boards = new ToastView[KitchenBuilder.BoardSpots.Length];
        readonly Dictionary<Order, CustomerView> customers = new Dictionary<Order, CustomerView>();
        readonly Dictionary<Ingredient, Target> sources = new Dictionary<Ingredient, Target>();
        readonly Dictionary<TargetKind, Target> stations = new Dictionary<TargetKind, Target>();
        HashSet<Ingredient> available;
        readonly Hand hand = new Hand();  // 지금 손에 든 것
        ToastView heldToast;
        int heldFrom;                     // 구운 재료나 토스트를 집어 온 자리
        readonly GrillItem[] items = new GrillItem[8];
        readonly GrillItem[] rests = new GrillItem[KitchenBuilder.RestSpots.Length]; // 대기 트레이
        readonly FoodView[] restViews = new FoodView[KitchenBuilder.RestSpots.Length];
        readonly Toast[] toasts = new Toast[KitchenBuilder.BoardSpots.Length];
        Tap[] taps = Drinks.MakeTaps();
        readonly Transform[] cups = new Transform[3]; // 꼭지 아래 놓인 컵
        readonly Target[] tapSpots = new Target[3];
        GameObject rain;
        readonly List<Target> places = new List<Target>();
        GameObject marker;                // 내려놓을 자리 표시
        bool trashMode;
        Target hover;
        float yaw, pitch = 47, shake, stride;
        Vector3 spot = Eye, walk;
        float lookDelay;       // 마우스를 가둔 직후 튀는 값을 버린다
        bool rushAnnounced, lastCall;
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
            {
                places.Add(t);
                if (t.Kind == TargetKind.Source) sources[t.Ingredient] = t; else if (t.Kind == TargetKind.Tap) tapSpots[t.Index] = t; else if (t.Kind != TargetKind.Slot && t.Kind != TargetKind.Board && t.Kind != TargetKind.Rest) stations[t.Kind] = t;
            }
            marker = GameObject.CreatePrimitive(PrimitiveType.Quad); marker.name = "PlaceMarker"; Destroy(marker.GetComponent<Collider>());
            marker.transform.SetParent(kitchen, false); marker.transform.localRotation = Quaternion.Euler(90, 0, 0); marker.transform.localScale = Vector3.one * .24f;
            var mr = marker.GetComponent<Renderer>(); mr.sharedMaterial = Lib.Mat("FxGlow"); mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; marker.SetActive(false);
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
            hud.MakeLabels(sources, stations, tapSpots);
            Unlock(Career.day);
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
            var c = JsonUtility.FromJson<Career>(Options.Booth ? "{}" : PlayerPrefs.GetString(SaveKey, "{}")) ?? new Career();
            c.Repair();
            return c;
        }

        public void Save() { if (Options.Booth) return; PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(Career)); PlayerPrefs.Save(); }

        public void ResetCareer() { Career = new Career(); Save(); Unlock(1); hud.ShowTitle(); }

        /// <summary>그날까지 열린 재료와 음료 기계만 보여 준다.</summary>
        void Unlock(int day)
        {
            available = Recipe.IngredientsFor(day);
            foreach (var s in sources) s.Value.gameObject.SetActive(available.Contains(s.Key));
            stations[TargetKind.Can].gameObject.SetActive(Drinks.UnlockDay(Drink.Cola) <= day);
            bool any = false;
            for (int i = 0; i < taps.Length; i++) { bool on = Drinks.UnlockDay(taps[i].Kind) <= day; any |= on; tapSpots[i].gameObject.SetActive(on); }
            stations[TargetKind.Cup].gameObject.SetActive(any);
            kitchen.Find("Coffee").gameObject.SetActive(tapSpots[0].gameObject.activeSelf);
            kitchen.Find("Dispenser").gameObject.SetActive(tapSpots[1].gameObject.activeSelf);
        }

        /// <summary>철판 불. 출근해서 켜고 퇴근할 때 끈다.</summary>
        bool Lit => Shift.Stage == Stage.Open || Shift.NextChore == Chore.OpenSign || Shift.NextChore == Chore.FireOff;

        public void StartDay()
        {
            Cleanup();
            Shift = new Shift(Career, Random.Range(1, int.MaxValue), Career.day == 1, (Difficulty)Options.Now.difficulty);
            Shift.OrderArrived += OnOrder;
            Shift.OrderLost += OnLost;
            Shift.Closed += OnClosed;
            Unlock(Shift.Day);
            if (rain) rain.SetActive(Shift.Event == DayEvent.Rain); else if (Shift.Event == DayEvent.Rain) rain = Fx.Rain(kitchen).gameObject;
            Turn(TargetKind.Sign, "SignOpen", "SignShut"); stations[TargetKind.Fire].transform.parent.Find("FireKnob").localRotation = Quaternion.identity;
            hands.Speed = Career.HandSpeed;
            hands.SetDirt(0);
            rushAnnounced = lastCall = false; closeAsk = 0;
            Phase = Phase.Playing;
            Time.timeScale = 1;
            spot = Eye; walk = Vector3.zero; yaw = 0; pitch = 24; lookDelay = .15f;
            hud.ShowPlay(); Options.Settle();
            var fresh = Recipe.Menu.Where(r => r.UnlockDay == Shift.Day).Select(r => r.Name).ToArray();
            var news = fresh.Concat(Drinks.All.Where(d => Drinks.UnlockDay(d) == Shift.Day).Select(Drinks.Name)).ToArray();
            hud.Banner(Calendar.Text(Shift.Day), Shift.Tutorial ? "첫 출근이에요! 화면 안내를 따라가세요" : news.Length > 0 ? "새로 팔아요: " + string.Join(", ", news) : Shift.Event != DayEvent.Normal ? $"{Calendar.Name(Shift.Event)}: {Calendar.Info(Shift.Event, Shift.Day)}" : $"오늘 목표는 손님 {Shift.Goal}명이에요");
            Sfx.Play("bell", .5f);
        }

        void Cleanup()
        {
            hands.Clear(); hands.Hold(null); hand.Clear(); heldToast = null; trashMode = false; marker.SetActive(false);
            hoverLine.Show(null); helpLine.Show(null); hover = null; nextObject = null;
            foreach (var s in slots) { if (s.View) Destroy(s.View.gameObject); if (s.Melt) Destroy(s.Melt); s.Item = null; s.View = null; s.Melt = null; Fx.Rate(s.Smoke, 0, Color.white); }
            for (int i = 0; i < boards.Length; i++) { if (boards[i]) Destroy(boards[i].gameObject); boards[i] = null; }
            for (int i = 0; i < rests.Length; i++) ClearRest(i);
            foreach (var c in customers.Values) if (c) Destroy(c.gameObject);
            customers.Clear();
            taps = Drinks.MakeTaps();
            for (int i = 0; i < cups.Length; i++) { if (cups[i]) Destroy(cups[i].gameObject); cups[i] = null; }
        }

        /// <summary>목표를 채웠거나 교대 시간이 됐다. 남은 손님은 다음 알바가 맡는다.</summary>
        void OnClosed()
        {
            // 팔지 못하고 남은 것은 재료값을 문다. 아직 안 구운 재료는 도로 넣으면 되니 괜찮다.
            int left = hand.Kind == HandKind.Raw || hand.Kind == HandKind.Topping ? 0 : InHand();
            foreach (var s in slots) if (s.Item != null) left += Food.Cost(s.Item.Kind);
            foreach (var r in rests) if (r != null) left += Food.Cost(r.Kind);
            foreach (var b in boards) if (b) left += b.Toast.Cost;
            foreach (var t in taps) if (t.Cup) left += DrinkCost;
            Shift.Waste(left);
            hands.Clear(); hands.Hold(null); hand.Clear(); heldToast = null; trashMode = false;
            hud.ClearTickets();
            foreach (var c in customers.Values) if (c) c.Leave(false);
            customers.Clear();
            hud.Banner("오늘 장사 끝!", left > 0 ? $"남은 재료값 {left:n0}원이 빠졌어요. 마감하고 퇴근!" : "남은 재료 없이 깔끔해요! 마감하고 퇴근!");
            Sfx.Play("perfect", .5f);
        }

        /// <summary>팻말의 그림을 바꾼다.</summary>
        void Turn(TargetKind kind, string from, string to) => Lib.SwapMaterial(stations[kind].gameObject, from, to);

        void DoChore(Chore c)
        {
            if (!Shift.Do(c)) return;
            var knob = kitchen.Find("FireKnob");
            switch (c)
            {
                case Chore.ClockIn: Sfx.Play("printer", .6f); hud.Pop("출근!", Hud.Yolk); break;
                case Chore.FireOn: knob.localRotation = Quaternion.Euler(0, 90, 0); Sfx.Play("sizzle", .3f); hud.Say("철판이 달궈졌어요"); break;
                case Chore.OpenSign: Turn(TargetKind.Sign, "SignShut", "SignOpen"); Sfx.Play("bell"); hud.Banner("영업 시작", $"목표는 손님 {Shift.Goal}명. 더 받을수록 더 벌어요"); break;
                case Chore.FireOff: knob.localRotation = Quaternion.identity; Sfx.Play("click"); foreach (var s in slots) Empty(s); break;
                case Chore.CloseSign: Turn(TargetKind.Sign, "SignOpen", "SignShut"); Sfx.Play("bell", .5f); break;
                default: Sfx.Play("printer", .6f); break;
            }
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

        const float IdleSeconds = 90;
        float idle, closeAsk;
        /// <summary>부스에서는 처음 화면으로 갈 때마다 1일차와 기본 조작으로 되돌려 다음 사람을 맞는다.</summary>
        void NextPlayer() { if (!Options.Booth) return; Career = new Career(); Options.FreshPlayer(); Unlock(1); }

        /// <summary>부스에서 하던 사람이 그냥 가 버리면 처음 화면으로 돌아간다. 정산 화면은 운영자가 확인하도록 그대로 둔다.</summary>
        void WatchIdle()
        {
            if (!Options.Booth || Phase == Phase.Title || Phase == Phase.Result) { idle = 0; return; }
            bool used = Input.anyKey || Mathf.Abs(Input.GetAxisRaw("Mouse X")) + Mathf.Abs(Input.GetAxisRaw("Mouse Y")) > 0;
            idle = used ? 0 : idle + Mathf.Min(Time.unscaledDeltaTime, .1f);
            if (idle > IdleSeconds) QuitToTitle();
        }

        public void QuitToTitle() { Time.timeScale = 1; Phase = Phase.Title; Cleanup(); Shift = null; Sfx.Sizzle(0); hud.ShowPause(false); NextPlayer(); hud.ShowTitle(); }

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
            var c = customers[o] = CustomerView.Create(kitchen, o, customers.Count);
            hud.Talk(c.transform, o.Regular >= 0 ? Regular.All[o.Regular].Name : null, o.Talk, 1.4f);
        }

        void OnLost(Order o)
        {
            hud.RemoveTicket(o, false);
            hud.Pop(o.Delivery ? "배달 취소!" : "손님이 그냥 갔어요", Hud.Red);
            Sfx.Play("angry", .6f);
            if (customers.TryGetValue(o, out var c)) { c.Leave(false); customers.Remove(o); LineUp(); }
        }

        /// <summary>먼저 온 손님이 늘 맨 왼쪽에 선다. 주문서 순서와 같다.</summary>
        void LineUp() { int n = 0; foreach (var o in Shift.Orders) if (customers.TryGetValue(o, out var c) && c) c.Sit(n++); }

        // ---------- 매 프레임 ----------
        void Update()
        {
            WatchIdle();
            LockMouse(Phase == Phase.Playing);
            Look();
            if (Input.GetKeyDown(KeyCode.Escape) && !hud.Back()) TogglePause();
            if (Phase != Phase.Playing) return;
            Shift.Tick(Time.deltaTime);
            if (Options.Watch(Time.unscaledDeltaTime)) hud.Say($"버벅여서 그래픽을 '{Options.Qualities[Options.Now.quality]}'으로 낮췄어요");
            Cook(); Pour();
            for (int i = 0; i < slots.Length; i++) items[i] = slots[i].Item;
            for (int i = 0; i < boards.Length; i++) toasts[i] = boards[i] ? boards[i].Toast : null;
            Point();
            if (Shift.Tutorial && Input.GetKeyDown(KeyCode.Tab)) SkipTutorial();
            if (Shift.Rush && !rushAnnounced) { rushAnnounced = true; hud.Banner("러시 타임!", "주문이 몰려옵니다"); Sfx.Play("delivery", .6f, 1.1f, 0); }
            if (!lastCall && Shift.Stage == Stage.Open && Shift.NoMoreGuests) { lastCall = true; hud.Banner("마지막 주문", "이제 새 손님은 안 와요. 남기지 말고 마저 팔아요"); Sfx.Play("bell", .5f); }
            bool chore = Shift.NextChore.HasValue;
            var step = Guide || Shift.Tutorial || chore ? NextStep() : default;
            if (step.text == null) nextObject = null;
            if (chore) hud.Checklist(Coach.ChoreList(Shift), Shift.Stage == Stage.Prep ? "출근 준비" : "마감");
            else hud.Checklist(Guide || Shift.Tutorial ? Coach.Checklist(Shift.Orders, toasts, items.Concat(rests).ToArray(), taps, hand) : null, Coach.Title(Shift.Orders));
            hud.Refresh(Shift);
            hud.ShowStep(step.at, step.text, Shift.Tutorial);
            // 도우미: 다음에 할 것이 노랗게 반짝인다. 지금 가리키는 물건이면 흰 윤곽선이 우선.
            float blink = .5f + .5f * Mathf.Sin(Time.time * 3);
            helpLine.Style(new Color(.02f, .42f, 1.1f, .45f + .45f * blink), 1);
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
                if (s.Item == null) { hud.Gauge(i, Vector3.zero, null, null); continue; }
                n++;
                if (Lit) s.Item.Tick(Time.deltaTime, Career.Heat, Shift.Tutorial ? Difficulty.Easy : Shift.Level);
                float c = s.Item.DownCook;
                var g = Food.Grade(c);
                Fx.Rate(s.Smoke, g == Doneness.Burnt ? 16 : g == Doneness.Over ? 8 : 2.5f, g >= Doneness.Over ? new Color(.16f, .15f, .14f, .5f) : new Color(1, 1, 1, .13f));
                if (g == Doneness.Perfect && !s.Rang) { s.Rang = true; Sfx.Play("ding", .22f, 1.2f); }
                if (g == Doneness.Over && !s.Warned) { s.Warned = true; Sfx.Play("error", .35f); }
                hud.Gauge(i, KitchenBuilder.Slots[i] + new Vector3(0, .05f, .085f), s.Item, s.Item.IsBurnt ? "탔어요" : null);
            }
            Sfx.Sizzle(n);
        }

        /// <summary>컵에 음료가 차오르는 모습. 다 차면 뚜껑을 덮는다.</summary>
        void Pour()
        {
            for (int i = 0; i < taps.Length; i++)
            {
                bool was = taps[i].Ready;
                taps[i].Tick(Time.deltaTime, Career.PourSpeed);
                if (!cups[i]) continue;
                cups[i].Find("Liquid").localScale = new Vector3(1, Mathf.Max(.02f, taps[i].Fill), 1);
                if (taps[i].Ready && !was) { Lib.Spawn("cuplid", cups[i]); Sfx.Play("ding", .3f, 1.4f); }
            }
        }

        static GameObject MakeCup(Drink? d, bool full)
        {
            if (d == Drink.Cola) return Lib.Spawn("can", null);
            var go = Lib.Spawn("cupglass", null);
            if (!d.HasValue) return go;
            var liquid = Lib.Spawn("cupfill", go.transform, "Liquid");
            Lib.SwapMaterial(liquid, "DrinkCoffee", "Drink" + d.Value);
            liquid.transform.localScale = new Vector3(1, full ? 1 : .02f, 1);
            if (full) Lib.Spawn("cuplid", go.transform);
            return go;
        }

        void SetCup(int i, bool full)
        {
            if (cups[i]) Destroy(cups[i].gameObject);
            cups[i] = MakeCup(taps[i].Kind, full).transform; cups[i].SetParent(kitchen, false); cups[i].localPosition = KitchenBuilder.TapSpots[i];
        }

        void Point()
        {
            var ray = new Ray(cam.transform.position, cam.transform.forward);
            hover = Physics.Raycast(ray, out var hit, 10) ? hit.collider.GetComponentInParent<Target>() : null;
            bool undo = hover && hand.Empty && hover.Kind == TargetKind.Board && CanUndo(hover.Index); // 만들던 토스트를 똑바로 보면 옆 물건으로 넘기지 않는다
            if (Options.Now.aimHelp && !undo && (!hover || !Describe(hover).can)) hover = Nearest(ray) ?? hover;
            var info = hover ? Describe(hover) : default;
            if (string.IsNullOrEmpty(info.text) && !hand.Empty) info = (hand.Name + " 들고 있음", false);
            hud.Cursor(info.text, info.can);
            var seen = hover && info.can ? Visible(hover) : null;
            hoverLine.Style(new Color(.04f, .55f, 1.3f, 1), 1.15f);
            hoverLine.Show(seen);
            // 놓을 빈자리는 윤곽선을 두를 물건이 없으니 바닥을 밝힌다.
            bool spotLit = hover && info.can && !seen && (hover.Kind == TargetKind.Slot || hover.Kind == TargetKind.Board || hover.Kind == TargetKind.Rest);
            if (marker.activeSelf != spotLit) marker.SetActive(spotLit);
            if (spotLit) marker.transform.localPosition = (hover.Kind == TargetKind.Slot ? KitchenBuilder.Slots[hover.Index] : hover.Kind == TargetKind.Rest ? KitchenBuilder.RestSpots[hover.Index] : KitchenBuilder.BoardSpots[hover.Index]) + Vector3.up * .006f;
            if (lookDelay > 0) return;
            if (Input.GetMouseButtonDown(1) || Input.GetKeyDown(KeyCode.Q))
            {
                if (hand.Empty && hover && hover.Kind == TargetKind.Board && CanUndo(hover.Index)) { int b = hover.Index; hands.Reach(Aim(hover), () => TakeOff(b)); }
                else hands.Reach(hands.Tip, PutBack);
            }
            else if (hover && (Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.E))) Click(hover);
        }

        /// <summary>조준 보정: 십자선이 살짝 빗나가도 가장 가까운, 지금 쓸 수 있는 것을 고른다.</summary>
        Target Nearest(Ray ray)
        {
            Target best = null; float least = 6.5f;
            void Try(Target t)
            {
                if (!t || !t.isActiveAndEnabled || t.Kind == TargetKind.Trash || t.Kind == TargetKind.Gloves || t.Kind == TargetKind.Fire && Shift.Stage == Stage.Open) return;
                if (!hand.Empty && Stock(t)) return; // 들고 있을 때는 놓을 곳만
                float angle = Vector3.Angle(ray.direction, Center(t) - ray.origin);
                if (angle < least && Describe(t).can) { least = angle; best = t; }
            }
            foreach (var t in places) Try(t);
            foreach (var c in customers.Values) if (c) Try(c.GetComponent<Target>());
            return best;
        }

        /// <summary>새로 꺼내 쓰는 것들.</summary>
        static bool Stock(Target t) => t.Kind == TargetKind.Source || t.Kind == TargetKind.Paper || t.Kind == TargetKind.Cup || t.Kind == TargetKind.Can || t.Kind == TargetKind.Butter;

        static Vector3 Center(Target t) => t.TryGetComponent<BoxCollider>(out var b) ? t.transform.TransformPoint(b.center) : t.transform.position;

        static Vector3 Aim(Target t)
        {
            switch (t.Kind)
            {
                case TargetKind.Slot: return KitchenBuilder.Slots[t.Index];
                case TargetKind.Rest: return KitchenBuilder.RestSpots[t.Index];
                case TargetKind.Board: return KitchenBuilder.BoardSpots[t.Index] + Vector3.up * .03f;
                case TargetKind.Customer: return new Vector3(t.transform.position.x * .6f, 1.22f, .62f);
                case TargetKind.Trash: return KitchenBuilder.TrashMouth;
                case TargetKind.Tap: return KitchenBuilder.TapSpots[t.Index] + Vector3.up * .04f;
                case TargetKind.Clock: return t.transform.position + new Vector3(-.08f, -.1f, 0);
                case TargetKind.Can: return t.transform.position + new Vector3(-.12f, .1f, 0);
                default: return t.transform.position + Vector3.up * .06f;
            }
        }

        void Click(Target t)
        {
            if (!hand.Empty && hand.Kind == HandKind.Topping && Food.IsSauce(hand.Item) && t.Kind == TargetKind.Board) hands.Tilt(new Vector3(0, .07f, .04f), Quaternion.Euler(150, 0, 0));
            if (!hands.Reach(Aim(t), () => Act(t))) hud.Say("손이 모자라요!");
        }

        // ---------- 동작: 클릭해서 집고, 다시 클릭해서 놓는다 ----------
        void Act(Target t)
        {
            if (Phase != Phase.Playing || !t) return;
            for (int i = 0; i < slots.Length; i++) items[i] = slots[i].Item;
            for (int i = 0; i < boards.Length; i++) toasts[i] = boards[i] ? boards[i].Toast : null;
            if (t.Kind == TargetKind.Gloves) { if (!Shift.Hard) return; Shift.ChangeGloves(); hands.SetDirt(0); Sfx.Play("glove"); hud.Pop("새 장갑!", Hud.Yolk); return; }
            var chore = ChoreOf(t);
            if (chore.HasValue) { DoChore(chore.Value); return; }
            if (t.Kind == TargetKind.Fire && Shift.CanClose && hand.Empty)
            {
                // 철판 바로 옆이라 잘못 눌러 끝나지 않게 두 번 눌러야 닫는다.
                if (Time.time > closeAsk) { closeAsk = Time.time + 3; hud.Say("한 번 더 누르면 불을 끄고 마감해요"); Sfx.Play("click"); return; }
                Shift.CloseEarly(); DoChore(Chore.FireOff); return;
            }
            if (t.Kind == TargetKind.Clock || t.Kind == TargetKind.Fire || t.Kind == TargetKind.Sign) { hud.Say("지금은 만질 필요 없어요"); return; }
            if (Shift.Stage == Stage.Close) { hud.Say("장사는 끝났어요. 마감하고 퇴근해요"); return; }
            if (hand.Empty) Take(t); else Place(t);
            hands.Tilt(hand.Kind == HandKind.Topping && Food.IsSauce(hand.Item) ? new Vector3(0, -.13f, .03f) : new Vector3(0, -.03f, .04f), Quaternion.identity);
        }

        /// <summary>이 물건을 눌러 지금 할 수 있는 출퇴근 일.</summary>
        Chore? ChoreOf(Target t)
        {
            var next = Shift.NextChore;
            if (!next.HasValue) return null;
            var kind = Station(next.Value);
            return t.Kind == kind ? next : null;
        }
        static TargetKind Station(Chore c) => c == Chore.ClockIn || c == Chore.ClockOut ? TargetKind.Clock : c == Chore.FireOn || c == Chore.FireOff ? TargetKind.Fire : TargetKind.Sign;

        const int DrinkCost = 300;
        int InHand() => hand.Kind == HandKind.Toast ? hand.Toast.Cost : hand.Kind == HandKind.Raw ? Food.Cost(hand.Item) * hand.Count : hand.Kind == HandKind.Cooked || hand.Kind == HandKind.Topping ? Food.Cost(hand.Item) : hand.Kind == HandKind.Drink ? DrinkCost : 0;

        /// <summary>버린 재료값을 매출에서 뺀다.</summary>
        void Waste(string what, int cost)
        {
            if (cost <= 0) return;
            Shift.Waste(cost); hud.Say($"{what} 버림  -{cost:n0}원");
        }

        void Deny(string why) { hud.Say(why); Sfx.Play("error", .4f); }

        int FreeBoard() => System.Array.FindIndex(boards, b => !b);

        /// <summary>빈손으로 클릭했을 때.</summary>
        void Take(Target t)
        {
            if (trashMode && (t.Kind == TargetKind.Slot || t.Kind == TargetKind.Board || t.Kind == TargetKind.Rest)) { Discard(t); return; }
            if (t.Kind != TargetKind.Trash) trashMode = false;
            switch (t.Kind)
            {
                case TargetKind.Source: TakeSource(t.Ingredient); break;
                case TargetKind.Butter: hand.TakeButter(); Grab(Lib.Spawn("brush", null)); Sfx.Play("soft", .4f, 1.2f); break;
                case TargetKind.Rest:
                    if (rests[t.Index] == null) { hud.Say("구운 재료를 잠시 두는 트레이예요"); return; }
                    hand.TakeCooked(rests[t.Index]); heldFrom = FromRest + t.Index;
                    var waiting = restViews[t.Index]; restViews[t.Index] = null; rests[t.Index] = null;
                    hands.Hold(waiting.gameObject, new Vector3(0, -.03f, .05f)); Sfx.Play("soft", .5f); break;
                case TargetKind.Paper:
                    if (!toasts.Any(b => b != null && b.CanWrap)) { Deny("식빵을 덮은 토스트가 있어야 포장해요"); return; }
                    hand.TakePaper(); Grab(Lib.Spawn("paperstack", null)).transform.localScale = Vector3.one * .7f; Sfx.Play("wrap", .3f, 1.5f); break;
                case TargetKind.Cup:
                case TargetKind.Can:
                    Drink? can = t.Kind == TargetKind.Can ? Drink.Cola : (Drink?)null;
                    if (can.HasValue) hand.TakeDrink(can.Value); else hand.TakeCup();
                    Grab(MakeCup(can, true)); Sfx.Play("soft", .5f, 1.3f); break;
                case TargetKind.Tap:
                    var tap = taps[t.Index];
                    if (!tap.Cup) { Deny("컵을 집어서 여기에 놓으세요"); return; }
                    if (!tap.Ready) { hud.Say("아직 차는 중이에요"); return; }
                    hand.TakeDrink(tap.Kind); tap.Take();
                    var full = cups[t.Index]; cups[t.Index] = null; hands.Hold(full.gameObject, CupOffset); Sfx.Play("soft", .5f); break;
                case TargetKind.Trash: trashMode = !trashMode; hud.Say(trashMode ? "버릴 재료나 토스트를 클릭하세요" : "버리기 취소"); Sfx.Play("click"); break;
                case TargetKind.Slot: TakeSlot(t.Index); break;
                case TargetKind.Board:
                    var b = boards[t.Index];
                    if (!b) { hud.Say("구운 식빵을 여기에 놓으세요"); return; }
                    if (b.Toast.OnlyBread) { TakeOff(t.Index); return; }
                    if (!b.Toast.Wrapped) { hud.Say(b.Toast.Closed ? "포장지를 집어서 토스트를 클릭하세요" : "재료를 집어서 토스트를 클릭하세요"); return; }
                    LiftToast(t.Index); break;
                default: Deny("포장한 토스트를 먼저 집으세요"); break;
            }
        }

        void LiftToast(int i)
        {
            var b = boards[i]; boards[i] = null; heldFrom = i; heldToast = b; hand.TakeToast(b.Toast);
            hands.Hold(b.gameObject, new Vector3(-.02f, -.05f, .06f)); Sfx.Play("soft");
        }

        const int FromRest = 100, FromBoard = 200; // heldFrom이 이 이상이면 트레이나 도마에서 집은 것
        void ClearRest(int i) { if (restViews[i]) Destroy(restViews[i].gameObject); restViews[i] = null; rests[i] = null; }

        /// <summary>든 재료를 트레이에 내려놓는다. 여기서는 더 익지 않는다.</summary>
        void SetDown(int i)
        {
            var g = hand.Grilled; hands.Hold(null); hand.Clear();
            rests[i] = g; restViews[i] = FoodView.Create(g, kitchen);
            restViews[i].transform.localPosition = KitchenBuilder.RestSpots[i]; restViews[i].PlayDrop(); Sfx.Play("place", .4f);
        }

        static readonly Vector3 CupOffset = new Vector3(0, -.06f, .05f);
        GameObject Grab(GameObject go) { go.transform.position = hands.Tip; hands.Hold(go, new Vector3(0, -.03f, .04f)); return go; }

        void TakeSource(Ingredient i)
        {
            hand.TakeSource(i);
            if (hand.Kind == HandKind.Raw)
            {
                Shift.TouchRaw(i); hands.SetDirt(1 - Shift.Hygiene);
                if (Shift.Hygiene < .35f) hud.Say("장갑이 더러워요! 장갑 상자를 클릭하세요");
            }
            Grab(hand.Kind == HandKind.Raw ? Bundle(i, 1) : Lib.Spawn(Model(i), null));
            Sfx.Play(i == Ingredient.Cabbage || i == Ingredient.Pickle || i == Ingredient.Corn ? "crunch" : "soft", .45f);
        }

        /// <summary>손에 쌓아 든 같은 재료 여러 개.</summary>
        GameObject Bundle(Ingredient i, int n)
        {
            var go = new GameObject("Bundle"); go.transform.position = hands.Tip;
            for (int k = 0; k < n; k++) Lib.Spawn(Model(i), go.transform).transform.localPosition = i == Ingredient.Egg ? new Vector3((k % 2) * .05f, 0, (k / 2) * .05f) : new Vector3(0, k * (i == Ingredient.Bread ? .023f : .012f), 0);
            return go;
        }

        static string Model(Ingredient i)
        {
            bool sauce = Food.IsSauce(i);
            return i == Ingredient.Egg ? "eggshell" : !sauce ? FoodView.Model(i) : i == Ingredient.Sugar ? "shaker" : i == Ingredient.SweetSauce ? "bottle_sweet" : i == Ingredient.Ketchup ? "bottle_ketchup" : i == Ingredient.Mayo ? "bottle_mayo" : i == Ingredient.French ? "bottle_french" : i == Ingredient.Mustard ? "bottle_mustard" : "bottle_spicy";
        }

        /// <summary>한 면이 익었으면 뒤집고, 다 익었으면 집는다.</summary>
        void TakeSlot(int i)
        {
            var s = slots[i];
            if (s.Item == null) { hud.Say("재료를 집어서 여기에 놓으세요"); return; }
            if (s.Item.IsBurnt) { Waste("탄 " + Food.Name(s.Item.Kind), Food.Cost(s.Item.Kind)); Toss(s.View.gameObject); Empty(s); return; }
            if (Coach.CanFlip(s.Item, Shift.Hard))
            {
                // 같은 재료는 익은 것끼리 한 번에 뒤집는다.
                for (int k = 0; k < slots.Length; k++) if (k == i || slots[k].Item != null && slots[k].Item.Kind == s.Item.Kind && Coach.CanFlip(slots[k].Item, Shift.Hard)) { slots[k].Item.Flip(); FlipFx(k); }
                return;
            }
            if (!Coach.CanLift(s.Item, Shift.Hard)) { hud.Say("아직 익는 중이에요"); return; }
            hand.TakeCooked(s.Item); heldFrom = i;
            var view = s.View; s.View = null; Empty(s);
            hands.Hold(view.gameObject, new Vector3(0, -.03f, .05f)); Sfx.Play("scrape", .5f);
        }

        /// <summary>무언가 들고 클릭했을 때.</summary>
        void Place(Target t)
        {
            if (t.Kind == TargetKind.Trash) { Waste(hand.Name, InHand()); hands.Hold(null); hand.Clear(); heldToast = null; Sfx.Play("trash"); return; }
            // 다른 재료를 클릭하면 바꿔 든다. 같은 재료면 도로 넣는다.
            if (Stock(t) && hand.Kind != HandKind.Cooked && hand.Kind != HandKind.Toast)
            {
                bool same = Same(t);
                if (same && hand.Kind == HandKind.Raw)
                {
                    if (!hand.More()) { Deny($"한 번에 {Hand.Max}개까지 들어요. 철판에 놓으세요"); return; }
                    Shift.TouchRaw(hand.Item); hands.SetDirt(1 - Shift.Hygiene);
                    hands.Hold(Bundle(hand.Item, hand.Count), new Vector3(0, -.03f, .04f)); Sfx.Play("soft", .45f, 1 + hand.Count * .08f); return;
                }
                PutBack(); if (!same && hand.Empty) Take(t); return;
            }
            if (hand.Kind == HandKind.Butter)
            {
                if (t.Kind != TargetKind.Slot || !Coach.NeedsButter(items[t.Index])) { Deny(t.Kind == TargetKind.Slot && items[t.Index]?.Kind == Ingredient.Bread ? "이미 발랐어요" : "철판 위 식빵에 발라요"); return; }
                for (int k = 0; k < slots.Length; k++) if (Coach.NeedsButter(slots[k].Item)) { slots[k].Item.Buttered = true; Melt(k); }
                Sfx.Play("sizzle", .35f, 1.3f); hands.Hold(null); hand.Clear(); return;
            }
            if (hand.Kind == HandKind.Cup)
            {
                if (t.Kind != TargetKind.Tap) { Deny("음료 꼭지 아래에 컵을 놓으세요"); return; }
                if (!taps[t.Index].Put()) { Deny("이미 컵이 있어요"); return; }
                SetCup(t.Index, false); Sfx.Play("squirt", .4f, .7f); hands.Hold(null); hand.Clear(); return;
            }
            if (hand.Kind == HandKind.Drink)
            {
                if (t.Kind == TargetKind.Tap && taps[t.Index].Kind == hand.Pour) { PutBack(); return; }
                var who = t.Kind == TargetKind.Customer ? Shift.Orders.FirstOrDefault(x => x.Number == t.Index) : t.Kind == TargetKind.Delivery ? Shift.Orders.FirstOrDefault(x => x.Delivery && x.Wants(hand.Pour)) : null;
                if (who == null) { Deny("음료를 시킨 손님을 클릭하세요"); return; }
                var got = Shift.ServeDrink(who, hand.Pour);
                if (!got.Accepted) { Deny($"{Drinks.Name(hand.Pour)}는 안 시켰대요"); return; }
                hands.Hold(null); hand.Clear(); Done(got, true); return;
            }
            var board = t.Kind == TargetKind.Board ? boards[t.Index] : null;
            switch (hand.Kind)
            {
                case HandKind.Raw:
                    if (t.Kind != TargetKind.Slot) { Deny("철판을 클릭해서 올리세요"); return; }
                    if (!Lit) { Deny("철판 불부터 켜세요"); return; }
                    if (slots[t.Index].Item != null) { Deny("다른 재료가 있어요. 빈자리를 클릭하세요"); return; }
                    // 든 것을 클릭한 자리부터 가까운 빈자리에 한꺼번에 올린다.
                    var at = KitchenBuilder.Slots[t.Index]; int put = 0;
                    foreach (int k in Enumerable.Range(0, slots.Length).Where(k => slots[k].Item == null).OrderBy(k => (KitchenBuilder.Slots[k] - at).sqrMagnitude).Take(hand.Count).ToList()) { Put(slots[k], k, new GrillItem(hand.Item)); put++; }
                    if (hand.Item == Ingredient.Egg) Sfx.Play("crack");
                    hand.Drop(put);
                    if (!hand.Empty) { hands.Hold(Bundle(hand.Item, hand.Count), new Vector3(0, -.03f, .04f)); return; }
                    break;
                case HandKind.Topping:
                    if (t.Kind == TargetKind.Slot && Coach.CanMix(slots[t.Index].Item, hand.Item)) { if (hand.Item == Ingredient.Corn) slots[t.Index].Item.WithCorn = true; else slots[t.Index].Item.WithCabbage = true; Sfx.Play("crunch"); break; }
                    if (t.Kind != TargetKind.Board) { Deny("도마 위 토스트를 클릭하세요"); return; }
                    string no = !board ? "구운 식빵부터 깔아 주세요" : board.Toast.WhyNot(hand.Item);
                    if (no != null) { Deny(no); return; }
                    board.Toast.Add(hand.Item); board.Sync(); Check(board.Toast, hand.Item);
                    Sfx.Play(!Food.IsSauce(hand.Item) ? hand.Item == Ingredient.Cheese ? "soft" : "crunch" : hand.Item == Ingredient.Sugar ? "sprinkle" : "squirt");
                    break;
                case HandKind.Cooked:
                    if (t.Kind == TargetKind.Slot && slots[t.Index].Item == null) { Restore(t.Index); return; }
                    if (t.Kind == TargetKind.Rest) { if (rests[t.Index] == null) SetDown(t.Index); else Deny("빈 칸에 놓으세요"); return; }
                    if (t.Kind != TargetKind.Board) { Deny("도마를 클릭해서 올리세요"); return; }
                    string bad = board ? board.Toast.WhyNot(hand.Item) : hand.Item == Ingredient.Bread ? null : "구운 식빵부터 깔아 주세요";
                    if (bad != null) { Deny(bad); return; }
                    Lay(t.Index); Check(boards[t.Index].Toast, hand.Item);
                    break;
                case HandKind.Paper:
                    if (!board || !board.Toast.Wrap()) { Deny("식빵을 덮은 토스트를 클릭하세요"); return; }
                    board.Sync(); Sfx.Play("wrap");
                    stars.transform.position = KitchenBuilder.BoardSpots[t.Index] + Vector3.up * .08f; stars.Emit(10);
                    // 감싼 토스트는 바로 손에 든다.
                    hands.Hold(null); hand.Clear(); LiftToast(t.Index); return;
                case HandKind.Toast:
                    if (t.Kind == TargetKind.Board && !board) { ToastDown(t.Index); return; }
                    var o = t.Kind == TargetKind.Customer ? Shift.Orders.FirstOrDefault(x => x.Number == t.Index) : t.Kind == TargetKind.Delivery ? Coach.Receiver(Shift.Orders.Where(x => x.Delivery), hand) : null;
                    if (o == null) { Deny(t.Kind == TargetKind.Delivery && Shift.Hard ? "지금은 배달 주문이 없어요" : "손님을 클릭해서 건네세요"); return; }
                    Finish(o, heldToast); return;
            }
            hands.Hold(null); hand.Clear();
        }

        /// <summary>주문과 다르게 만들었으면 건네기 전에 알려 준다. 막지는 않는다. 어려움에서는 스스로 확인한다.</summary>
        void Check(Toast t, Ingredient added)
        {
            string slip = Shift.Hard ? null : Judge.Slip(Shift.Orders, t, added);
            if (slip != null) { hud.Say(slip + ". 우클릭하면 도로 빼요", 3.5f); Sfx.Play("error", .3f); }
        }

        /// <summary>손에 든 구운 재료를 도마 위에 올린다.</summary>
        void Lay(int i)
        {
            if (!boards[i]) boards[i] = ToastView.Create(kitchen, KitchenBuilder.BoardSpots[i]);
            boards[i].Toast.Add(hand.Item, hand.Grilled.Quality, hand.Grilled); boards[i].Sync(); Sfx.Play("soft");
        }

        bool CanUndo(int i) => Shift.Stage == Stage.Open && boards[i] && !boards[i].Toast.Wrapped;

        /// <summary>빈손으로 토스트를 우클릭: 맨 위 재료를 뺀다. 구운 것은 손에 들고, 나머지는 제자리로 간다.</summary>
        void TakeOff(int i)
        {
            if (Phase != Phase.Playing || !hand.Empty || !CanUndo(i)) return;
            var b = boards[i]; var top = b.Toast.Undo();
            if (!top.HasValue) return;
            bool bare = b.Toast.Layers.Count == 0; // 빈 식빵을 통째로 집었다
            if (bare) { boards[i] = null; Destroy(b.gameObject); } else b.Rebuild();
            if (top.Value.Grilled != null)
            {
                hand.TakeCooked(top.Value.Grilled); heldFrom = bare ? FromBoard + i : 0;
                var v = FoodView.Create(top.Value.Grilled, kitchen); v.transform.position = hands.Tip;
                hands.Hold(v.gameObject, new Vector3(0, -.03f, .05f));
            }
            if (!bare) hud.Say(Food.Name(top.Value.Kind) + " 뺐어요"); Sfx.Play("soft", .5f);
        }

        bool Same(Target t) => t.Kind == TargetKind.Butter ? hand.Kind == HandKind.Butter : t.Kind == TargetKind.Paper ? hand.Kind == HandKind.Paper : t.Kind == TargetKind.Cup ? hand.Kind == HandKind.Cup : t.Kind == TargetKind.Can ? hand.Kind == HandKind.Drink && hand.Pour == Drink.Cola : (hand.Kind == HandKind.Raw || hand.Kind == HandKind.Topping) && hand.Item == t.Ingredient;

        /// <summary>우클릭: 든 것을 원래 자리로 돌려놓는다.</summary>
        void PutBack()
        {
            if (Phase != Phase.Playing || hand.Empty) return;
            if (hand.Kind == HandKind.Toast) { int b = boards[heldFrom] ? FreeBoard() : heldFrom; if (b < 0) Deny("놓을 도마가 없어요"); else ToastDown(b); return; }
            if (hand.Kind == HandKind.Cooked)
            {
                if (heldFrom >= FromBoard && !boards[heldFrom - FromBoard]) { Lay(heldFrom - FromBoard); hands.Hold(null); hand.Clear(); return; }
                if (heldFrom >= FromRest && heldFrom < FromBoard && rests[heldFrom - FromRest] == null) { SetDown(heldFrom - FromRest); return; }
                int i = heldFrom < slots.Length && slots[heldFrom].Item == null ? heldFrom : System.Array.FindIndex(slots, s => s.Item == null);
                if (i < 0) Deny("철판에 자리가 없어요"); else Restore(i);
                return;
            }
            if (hand.Kind == HandKind.Drink && !Drinks.IsCan(hand.Pour))
            {
                int k = System.Array.FindIndex(taps, x => x.Kind == hand.Pour);
                if (taps[k].Cup) { Deny("꼭지에 다른 컵이 있어요. 손님에게 주거나 버리세요"); return; }
                taps[k].PutFull(); SetCup(k, true);
            }
            hands.Hold(null); hand.Clear(); Sfx.Play("soft", .4f);
        }

        void Restore(int i) { var g = hand.Grilled; hands.Hold(null); hand.Clear(); Put(slots[i], i, g); }

        void ToastDown(int b)
        {
            hands.Release(); boards[b] = heldToast; heldToast = null; hand.Clear();
            var t = boards[b].transform; t.SetParent(kitchen, false); t.localPosition = KitchenBuilder.BoardSpots[b]; t.localRotation = Quaternion.identity; Sfx.Play("soft");
        }

        void Put(Slot s, int i, GrillItem item)
        {
            s.Item = item;
            if (item.Buttered) Melt(i);
            s.View = FoodView.Create(item, kitchen);
            s.View.transform.localPosition = KitchenBuilder.Slots[i];
            s.View.transform.localRotation = Quaternion.Euler(0, Random.Range(-7f, 7f), 0);
            s.View.PlayDrop(); s.Warned = s.Rang = false;
            Sfx.Play("place", .65f);
        }

        /// <summary>식빵 둘레에 녹은 버터 자국.</summary>
        void Melt(int i)
        {
            var s = slots[i]; if (s.Melt) Destroy(s.Melt);
            s.Melt = Lib.Spawn("melt", kitchen); s.Melt.transform.localPosition = KitchenBuilder.Slots[i] - Vector3.up * .001f;
        }

        void FlipFx(int i)
        {
            slots[i].View.PlayFlip(); slots[i].Warned = slots[i].Rang = false;
            Sfx.Play("scrape", .4f); Sfx.Play("flip", .6f);
            crumbs.transform.position = KitchenBuilder.Slots[i]; crumbs.Emit(7);
        }

        void Empty(Slot s) { if (s.View) Destroy(s.View.gameObject); if (s.Melt) Destroy(s.Melt); s.Melt = null; s.View = null; s.Item = null; Fx.Rate(s.Smoke, 0, Color.white); }

        /// <summary>집어서 쓰레기통에 넣는다.</summary>
        void Toss(GameObject go)
        {
            foreach (var s in slots) if (s.View && s.View.gameObject == go) s.View = null;
            go.transform.position = hands.Tip; hands.Hold(go, new Vector3(0, -.03f, .05f));
            hands.Then(KitchenBuilder.TrashMouth, () => { hands.Hold(null); Sfx.Play("trash"); });
        }

        void Discard(Target t)
        {
            if (t.Kind == TargetKind.Slot)
            {
                var s = slots[t.Index];
                if (s.Item == null) { hud.Say("빈자리예요"); return; }
                Waste(Food.Name(s.Item.Kind), Food.Cost(s.Item.Kind)); Toss(s.View.gameObject); Empty(s);
            }
            else if (t.Kind == TargetKind.Rest)
            {
                if (rests[t.Index] == null) { hud.Say("빈자리예요"); return; }
                Waste(Food.Name(rests[t.Index].Kind), Food.Cost(rests[t.Index].Kind));
                var go = restViews[t.Index].gameObject; restViews[t.Index] = null; rests[t.Index] = null; Toss(go);
            }
            else
            {
                var b = boards[t.Index];
                if (!b) { hud.Say("빈 도마예요"); return; }
                Waste("토스트", b.Toast.Cost); boards[t.Index] = null; Toss(b.gameObject);
            }
            trashMode = false;
        }

        void Finish(Order o, ToastView toast)
        {
            var r = Shift.Serve(o, toast.Toast);
            if (!r.Accepted) { Deny(Shift.Orders.Contains(o) ? "토스트는 다 받았대요" : "그 손님은 이미 떠났어요"); return; } // 토스트는 손에 남는다
            hands.Hold(null); hand.Clear(); heldToast = null;
            Done(r, r.Verdict.Score >= 75 && !r.DirtyHands);
        }

        /// <summary>건넨 뒤의 반응. 다 받은 손님은 돌아간다.</summary>
        void Done(ServeResult r, bool good)
        {
            var o = r.Order;
            hud.Served(r);
            Sfx.Play(r.Drink.HasValue ? "cash" : r.Verdict.Score >= 95 ? "perfect" : good ? "cash" : "error", .6f);
            if (!r.Drink.HasValue && Shift.Combo > 1) Sfx.Play("combo", .4f, 1 + Mathf.Min(Shift.Combo, 12) * .05f, 0);
            shake = good ? .35f : 0;
            customers.TryGetValue(o, out var c);
            if (c) { stars.transform.position = c.transform.position + new Vector3(0, 1.45f, -.25f); if (good) stars.Emit(16); c.React(good); }
            if (!r.OrderComplete) return;
            hud.RemoveTicket(o, true);
            if (Shift.Guests == Shift.Goal) { hud.Banner("목표 달성!", Shift.Closing ? "이제 마감하고 퇴근해요" : "더 팔아도 되고, 철판 불을 끄면 바로 마감할 수 있어요"); Sfx.Play("perfect", .6f); }
            if (c) { hud.Talk(c.transform, o.Regular >= 0 ? Regular.All[o.Regular].Name : null, !good ? "음..." : o.Regular >= 0 ? Regular.All[o.Regular].Thanks : "잘 먹겠습니다!", 0); c.Leave(good); customers.Remove(o); LineUp(); }
        }

        // ---------- 안내 ----------
        /// <summary>윤곽선을 두를 실제 모양. 철판과 도마 자리는 그 위에 놓인 음식이다.</summary>
        GameObject Visible(Target t)
        {
            if (t.Kind == TargetKind.Slot) return slots[t.Index].View ? slots[t.Index].View.gameObject : null;
            if (t.Kind == TargetKind.Rest) return restViews[t.Index] ? restViews[t.Index].gameObject : null;
            if (t.Kind == TargetKind.Board) return boards[t.Index] ? boards[t.Index].gameObject : null;
            if (t.Kind == TargetKind.Tap) return cups[t.Index] ? cups[t.Index].gameObject : kitchen.Find(t.Index == 0 ? "Coffee" : "Dispenser").gameObject;
            return t.gameObject;
        }

        /// <summary>십자선 아래에 띄울 말. can이면 클릭해서 할 수 있는 일이다.</summary>
        (string text, bool can) Describe(Target t)
        {
            var chore = ChoreOf(t);
            if (chore.HasValue) return (Chores.Text(chore.Value), true);
            if (t.Kind == TargetKind.Clock) return ("출퇴근 기록기", false);
            if (t.Kind == TargetKind.Fire) return Shift.CanClose && hand.Empty ? ("불 끄고 마감하기", true) : ("철판 불", false);
            if (t.Kind == TargetKind.Sign) return default;
            if (Shift.Stage == Stage.Close) return default;
            if (t.Kind == TargetKind.Gloves) return Shift.Hard ? ("새 장갑 끼기", true) : default;
            if (t.Kind == TargetKind.Trash) return (!hand.Empty ? hand.Name + " 버리기" : trashMode ? "버리기 취소" : "버리기", true);
            return hand.Empty ? DescribeTake(t) : DescribePlace(t);
        }

        (string, bool) DescribeTake(Target t)
        {
            switch (t.Kind)
            {
                case TargetKind.Source:
                    return (Food.Name(t.Ingredient) + " 집기", true);
                case TargetKind.Cup: return ("컵 집기", true);
                case TargetKind.Can: return ("콜라 집기", true);
                case TargetKind.Tap: var tp = taps[t.Index]; return tp.Ready ? (Drinks.Name(tp.Kind) + " 집기", true) : (Drinks.Name(tp.Kind) + (tp.Cup ? " 차는 중" : ": 컵을 놓으세요"), false);
                case TargetKind.Butter: return ("버터 솔 집기", true);
                case TargetKind.Rest: return rests[t.Index] == null ? ("대기 트레이", false) : trashMode ? (Food.Name(rests[t.Index].Kind) + " 버리기", true) : ("구운 " + Food.Name(rests[t.Index].Kind) + " 집기", true);
                case TargetKind.Paper: return toasts.Any(b => b != null && b.CanWrap) ? ("포장지 집기", true) : ("포장지: 식빵을 덮은 다음에 써요", false);
                case TargetKind.Customer: var w = Shift.Orders.FirstOrDefault(x => x.Number == t.Index); return (w != null && w.Regular >= 0 ? "단골 " + Regular.All[w.Regular].Name : "기다리는 손님", false);
                case TargetKind.Delivery: return default;
                case TargetKind.Slot:
                    var it = items[t.Index];
                    if (it == null) return default;
                    string n = Food.Name(it.Kind) + (it.WithCabbage ? "+양배추" : "") + (it.WithCorn ? "+콘샐러드" : "") + (Coach.NeedsButter(it) ? "(버터 전)" : "");
                    if (trashMode || it.IsBurnt) return (n + (it.IsBurnt ? " 탔어요! 버리기" : " 버리기"), true);
                    if (Coach.CanFlip(it, Shift.Hard)) return (n + " 뒤집기", true);
                    if (!Coach.CanLift(it, Shift.Hard)) return (n + " 익는 중", false);
                    return ("구운 " + n + " 집기", true);
                default:
                    var b = toasts[t.Index];
                    if (b == null) return default;
                    if (trashMode) return ("토스트 버리기", true);
                    if (b.OnlyBread) return ("구운 식빵 집기", true);
                    return b.Wrapped ? ("토스트 집기", true) : (b.Closed ? "포장지를 집어 오세요 (우클릭: 빵 다시 열기)" : string.Join(", ", b.Layers.Select(l => Food.Name(l.Kind))) + " (우클릭: 맨 위 빼기)", false);
            }
        }

        (string, bool) DescribePlace(Target t)
        {
            bool loose = hand.Kind != HandKind.Cooked && hand.Kind != HandKind.Toast;
            switch (t.Kind)
            {
                case TargetKind.Butter: return hand.Kind == HandKind.Butter ? ("도로 놓기", true) : default;
                case TargetKind.Rest: return hand.Kind != HandKind.Cooked ? default : rests[t.Index] == null ? ("트레이에 내려놓기", true) : ("빈 칸에 놓으세요", false);
                case TargetKind.Cup: return Same(t) ? ("도로 놓기", true) : default;
                case TargetKind.Can: return Same(t) ? ("도로 넣기", true) : default;
                case TargetKind.Tap:
                    if (hand.Kind == HandKind.Cup) return taps[t.Index].Cup ? ("이미 컵이 있어요", false) : (Drinks.Name(taps[t.Index].Kind) + " 따르기", true);
                    return hand.Kind == HandKind.Drink && hand.Pour == taps[t.Index].Kind && !taps[t.Index].Cup ? ("도로 놓기", true) : default;
                case TargetKind.Source: return !loose ? default : Same(t) ? hand.Kind != HandKind.Raw ? ("도로 넣기", true) : hand.Count < Hand.Max ? ($"{Food.Name(hand.Item)} 하나 더 집기", true) : ($"{hand.Name}: 철판에 놓으세요", false) : (Food.Name(t.Ingredient) + "로 바꿔 들기", true);
                case TargetKind.Paper: return hand.Kind == HandKind.Paper ? ("도로 놓기", true) : default;
                case TargetKind.Customer:
                    var cu = Shift.Orders.FirstOrDefault(x => x.Number == t.Index);
                    if (cu == null || hand.Kind != HandKind.Toast && hand.Kind != HandKind.Drink) return default;
                    if (hand.Kind == HandKind.Drink) return cu.Wants(hand.Pour) ? (Drinks.Name(hand.Pour) + " 건네기", true) : ("이 음료는 안 시켰어요", false);
                    return cu.Lines.Any(l => !l.Done) ? ("토스트 건네기", true) : ("토스트는 이미 받았어요", false);
                case TargetKind.Delivery: return (hand.Kind == HandKind.Toast || hand.Kind == HandKind.Drink) && Shift.Orders.Any(o => o.Delivery) ? ("배달 기사에게 건네기", true) : default;
                case TargetKind.Slot:
                    if (hand.Kind == HandKind.Butter) return Coach.NeedsButter(items[t.Index]) ? ("버터 바르기", true) : items[t.Index]?.Kind == Ingredient.Bread ? ("버터를 바른 식빵", false) : default;
                    if (hand.Kind == HandKind.Topping) return Coach.CanMix(items[t.Index], hand.Item) ? ($"계란에 {Food.Name(hand.Item)} 섞기", true) : default;
                    return items[t.Index] == null && (hand.Kind == HandKind.Raw || hand.Kind == HandKind.Cooked) ? (hand.Name + " 철판에 놓기", true) : default;
                default:
                    var b = toasts[t.Index];
                    if (hand.Kind == HandKind.Raw || hand.Kind == HandKind.Cup || hand.Kind == HandKind.Drink || hand.Kind == HandKind.Butter) return default;
                    if (hand.Kind == HandKind.Paper) return b != null && b.CanWrap ? ("토스트 포장하기", true) : default;
                    if (hand.Kind == HandKind.Toast) return b == null ? ("도마에 내려놓기", true) : default;
                    if (b == null) return hand.Kind == HandKind.Cooked && hand.Item == Ingredient.Bread ? ("식빵 깔기", true) : ("구운 식빵부터 깔아야 해요", false);
                    string why = b.WhyNot(hand.Item);
                    return why != null ? (why, false) : hand.Item == Ingredient.Bread ? ("식빵 덮기", true) : (Food.Name(hand.Item) + (Food.IsSauce(hand.Item) ? " 뿌리기" : " 올리기"), true);
            }
        }

        /// <summary>지금 먼저 온 손님을 기준으로 다음에 클릭할 곳을 찾는다.</summary>
        (Vector3? at, string text) NextStep()
        {
            nextObject = null;
            if (hands.Busy) return default;
            if (Shift.NextChore.HasValue) return (Above(Station(Shift.NextChore.Value)), Chores.Text(Shift.NextChore.Value));
            var s = Coach.Next(Shift.Orders, toasts, items, rests, taps, hand, Shift.Hard);
            switch (s.Kind)
            {
                case StepKind.Source: return (Above(s.Item), s.Text);
                case StepKind.Paper: return (Above(TargetKind.Paper), s.Text);
                case StepKind.Butter: return (Above(TargetKind.Butter), s.Text);
                case StepKind.Rest: return (Point(restViews[s.Index] ? restViews[s.Index].gameObject : kitchen.Find("Tray").gameObject, KitchenBuilder.RestSpots[s.Index] + Vector3.up * .05f), s.Text);
                case StepKind.Trash: return (Above(TargetKind.Trash), s.Text);
                case StepKind.Cup: return (Above(TargetKind.Cup), s.Text);
                case StepKind.Can: return (Above(TargetKind.Can), s.Text);
                case StepKind.Tap: return (Point(Visible(tapSpots[s.Index]), KitchenBuilder.TapSpots[s.Index] + Vector3.up * .2f), s.Text);
                case StepKind.Slot: return (Over(s.Index), s.Text);
                case StepKind.Board: return (Point(boards[s.Index] ? boards[s.Index].gameObject : null, KitchenBuilder.BoardSpots[s.Index] + Vector3.up * .09f), s.Text);
                case StepKind.Serve:
                    var o = Coach.Receiver(Shift.Orders, hand);
                    if (customers.TryGetValue(o, out var c) && c) return (Point(c.gameObject, c.transform.position + Vector3.up * 1.8f), s.Text);
                    return (Above(TargetKind.Delivery), "배달 봉투를 클릭해서 건네기");
                default: return (null, s.Text);
            }
        }

        Vector3 Point(GameObject go, Vector3 at) { nextObject = go; return at; }
        Vector3 Over(int slot) => Point(slots[slot].View ? slots[slot].View.gameObject : null, KitchenBuilder.Slots[slot] + new Vector3(0, .05f, .02f));
        Vector3? Above(Ingredient i) => sources.TryGetValue(i, out var t) ? Point(t.gameObject, Hud.TopOf(t)) : (Vector3?)null;
        Vector3? Above(TargetKind k) => stations.TryGetValue(k, out var t) ? Point(t.gameObject, Hud.TopOf(t)) : (Vector3?)null;
    }
}
