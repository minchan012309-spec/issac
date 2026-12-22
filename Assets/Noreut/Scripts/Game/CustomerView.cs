using Noreut.Core;
using UnityEngine;

namespace Noreut
{
    public sealed class CustomerView : MonoBehaviour
    {
        static readonly Color[] Coats = { C("d8674a"), C("3f6f8f"), C("e0b04a"), C("5b7f55"), C("8a5a83"), C("e9e2d2"), C("38404c"), C("c98a9a") };
        static readonly Color[] Hairs = { C("2a1d18"), C("15120f"), C("5b3a26"), C("8a5b34"), C("6b6460") };
        static readonly Color[] Skins = { C("f3c6a5"), C("ffdcc2"), C("dda57e"), C("b57a52"), C("8a5638") };
        static readonly Color[] Scarves = { C("f4efe4"), C("e2583a"), C("ffbe28"), C("8fb4c4"), C("2b3640") };

        public Order Order;
        public int Seat;
        Vector3 seat, exit;
        float walk, joy;
        bool leaving;
        GameObject body;
        int mood = -1;

        static Color C(string hex) { ColorUtility.TryParseHtmlString("#" + hex, out var c); return c; }

        public static CustomerView Create(Transform root, Order order, int seatIndex)
        {
            var v = new GameObject("Customer" + order.Number).AddComponent<CustomerView>();
            v.transform.SetParent(root, false);
            v.Order = order; v.Seat = seatIndex;
            var r = new System.Random(order.CustomerSeed);
            v.seat = new Vector3(-.86f + .43f * seatIndex, .12f, 1.47f + (seatIndex % 2) * .13f);
            v.exit = new Vector3(r.Next(2) == 0 ? -3.4f : 3.4f, .12f, 2.7f);
            v.transform.localPosition = v.exit;
            v.body = Lib.Spawn("customer", v.transform);
            float s = .84f + (float)r.NextDouble() * .1f;
            v.transform.localScale = new Vector3(s, s, s);
            int hair = r.Next(4); bool beanie = r.NextDouble() < .28, glasses = r.NextDouble() < .3;
            foreach (var t in v.body.GetComponentsInChildren<Renderer>(true))
            {
                string n = t.name;
                if (n.StartsWith("Hair")) t.gameObject.SetActive(n == "Hair" + (beanie && hair >= 2 ? 0 : hair));
                else if (n == "Beanie") t.gameObject.SetActive(beanie);
                else if (n == "Glasses") t.gameObject.SetActive(glasses);
            }
            Lib.Tint(v.body, "Coat", Coats[r.Next(Coats.Length)]);
            Lib.Tint(v.body, "Hair", Hairs[r.Next(Hairs.Length)]);
            Lib.Tint(v.body, "Skin", Skins[r.Next(Skins.Length)]);
            Lib.Tint(v.body, "Shirt", Scarves[r.Next(Scarves.Length)]);
            if (beanie) Lib.Tint(v.body, "PlasticRed", Coats[r.Next(Coats.Length)]);
            var box = v.gameObject.AddComponent<BoxCollider>();
            box.center = new Vector3(0, 1.2f, 0); box.size = new Vector3(.5f, 1f, .45f);
            var target = v.gameObject.AddComponent<Target>();
            target.Kind = TargetKind.Customer; target.Label = "손님에게 건네기"; target.Index = order.Number;
            v.SetMood(0);
            return v;
        }

        void SetMood(int m)
        {
            if (m == mood) return;
            mood = m;
            foreach (var t in body.GetComponentsInChildren<Renderer>(true))
            {
                string n = t.name;
                if (n.StartsWith("Mouth")) t.gameObject.SetActive(n == (m == 0 ? "MouthSmile" : m == 1 ? "MouthFlat" : "MouthAngry"));
                else if (n.StartsWith("Brow")) t.gameObject.SetActive(n == (m == 2 ? "BrowAngry" : "BrowCalm"));
            }
        }

        public void React(bool happy) { joy = happy ? 1 : 0; SetMood(happy ? 0 : 2); }

        public void Leave(bool happy)
        {
            React(happy);
            leaving = true;
            Destroy(GetComponent<Collider>());
            Destroy(gameObject, 5);
        }

        void Update()
        {
            if (!leaving) SetMood(Order.PatienceRatio > .55f ? 0 : Order.PatienceRatio > .25f ? 1 : 2);
            joy = Mathf.MoveTowards(joy, 0, Time.deltaTime * .9f);
            bool celebrating = leaving && joy > .25f;
            Vector3 goal = celebrating ? transform.localPosition : leaving ? exit : seat;
            Vector3 d = goal - transform.localPosition;
            transform.localPosition = Vector3.MoveTowards(transform.localPosition, goal, Time.deltaTime * (leaving ? 1.6f : 2.2f));
            bool moving = d.sqrMagnitude > .0004f;
            walk += Time.deltaTime * (moving ? 11 : 2);
            // 모델 앞면은 -z라서 진행 방향의 반대로 돌린다.
            var look = moving ? Quaternion.LookRotation(-d.normalized) : Quaternion.LookRotation(new Vector3(transform.localPosition.x * .55f, 0, 1.9f));
            transform.localRotation = Quaternion.Slerp(transform.localRotation, look, Ease.Damp(7));
            float hop = Mathf.Abs(Mathf.Sin(joy * 14)) * .07f * joy;
            float fidget = mood == 2 && !moving ? Mathf.Sin(Time.time * 17) * 1.3f : 0;
            body.transform.localPosition = Vector3.up * ((moving ? Mathf.Abs(Mathf.Sin(walk)) * .035f : Mathf.Sin(walk) * .004f) + hop);
            body.transform.localRotation = Quaternion.Euler(0, 0, (moving ? Mathf.Sin(walk) * 3 : 0) + fidget);
        }
    }
}
