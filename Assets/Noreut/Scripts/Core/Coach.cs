using System;
using System.Collections.Generic;
using System.Linq;

namespace Noreut.Core
{
    public enum HandKind { Empty, Raw, Cooked, Topping, Paper, Toast, Cup, Drink }

    /// <summary>지금 손에 든 것 하나. 클릭하면 집고, 다시 클릭하면 놓는다.</summary>
    public sealed class Hand
    {
        public HandKind Kind { get; private set; }
        public Ingredient Item { get; private set; }
        public GrillItem Grilled { get; private set; }
        public bool Empty => Kind == HandKind.Empty;

        public void Clear() { Kind = HandKind.Empty; Grilled = null; }
        public void TakeSource(Ingredient i) { Kind = Food.IsGrillable(i) ? HandKind.Raw : HandKind.Topping; Item = i; Grilled = null; }
        public void TakeCooked(GrillItem g) { Kind = HandKind.Cooked; Item = g.Kind; Grilled = g; }
        public void TakePaper() { Kind = HandKind.Paper; Grilled = null; }
        public Drink Pour { get; private set; }
        public void TakeCup() { Kind = HandKind.Cup; Grilled = null; }
        public void TakeDrink(Drink d) { Kind = HandKind.Drink; Pour = d; Grilled = null; }
        public void TakeToast() { Kind = HandKind.Toast; Grilled = null; }
        public string Name => Kind == HandKind.Paper ? "포장지" : Kind == HandKind.Toast ? "토스트" : Kind == HandKind.Cup ? "빈 컵" : Kind == HandKind.Drink ? Drinks.Name(Pour) : (Kind == HandKind.Cooked ? "구운 " : "") + Food.Name(Item);
    }

    public enum StepKind { Wait, Source, Slot, Board, Paper, Serve, Cup, Can, Tap }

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

    /// <summary>주문을 보고 다음 할 일, 만드는 순서, 틀린 재료를 판단한다. 화면과 테스트가 같이 쓴다.</summary>
    public static class Coach
    {
        /// <summary>이 면은 뒤집거나 옮겨도 될 만큼 익었는지.</summary>
        public static bool Ready(float cook, bool hard) => Food.Grade(cook) >= (hard ? Doneness.Good : Doneness.Perfect);
        public static bool CanFlip(GrillItem g, bool hard) => Ready(g.DownCook, hard) && !Ready(g.UpCook, hard);
        public static bool CanLift(GrillItem g, bool hard) => Ready(g.DownCook, hard) && Ready(g.UpCook, hard);

        public static OrderLine Current(IEnumerable<Order> orders) => orders.OrderBy(o => o.Patience).SelectMany(o => o.Lines).FirstOrDefault(l => !l.Done);
        /// <summary>손에 든 것을 받을 손님. 급한 순서.</summary>
        public static Order Receiver(IEnumerable<Order> orders, Hand hand) => orders.OrderBy(o => o.Patience).FirstOrDefault(o => hand.Kind == HandKind.Drink ? o.Wants(hand.Pour) : o.Lines.Any(l => !l.Done));
        static IEnumerable<Drink> Thirst(IEnumerable<Order> orders) => orders.OrderBy(o => o.Patience).SelectMany(o => o.Drinks).Where(d => !d.Done).Select(d => d.Kind);

        /// <summary>지금 이 음료(컵이면 null)를 집으면 안 되는 이유.</summary>
        public static string WhyNotPour(IEnumerable<Order> orders, Tap[] taps, Drink? d)
        {
            var want = Thirst(orders).ToList();
            if (d.HasValue) return want.Contains(d.Value) ? null : "주문한 손님이 없어요";
            return want.Any(k => !Drinks.IsCan(k) && !taps.First(t => t.Kind == k).Cup) ? null : "컵에 따를 음료 주문이 없어요";
        }

        static Step? Pour(IEnumerable<Order> orders, Tap[] taps)
        {
            foreach (var k in Thirst(orders))
            {
                if (Drinks.IsCan(k)) return new Step(StepKind.Can, Drinks.Name(k) + " 집기", (int)k);
                int i = Array.FindIndex(taps, t => t.Kind == k);
                if (taps[i].Ready) return new Step(StepKind.Tap, Drinks.Name(k) + " 집기", i);
                if (!taps[i].Cup) return new Step(StepKind.Cup, Drinks.Name(k) + " 담을 컵 집기");
            }
            return null;
        }
        public static int Open(Toast[] boards) => Array.FindIndex(boards, b => b != null && !b.Closed);
        public static int Free(Toast[] boards) => Array.FindIndex(boards, b => b == null);

        static int OnGrill(GrillItem[] slots, Ingredient k) => slots.Count(s => s != null && s.Kind == k);
        /// <summary>계란에 섞어 굽는 양배추까지 센다.</summary>
        static int Coming(GrillItem[] slots, Ingredient k) => k == Ingredient.Cabbage ? slots.Count(s => s != null && s.WithCabbage) : OnGrill(slots, k);

        static List<string> Missing(OrderLine line, Toast t) => line.Required().Where(kv => t.Count(kv.Key) < kv.Value).Select(kv => Food.Name(kv.Key)).ToList();

        /// <summary>지금 이 재료를 집으면 안 되는 이유. 집어도 되면 null.</summary>
        public static string WhyNotTake(IList<Order> orders, Toast[] boards, GrillItem[] slots, Ingredient i)
        {
            var line = Current(orders);
            if (line == null) return "손님이 오면 시작해요";
            if (Food.IsGrillable(i))
            {
                int need = 0;
                foreach (var l in orders.SelectMany(o => o.Lines).Where(l => !l.Done)) need += i == Ingredient.Bread ? 2 : l.Required().TryGetValue(i, out var n) ? n : 0;
                if (need == 0) return "이 주문에는 안 들어가요";
                return OnGrill(slots, i) + boards.Sum(b => b == null ? 0 : b.Count(i)) >= need ? "지금은 충분해요" : null;
            }
            if (!line.Required().TryGetValue(i, out int want)) return "이 주문에는 안 들어가요";
            int open = Open(boards);
            if (open < 0) return i == Ingredient.Cabbage && slots.Any(CanMix) ? null : "구운 식빵부터 도마에 깔아요";
            return boards[open].Count(i) + Coming(slots, i) >= want ? "지금은 충분해요" : null;
        }

        /// <summary>구운 재료를 도마로 옮기면 안 되는 이유. 옮겨도 되면 null.</summary>
        public static string WhyNotLift(IList<Order> orders, Toast[] boards, Ingredient i)
        {
            var line = Current(orders);
            if (line == null) return null;
            int open = Open(boards);
            if (open < 0) return i == Ingredient.Bread ? null : "구운 식빵부터 도마에 깔아요";
            if (i != Ingredient.Bread) return boards[open].Count(i) >= (line.Required().TryGetValue(i, out int n) ? n : 0) ? "이 토스트에는 충분해요" : null;
            var missing = Missing(line, boards[open]);
            return missing.Count == 0 ? null : "덮기 전에 넣을 것: " + string.Join(", ", missing);
        }

        /// <summary>아직 안 익은 계란에는 양배추를 섞을 수 있다.</summary>
        public static bool CanMix(GrillItem g) => g != null && g.Kind == Ingredient.Egg && !g.WithCabbage && Food.Grade(g.UpCook) == Doneness.Raw;

        public static Step Next(IList<Order> orders, Toast[] boards, GrillItem[] slots, Tap[] taps, Hand hand, bool hard)
        {
            int open = Open(boards), free = Free(boards), slot = Array.FindIndex(slots, s => s == null);
            const string back = " (우클릭: 되돌리기)";
            switch (hand.Kind)
            {
                case HandKind.Raw: return slot < 0 ? new Step(StepKind.Wait, "철판이 꽉 찼어요" + back) : new Step(StepKind.Slot, "철판을 클릭해서 올리기", slot);
                case HandKind.Cooked:
                    int to = open >= 0 ? open : hand.Item == Ingredient.Bread ? free : -1;
                    return to < 0 ? new Step(StepKind.Wait, "놓을 도마가 없어요" + back) : new Step(StepKind.Board, "도마를 클릭해서 올리기", to);
                case HandKind.Topping:
                    if (open >= 0) return new Step(StepKind.Board, Food.IsSauce(hand.Item) ? "토스트를 클릭해서 뿌리기" : "토스트를 클릭해서 올리기", open);
                    int egg = hand.Item == Ingredient.Cabbage ? Array.FindIndex(slots, CanMix) : -1;
                    return egg >= 0 ? new Step(StepKind.Slot, "계란을 클릭해서 섞기", egg) : new Step(StepKind.Wait, "구운 식빵부터 깔아야 해요" + back);
                case HandKind.Paper:
                    int wrap = Array.FindIndex(boards, b => b != null && b.CanWrap);
                    return wrap < 0 ? new Step(StepKind.Wait, "포장할 토스트가 없어요" + back) : new Step(StepKind.Board, "토스트를 클릭해서 감싸기", wrap);
                case HandKind.Cup:
                    foreach (var k in Thirst(orders)) { int t = Array.FindIndex(taps, x => x.Kind == k && !x.Cup); if (t >= 0) return new Step(StepKind.Tap, Drinks.Name(k) + " 꼭지에 컵 놓기", t); }
                    return new Step(StepKind.Wait, "컵에 따를 음료 주문이 없어요" + back);
                case HandKind.Drink: return Receiver(orders, hand) == null ? new Step(StepKind.Wait, "이 음료를 시킨 손님이 없어요" + back) : new Step(StepKind.Serve, "손님에게 " + Drinks.Name(hand.Pour) + " 건네기");
                case HandKind.Toast: return Receiver(orders, hand) == null ? new Step(StepKind.Wait, "받을 손님이 없어요" + back) : new Step(StepKind.Serve, "손님을 클릭해서 건네기");
            }
            var line = Current(orders);
            for (int i = 0; i < slots.Length; i++)
            {
                if (slots[i] == null) continue;
                if (slots[i].IsBurnt) return new Step(StepKind.Slot, "탔어요! 클릭해서 버리기", i);
                if (Food.Grade(slots[i].DownCook) >= Doneness.Perfect && CanFlip(slots[i], hard)) return new Step(StepKind.Slot, Food.Name(slots[i].Kind) + " 클릭해서 뒤집기", i);
            }
            int done = Array.FindIndex(boards, b => b != null && b.Wrapped);
            if (done >= 0) return new Step(StepKind.Board, "완성! 토스트 집기", done);
            if (boards.Any(b => b != null && b.CanWrap)) return new Step(StepKind.Paper, "포장지 집기");

            if (line == null) return Pour(orders, taps) ?? new Step(StepKind.Wait, orders.Count == 0 ? "손님을 기다리는 중" : "음료가 차는 중");
            var need = line.Required();
            var toast = open >= 0 ? boards[open] : null;
            int Have(Ingredient k) => toast == null ? 0 : toast.Count(k);
            int Cooked(Ingredient k) => Array.FindIndex(slots, s => s != null && s.Kind == k && CanLift(s, hard) && Food.Grade(s.DownCook) >= Doneness.Perfect);
            if (toast == null && Cooked(Ingredient.Bread) >= 0) return new Step(StepKind.Slot, "다 구운 식빵 집기", Cooked(Ingredient.Bread));
            int bread = Have(Ingredient.Bread) + OnGrill(slots, Ingredient.Bread);
            if (bread < 2 && slot >= 0) return new Step(StepKind.Source, bread == 0 ? "식빵 집기" : "식빵 한 장 더 집기", 0, Ingredient.Bread);
            foreach (var kv in need)
                if (Food.IsGrillable(kv.Key) && slot >= 0 && Have(kv.Key) + OnGrill(slots, kv.Key) < kv.Value) return new Step(StepKind.Source, Food.Name(kv.Key) + " 집기", 0, kv.Key);
            if (toast != null)
            {
                bool all = true;
                foreach (var kv in need)
                {
                    if (Have(kv.Key) >= kv.Value) continue;
                    if (Food.IsGrillable(kv.Key))
                    {
                        all = false;
                        if (Cooked(kv.Key) >= 0) return new Step(StepKind.Slot, "다 익은 " + Food.Name(kv.Key) + " 집기", Cooked(kv.Key));
                    }
                    else if (Have(kv.Key) + Coming(slots, kv.Key) >= kv.Value) all = false;
                    else return new Step(StepKind.Source, Food.Name(kv.Key) + " 집기", 0, kv.Key);
                }
                if (all && Cooked(Ingredient.Bread) >= 0) return new Step(StepKind.Slot, "마지막! 구운 식빵 집기", Cooked(Ingredient.Bread));
            }
            // 굽는 동안 음료를 준비한다.
            return Pour(orders, taps) ?? new Step(StepKind.Wait, "익는 중... 고리가 초록색으로 다 차면 뒤집어요");
        }

        /// <summary>화면 왼쪽에 띄우는 만드는 순서.</summary>
        public static List<Row> Checklist(IList<Order> orders, Toast[] boards, GrillItem[] slots, Tap[] taps, Hand hand)
        {
            var rows = new List<Row>();
            var first = orders.OrderBy(o => o.Patience).FirstOrDefault();
            if (first == null) return rows;
            var line = first.Lines.FirstOrDefault(l => !l.Done);
            if (line == null) { Sip(rows, first, taps, hand); return rows; }
            var toast = boards.FirstOrDefault(b => b != null && b.Closed) ?? boards.FirstOrDefault(b => b != null);
            void Add(string text, bool done, bool working, Ingredient? item = null) => rows.Add(new Row { Text = text, State = done ? RowState.Done : working ? RowState.Working : RowState.Todo, Item = item });
            bool closed = toast != null && toast.Closed, wrapped = toast != null && toast.Wrapped, holding = hand.Kind == HandKind.Toast;
            Add("식빵 구워서 깔기", toast != null || holding, OnGrill(slots, Ingredient.Bread) > 0, Ingredient.Bread);
            foreach (var kv in line.Required())
                Add(Food.Name(kv.Key) + (kv.Value > 1 ? $" {kv.Value}개" : "") + (Food.IsGrillable(kv.Key) ? " 구워서 올리기" : Food.IsSauce(kv.Key) ? " 뿌리기" : " 올리기"),
                    holding || toast != null && toast.Count(kv.Key) >= kv.Value, Coming(slots, kv.Key) > 0, kv.Key);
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
