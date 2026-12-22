using Noreut.Core;
using UnityEngine;

namespace Noreut
{
    /// <summary>실사 손님 한 명. 걸어와서 기다리다가, 기분에 따라 동작을 바꾸고 떠난다.</summary>
    public sealed class CustomerView : MonoBehaviour
    {
        public static readonly string[] People = { "k1", "k2", "k3", "k4", "k5", "k6", "k7", "k8", "k9" };
        static int last = -1;
        const float WalkSpeed = 1.5f;

        public Order Order;
        public int Seat;
        Vector3 seat, exit;
        float joy;
        bool leaving;
        Animation anim;
        string playing;

        public static CustomerView Create(Transform root, Order order, int seatIndex)
        {
            var v = new GameObject("Customer" + order.Number).AddComponent<CustomerView>();
            v.transform.SetParent(root, false);
            v.Order = order; v.Seat = seatIndex;
            var r = new System.Random(order.CustomerSeed);
            v.Sit(seatIndex);
            v.exit = new Vector3(1.5f, 0, 5.9f); // 열린 출입문으로 드나든다
            v.transform.localPosition = v.exit;
            int who = order.Regular >= 0 ? System.Array.IndexOf(People, Regular.All[order.Regular].Person) : r.Next(People.Length);
            if (order.Regular < 0 && who == last) who = (who + 1) % People.Length; // 같은 사람이 연달아 오지 않게
            last = who;
            var body = Lib.Spawn("person_" + People[who], v.transform);
            foreach (var s in body.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                // 범위를 매 프레임 다시 재지 않도록, 팔을 들어도 벗어나지 않을 만큼 넉넉히 잡아 둔다.
                var b = s.localBounds; b.Expand(b.size.magnitude); s.localBounds = b; s.updateWhenOffscreen = false;
                if (Options.Now.quality < 3) s.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            v.anim = body.GetComponentInChildren<Animation>();
            if (v.anim)
            {
                v.anim.playAutomatically = false;
                v.anim.cullingType = AnimationCullingType.BasedOnRenderers;
                foreach (AnimationState st in v.anim) { st.wrapMode = WrapMode.Loop; st.time = (float)r.NextDouble() * st.length; }
            }
            v.Play("walk");
            var box = v.gameObject.AddComponent<BoxCollider>();
            box.center = new Vector3(0, 1.25f, 0); box.size = new Vector3(.46f, 1f, .4f);
            var target = v.gameObject.AddComponent<Target>();
            target.Kind = TargetKind.Customer; target.Label = "손님에게 건네기"; target.Index = order.Number;
            return v;
        }

        /// <summary>FBX가 "Rig|idle"처럼 앞에 이름을 붙이므로 끝부분으로 찾는다.</summary>
        void Play(string clip)
        {
            if (!anim || playing == clip) return;
            foreach (AnimationState st in anim)
            {
                if (st.name != clip && !st.name.EndsWith("|" + clip)) continue;
                anim.CrossFade(st.name, playing == null ? 0 : .3f);
                playing = clip;
                return;
            }
        }

        /// <summary>줄에서 몇 번째인지. 0이 맨 왼쪽이고 먼저 온 손님이다.</summary>
        public void Sit(int index) { Seat = index; seat = new Vector3(-.66f + .44f * index, 0, 1.45f + (index % 2) * .2f); }

        public void React(bool happy) => joy = happy ? 1.4f : 0;

        public void Leave(bool happy)
        {
            React(happy);
            leaving = true;
            Destroy(GetComponent<Collider>());
            Destroy(gameObject, 6);
        }

        void Update()
        {
            joy = Mathf.MoveTowards(joy, 0, Time.deltaTime);
            bool celebrating = joy > 0;
            Vector3 goal = celebrating ? transform.localPosition : leaving ? exit : seat;
            Vector3 d = goal - transform.localPosition;
            transform.localPosition = Vector3.MoveTowards(transform.localPosition, goal, Time.deltaTime * WalkSpeed);
            bool moving = d.sqrMagnitude > .0004f;
            Play(moving ? "walk" : celebrating ? "cheer" : Order.PatienceRatio < .3f ? "angry" : "idle");
            // 모델 앞면은 -z라서 진행 방향의 반대로 돌린다.
            var look = Quaternion.LookRotation(moving ? -d.normalized : new Vector3(transform.localPosition.x * .5f, 0, 1.9f));
            transform.localRotation = Quaternion.Slerp(transform.localRotation, look, Ease.Damp(7));
        }
    }
}
