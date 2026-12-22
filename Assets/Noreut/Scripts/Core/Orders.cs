using System;
using System.Collections.Generic;
using System.Linq;

namespace Noreut.Core
{
    public sealed class Recipe
    {
        public readonly string Name;
        public readonly int Price;
        public readonly int UnlockDay;
        public readonly Ingredient[] Fillings;

        public Recipe(string name, int price, int unlockDay, params Ingredient[] fillings)
        {
            Name = name; Price = price; UnlockDay = unlockDay; Fillings = fillings;
        }

        public static readonly Recipe[] Menu =
        {
            new Recipe("기본 토스트", 3200, 1, Ingredient.Egg, Ingredient.Cabbage, Ingredient.SweetSauce),
            new Recipe("햄치즈 토스트", 3900, 1, Ingredient.Egg, Ingredient.Ham, Ingredient.Cheese, Ingredient.SweetSauce),
            new Recipe("옛날 시장통", 3500, 2, Ingredient.Egg, Ingredient.Cabbage, Ingredient.Ketchup, Ingredient.Sugar),
            new Recipe("해시 에그", 4200, 2, Ingredient.Egg, Ingredient.Hashbrown, Ingredient.French),
            new Recipe("베이컨 브런치", 4600, 3, Ingredient.Egg, Ingredient.Bacon, Ingredient.Cheese, Ingredient.French),
            new Recipe("햄 듬뿍 스페셜", 4500, 3, Ingredient.Egg, Ingredient.Ham, Ingredient.Cheese, Ingredient.Pickle, Ingredient.Cabbage, Ingredient.SweetSauce),
            new Recipe("토마토 모닝", 4300, 4, Ingredient.Egg, Ingredient.Tomato, Ingredient.Cheese, Ingredient.French),
            new Recipe("콘치즈 폭탄", 4400, 4, Ingredient.Egg, Ingredient.Corn, Ingredient.Cheese, Ingredient.SweetSauce),
            new Recipe("불고기 한판", 5200, 5, Ingredient.Egg, Ingredient.Bulgogi, Ingredient.Pickle, Ingredient.Cabbage, Ingredient.SweetSauce),
            new Recipe("치킨 마요", 4900, 6, Ingredient.Chicken, Ingredient.Cabbage, Ingredient.Mayo),
            new Recipe("매콤 불베", 5900, 7, Ingredient.Bulgogi, Ingredient.Bacon, Ingredient.Cheese, Ingredient.Pickle, Ingredient.SpicySauce),
            new Recipe("핫 치킨", 5500, 8, Ingredient.Chicken, Ingredient.Cheese, Ingredient.Cabbage, Ingredient.Mustard, Ingredient.SpicySauce),
            new Recipe("다 때려넣어", 7900, 9, Ingredient.Egg, Ingredient.Ham, Ingredient.Bacon, Ingredient.Cheese, Ingredient.Pickle, Ingredient.Cabbage, Ingredient.Ketchup, Ingredient.French),
        };

        public static Recipe Find(string name) => Menu.First(r => r.Name == name);
        public static List<Recipe> Unlocked(int day) => Menu.Where(r => r.UnlockDay <= day).ToList();

        public static HashSet<Ingredient> IngredientsFor(int day)
        {
            var set = new HashSet<Ingredient> { Ingredient.Bread };
            foreach (var r in Unlocked(day)) foreach (var f in r.Fillings) set.Add(f);
            return set;
        }
    }

    public sealed class OrderLine
    {
        public Recipe Recipe;
        public Ingredient? Without;
        public Ingredient? Extra;
        public bool Done;

        public Dictionary<Ingredient, int> Required()
        {
            var need = new Dictionary<Ingredient, int>();
            foreach (var f in Recipe.Fillings) need[f] = need.TryGetValue(f, out var n) ? n + 1 : 1;
            if (Without.HasValue) need.Remove(Without.Value);
            if (Extra.HasValue) need[Extra.Value] = (need.TryGetValue(Extra.Value, out var m) ? m : 0) + 1;
            return need;
        }
    }

    public sealed class Order
    {
        public int Number;
        public bool Delivery;
        public int CustomerSeed;
        public readonly List<OrderLine> Lines = new List<OrderLine>();
        public readonly List<DrinkLine> Drinks = new List<DrinkLine>();
        public int Regular = -1;     // Regular.All의 순번. 단골이 아니면 -1
        public string Talk;          // 들어오면서 하는 말
        public float MaxPatience;
        public float Patience;
        public float ScoreSum;
        public float PatienceRatio => MaxPatience <= 0 ? 0 : Math.Max(0, Patience / MaxPatience);
        public bool Complete => Lines.All(l => l.Done) && Drinks.All(d => d.Done);
        public bool Wants(Drink k) => Drinks.Any(d => !d.Done && d.Kind == k);
    }

    public struct Verdict
    {
        public float Score;          // 0~100
        public List<string> Notes;
        public int Missing, Extra;
    }

    public static class Judge
    {
        public static Verdict Evaluate(OrderLine line, Toast toast)
        {
            var need = line.Required();
            var v = new Verdict { Notes = new List<string>() };
            var seen = new HashSet<Ingredient>(need.Keys);
            foreach (var l in toast.Layers) if (l.Kind != Ingredient.Bread) seen.Add(l.Kind);
            foreach (var i in seen)
            {
                need.TryGetValue(i, out int want);
                int have = toast.Count(i);
                if (have < want) { v.Missing += want - have; v.Notes.Add(Food.Name(i) + " 빠짐"); }
                else if (have > want) { v.Extra += have - want; v.Notes.Add(Food.Name(i) + (want == 0 ? " 안 시켰음" : " 과함")); }
            }

            var cooked = toast.Layers.Where(l => l.Grilled != null).ToList();
            float quality = cooked.Count == 0 ? 0f : cooked.Average(l => l.Quality);
            if (cooked.Any(l => l.Grilled.IsBurnt)) v.Notes.Add("탔음");
            else if (cooked.Any(l => l.Quality < 0.45f)) v.Notes.Add("덜 익음");
            else if (cooked.Any(l => l.Kind == Ingredient.Bread && !l.Grilled.Buttered)) v.Notes.Add("버터 빠짐");
            else if (quality >= 0.95f) v.Notes.Add("굽기 완벽");

            float score = 45f + 55f * quality - 25f * v.Missing - 16f * v.Extra;
            v.Score = Math.Max(0f, Math.Min(100f, score));
            return v;
        }

        /// <summary>방금 올린 것이 주문과 안 맞으면 알려 준다. 맞으면 null.</summary>
        public static string Slip(IEnumerable<Order> orders, Toast toast, Ingredient added)
        {
            var open = orders.SelectMany(o => o.Lines).Where(l => !l.Done).ToList();
            if (open.Count == 0) return null;
            string Name(Ingredient i) => Food.Name(i);
            if (added != Ingredient.Bread)
            {
                if (open.Any(l => l.Required().TryGetValue(added, out int n) && toast.Count(added) <= n)) return null;
                return open.Any(l => l.Required().ContainsKey(added)) ? "이미 충분히 넣었어요 (" + Name(added) + ")" : "주문에 없는 재료예요 (" + Name(added) + ")";
            }
            if (!toast.Closed) return null;
            var lacks = open.Select(l => l.Required().Where(kv => toast.Count(kv.Key) < kv.Value).Select(kv => kv.Key).ToList()).OrderBy(l => l.Count).First();
            return lacks.Count == 0 ? null : string.Join(", ", lacks.Select(Name)) + " 빠졌어요";
        }

        /// <summary>주문 안에서 이 토스트와 제일 잘 맞는 줄.</summary>
        public static OrderLine BestLine(Order o, Toast t, out Verdict verdict)
        {
            OrderLine best = null;
            verdict = default;
            foreach (var l in o.Lines)
            {
                if (l.Done) continue;
                var v = Evaluate(l, t);
                int wrong = v.Missing + v.Extra;
                int bestWrong = verdict.Missing + verdict.Extra;
                if (best == null || wrong < bestWrong || (wrong == bestWrong && v.Score > verdict.Score)) { best = l; verdict = v; }
            }
            return best;
        }
    }
}
