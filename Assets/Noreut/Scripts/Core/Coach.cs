using System;
using System.Collections.Generic;
using System.Linq;

namespace Noreut.Core
{
    public enum HandKind { Empty, Raw, Cooked, Topping, Paper, Toast, Cup, Drink, Butter }

    /// <summary>지금 손에 든 것 하나. 클릭하면 집고, 다시 클릭하면 놓는다.</summary>
    public sealed class Hand
    {
        public HandKind Kind { get; private set; }
        public Ingredient Item { get; private set; }
        public GrillItem Grilled { get; private set; }
        public bool Empty => Kind == HandKind.Empty;
        /// <summary>구울 재료는 같은 것을 여러 개 집어 한꺼번에 올린다.</summary>
        public const int Max = 4;
        public int Count { get; private set; }
        public bool More() { if (Kind != HandKind.Raw || Count >= Max) return false; Count++; return true; }
        public void Drop(int n) { Count -= n; if (Count <= 0) Clear(); }
        public Toast Toast { get; private set; }

        public void Clear() { Kind = HandKind.Empty; Grilled = null; Toast = null; Count = 0; }
        public void TakeSource(Ingredient i) { Kind = Food.IsGrillable(i) ? HandKind.Raw : HandKind.Topping; Item = i; Grilled = null; Count = 1; }
        public void TakeCooked(GrillItem g) { Kind = HandKind.Cooked; Item = g.Kind; Grilled = g; }
        public void TakePaper() { Kind = HandKind.Paper; Grilled = null; }
        public Drink Pour { get; private set; }
        public void TakeButter() { Kind = HandKind.Butter; Grilled = null; }
        public void TakeCup() { Kind = HandKind.Cup; Grilled = null; }
        public void TakeDrink(Drink d) { Kind = HandKind.Drink; Pour = d; Grilled = null; }
        public void TakeToast(Toast t) { Kind = HandKind.Toast; Toast = t; Grilled = null; }
        public string Name => Kind == HandKind.Paper ? "포장지" : Kind == HandKind.Butter ? "버터 솔" : Kind == HandKind.Toast ? "토스트" : Kind == HandKind.Cup ? "빈 컵" : Kind == HandKind.Drink ? Drinks.Name(Pour) : (Kind == HandKind.Cooked ? "구운 " : "") + Food.Name(Item) + (Kind == HandKind.Raw && Count > 1 ? $" {Count}개" : "");
    }

    public enum StepKind { Wait, Source, Slot, Board, Paper, Serve, Cup, Can, Tap, Trash, Butter, Rest }

    /// <summary>다음에 클릭할 곳 하나.</summary>
    public struct Step
    {
        public StepKind Kind;
        public Ingredient Item;
        public int Index;
        public string Text;
        public Step(StepKind kind, string text, int index = 0, Ingredient item = default) { Kind = kind; Text = text; Index = index; Item = item; }
    }

    public enum RowState { Todo, Working, Done }
    public struct Row { public string Text; public RowState State; public Ingredient? Item; public Drink? Drink; }

    /// <summary>주문을 보고 다음 할 일과 만드는 순서를 알려준다. 재료를 고르는 것은 막지 않는다. 화면과 테스트가 같이 쓴다.</summary>
    public static class Coach
    {
        /// <summary>이 면은 뒤집거나 옮겨도 될 만큼 익었는지.</summary>
        public static bool Ready(float cook, bool hard) => Food.Grade(cook) >= (hard ? Doneness.Good : Doneness.Perfect);
        public static bool CanFlip(GrillItem g, bool hard) => Ready(g.DownCook, hard) && !Ready(g.UpCook, hard);
        public static bool CanLift(GrillItem g, bool hard) => g != null && Ready(g.DownCook, hard) && Ready(g.UpCook, hard);

        /// <summary>먼저 온 손님부터. orders는 온 순서다.</summary>
        static IEnumerable<Drink> Thirst(IEnumerable<Order> orders) => orders.SelectMany(o => o.Drinks).Where(d => !d.Done).Select(d => d.Kind);

        /// <summary>손에 든 것을 받을 손님. 먼저 온 순서로 보되, 토스트는 주문과 맞는 손님이 우선이다.</summary>
        public static Order Receiver(IEnumerable<Order> orders, Hand hand)
        {
            if (hand.Kind == HandKind.Drink) return orders.FirstOrDefault(o => o.Wants(hand.Pour));
            Order best = null; int least = int.MaxValue;
            foreach (var o in orders)
                foreach (var l in o.Lines)
                {
                    if (l.Done) continue;
                    int wrong = 0;
                    if (hand.Toast != null) { var v = Judge.Evaluate(l, hand.Toast); wrong = v.Missing + v.Extra; }
                    if (wrong < least) { least = wrong; best = o; }
                }
            return best;
        }

        static Step? Pour(Order o, Tap[] taps)
        {
            foreach (var d in o.Drinks)
            {
                if (d.Done) continue;
                var k = d.Kind;
                if (Drinks.IsCan(k)) return new Step(StepKind.Can, Drinks.Name(k) + " 집기", (int)k);
                int i = Array.FindIndex(taps, t => t.Kind == k);
                if (taps[i].Ready) return new Step(StepKind.Tap, Drinks.Name(k) + " 집기", i);
                if (!taps[i].Cup) return new Step(StepKind.Cup, Drinks.Name(k) + " 담을 컵 집기");
            }
            return null;
        }
        public static bool NeedsButter(GrillItem g) => g != null && g.Kind == Ingredient.Bread && !g.Buttered && !g.IsBurnt;
        public static int Free(Toast[] boards) => Array.FindIndex(boards, b => b == null);

        /// <summary>토스트 하나를 만드는 일. 어느 도마에서 만드는지, 철판의 무엇을 쓸지 정해 둔다.</summary>
        sealed class Job
        {
            public Order Order;
            public OrderLine Line;
            public Dictionary<Ingredient, int> Need;
            public int Board = -1;
            public int Spare = -1; // 덮을 때 쓸, 다른 도마에 놓인 빈 식빵
            public Toast Toast;
            public readonly List<int> Slots = new List<int>();
            public int Have(Ingredient k) => Toast == null ? 0 : Toast.Count(k);
            public int Coming(GrillItem[] slots, Ingredient k) => k == Ingredient.Cabbage ? Slots.Count(i => slots[i].WithCabbage) : k == Ingredient.Corn ? Slots.Count(i => slots[i].WithCorn) : Slots.Count(i => slots[i].Kind == k);
            public int Short(GrillItem[] slots, Ingredient k) => Math.Max(0, (k == Ingredient.Bread ? 2 : Need.TryGetValue(k, out int n) ? n : 0) - Have(k) - Coming(slots, k) - (k == Ingredient.Bread && Spare >= 0 ? 1 : 0));
            public bool Filled => Toast != null && Need.All(kv => Toast.Count(kv.Key) >= kv.Value);
        }

        const int Ahead = 2; // 한꺼번에 준비하는 토스트 수

        /// <summary>먼저 온 손님의 토스트부터 도마와 철판 위의 것을 나눠 맡긴다.</summary>
        static List<Job> Plan(IList<Order> orders, Toast[] boards, GrillItem[] slots)
        {
            var jobs = new List<Job>(); var used = new HashSet<int>(); var taken = new HashSet<int>();
            foreach (var o in orders)
                foreach (var l in o.Lines)
                {
                    if (l.Done || jobs.Count == Ahead) continue;
                    var j = new Job { Order = o, Line = l, Need = l.Required() };
                    int most = -1;
                    for (int b = 0; b < boards.Length; b++)
                    {
                        var t = boards[b];
                        if (t == null || used.Contains(b) || !Fits(j.Need, t)) continue;
                        if (t.Layers.Count > most) { most = t.Layers.Count; j.Board = b; }
                    }
                    jobs.Add(j);
                    if (j.Board >= 0) { used.Add(j.Board); j.Toast = boards[j.Board]; }
                }
            // 도마가 꽉 찼는데 맞는 토스트가 없으면 있는 것을 마저 만들어 건넨다.
            if (jobs.Count > 0 && jobs[0].Toast == null && Free(boards) < 0)
            {
                int b = Enumerable.Range(0, boards.Length).OrderBy(i => used.Contains(i) ? 1 : 0).First();
                foreach (var j in jobs) if (j.Board == b) { j.Board = -1; j.Toast = null; }
                jobs[0].Board = b; jobs[0].Toast = boards[b];
            }
            foreach (var j in jobs)
            {
                if (j.Toast != null && j.Toast.Closed) continue;
                if (j.Toast != null) { j.Spare = Array.FindIndex(boards, b => b != null && b.OnlyBread && !jobs.Any(x => x.Toast == b || x.Spare >= 0 && boards[x.Spare] == b)); }
                foreach (var k in new[] { Ingredient.Bread }.Concat(j.Need.Keys).Where(Food.IsGrillable))
                    // 다 익은 것부터 쓴다. 양배추나 콘샐러드를 섞은 계란은 그것이 필요한 토스트에만 쓴다.
                    foreach (int i in Enumerable.Range(0, slots.Length).Where(i => slots[i] != null && slots[i].Kind == k && !slots[i].IsBurnt && !taken.Contains(i) && (!slots[i].WithCabbage || j.Need.ContainsKey(Ingredient.Cabbage)) && (!slots[i].WithCorn || j.Need.ContainsKey(Ingredient.Corn))).OrderByDescending(i => Math.Min(1f, slots[i].Cook[0]) + Math.Min(1f, slots[i].Cook[1])))
                    {
                        if (j.Short(slots, k) == 0) break;
                        j.Slots.Add(i); taken.Add(i);
                    }
            }
            return jobs;
        }

        /// <summary>이 주문에 없는 재료가 들어가지 않은 토스트인지. 덮었다면 빠진 것도 없어야 한다.</summary>
        static bool Fits(Dictionary<Ingredient, int> need, Toast t)
        {
            foreach (var l in t.Layers) if (l.Kind != Ingredient.Bread && t.Count(l.Kind) > (need.TryGetValue(l.Kind, out int n) ? n : 0)) return false;
            return !t.Closed || need.All(kv => t.Count(kv.Key) >= kv.Value);
        }

        /// <summary>아직 안 익은 계란에는 양배추나 콘샐러드를 섞을 수 있다.</summary>
        public static bool CanMix(GrillItem g, Ingredient i) => g != null && g.Kind == Ingredient.Egg && (i == Ingredient.Cabbage && !g.WithCabbage || i == Ingredient.Corn && !g.WithCorn) && Food.Grade(g.UpCook) == Doneness.Raw;

        public static Step Next(IList<Order> orders, Toast[] boards, GrillItem[] slots, GrillItem[] rests, Tap[] taps, Hand hand, bool hard)
        {
            int free = Free(boards), slot = Array.FindIndex(slots, s => s == null);
            // 철판 다음에 대기 트레이를 이어 붙여, 어디에 있든 구운 재료로 친다.
            var all = slots.Concat(rests).ToArray(); int rest = Array.FindIndex(rests, r => r == null);
            var jobs = Plan(orders, boards, all);
            const string back = " (우클릭: 되돌리기)";
            switch (hand.Kind)
            {
                case HandKind.Raw:
                    int more = jobs.Sum(j => j.Short(all, hand.Item)) - hand.Count;
                    if (more > 0 && hand.Count < Hand.Max && slots.Count(s => s == null) > hand.Count) return new Step(StepKind.Source, Food.Name(hand.Item) + " 하나 더 집기", 0, hand.Item);
                    return slot < 0 ? new Step(StepKind.Wait, "철판이 꽉 찼어요" + back) : new Step(StepKind.Slot, "철판을 클릭해서 올리기", slot);
                case HandKind.Cooked:
                    foreach (var j in jobs)
                    {
                        if (j.Toast == null) { if (hand.Item == Ingredient.Bread && free >= 0) return new Step(StepKind.Board, "도마를 클릭해서 올리기", free); }
                        else if (!j.Toast.Closed && (hand.Item == Ingredient.Bread ? j.Filled : j.Have(hand.Item) < (j.Need.TryGetValue(hand.Item, out int n) ? n : 0))) return new Step(StepKind.Board, "도마를 클릭해서 올리기", j.Board);
                    }
                    return rest >= 0 ? new Step(StepKind.Rest, "트레이에 잠시 두기", rest) : slot >= 0 ? new Step(StepKind.Slot, "지금은 쓸 데가 없어요. 철판에 도로 놓기", slot) : new Step(StepKind.Trash, "쓸 데가 없어요. 투입구에 버리기");
                case HandKind.Topping:
                    foreach (var j in jobs)
                        if (j.Toast != null && !j.Toast.Closed && j.Have(hand.Item) < (j.Need.TryGetValue(hand.Item, out int n) ? n : 0)) return new Step(StepKind.Board, Food.IsSauce(hand.Item) ? "토스트를 클릭해서 뿌리기" : "토스트를 클릭해서 올리기", j.Board);
                    int egg = jobs.Any(j => j.Short(all, hand.Item) > 0) ? Array.FindIndex(slots, g => CanMix(g, hand.Item)) : -1;
                    return egg >= 0 ? new Step(StepKind.Slot, "계란을 클릭해서 섞기", egg) : new Step(StepKind.Wait, "지금 만드는 토스트에는 안 들어가요" + back);
                case HandKind.Butter:
                    int dry = Array.FindIndex(slots, NeedsButter);
                    return dry >= 0 ? new Step(StepKind.Slot, "식빵을 클릭해서 버터 바르기", dry) : new Step(StepKind.Butter, "버터 솔 도로 놓기");
                case HandKind.Paper:
                    int wrap = Array.FindIndex(boards, b => b != null && b.CanWrap);
                    return wrap < 0 ? new Step(StepKind.Wait, "포장할 토스트가 없어요" + back) : new Step(StepKind.Board, "토스트를 클릭해서 감싸 들기", wrap);
                case HandKind.Cup:
                    foreach (var k in Thirst(orders)) { int t = Array.FindIndex(taps, x => x.Kind == k && !x.Cup); if (t >= 0) return new Step(StepKind.Tap, Drinks.Name(k) + " 꼭지에 컵 놓기", t); }
                    return new Step(StepKind.Wait, "컵에 따를 음료 주문이 없어요" + back);
                case HandKind.Drink: return Receiver(orders, hand) == null ? new Step(StepKind.Wait, "이 음료를 시킨 손님이 없어요" + back) : new Step(StepKind.Serve, "손님에게 " + Drinks.Name(hand.Pour) + " 건네기");
                case HandKind.Toast: return Receiver(orders, hand) == null ? new Step(StepKind.Wait, "받을 손님이 없어요" + back) : new Step(StepKind.Serve, "손님을 클릭해서 건네기");
            }
            for (int i = 0; i < slots.Length; i++)
            {
                if (slots[i] == null) continue;
                if (slots[i].IsBurnt) return new Step(StepKind.Slot, "탔어요! 클릭해서 버리기", i);
                if (Food.Grade(slots[i].DownCook) >= Doneness.Perfect && CanFlip(slots[i], hard)) return new Step(StepKind.Slot, Food.Name(slots[i].Kind) + " 클릭해서 뒤집기", i);
            }
            if (slots.Any(NeedsButter)) return new Step(StepKind.Butter, "버터 솔 집기");
            // 먼저 온 손님의 토스트와 음료를 다 챙기고, 기다리는 동안에만 다음 손님 것을 준비한다.
            foreach (var o in orders)
            {
                foreach (var j in jobs)
                {
                    if (j.Order != o) continue;
                    var step = Make(j, jobs, all, slots.Length, free, slot, hard);
                    if (step.HasValue) return step.Value;
                }
                var sip = Pour(o, taps);
                if (sip.HasValue) return sip.Value;
            }
            // 철판이 남는 재료로 꽉 차서 못 굽고 있으면 하나를 치운다.
            if (slot < 0 && jobs.Count > 0 && Lacking(jobs[0], all).HasValue)
            {
                int extra = Array.FindIndex(slots, s => CanLift(s, hard) && !jobs[0].Slots.Contains(Array.IndexOf(slots, s)));
                if (extra >= 0) return new Step(StepKind.Slot, "철판이 꽉 찼어요. 남는 " + Food.Name(slots[extra].Kind) + " 집기", extra);
            }
            // 어려움에서는 다 익은 것을 철판에 두면 탄다.
            int hot = hard && rest >= 0 ? Array.FindIndex(slots, s => CanLift(s, true)) : -1;
            if (hot >= 0) return new Step(StepKind.Slot, "타기 전에 " + Food.Name(slots[hot].Kind) + " 옮기기", hot);
            if (orders.Count == 0) return new Step(StepKind.Wait, "손님을 기다리는 중");
            return new Step(StepKind.Wait, jobs.Count == 0 ? "음료가 차는 중" : "익는 중... 고리가 초록색으로 다 차면 뒤집어요");
        }

        /// <summary>아직 철판에 올리지 않은, 구워야 할 재료.</summary>
        static Ingredient? Lacking(Job j, GrillItem[] slots)
        {
            if (j.Toast != null && j.Toast.Closed) return null;
            if (j.Short(slots, Ingredient.Bread) > 0) return Ingredient.Bread;
            foreach (var k in j.Need.Keys) if (Food.IsGrillable(k) && j.Short(slots, k) > 0) return k;
            return null;
        }

        /// <summary>토스트 하나를 만드는 데 지금 할 수 있는 일. 익기를 기다려야 하면 null.</summary>
        static Step? Make(Job j, List<Job> jobs, GrillItem[] slots, int grill, int free, int slot, bool hard)
        {
            var t = j.Toast;
            if (t != null && t.Wrapped) return new Step(StepKind.Board, "완성! 토스트 집기", j.Board);
            if (t != null && t.CanWrap) return new Step(StepKind.Paper, "포장지 집기");
            int Cooked(Ingredient k) { foreach (int i in j.Slots) if (slots[i].Kind == k && CanLift(slots[i], hard) && Food.Grade(slots[i].DownCook) >= Doneness.Perfect) return i; return -1; }
            Step Lift(Ingredient k, string text) { int i = Cooked(k); return i < grill ? new Step(StepKind.Slot, text, i) : new Step(StepKind.Rest, text, i - grill); }
            // 앞 손님 몫의 도마는 남겨 둔다.
            bool room = free >= 0 && jobs.TakeWhile(x => x != j).All(x => x.Toast != null);
            if (t == null && room && Cooked(Ingredient.Bread) >= 0) return Lift(Ingredient.Bread, "다 구운 식빵 집기");
            var lack = slot >= 0 ? Lacking(j, slots) : null;
            if (lack.HasValue) return new Step(StepKind.Source, Food.Name(lack.Value) + " 집기", 0, lack.Value);
            if (t == null) return null;
            foreach (var kv in j.Need)
            {
                if (j.Have(kv.Key) >= kv.Value) continue;
                if (Food.IsGrillable(kv.Key)) { if (Cooked(kv.Key) >= 0) return Lift(kv.Key, "다 익은 " + Food.Name(kv.Key) + " 집기"); }
                else if (j.Short(slots, kv.Key) > 0) return new Step(StepKind.Source, Food.Name(kv.Key) + " 집기", 0, kv.Key);
            }
            if (j.Filled && j.Spare >= 0) return new Step(StepKind.Board, "마지막! 도마 위 식빵 집기", j.Spare);
            if (j.Filled && Cooked(Ingredient.Bread) >= 0) return Lift(Ingredient.Bread, "마지막! 구운 식빵 집기");
            return null;
        }

        /// <summary>목록의 제목. 제일 먼저 온 손님이 받을 것.</summary>
        public static string Title(IList<Order> orders)
        {
            if (orders.Count == 0) return "";
            var line = orders[0].Lines.FirstOrDefault(l => !l.Done);
            return $"{orders[0].Number}번 " + (line == null ? "음료" : line.Recipe.Name);
        }

        /// <summary>화면 왼쪽에 띄우는 만드는 순서.</summary>
        public static List<Row> Checklist(IList<Order> orders, Toast[] boards, GrillItem[] slots, Tap[] taps, Hand hand)
        {
            var rows = new List<Row>();
            if (orders.Count == 0) return rows;
            var first = orders[0];
            var j = Plan(orders, boards, slots).FirstOrDefault(x => x.Order == first);
            if (j == null) { Sip(rows, first, taps, hand); return rows; }
            var toast = j.Toast;
            void Add(string text, bool done, bool working, Ingredient? item = null) => rows.Add(new Row { Text = text, State = done ? RowState.Done : working ? RowState.Working : RowState.Todo, Item = item });
            bool closed = toast != null && toast.Closed, wrapped = toast != null && toast.Wrapped, holding = hand.Kind == HandKind.Toast && Receiver(orders, hand) == first;
            Add("식빵 버터 발라 굽기", toast != null || holding, j.Coming(slots, Ingredient.Bread) > 0, Ingredient.Bread);
            foreach (var kv in j.Need)
                Add(Food.Name(kv.Key) + (kv.Value > 1 ? $" {kv.Value}개" : "") + (Food.IsGrillable(kv.Key) ? " 구워서 올리기" : Food.IsSauce(kv.Key) ? " 뿌리기" : kv.Key == Ingredient.Cabbage ? " 듬뿍 올리기" : " 올리기"),
                    holding || j.Have(kv.Key) >= kv.Value, j.Coming(slots, kv.Key) > 0, kv.Key);
            Add("식빵 덮기", closed || holding, false);
            Add("포장하기", wrapped || holding, hand.Kind == HandKind.Paper);
            Add("손님에게 건네기", false, holding);
            Sip(rows, first, taps, hand);
            return rows;
        }

        static void Sip(List<Row> rows, Order o, Tap[] taps, Hand hand)
        {
            foreach (var d in o.Drinks)
                rows.Add(new Row { Text = Drinks.Name(d.Kind) + (Drinks.IsCan(d.Kind) ? " 꺼내 주기" : " 따라 주기"), Drink = d.Kind, State = d.Done ? RowState.Done : hand.Kind == HandKind.Drink && hand.Pour == d.Kind || taps.Any(t => t.Kind == d.Kind && t.Cup) ? RowState.Working : RowState.Todo });
        }

        /// <summary>문 열기 전과 닫은 뒤의 할 일 목록.</summary>
        public static List<Row> ChoreList(Shift s)
        {
            var rows = new List<Row>();
            if (!s.NextChore.HasValue) return rows;
            int from = s.Stage == Stage.Prep ? 0 : 3;
            for (int i = from; i < from + 3; i++) rows.Add(new Row { Text = Chores.Text((Chore)i), State = i < (int)s.NextChore.Value ? RowState.Done : RowState.Todo });
            return rows;
        }
    }
}
