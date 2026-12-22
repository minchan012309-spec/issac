// 엔진 없이 도는 규칙 테스트. 실행 방법은 README.md 참고.
using System;
using System.Linq;
using Noreut.Core;

static class CoreTests
{
    static int failed, passed; static double slowest; static int skipped; static bool sawDelivery;
    static void Check(bool ok, string what) { if (ok) passed++; else { failed++; Console.WriteLine("FAIL " + what); } }

    static GrillItem Cooked(Ingredient k, bool butter = true)
    {
        var g = new GrillItem(k) { Buttered = butter && k == Ingredient.Bread };
        for (int s = 0; s < 2; s++) { while (g.DownCook < 1f) g.Tick(0.05f, 1f); g.Flip(); }
        return g;
    }

    /// <summary>Coach가 가리키는 곳을 pace초마다 한 번 클릭하는 플레이어.</summary>
    static (bool ok, int clicks, int served, double seconds, double low) Play(Career career, int seed, Difficulty level, double pace)
    {
        bool hard = level == Difficulty.Hard; double wait = pace, time = 0, low = 100; int clicks = 0;
        var s = new Shift(career, seed, false, level); var boards = new Toast[6]; var slots = new GrillItem[8]; var rests = new GrillItem[6]; var hand = new Hand(); var taps = Drinks.MakeTaps(); Toast held = null; Open(s);
        s.Closed += () => { while (s.NextChore.HasValue) s.Do(s.NextChore.Value); };
        while (!s.Finished && time < 600)
        {
            const float dt = .1f; s.Tick(dt); time += dt; wait -= dt;
            foreach (var g in slots) if (g != null) g.Tick(dt, career.Heat, level);
            foreach (var t in taps) t.Tick(dt, career.PourSpeed);
            if (wait > 0 || s.Finished) continue;
            var step = Coach.Next(s.Orders, boards, slots, rests, taps, hand, hard);
            if (step.Kind == StepKind.Wait) { if (!hand.Empty) { if (held != null) boards[Coach.Free(boards)] = held; if (hand.Kind == HandKind.Drink && !Drinks.IsCan(hand.Pour)) taps.First(t => t.Kind == hand.Pour).PutFull(); held = null; hand.Clear(); } continue; }
            wait = pace; clicks++; int i = step.Index;
            switch (step.Kind)
            {
                case StepKind.Source:
                    if (hand.Kind == HandKind.Raw) Check(hand.Item == step.Item && hand.More(), "여러 개 집기"); else hand.TakeSource(step.Item); break;
                case StepKind.Butter: if (hand.Empty) hand.TakeButter(); else hand.Clear(); break;
                case StepKind.Rest: if (hand.Empty) { hand.TakeCooked(rests[i]); rests[i] = null; } else { Check(rests[i] == null, "빈 트레이"); rests[i] = hand.Grilled; hand.Clear(); } break;
                case StepKind.Trash: s.Waste(Food.Cost(hand.Item)); hand.Clear(); break;
                case StepKind.Paper: hand.TakePaper(); break;
                case StepKind.Can: hand.TakeDrink((Drink)i); break;
                case StepKind.Cup: hand.TakeCup(); break;
                case StepKind.Tap: if (hand.Kind == HandKind.Cup) { Check(taps[i].Put(), "빈 꼭지에 놓는다"); hand.Clear(); } else { Check(taps[i].Ready, "다 찬 음료만 집는다"); hand.TakeDrink(taps[i].Kind); taps[i].Take(); } break;
                case StepKind.Slot:
                    if (hand.Kind == HandKind.Raw) { Check(slots[i] == null, "빈 철판"); int n = 0; for (int k = 0; k < slots.Length && n < hand.Count; k++) if (slots[k] == null) { slots[k] = new GrillItem(hand.Item); n++; } hand.Drop(n); }
                    else if (hand.Kind == HandKind.Cooked) { slots[i] = hand.Grilled; hand.Clear(); }
                    else if (hand.Kind == HandKind.Butter) { foreach (var g in slots) if (Coach.NeedsButter(g)) g.Buttered = true; hand.Clear(); }
                    else if (hand.Kind == HandKind.Topping) { if (hand.Item == Ingredient.Corn) slots[i].WithCorn = true; else slots[i].WithCabbage = true; hand.Clear(); }
                    else if (slots[i].IsBurnt) slots[i] = null;
                    else if (Coach.CanFlip(slots[i], hard)) { var kind = slots[i].Kind; foreach (var g in slots) if (g != null && g.Kind == kind && Coach.CanFlip(g, hard)) g.Flip(); }
                    else
                    {
                        Check(Coach.CanLift(slots[i], hard), "다 익은 것만 집는다");
                        hand.TakeCooked(slots[i]); slots[i] = null;
                    }
                    break;
                case StepKind.Board:
                    if (hand.Empty && boards[i].OnlyBread) { hand.TakeCooked(boards[i].Undo().Value.Grilled); boards[i] = null; break; }
                    if (hand.Empty) { held = boards[i]; boards[i] = null; hand.TakeToast(held); break; }
                    if (hand.Kind == HandKind.Paper) { Check(boards[i].Wrap(), "포장"); held = boards[i]; boards[i] = null; hand.TakeToast(held); break; }
                    else { if (boards[i] == null) boards[i] = new Toast(); Check(boards[i].Add(hand.Item, hand.Grilled?.Quality ?? 1, hand.Grilled), "도마에 올리기"); }
                    hand.Clear(); break;
                case StepKind.Serve:
                    var o = Coach.Receiver(s.Orders, hand); if (o != s.Orders[0]) skipped++; var r = hand.Kind == HandKind.Drink ? s.ServeDrink(o, hand.Pour) : s.Serve(o, held); Check(r.Accepted, "건네기"); if (hand.Kind == HandKind.Toast) low = Math.Min(low, r.Verdict.Score); held = null; hand.Clear(); break;
            }
        }
        return (s.Cleared, clicks, s.Guests, time, low);
    }

    static void Open(Shift s) { while (s.Stage == Stage.Prep) Check(s.Do(s.NextChore.Value), "출근 준비"); }
    static void Pour(Shift s, Order o) { foreach (var d in o.Drinks.Where(d => !d.Done).ToList()) Check(s.ServeDrink(o, d.Kind).Accepted, "음료 건네기"); }

    static Toast Make(OrderLine line, bool cabbageInEgg = false)
    {
        var t = new Toast();
        void Grill(Ingredient k, bool cab = false) { var g = Cooked(k); g.WithCabbage = cab; t.Add(k, g.Quality, g); }
        Grill(Ingredient.Bread);
        foreach (var kv in line.Required())
            for (int i = 0; i < kv.Value; i++)
            {
                if (cabbageInEgg && kv.Key == Ingredient.Cabbage) continue;
                if (Food.IsGrillable(kv.Key)) Grill(kv.Key, cabbageInEgg && kv.Key == Ingredient.Egg); else t.Add(kv.Key);
            }
        Grill(Ingredient.Bread);
        t.Wrap();
        return t;
    }

    static int Main()
    {
        foreach (var r in Recipe.Menu)
        {
            var v = Judge.Evaluate(new OrderLine { Recipe = r }, Make(new OrderLine { Recipe = r }));
            Check(v.Score >= 99.9f, r.Name + " 완벽 조리는 100점: " + v.Score);
        }
        var basic = new OrderLine { Recipe = Recipe.Menu[0] };
        Check(Judge.Evaluate(basic, Make(basic, true)).Score >= 99.9f, "양배추 섞은 계란 인정");
        Check(Judge.Evaluate(basic, Make(new OrderLine { Recipe = Recipe.Menu[1] })).Score < 50, "다른 메뉴는 낮은 점수");

        var burnt = new GrillItem(Ingredient.Bread);
        for (int i = 0; i < 400; i++) burnt.Tick(0.05f, 1f);
        Check(burnt.IsBurnt && burnt.Quality < 0.2f, "방치하면 탄다");
        var one = new GrillItem(Ingredient.Ham); one.Tick(3.5f, 1f);
        Check(Food.Grade(one.DownCook) == Doneness.Perfect && Food.Grade(one.UpCook) == Doneness.Raw, "양면 따로 익음");

        var t = new Toast();
        Check(!t.Add(Ingredient.Cheese), "빵 없이 못 쌓음");
        Check(t.Add(Ingredient.Bread) && !t.Add(Ingredient.Bread), "속 없이 못 덮음");
        Check(!t.Wrap(), "덮기 전 포장 불가");

        var c = new Career { money = 12000 };
        Check(c.Buy(Upgrade.Heat) && c.money == 0 && !c.Buy(Upgrade.Heat), "업그레이드 구매");

        // 출근, 영업, 퇴근
        int drinkOnly = 0; var day = new Shift(new Career { day = 2 }, 1, false, Difficulty.Normal);
        for (int i = 0; i < 500; i++) day.Tick(.1f);
        Check(day.Elapsed == 0 && day.Orders.Count == 0, "문을 열기 전에는 손님이 없다");
        Check(!day.Do(Chore.OpenSign) && day.Do(Chore.ClockIn) && day.Do(Chore.FireOn) && day.Do(Chore.OpenSign) && day.Stage == Stage.Open, "출근 순서");
        Check(day.Minutes == 420 && Calendar.Time(420) == "오전 7:00" && Calendar.Time(840) == "오후 2:00" && Calendar.Time(725) == "오후 12:05", "시계");
        Check(Calendar.Text(1) == "3월 2일 월요일" && Calendar.Text(31) == "4월 1일 수요일", "달력");
        while (day.Orders.Count == 0 || day.Orders[0].Lines.Count == 0) { day.Tick(.1f); if (day.Orders.Count > 0 && day.Orders[0].Lines.Count == 0) { Pour(day, day.Orders[0]); drinkOnly++; } }
        var guest = day.Orders[0]; if (guest.Drinks.Count == 0) guest.Drinks.Add(new DrinkLine { Kind = Drink.Cola });
        Check(guest.Drinks.Count == 1 && !day.ServeDrink(guest, Drink.Grain).Accepted, "안 시킨 음료는 안 받는다");
        Check(!day.Serve(guest, Make(guest.Lines[0])).OrderComplete && day.Orders.Count == 1, "음료까지 줘야 끝난다");
        Check(day.ServeDrink(guest, guest.Drinks[0].Kind).OrderComplete && day.Guests == 1 + drinkOnly && day.DrinksSold == 1 + drinkOnly, "음료 판매");
        for (int i = 0; i < 3000; i++) day.Tick(.1f);
        Check(day.Stage == Stage.Close && !day.Finished && day.Do(Chore.FireOff) && day.Do(Chore.CloseSign) && day.Do(Chore.ClockOut) && day.Finished, "퇴근 순서");
        var old = new Career { day = 5, levels = new[] { 1, 2, 3, 4 }, visits = null }; old.Repair();
        Check(old.levels.Length == 5 && old.levels[3] == 4 && old.visits.Length == Regular.All.Length, "옛 저장 파일");
        foreach (var g in Regular.All) Check(Recipe.Find(g.Favorite) != null && g.Lines.Length == Regular.MaxHeart + 1, "단골 " + g.Name);
        Check(Enumerable.Range(3, 40).Select(Calendar.Event).Distinct().Count() == 7, "날마다 다른 일");

        var ts = new Shift(new Career(), 3, true); Open(ts);
        for (int i = 0; i < 2000; i++) ts.Tick(0.1f);
        Check(ts.Elapsed == 0 && ts.Orders.Count == 1 && ts.Orders[0].Lines[0].Recipe == Recipe.Menu[0], "튜토리얼은 기다려 준다");
        Check(ts.Serve(ts.Orders[0], Make(ts.Orders[0].Lines[0])).OrderComplete && !ts.Tutorial, "첫 서빙으로 튜토리얼 종료");
        ts.Tick(0.1f); Check(ts.Elapsed > 0, "튜토리얼 뒤 시간이 흐른다");

        // 잘못 올린 재료 빼기와 주문 확인
        {
            var o = new Order(); o.Lines.Add(new OrderLine { Recipe = Recipe.Find("햄치즈 토스트") }); var asks = new[] { o };
            var u = new Toast(); u.Add(Ingredient.Bread, 1, Cooked(Ingredient.Bread));
            Check(Judge.Slip(asks, u, Ingredient.Bread) == null, "첫 식빵은 괜찮다");
            u.Add(Ingredient.Pickle); Check(Judge.Slip(asks, u, Ingredient.Pickle).Contains("주문에 없는"), "없는 재료를 알려 준다");
            Check(u.Undo().Value.Kind == Ingredient.Pickle && u.Layers.Count == 1, "맨 위 빼기");
            u.Add(Ingredient.Cheese); Check(Judge.Slip(asks, u, Ingredient.Cheese) == null, "맞는 재료는 조용하다");
            var egg = Cooked(Ingredient.Egg); egg.WithCabbage = egg.WithCorn = true; u.Add(Ingredient.Egg, 1, egg);
            Check(u.Layers.Count == 5 && u.Undo().Value.Grilled == egg && u.Layers.Count == 2, "섞은 계란은 통째로 빠진다");
            u.Add(Ingredient.Bread, 1, Cooked(Ingredient.Bread)); Check(Judge.Slip(asks, u, Ingredient.Bread).Contains("햄"), "덮을 때 빠진 것을 알려 준다");
            Check(u.Undo().Value.Kind == Ingredient.Bread && !u.Closed, "덮은 빵도 다시 연다");
            u.Undo(); u.Undo(); Check(u.Undo() == null, "빈 토스트"); Check(!Make(o.Lines[0]).Undo().HasValue, "포장하면 못 뺀다");
        }
        // 도마에 식빵 두 장을 따로 놓고 만들어도, 남은 한 장을 집어서 덮는다.
        {
            var o = new Order(); o.Lines.Add(new OrderLine { Recipe = Recipe.Find("햄치즈 토스트") }); var asks = new[] { o };
            var boards = new Toast[6]; var slots = new GrillItem[8]; var rests = new GrillItem[6]; var taps = Drinks.MakeTaps(); var hand = new Hand();
            foreach (int b in new[] { 0, 3 }) { boards[b] = new Toast(); boards[b].Add(Ingredient.Bread, 1, Cooked(Ingredient.Bread)); }
            Check(boards[0].OnlyBread && boards[3].OnlyBread, "빈 식빵 두 장");
            var first = Coach.Next(asks, boards, slots, rests, taps, hand, false);
            Check(first.Kind == StepKind.Source && first.Item != Ingredient.Bread, "식빵을 더 굽게 하지 않는다");
            foreach (var kv in o.Lines[0].Required()) for (int n = 0; n < kv.Value; n++) boards[3].Add(kv.Key, 1, Food.IsGrillable(kv.Key) ? Cooked(kv.Key) : null);
            var step = Coach.Next(asks, boards, slots, rests, taps, hand, false);
            Check(!boards[3].OnlyBread && step.Kind == StepKind.Board && step.Index == 0, "남은 식빵을 집으라고 안내한다");
            hand.TakeCooked(boards[0].Undo().Value.Grilled); boards[0] = null;
            step = Coach.Next(asks, boards, slots, rests, taps, hand, false);
            Check(step.Kind == StepKind.Board && step.Index == 3 && boards[3].Add(hand.Item, 1, hand.Grilled) && boards[3].CanWrap, "집은 식빵으로 덮는다");
        }
        // 쉬움: 오래 걸려도 조급해하지 않고, 목표를 채우면 일찍 닫을 수 있다.
        {
            int closed = 0; var s = new Shift(new Career(), 9); Open(s); s.Closed += () => closed++;
            while (s.Guests < s.Goal)
            {
                Check(!s.CloseEarly(), "목표 전에는 못 닫는다");
                while (s.Orders.Count == 0) s.Tick(.1f);
                for (int i = 0; i < 3000; i++) s.Tick(.1f);
                var o = s.Orders[0]; Check(o.PatienceRatio >= .5f, "쉬움 손님은 느긋하다"); Pour(s, o); if (o.Lines.Count > 0) s.Serve(o, Make(o.Lines[0]));
            }
            Check(s.StarAverage >= 4.5f, "느려도 잘 만들면 별점 4.5"); Check(s.CloseEarly() && closed == 1 && s.Stage == Stage.Close && !s.CloseEarly() && s.Do(Chore.FireOff), "일찍 닫기");
        }

        // 안내는 먼저 온 손님을 끝까지 챙긴 다음에야 다음 손님으로 넘어간다.
        {
            Order Ask(int n, string recipe, params Drink[] cups) { var o = new Order { Number = n, MaxPatience = 100, Patience = n == 1 ? 90 : 10 }; if (recipe != null) o.Lines.Add(new OrderLine { Recipe = Recipe.Find(recipe) }); foreach (var d in cups) o.Drinks.Add(new DrinkLine { Kind = d }); return o; }
            var line = new System.Collections.Generic.List<Order> { Ask(1, "햄치즈 토스트", Drink.Coffee), Ask(2, "기본 토스트") };
            var boards = new Toast[6]; var slots = new GrillItem[8]; var taps = Drinks.MakeTaps(); var hand = new Hand();
            Check(Coach.Title(line).StartsWith("1번 햄치즈") && Coach.Checklist(line, boards, slots, taps, hand).Any(r => r.Item == Ingredient.Ham), "목록은 첫 손님 것");
            line[0].Lines[0].Done = true;
            Check(Coach.Next(line, boards, slots, new GrillItem[6], taps, hand, false).Kind == StepKind.Cup, "첫 손님 음료가 둘째 손님 토스트보다 먼저");
            hand.TakeToast(Make(line[1].Lines[0])); Check(Coach.Receiver(line, hand) == line[1], "토스트는 맞는 주문으로");
            line[0].Lines[0].Done = false; line[0].Drinks.Clear(); hand.Clear();
            for (int b = 0; b < 6; b++) { boards[b] = new Toast(); boards[b].Add(Ingredient.Bread); boards[b].Add(Ingredient.Pickle); }
            for (int i = 0; i < 8; i++) slots[i] = Cooked(Ingredient.Bulgogi);
            Check(Coach.Next(line, boards, slots, new GrillItem[6], taps, hand, false).Kind != StepKind.Wait, "엉뚱한 재료로 꽉 차도 막히지 않는다");
            hand.TakeSource(Ingredient.Bread); while (hand.More()) { } Check(hand.Count == Hand.Max && hand.Name == "식빵 4개", "식빵 여러 장 집기");
            var waste = new Shift(new Career { money = 100 }, 5); waste.Waste(Food.Cost(Ingredient.Egg)); Check(waste.Earned == -300, "버리면 돈이 깎인다"); waste.Settle(); Check(waste.Career.money == 0, "돈은 0원 밑으로 안 내려간다");
        }

        // 쉬움: 한 번 누르는 데 3초씩 걸리는 처음 하는 사람도 매일 3분 안에 클리어해야 한다.
        for (int seed = 0; seed < 15; seed++)
        {
            var career = new Career();
            for (int d = 0; d < 14; d++)
            {
                var s = new Shift(career, seed * 100 + d); Open(s); s.Closed += () => { while (s.NextChore.HasValue) s.Do(s.NextChore.Value); };
                s.OrderArrived += o => Check(!o.Delivery, "쉬움에는 배달이 없다");
                double left = -1, total = 0; int most = 0;
                while (!s.Finished)
                {
                    s.Tick(0.1f); total += 0.1; most = Math.Max(most, s.Orders.Count);
                    if (s.Orders.Count == 0) continue;
                    var line = s.Orders[0].Lines.FirstOrDefault();
                    int clicks = (line == null ? 0 : 6) + 4 * s.Orders[0].Drinks.Count; // 식빵 굽기, 두 장 옮기기, 포장, 건네기, 실수 한 번
                    if (line != null) foreach (var kv in line.Required()) clicks += Food.IsGrillable(kv.Key) ? 2 : 1;
                    if (left < 0) left = clicks * 3.0 + 4;
                    left -= 0.1;
                    if (left > 0) continue;
                    var who = s.Orders[0]; Pour(s, who); if (line != null) s.Serve(who, Make(line)); left = -1;
                }
                Check(s.Cleared && s.Lost == 0, $"쉬움 {d + 1}일차 클리어: {s.Guests}/{s.Goal}, {total:0}초");
                Check(most == 1 && s.Goal == 4, "쉬움은 손님이 한 명씩만 오고 목표는 4명");
                slowest = Math.Max(slowest, total);
                s.Settle();
            }
        }
        Console.WriteLine($"쉬움 최장 {slowest:0}초");
        var easy = new GrillItem(Ingredient.Bread) { Buttered = true };
        for (int i = 0; i < 2000; i++) easy.Tick(0.05f, 1.6f, Difficulty.Easy);
        Check(easy.UpCook == 0 && Food.Grade(easy.DownCook) == Doneness.Perfect, "쉬움: 저절로 뒤집히지 않고 타지도 않는다");
        easy.Flip(); for (int i = 0; i < 2000; i++) easy.Tick(0.05f, 1.6f, Difficulty.Easy);
        Check(easy.Quality >= .99f, "직접 뒤집으면 완벽");

        // 안내대로 한 번씩 클릭해서 정말 깰 수 있는지 실제 조작 순서로 확인한다.
        foreach (var level in new[] { Difficulty.Easy, Difficulty.Normal, Difficulty.Hard })
            foreach (double pace in new[] { .8, 1.2, 1.8, 2.5 })
            {
                int cleared = 0, clicks = 0, serves = 0; double worst = 0, low = 100;
                for (int seed = 0; seed < 6; seed++)
                    for (int d = 0; d < 10; d++)
                    {
                        var p = Play(new Career { day = d + 1 }, seed * 31 + d, level, pace);
                        if (p.ok) cleared++; clicks += p.clicks; serves += p.served; worst = Math.Max(worst, p.seconds); low = Math.Min(low, p.low);
                    }
                Console.WriteLine($"{level} 클릭 {pace}초: 클리어 {cleared}/60, 최장 {worst:0}초, 손님당 {clicks / (double)Math.Max(1, serves):0}클릭, 최저 점수 {low:0}, 손님 {serves / 60.0:0.0}명");
                Check(worst <= 180 || level == Difficulty.Easy && pace > 1, "3분 안에 끝난다");
                if (level == Difficulty.Easy) Check(cleared == 60 && low >= 90, "쉬움은 천천히 해도 깬다");
            }

        // 손이 toastSeconds마다 하나씩 완성하는 알바를 흉내 내 난이도 곡선을 본다.
        foreach (var level in new[] { Difficulty.Normal, Difficulty.Hard })
        foreach (float pace in new[] { 14f, 22f, 32f })
        {
            var career = new Career();
            string log = ""; int cleared = 0;
            for (int d = 0; d < 10; d++)
            {
                var s = new Shift(career, 7 + d, false, level); Open(s); s.Closed += () => { while (s.NextChore.HasValue) s.Do(s.NextChore.Value); }; int deliveries = 0; s.OrderArrived += o => { if (o.Delivery) deliveries++; };
                float work = 0; float guard = 0;
                while (!s.Finished && guard < 1000)
                {
                    s.Tick(0.1f); guard += 0.1f;
                    if (s.Orders.Count == 0) { work = 0; continue; }
                    work += 0.1f;
                    if (work < pace) continue;
                    work = 0;
                    var o = s.Orders.OrderBy(x => x.Patience).First(); Pour(s, o); if (o.Complete) continue;
                    Check(s.Serve(o, Make(o.Lines.First(l => !l.Done))).Accepted, "서빙 접수");
                }
                if (level != Difficulty.Hard) Check(deliveries == 0, "보통에는 배달이 없다"); else sawDelivery |= deliveries > 0;
                Check(guard <= 180, "한 판이 3분 안에 끝난다: " + guard);
                log += $" {s.Guests}/{s.Goal}" + (s.Cleared ? "" : "x"); if (s.Cleared) cleared++;
                s.Settle();
            }
            Check(career.day == 11 && career.money > 0, "정산");
            Console.WriteLine($"{level} {pace}초에 하나, 클리어 {cleared}/10:{log}  돈 {career.money:n0}");
        }
        Check(sawDelivery, "어려움에는 배달이 있다");
        Console.WriteLine($"먼저 온 손님을 건너뛴 횟수 {skipped}");
        Console.WriteLine($"{passed} passed, {failed} failed");
        return failed == 0 ? 0 : 1;
    }
}
