using System;
using System.Collections.Generic;
using System.Linq;

namespace Noreut.Core
{
    /// <summary>배달은 어려움에만 있다. 쉬움: 타지 않고 손님이 떠나지 않는다. 보통: 태우거나 놓칠 수 있지만 넉넉하다. 어려움: 직접 뒤집고 주문이 몰린다.</summary>
    public enum Difficulty { Easy, Normal, Hard }

    public enum Upgrade { Heat, Gloves, Patience, Camera }

    [Serializable]
    public sealed class Career
    {
        public int day = 1;
        public int money;
        public long views;
        public int bestCombo;
        public int[] levels = new int[4];

        public const int MaxLevel = 4;
        public int Level(Upgrade u) => levels[(int)u];
        public int Cost(Upgrade u) => 12000 + 14000 * Level(u) * (Level(u) + 1) / 2 + 3000 * (int)u;

        public bool Buy(Upgrade u)
        {
            if (Level(u) >= MaxLevel || money < Cost(u)) return false;
            money -= Cost(u);
            levels[(int)u]++;
            return true;
        }

        public float Heat => 1f + 0.15f * Level(Upgrade.Heat);
        public float HandSpeed => 1f + 0.15f * Level(Upgrade.Gloves);
        public float PatienceMul => 1f + 0.12f * Level(Upgrade.Patience);
        public float ViewMul => 1f + 0.5f * Level(Upgrade.Camera);
        public long Subscribers => views / 90;
    }

    public struct ServeResult
    {
        public bool Accepted;
        public Order Order;
        public OrderLine Line;
        public Verdict Verdict;
        public bool OrderComplete;
        public int Earned;
        public int Tip;
        public long Views;
        public float Stars;
        public bool DirtyHands;
    }

    /// <summary>하루 근무. 주문 생성, 인내심, 콤보, 위생, 정산을 맡는다.</summary>
    public sealed class Shift
    {
        /// <summary>한 판은 3분을 넘기지 않는다.</summary>
        public const float MaxSeconds = 175f;
        public int MaxOrders => Hard ? 5 : 2;
        public readonly Career Career;
        public readonly int Day;
        public readonly float Duration;
        public readonly List<Order> Orders = new List<Order>();
        public float Elapsed { get; private set; }
        public int Sales { get; private set; }
        public int Tips { get; private set; }
        public int Served { get; private set; }
        public int Lost { get; private set; }
        public int Combo { get; private set; }
        public int BestCombo { get; private set; }
        public long Views { get; private set; }
        /// <summary>장갑 청결도 0~1. 날계란·고기를 만지면 떨어지고 장갑을 갈면 회복된다.</summary>
        public float Hygiene { get; private set; } = 1f;
        public float StarAverage => stars.Count == 0 ? 0 : stars.Average();

        public event Action<Order> OrderArrived;
        public event Action<Order> OrderLost;

        readonly List<float> stars = new List<float>();
        readonly Random rng;
        readonly List<Recipe> menu;
        float nextOrder = 2f;
        int number;

        public readonly Difficulty Level;
        public bool Easy => Level == Difficulty.Easy;
        public bool Hard => Level == Difficulty.Hard;
        /// <summary>이만큼 건네면 그날은 클리어.</summary>
        public readonly int Goal;
        public bool Cleared => Served >= Goal;
        int spawned;

        /// <summary>첫 토스트를 건넬 때까지 시간과 인내심이 멈추는 연습 상태.</summary>
        public bool Tutorial { get; private set; }
        public void EndTutorial() { if (!Tutorial) return; Tutorial = false; nextOrder = 3f; }

        public Shift(Career career, int seed, bool tutorial = false, Difficulty level = Difficulty.Easy)
        {
            Tutorial = tutorial;
            Career = career;
            Day = career.day;
            Level = level;
            Duration = MaxSeconds;
            Goal = Hard ? Math.Min(9, 3 + Day) : Day == 1 ? 2 : Easy ? 3 : Math.Min(5, 2 + Day / 2);
            rng = new Random(seed);
            menu = Recipe.Unlocked(Day);
            number = rng.Next(100, 400);
        }

        public float TimeLeft => Math.Max(0, Duration - Elapsed);
        public bool Closing => Elapsed >= Duration;
        public bool Finished => Cleared || Closing;
        /// <summary>점심 러시. 영업 시간의 45~70% 구간.</summary>
        public bool Rush => Hard && Day >= 2 && Elapsed > Duration * 0.45f && Elapsed < Duration * 0.7f;

        public void Tick(float dt)
        {
            if (Tutorial)
            {
                if (Orders.Count == 0) Spawn();
                return;
            }
            Elapsed += dt;
            nextOrder -= dt;
            if (!Closing && Orders.Count < MaxOrders && (!Easy || spawned < Goal) && (nextOrder <= 0 || Orders.Count == 0 && nextOrder < Gap() - 5f))
            {
                Spawn();
                nextOrder = Gap();
            }
            for (int i = Orders.Count - 1; i >= 0; i--)
            {
                var o = Orders[i];
                o.Patience = Math.Max(0, o.Patience - dt);
                if (o.Patience > 0 || Easy) continue;
                Orders.RemoveAt(i);
                Lost++;
                Combo = 0;
                stars.Add(1f);
                OrderLost?.Invoke(o);
            }
        }

        float Gap()
        {
            if (!Hard) return 24f;
            float g = Math.Max(10f, 21f - 1.2f * Day);
            return Rush ? g * 0.6f : g;
        }

        void Spawn()
        {
            spawned++;
            var o = new Order { Number = ++number, CustomerSeed = rng.Next(), Delivery = Hard && Day >= 2 && rng.NextDouble() < 0.35 };
            double roll = rng.NextDouble();
            int count = Day < 2 || !Hard ? 1 : roll < 0.12 + 0.02 * Day ? 2 : 1;
            if (Hard && Day >= 5 && roll < 0.08) count = 3;
            for (int i = 0; i < count; i++)
            {
                var line = new OrderLine { Recipe = Tutorial ? menu[0] : menu[rng.Next(menu.Count)] };
                if (Hard && Day >= 3)
                {
                    double m = rng.NextDouble();
                    if (m < 0.12) line.Without = line.Recipe.Fillings[1 + rng.Next(line.Recipe.Fillings.Length - 1)];
                    else if (m < 0.24) line.Extra = line.Recipe.Fillings.FirstOrDefault(f => f == Ingredient.Cheese || f == Ingredient.Ham || f == Ingredient.Bacon || f == Ingredient.Egg);
                    if (line.Extra == Ingredient.Bread) line.Extra = null;
                }
                o.Lines.Add(line);
            }
            float p = (Math.Max(46f, 76f - 2.5f * Day) + 26f * (count - 1)) * Career.PatienceMul;
            if (!Hard) p = 100f * Career.PatienceMul;
            if (o.Delivery) p *= 1.25f;
            o.MaxPatience = o.Patience = p;
            Orders.Add(o);
            OrderArrived?.Invoke(o);
        }

        public void TouchRaw(Ingredient i)
        {
            if (Day < 2 || !Hard) return; // 장갑 관리는 어려움 2일차부터
            if (i == Ingredient.Egg || i == Ingredient.Bacon || i == Ingredient.Bulgogi)
                Hygiene = Math.Max(0, Hygiene - 0.09f);
        }

        public void ChangeGloves() => Hygiene = 1f;

        public ServeResult Serve(Order o, Toast t)
        {
            var r = new ServeResult { Order = o };
            if (o == null || !Orders.Contains(o) || !t.Wrapped) return r;
            r.Line = Judge.BestLine(o, t, out r.Verdict);
            if (r.Line == null) return r;
            r.Accepted = true;
            r.Line.Done = true;
            r.DirtyHands = Hygiene < 0.35f;
            float score = r.Verdict.Score;
            if (r.DirtyHands) score = Math.Max(0, score - 20f);
            o.ScoreSum += score;

            bool good = score >= 75f;
            Combo = good ? Combo + 1 : 0;
            BestCombo = Math.Max(BestCombo, Combo);
            r.Earned = (int)Math.Round(r.Line.Recipe.Price * (score >= 40f ? 1f : 0.5f) / 100f) * 100;
            if (r.Line.Extra.HasValue) r.Earned += 700;
            r.Views = (long)(score * score * 1.2f * (1f + 0.35f * Math.Min(Combo, 20)) * Career.ViewMul);
            Sales += r.Earned;
            Views += r.Views;
            Served++;
            EndTutorial();

            if (o.Complete)
            {
                r.OrderComplete = true;
                float avg = o.ScoreSum / o.Lines.Count;
                if (avg >= 75f) r.Tip = (int)(o.PatienceRatio * 12f * o.Lines.Count) * 100;
                Tips += r.Tip;
                r.Stars = Math.Max(1f, Math.Min(5f, 1f + avg / 100f * 3.4f + o.PatienceRatio * 0.9f));
                stars.Add(r.Stars);
                Orders.Remove(o);
            }
            return r;
        }

        /// <summary>하루를 마감하고 커리어에 반영한다.</summary>
        public void Settle()
        {
            Career.money += Sales + Tips;
            Career.views += Views;
            Career.bestCombo = Math.Max(Career.bestCombo, BestCombo);
            Career.day = Day + 1;
        }
    }
}
