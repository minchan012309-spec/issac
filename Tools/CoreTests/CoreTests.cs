// 엔진 없이 도는 규칙 테스트. 실행 방법은 README.md 참고.
using System;
using System.Linq;
using Noreut.Core;

static class CoreTests
{
    static int failed, passed; static double slowest; static bool sawDelivery;
    static void Check(bool ok, string what) { if (ok) passed++; else { failed++; Console.WriteLine("FAIL " + what); } }

    static GrillItem Cooked(Ingredient k, bool butter = true)
    {
        var g = new GrillItem(k) { Buttered = butter && k == Ingredient.Bread };
        for (int s = 0; s < 2; s++) { while (g.DownCook < 1f) g.Tick(0.05f, 1f); g.Flip(); }
        return g;
    }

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

        var ts = new Shift(new Career(), 3, true);
        for (int i = 0; i < 2000; i++) ts.Tick(0.1f);
        Check(ts.Elapsed == 0 && ts.Orders.Count == 1 && ts.Orders[0].Lines[0].Recipe == Recipe.Menu[0], "튜토리얼은 기다려 준다");
        Check(ts.Serve(ts.Orders[0], Make(ts.Orders[0].Lines[0])).OrderComplete && !ts.Tutorial, "첫 서빙으로 튜토리얼 종료");
        ts.Tick(0.1f); Check(ts.Elapsed > 0, "튜토리얼 뒤 시간이 흐른다");

        // 쉬움: 한 번 누르는 데 3초씩 걸리는 처음 하는 사람도 매일 3분 안에 클리어해야 한다.
        for (int seed = 0; seed < 40; seed++)
        {
            var career = new Career();
            for (int d = 0; d < 14; d++)
            {
                var s = new Shift(career, seed * 100 + d);
                s.OrderArrived += o => Check(!o.Delivery, "쉬움에는 배달이 없다");
                double left = -1, total = 0;
                while (!s.Finished)
                {
                    s.Tick(0.1f); total += 0.1;
                    if (s.Orders.Count == 0) continue;
                    var line = s.Orders[0].Lines[0];
                    int clicks = 6; // 식빵 굽기, 두 장 옮기기, 포장, 건네기, 실수 한 번
                    foreach (var kv in line.Required()) clicks += Food.IsGrillable(kv.Key) ? 2 : 1;
                    if (left < 0) left = clicks * 3.0 + 4;
                    left -= 0.1;
                    if (left > 0) continue;
                    s.Serve(s.Orders[0], Make(line)); left = -1;
                }
                Check(s.Cleared && s.Lost == 0 && total <= 180, $"쉬움 {d + 1}일차 클리어: {s.Served}/{s.Goal}, {total:0}초");
                slowest = Math.Max(slowest, total);
                s.Settle();
            }
        }
        Console.WriteLine($"쉬움 최장 {slowest:0}초");
        var easy = new GrillItem(Ingredient.Bread) { Buttered = true };
        int flips = 0; for (int i = 0; i < 2000; i++) if (easy.TickAuto(0.05f, 1.6f, false)) flips++;
        Check(flips == 1 && easy.Quality >= .99f, "쉬움는 한 번 뒤집히고 타지 않는다");

        // 손이 toastSeconds마다 하나씩 완성하는 알바를 흉내 내 난이도 곡선을 본다.
        foreach (var level in new[] { Difficulty.Normal, Difficulty.Hard })
        foreach (float pace in new[] { 14f, 22f, 32f })
        {
            var career = new Career();
            string log = ""; int cleared = 0;
            for (int d = 0; d < 10; d++)
            {
                var s = new Shift(career, 7 + d, false, level); int deliveries = 0; s.OrderArrived += o => { if (o.Delivery) deliveries++; };
                float work = 0; float guard = 0;
                while (!s.Finished && guard < 1000)
                {
                    s.Tick(0.1f); guard += 0.1f;
                    if (s.Orders.Count == 0) { work = 0; continue; }
                    work += 0.1f;
                    if (work < pace) continue;
                    work = 0;
                    var o = s.Orders.OrderBy(x => x.Patience).First();
                    Check(s.Serve(o, Make(o.Lines.First(l => !l.Done))).Accepted, "서빙 접수");
                }
                if (level != Difficulty.Hard) Check(deliveries == 0, "보통에는 배달이 없다"); else sawDelivery |= deliveries > 0;
                Check(guard <= 180, "한 판이 3분 안에 끝난다: " + guard);
                log += $" {s.Served}/{s.Goal}" + (s.Cleared ? "" : "x"); if (s.Cleared) cleared++;
                s.Settle();
            }
            Check(career.day == 11 && career.money > 0 && career.views > 0, "정산");
            Console.WriteLine($"{level} {pace}초에 하나, 클리어 {cleared}/10:{log}  돈 {career.money:n0} 조회수 {career.views:n0}");
        }
        Check(sawDelivery, "어려움에는 배달이 있다");
        Console.WriteLine($"{passed} passed, {failed} failed");
        return failed == 0 ? 0 : 1;
    }
}
