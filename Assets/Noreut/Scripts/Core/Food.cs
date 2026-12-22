using System;
using System.Collections.Generic;

namespace Noreut.Core
{
    public enum Ingredient
    {
        Bread, Egg, Ham, Bacon, Bulgogi, Hashbrown, Chicken, // 철판에 굽는 재료
        Cabbage, Cheese, Pickle, Corn, Tomato,      // 바로 올리는 재료
        SweetSauce, Ketchup, Mayo, SpicySauce, French, Mustard, Sugar // 뿌리는 재료
    }

    public enum Doneness { Raw, Under, Good, Perfect, Over, Burnt }

    public static class Food
    {
        public static bool IsGrillable(Ingredient i) => i <= Ingredient.Chicken;
        public static bool IsSauce(Ingredient i) => i >= Ingredient.SweetSauce;

        public static string Name(Ingredient i)
        {
            switch (i)
            {
                case Ingredient.Bread: return "식빵";
                case Ingredient.Egg: return "계란";
                case Ingredient.Ham: return "햄";
                case Ingredient.Bacon: return "베이컨";
                case Ingredient.Bulgogi: return "불고기";
                case Ingredient.Hashbrown: return "해시브라운";
                case Ingredient.Chicken: return "치킨";
                case Ingredient.Cabbage: return "양배추";
                case Ingredient.Cheese: return "치즈";
                case Ingredient.Pickle: return "피클";
                case Ingredient.Corn: return "콘샐러드";
                case Ingredient.Tomato: return "토마토";
                case Ingredient.SweetSauce: return "키위소스";
                case Ingredient.Ketchup: return "케첩";
                case Ingredient.Mayo: return "마요";
                case Ingredient.SpicySauce: return "매콤소스";
                case Ingredient.French: return "프렌치소스";
                case Ingredient.Mustard: return "머스타드";
                default: return "설탕";
            }
        }

        /// <summary>재료 원가. 버리거나 남기면 그날 매출에서 빠진다.</summary>
        public static int Cost(Ingredient i)
        {
            switch (i)
            {
                case Ingredient.Bread: return 200;
                case Ingredient.Bacon: case Ingredient.Bulgogi: case Ingredient.Chicken: return 500;
                case Ingredient.Egg: case Ingredient.Ham: case Ingredient.Hashbrown: case Ingredient.Cheese: return 300;
                default: return IsSauce(i) ? 100 : 200;
            }
        }

        /// <summary>한 면이 '완벽'(1.0)에 도달하기까지 걸리는 초.</summary>
        public static float SecondsPerSide(Ingredient i)
        {
            switch (i)
            {
                case Ingredient.Bread: return 4f;
                case Ingredient.Egg: return 4.5f;
                case Ingredient.Ham: return 3.5f;
                case Ingredient.Bacon: return 4.5f;
                case Ingredient.Bulgogi: return 5f;
                case Ingredient.Hashbrown: return 4.5f;
                case Ingredient.Chicken: return 5f;
                default: return 0f;
            }
        }

        public static Doneness Grade(float cook)
        {
            if (cook < 0.35f) return Doneness.Raw;
            if (cook < 0.7f) return Doneness.Under;
            if (cook < 0.88f) return Doneness.Good;
            if (cook <= 1.22f) return Doneness.Perfect;
            if (cook < 1.7f) return Doneness.Over;
            return Doneness.Burnt;
        }

        public static float Quality(float cook)
        {
            switch (Grade(cook))
            {
                case Doneness.Perfect: return 1f;
                case Doneness.Good: return 0.85f;
                case Doneness.Under: return 0.5f;
                case Doneness.Over: return 0.55f;
                case Doneness.Burnt: return 0.05f;
                default: return 0.1f;
            }
        }
    }

    /// <summary>철판 위에 올라간 재료 하나. 양면의 익힘을 따로 추적한다.</summary>
    public sealed class GrillItem
    {
        public readonly Ingredient Kind;
        public readonly float[] Cook = new float[2];
        public int DownSide { get; private set; }
        public bool Buttered;
        public bool WithCabbage, WithCorn;

        public GrillItem(Ingredient kind)
        {
            if (!Food.IsGrillable(kind)) throw new ArgumentException(kind + "은(는) 구울 수 없음");
            Kind = kind;
        }

        public float DownCook => Cook[DownSide];
        public float UpCook => Cook[1 - DownSide];
        public bool IsBurnt => Food.Grade(Cook[0]) == Doneness.Burnt || Food.Grade(Cook[1]) == Doneness.Burnt;

        /// <summary>버터를 바르면 1.2배 빨리 익고, 과하게 익는 속도는 느려진다.</summary>
        public void Tick(float dt, float heat)
        {
            float rate = heat / Food.SecondsPerSide(Kind);
            if (Buttered) rate *= Cook[DownSide] < 1f ? 1.2f : 0.8f;
            Cook[DownSide] = Math.Min(2.2f, Cook[DownSide] + rate * dt);
        }

        /// <summary>다 익은 뒤로는 난이도에 따라 천천히 탄다. 쉬움은 멈춰서 기다린다.</summary>
        public void Tick(float dt, float heat, Difficulty level)
        {
            if (DownCook < 1f) Tick(dt, heat);
            else if (level != Difficulty.Easy) Tick(dt, heat * (level == Difficulty.Hard ? .16f : .05f));
        }

        public void Flip() => DownSide = 1 - DownSide;

        public float Quality
        {
            get
            {
                float q = (Food.Quality(Cook[0]) + Food.Quality(Cook[1])) * 0.5f;
                if (Kind == Ingredient.Bread && !Buttered) q *= 0.85f;
                return q;
            }
        }
    }

    public struct Layer
    {
        public Ingredient Kind;
        public float Quality;
        public GrillItem Grilled;
        /// <summary>계란에 섞여 함께 올라간 것. 계란과 같이 빠진다.</summary>
        public bool Mixed;
    }

    /// <summary>조립대 위에서 만들고 있는 토스트.</summary>
    public sealed class Toast
    {
        public const int MaxLayers = 14;
        public readonly List<Layer> Layers = new List<Layer>();
        public bool Wrapped { get; private set; }

        public int Count(Ingredient i)
        {
            int n = 0;
            foreach (var l in Layers) if (l.Kind == i) n++;
            return n;
        }

        public int Cost { get { int c = 0; foreach (var l in Layers) c += Food.Cost(l.Kind); return c; } }
        public bool Closed => Count(Ingredient.Bread) >= 2;
        /// <summary>아직 아무것도 안 올린 구운 식빵 한 장. 도로 집어서 다른 토스트를 덮을 수 있다.</summary>
        public bool OnlyBread => !Wrapped && Layers.Count == 1;
        public bool CanWrap => Closed && !Wrapped;

        /// <summary>왜 못 올리는지 알려준다. null이면 올릴 수 있다.</summary>
        public string WhyNot(Ingredient i)
        {
            if (Wrapped) return "이미 포장한 토스트예요";
            if (Closed) return "빵을 덮었어요. 포장지를 집으세요";
            if (Layers.Count == 0 && i != Ingredient.Bread) return "구운 식빵부터 깔아야 해요";
            if (Layers.Count == 1 && i == Ingredient.Bread) return "속재료가 하나도 없어요";
            if (Layers.Count >= MaxLayers) return "너무 많이 쌓았어요";
            return null;
        }

        public bool Add(Ingredient i, float quality = 1f, GrillItem grilled = null)
        {
            if (WhyNot(i) != null) return false;
            Layers.Add(new Layer { Kind = i, Quality = quality, Grilled = grilled });
            // 양배추를 섞어 부친 계란은 양배추까지 들어간 것으로 친다.
            if (grilled != null && grilled.WithCabbage)
                Layers.Add(new Layer { Kind = Ingredient.Cabbage, Quality = quality, Mixed = true });
            if (grilled != null && grilled.WithCorn)
                Layers.Add(new Layer { Kind = Ingredient.Corn, Quality = quality, Mixed = true });
            return true;
        }

        /// <summary>맨 위 재료를 도로 뺀다. 포장한 뒤에는 못 뺀다.</summary>
        public Layer? Undo()
        {
            if (Wrapped || Layers.Count == 0) return null;
            int i = Layers.Count - 1;
            while (i > 0 && Layers[i].Mixed) i--;
            var top = Layers[i];
            Layers.RemoveRange(i, Layers.Count - i);
            return top;
        }

        public bool Wrap()
        {
            if (!CanWrap) return false;
            Wrapped = true;
            return true;
        }
    }
}
