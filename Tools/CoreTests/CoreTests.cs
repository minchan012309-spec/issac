// 엔진 없이 도는 규칙 테스트. 실행 방법은 README.md 참고.
using System;
using System.Linq;
using Noreut.Core;

static class CoreTests
{
    static int failed, passed;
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
        var one = new GrillItem(Ingredient.Ham); one.Tick(5f, 1f);
        Check(Food.Grade(one.DownCook) == Doneness.Perfect && Food.Grade(one.UpCook) == Doneness.Raw, "양면 따로 익음");

        var t = new Toast();
        Check(!t.Add(Ingredient.Cheese), "빵 없이 못 쌓음");
        Check(t.Add(Ingredient.Bread) && !t.Add(Ingredient.Bread), "속 없이 못 덮음");
        Check(!t.Wrap(), "덮기 전 포장 불가");

        var c = new Career { money = 12000 };
        Check(c.Buy(Upgrade.Heat) && c.money == 0 && !c.Buy(Upgrade.Heat), "업그레이드 구매");

        // 손이 toastSeconds마다 하나씩 완성하는 알바를 흉내 내 난이도 곡선을 본다.
        foreach (float pace in new[] { 14f, 22f, 32f })
        {
            var career = new Career();
            string log = "";
            for (int d = 0; d < 10; d++)
            {
                var s = new Shift(career, 7 + d);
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
                Check(guard < 1000, "하루가 끝난다");
                log += $" {s.Served}/{s.Lost}";
                s.Settle();
            }
            Check(career.day == 11 && career.money > 0 && career.views > 0, "정산");
            Console.WriteLine($"pace {pace}s 일차별 완성/이탈:{log}  돈 {career.money:n0} 조회수 {career.views:n0}");
        }
        Console.WriteLine($"{passed} passed, {failed} failed");
        return failed == 0 ? 0 : 1;
    }
}
