using System;
using System.Collections.Generic;
using System.Linq;

namespace Noreut.Core
{
    // ---------- 음료 ----------
    public enum Drink { Cola, Coffee, Orange, Grain }

    public static class Drinks
    {
        public static readonly Drink[] All = { Drink.Cola, Drink.Coffee, Drink.Orange, Drink.Grain };
        public static string Name(Drink d) => d == Drink.Cola ? "콜라" : d == Drink.Coffee ? "아이스커피" : d == Drink.Orange ? "오렌지주스" : "미숫가루";
        public static int Price(Drink d) => d == Drink.Cola ? 1500 : d == Drink.Coffee ? 2000 : 2500;
        public static int UnlockDay(Drink d) => d == Drink.Cola ? 2 : d == Drink.Coffee ? 3 : d == Drink.Orange ? 5 : 7;
        /// <summary>캔은 꺼내서 바로 건네고, 나머지는 컵을 받쳐 따른다.</summary>
        public static bool IsCan(Drink d) => d == Drink.Cola;
        public static List<Drink> Unlocked(int day) => All.Where(d => UnlockDay(d) <= day).ToList();
        public static Tap[] MakeTaps() => All.Where(d => !IsCan(d)).Select(d => new Tap(d)).ToArray();
    }

    /// <summary>음료 꼭지 하나. 컵을 놓으면 저절로 차고, 넘치지 않는다.</summary>
    public sealed class Tap
    {
        public const float Seconds = 3f;
        public readonly Drink Kind;
        public bool Cup { get; private set; }
        public float Fill { get; private set; }
        public bool Ready => Cup && Fill >= 1f;
        public Tap(Drink kind) { Kind = kind; }
        public bool Put() { if (Cup) return false; Cup = true; Fill = 0; return true; }
        public void Take() { Cup = false; Fill = 0; }
        public void PutFull() { Cup = true; Fill = 1; }
        public void Tick(float dt, float speed) { if (Cup) Fill = Math.Min(1f, Fill + dt * speed / Seconds); }
    }

    public sealed class DrinkLine { public Drink Kind; public bool Done; }

    // ---------- 출근과 퇴근 ----------
    public enum Stage { Prep, Open, Close, Done }
    public enum Chore { ClockIn, FireOn, OpenSign, FireOff, CloseSign, ClockOut }

    public static class Chores
    {
        public static string Text(Chore c)
        {
            switch (c)
            {
                case Chore.ClockIn: return "출근 카드 찍기";
                case Chore.FireOn: return "철판 불 켜기";
                case Chore.OpenSign: return "영업중 팻말로 바꾸기";
                case Chore.FireOff: return "철판 불 끄기";
                case Chore.CloseSign: return "준비중 팻말로 바꾸기";
                default: return "퇴근 카드 찍기";
            }
        }
    }

    // ---------- 달력과 그날의 일 ----------
    public enum DayEvent { Normal, Rain, DrinkSale, Special, Boss, Payday, Weekend }

    public static class Calendar
    {
        static readonly DateTime First = new DateTime(2026, 3, 2); // 월요일에 첫 출근
        const string Week = "일월화수목금토";
        public static DateTime Date(int day) => First.AddDays(Math.Max(1, day) - 1);
        public static string Text(int day) { var d = Date(day); return $"{d.Month}월 {d.Day}일 {Week[(int)d.DayOfWeek]}요일"; }
        public static string Time(int minutes) { int h = minutes / 60 % 24; return $"{(h < 12 ? "오전" : "오후")} {(h % 12 == 0 ? 12 : h % 12)}:{minutes % 60:00}"; }

        /// <summary>같은 날은 언제나 같은 일이 생긴다.</summary>
        public static DayEvent Event(int day)
        {
            var d = Date(day);
            if (day <= 2) return DayEvent.Normal;
            if (d.Day == 25) return DayEvent.Payday;
            int roll = new Random(day * 7919 + 13).Next(100);
            if (roll < 24) return DayEvent.Rain;
            if (roll < 42) return DayEvent.DrinkSale;
            if (roll < 64) return DayEvent.Special;
            if (roll < 78) return DayEvent.Boss;
            return d.DayOfWeek == DayOfWeek.Saturday || d.DayOfWeek == DayOfWeek.Sunday ? DayEvent.Weekend : DayEvent.Normal;
        }

        public static Recipe Special(int day) { var m = Recipe.Unlocked(day); return m[new Random(day * 31 + 5).Next(m.Count)]; }

        public static string Name(DayEvent e)
        {
            switch (e)
            {
                case DayEvent.Rain: return "비 오는 날";
                case DayEvent.DrinkSale: return "음료 행사";
                case DayEvent.Special: return "오늘의 메뉴";
                case DayEvent.Boss: return "사장님 방문";
                case DayEvent.Payday: return "월급날";
                case DayEvent.Weekend: return "주말";
                default: return "평범한 날";
            }
        }

        public static string Info(DayEvent e, int day)
        {
            switch (e)
            {
                case DayEvent.Rain: return "손님이 느긋하고 팁도 후해요";
                case DayEvent.DrinkSale: return "모든 손님이 음료도 같이 시켜요";
                case DayEvent.Special: return $"{Special(day).Name} 주문이 많고 700원 더 받아요";
                case DayEvent.Boss: return "별점 4.5를 넘기면 보너스 8,000원";
                case DayEvent.Payday: return "다들 기분이 좋아서 팁이 두 배예요";
                case DayEvent.Weekend: return "늦잠 잔 손님들이라 급하지 않아요";
                default: return "손님만 잘 챙기면 돼요";
            }
        }
    }

    // ---------- 단골 ----------
    /// <summary>얼굴과 입맛이 정해진 손님. 자주 올수록 하는 말이 바뀌고 팁이 늘어난다.</summary>
    public sealed class Regular
    {
        public string Name, Person, Favorite;
        public Drink? Cup;
        public string[] Lines;   // 친해질수록 뒤의 말을 한다
        public string Thanks;

        public const int MaxHeart = 3;
        public static int Heart(int visits) => visits >= 6 ? 3 : visits >= 3 ? 2 : visits >= 1 ? 1 : 0;

        public static readonly Regular[] All =
        {
            new Regular { Name = "오 과장", Person = "k8", Favorite = "햄치즈 토스트", Cup = Drink.Coffee, Thanks = "이걸로 오전은 버틴다", Lines = new[] { "여기 오늘 처음 와 봤어요", "회의 전에 얼른 하나만요", "늘 먹던 걸로 부탁해요", "이제 회사보다 여기가 편하네요" } },
            new Regular { Name = "윤 간호사", Person = "k3", Favorite = "기본 토스트", Cup = Drink.Orange, Thanks = "먹고 푹 잘게요", Lines = new[] { "야간 근무 끝나고 오는 길이에요", "퇴근길엔 역시 따뜻한 거죠", "냄새 맡고 한 정거장 먼저 내렸어요", "이거 먹어야 하루가 끝나요" } },
            new Regular { Name = "한 기사님", Person = "k7", Favorite = "옛날 시장통", Cup = Drink.Grain, Thanks = "든든하니 좋구먼", Lines = new[] { "설탕 뿌린 옛날식 되나요?", "시장에서 먹던 맛 그대로네", "기사들한테 소문냈어요", "여기 앞은 눈 감고도 와요" } },
            new Regular { Name = "강 대리", Person = "k4", Favorite = "토마토 모닝", Cup = Drink.Coffee, Thanks = "오늘 발표 잘될 것 같아요", Lines = new[] { "가볍게 먹을 거 있을까요?", "토마토 들어간 거요!", "발표 날엔 꼭 여기 와요", "승진하면 제가 한턱낼게요" } },
            new Regular { Name = "배 코치", Person = "k6", Favorite = "치킨 마요", Cup = Drink.Cola, Thanks = "운동은 내일부터!", Lines = new[] { "단백질 많은 걸로 주세요", "치킨은 살 안 쪄요", "회원님들한텐 비밀이에요", "내일은 샐러드... 아니, 또 올게요" } },
            new Regular { Name = "문 작가", Person = "k5", Favorite = "콘치즈 폭탄", Cup = Drink.Coffee, Thanks = "마감할 힘이 나네요", Lines = new[] { "밤을 새웠더니 배가 고파서요", "원고 마감이 오늘이에요", "주인공이 토스트집에서 일해요", "다음 책에 이 가게가 나와요" } },
        };

        static readonly string[] Small = { "금방 되죠?", "냄새 좋다", "처음 왔는데 뭐가 맛있어요?", "아침을 못 먹었어요", "바삭하게 부탁드려요", "친구가 여기 추천했어요", "버스 오기 전에 될까요?", "어제도 생각났어요", "하나 먹고 출근하려고요", "천천히 해 주세요", "사진 보고 왔어요", "오늘은 이게 당기네요" };
        static readonly string[] Dry = { "마실 것만 하나 주세요", "토스트는 됐고 음료만요", "목말라서 들어왔어요" };
        public static string Thirsty(int seed) => Dry[(seed & 0x7fffffff) % Dry.Length];
        public static string Chat(int seed) => Small[(seed & int.MaxValue) % Small.Length];
    }
}
