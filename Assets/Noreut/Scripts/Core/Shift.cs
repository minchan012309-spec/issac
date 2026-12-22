using System;
using System.Collections.Generic;
using System.Linq;

namespace Noreut.Core
{
    /// <summary>배달은 어려움에만 있다. 쉬움: 손님이 한 명씩 오고, 타지 않고, 떠나지 않는다. 보통: 태우거나 놓칠 수 있지만 넉넉하다. 어려움: 빨리 타고 주문이 몰린다.</summary>
    public enum Difficulty { Easy, Normal, Hard }

    public enum Upgrade { Heat, Gloves, Patience, Drinks, Decor }

    [Serializable]
    public sealed class Career
    {
        public int day = 1;
        public int money;
        public int bestCombo;
        public int[] levels = new int[Kinds];
        public int[] visits = new int[Regular.All.Length]; // 단골이 다녀간 횟수
        public const int Kinds = 5;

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
        public float PourSpeed => 1f + 0.3f * Level(Upgrade.Drinks);
        public float TipMul => 1f + 0.15f * Level(Upgrade.Decor);

        /// <summary>항목이 늘기 전 저장 파일도 그대로 이어서 쓴다.</summary>
        public void Repair()
        {
            day = Math.Max(1, day);
            if (levels == null) levels = new int[Kinds]; else if (levels.Length != Kinds) Array.Resize(ref levels, Kinds);
            if (visits == null) visits = new int[Regular.All.Length]; else if (visits.Length != Regular.All.Length) Array.Resize(ref visits, Regular.All.Length);
        }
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
        public Drink? Drink;
        public float Stars;
        public bool DirtyHands;
    }

    /// <summary>하루 근무. 주문 생성, 인내심, 콤보, 위생, 출퇴근, 정산을 맡는다.</summary>
    public sealed class Shift
    {
        /// <summary>한 판은 3분을 넘기지 않는다. 쉬움에서 목표를 못 채웠을 때만 늘어난다.</summary>
        public const float MaxSeconds = 165f;
        /// <summary>쉬움은 한 명을 다 챙겨야 다음 손님이 온다.</summary>
        public int MaxOrders => Hard ? 4 : Easy ? 1 : 3;
        /// <summary>쉬움에서 손님이 돌아가고 다음 손님이 올 때까지의 초.</summary>
        public const float EasyBreath = 2f;
        /// <summary>쉬움 손님은 이 아래로는 조급해하지 않는다. 화난 모습도 없고 별점도 덜 깎인다.</summary>
        public const float CalmFloor = .5f;
        /// <summary>더 올 손님이 없는지. 쉬움은 목표를 채울 때까지 계속 온다.</summary>
        public bool NoMoreGuests => TimeLeft < LastCall && !(Easy && !Cleared);
        /// <summary>문 닫기 이만큼 전부터는 새 손님을 받지 않는다.</summary>
        public const float LastCall = 25f;
        public readonly Career Career;
        public readonly int Day;
        public readonly float Duration;
        public readonly List<Order> Orders = new List<Order>();
        public float Elapsed { get; private set; }
        public int Sales { get; private set; }
        public int Tips { get; private set; }
        /// <summary>건넨 토스트 수.</summary>
        public int Served { get; private set; }
        public int DrinksSold { get; private set; }
        /// <summary>주문을 다 받고 돌아간 손님 수.</summary>
        public int Guests { get; private set; }
        /// <summary>버리거나 남긴 재료값. 정산에서 뺀다.</summary>
        public int Wasted { get; private set; }
        public void Waste(int cost) => Wasted += cost;
        public int Earned => Sales + Tips - Wasted;
        public int Bonus { get; private set; }
        public int Lost { get; private set; }
        public int Combo { get; private set; }
        public int BestCombo { get; private set; }
        /// <summary>장갑 청결도 0~1. 날계란·고기를 만지면 떨어지고 장갑을 갈면 회복된다.</summary>
        public float Hygiene { get; private set; } = 1f;
        public float StarAverage => stars.Count == 0 ? 0 : stars.Average();

        public event Action<Order> OrderArrived;
        public event Action<Order> OrderLost;

        readonly List<float> stars = new List<float>();
        readonly Random rng;
        readonly List<Recipe> menu;
        readonly List<Drink> drinks;
        readonly HashSet<int> came = new HashSet<int>();
        float nextOrder = 2f;
        int number;

        public readonly Difficulty Level;
        public bool Easy => Level == Difficulty.Easy;
        public bool Hard => Level == Difficulty.Hard;
        /// <summary>이만큼 손님을 챙기면 그날은 클리어. 문 닫을 때까지 더 받을 수 있다.</summary>
        public readonly int Goal;
        public bool Cleared => Guests >= Goal;

        /// <summary>첫 토스트를 건넬 때까지 시간과 인내심이 멈추는 연습 상태.</summary>
        public bool Tutorial { get; private set; }
        public void EndTutorial() { if (!Tutorial) return; Tutorial = false; nextOrder = 3f; }

        public readonly DayEvent Event;
        public readonly Recipe Special;
        public Stage Stage { get; private set; } = Stage.Prep;
        int chores;
        /// <summary>문 열기 전과 닫은 뒤에 순서대로 할 일.</summary>
        public Chore? NextChore => Stage == Stage.Prep || Stage == Stage.Close ? (Chore)chores : (Chore?)null;
        public event Action Closed;

        /// <summary>목표를 채웠으면 시간이 남아도 마감할 수 있다.</summary>
        public bool CanClose => Stage == Stage.Open && Cleared;
        public bool CloseEarly() { if (!CanClose) return false; Shut(); return true; }
        void Shut() { Stage = Stage.Close; Orders.Clear(); Closed?.Invoke(); }

        public bool Do(Chore c)
        {
            if (NextChore != c) return false;
            chores++;
            if (c == Chore.OpenSign) { Stage = Stage.Open; nextOrder = 1f; }
            if (c == Chore.ClockOut) Stage = Stage.Done;
            return true;
        }

        /// <summary>게임 속 시각(분). 6시 40분에 출근해 7시에 열고, 늦어도 오후 2시에 교대한다.</summary>
        public int Minutes => (Stage == Stage.Prep ? 400 + chores * 7 : 420 + (int)(Math.Min(1f, Elapsed / Duration) * 420f)) + (Stage == Stage.Close ? (chores - 3) * 4 : Stage == Stage.Done ? 12 : 0);

        public Shift(Career career, int seed, bool tutorial = false, Difficulty level = Difficulty.Easy)
        {
            Tutorial = tutorial;
            Career = career;
            Day = career.day;
            Level = level;
            Duration = MaxSeconds;
            Goal = Easy ? 4 : 6 + (Hard ? Math.Min(2, Day / 5) : 0);
            rng = new Random(seed);
            menu = Recipe.Unlocked(Day).Where(r => !Easy || r.Fillings.Length <= 4).ToList();
            Event = Calendar.Event(Day);
            Special = Event == DayEvent.Special ? Calendar.Special(Day) : null;
            drinks = Drinks.Unlocked(Day);
            number = rng.Next(100, 400);
        }

        public float TimeLeft => Math.Max(0, Duration - Elapsed);
        public bool Closing => Elapsed >= Duration;
        public bool Finished => Stage == Stage.Done;
        /// <summary>점심 러시. 영업 시간의 45~70% 구간.</summary>
        public bool Rush => Hard && Day >= 2 && Elapsed > Duration * 0.45f && Elapsed < Duration * 0.7f;

        public void Tick(float dt)
        {
            if (Stage != Stage.Open) return;
            // 쉬움은 시간이 지나도 목표 손님을 다 챙길 때까지 문을 닫지 않는다.
            bool late = Easy && !Cleared;
            if (!late && (Closing || !Tutorial && TimeLeft < LastCall && Orders.Count == 0)) { Shut(); return; }
            if (Tutorial)
            {
                if (Orders.Count == 0) Spawn();
                return;
            }
            Elapsed += dt;
            nextOrder -= dt;
            if ((TimeLeft >= LastCall || late && Guests + Orders.Count < Goal) && Orders.Count < MaxOrders && (nextOrder <= 0 || !Easy && Orders.Count == 0 && nextOrder < Gap() - 3f))
            {
                Spawn();
                nextOrder = Gap();
            }
            for (int i = Orders.Count - 1; i >= 0; i--)
            {
                var o = Orders[i];
                o.Patience = Math.Max(Easy ? o.MaxPatience * CalmFloor : 0, o.Patience - dt);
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
            if (!Hard) return 11f;
            float g = Math.Max(9f, 13f - .4f * Day);
            return Rush ? g * 0.6f : g;
        }

        void Spawn()
        {
            var o = new Order { Number = ++number, CustomerSeed = rng.Next(), Delivery = Hard && Day >= 2 && rng.NextDouble() < 0.35 };
            double roll = rng.NextDouble();
            int count = Day < 2 || !Hard ? 1 : roll < 0.12 + 0.02 * Day ? 2 : 1;
            if (Hard && Day >= 5 && roll < 0.05) count = 3;
            Regular regular = null;
            if (!Tutorial && !o.Delivery && Day >= 2 && rng.NextDouble() < .5)
            {
                var pick = Enumerable.Range(0, Regular.All.Length).Where(k => !came.Contains(k) && Recipe.Find(Regular.All[k].Favorite).UnlockDay <= Day).ToList();
                if (pick.Count > 0) { o.Regular = pick[rng.Next(pick.Count)]; came.Add(o.Regular); regular = Regular.All[o.Regular]; }
            }
            o.Talk = Tutorial ? "기본 토스트 하나 주세요" : regular != null ? regular.Lines[Regular.Heart(Career.visits[o.Regular])] : Regular.Chat(o.CustomerSeed);
            if (!Tutorial && drinks.Count > 0)
            {
                if (regular?.Cup != null && drinks.Contains(regular.Cup.Value)) { if (Event == DayEvent.DrinkSale || rng.NextDouble() < .7) o.Drinks.Add(new DrinkLine { Kind = regular.Cup.Value }); }
                else if (Event == DayEvent.DrinkSale || rng.NextDouble() < (Easy ? .25 : .4)) o.Drinks.Add(new DrinkLine { Kind = drinks[rng.Next(drinks.Count)] });
            }
            // 음료만 사러 오는 손님도 있다.
            if (!Tutorial && drinks.Count > 0 && regular == null && !o.Delivery && rng.NextDouble() < (Easy ? .45 : .3))
            {
                count = 0; o.Talk = Regular.Thirsty(o.CustomerSeed);
                if (o.Drinks.Count == 0) o.Drinks.Add(new DrinkLine { Kind = drinks[rng.Next(drinks.Count)] });
            }
            for (int i = 0; i < count; i++)
            {
                var line = new OrderLine { Recipe = Tutorial ? menu[0] : Special != null && rng.NextDouble() < .5 ? Special : regular != null && i == 0 ? Recipe.Find(regular.Favorite) : menu[rng.Next(menu.Count)] };
                if (Hard && Day >= 3)
                {
                    double m = rng.NextDouble();
                    if (m < 0.12) line.Without = line.Recipe.Fillings[1 + rng.Next(line.Recipe.Fillings.Length - 1)];
                    else if (m < 0.24) line.Extra = line.Recipe.Fillings.FirstOrDefault(f => f == Ingredient.Cheese || f == Ingredient.Ham || f == Ingredient.Bacon || f == Ingredient.Egg);
                    if (line.Extra == Ingredient.Bread) line.Extra = null;
                }
                o.Lines.Add(line);
            }
            float p = (Math.Max(115f, 140f - 3f * Day) + 40f * Math.Max(0, count - 1)) * Career.PatienceMul;
            if (!Hard) p = 140f * Career.PatienceMul;
            if (o.Delivery) p *= 1.25f;
            p += 15f * o.Drinks.Count;
            if (Event == DayEvent.Rain || Event == DayEvent.Weekend) p *= 1.2f;
            o.MaxPatience = o.Patience = p;
            Orders.Add(o);
            OrderArrived?.Invoke(o);
        }

        public void TouchRaw(Ingredient i)
        {
            if (Day < 2 || !Hard) return; // 장갑 관리는 어려움 2일차부터
            if (i == Ingredient.Egg || i == Ingredient.Bacon || i == Ingredient.Bulgogi || i == Ingredient.Chicken)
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
            if (Special != null && r.Line.Recipe == Special) r.Earned += 700;
            Sales += r.Earned;
            Served++;
            EndTutorial();

            Complete(o, ref r);
            return r;
        }

        /// <summary>음료를 건넨다. 시키지 않은 음료는 받지 않는다.</summary>
        public ServeResult ServeDrink(Order o, Drink d)
        {
            var r = new ServeResult { Order = o, Drink = d };
            var line = o == null || !Orders.Contains(o) ? null : o.Drinks.FirstOrDefault(x => !x.Done && x.Kind == d);
            if (line == null) return r;
            line.Done = true; r.Accepted = true;
            r.Earned = Drinks.Price(d); Sales += r.Earned; DrinksSold++;
            Complete(o, ref r);
            return r;
        }

        void Complete(Order o, ref ServeResult r)
        {
            if (o.Complete)
            {
                r.OrderComplete = true; Guests++;
                float avg = o.Lines.Count == 0 ? 100f : o.ScoreSum / o.Lines.Count;
                if (avg >= 75f)
                {
                    float tip = o.PatienceRatio * 12f * Math.Max(.4f, o.Lines.Count) + (o.Regular >= 0 ? 4 * Regular.Heart(Career.visits[o.Regular]) : 0);
                    if (Event == DayEvent.Rain) tip *= 1.5f; else if (Event == DayEvent.Payday) tip *= 2f;
                    r.Tip = (int)(tip * Career.TipMul) * 100;
                }
                if (o.Regular >= 0) Career.visits[o.Regular]++;
                Tips += r.Tip;
                r.Stars = Math.Max(1f, Math.Min(5f, 1f + avg / 100f * 3.4f + o.PatienceRatio * 0.9f));
                stars.Add(r.Stars);
                Orders.Remove(o);
                if (Easy) nextOrder = EasyBreath;
            }
        }

        /// <summary>하루를 마감하고 커리어에 반영한다.</summary>
        public void Settle()
        {
            if (Event == DayEvent.Boss && StarAverage >= 4.5f) Bonus = 8000;
            Career.money = Math.Max(0, Career.money + Earned + Bonus);
            Career.bestCombo = Math.Max(Career.bestCombo, BestCombo);
            Career.day = Day + 1;
        }
    }
}
