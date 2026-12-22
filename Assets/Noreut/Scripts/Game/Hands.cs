using System;
using System.Collections.Generic;
using UnityEngine;

namespace Noreut
{
    /// <summary>1인칭 두 손. 클릭한 동작을 큐에 쌓아 순서대로 뻗고, 닿는 순간 실행한다.</summary>
    public sealed class Hands : MonoBehaviour
    {
        struct Job { public Vector3 At; public Action Do; }
        sealed class Arm { public Transform T; public GameObject Open, Grip; public float Side; public Vector3 Pos; public Vector3 Vel; }

        const int MaxQueue = 8;
        readonly List<Job> queue = new List<Job>();
        readonly Arm[] arms = new Arm[2];
        Transform cam;
        Job job;
        Arm busy;
        float t, bob;
        bool acted;
        Vector3 from;
        GameObject held;
        Quaternion heldRot = Quaternion.identity;
        Vector3 heldOffset;
        public float Speed = 1f;
        /// <summary>지금 움직이는 손끝 위치.</summary>
        public Vector3 Tip { get { var a = busy ?? arms[1]; return a.T.position + a.T.forward * .1f; } }
        public bool Busy => busy != null || queue.Count > 0;

        public static Hands Create(Transform cam)
        {
            var h = new GameObject("Hands").AddComponent<Hands>();
            h.cam = cam;
            for (int i = 0; i < 2; i++)
            {
                var a = new Arm { Side = i == 0 ? -1 : 1, T = new GameObject(i == 0 ? "Left" : "Right").transform };
                a.T.SetParent(h.transform, false);
                a.T.localScale = new Vector3(a.Side, 1, 1);
                a.Open = Lib.Spawn("hand_open", a.T);
                a.Grip = Lib.Spawn("hand_grip", a.T);
                a.Grip.SetActive(false);
                h.arms[i] = a;
                a.Pos = h.Rest(a);
            }
            return h;
        }

        Vector3 Rest(Arm a)
        {
            // 무언가 들고 있으면 오른손을 화면 오른쪽 아래에 늘 보이게 든다.
            if (held && a.Side > 0) return cam.position + cam.rotation * new Vector3(.21f, -.17f + Mathf.Sin(bob) * .003f, .36f);
            var yaw = Quaternion.Euler(0, cam.eulerAngles.y * 1f, 0);
            // 아래를 볼수록 손을 몸 쪽으로 당겨 음식을 가리지 않게 한다.
            float down = Mathf.InverseLerp(28, 55, Mathf.DeltaAngle(0, cam.eulerAngles.x));
            return cam.position + yaw * new Vector3(a.Side * Mathf.Lerp(.29f, .37f, down), -.52f + Mathf.Sin(bob + a.Side) * .004f, Mathf.Lerp(.30f, .10f, down));
        }

        public bool Reach(Vector3 at, Action action)
        {
            if (queue.Count >= MaxQueue) return false;
            queue.Add(new Job { At = at, Do = action });
            return true;
        }

        /// <summary>지금 동작에 바로 이어지는 동작. 집은 재료를 내려놓을 때 쓴다.</summary>
        public void Then(Vector3 at, Action action) => queue.Insert(0, new Job { At = at, Do = action });

        public void Clear() { queue.Clear(); busy = null; }

        /// <summary>손에 든 물건의 겉모습을 바꾼다. 이전 것은 없앤다.</summary>
        public void Hold(GameObject go, Vector3 offset = default, Quaternion? rot = null, bool keepOld = false)
        {
            if (held && held != go && !keepOld) Destroy(held);
            held = go;
            heldOffset = offset;
            heldRot = rot ?? Quaternion.identity;
            if (go) go.transform.SetParent(transform, true);
        }

        /// <summary>들고 있는 채로 각도만 바꾼다. 소스를 뿌릴 때 통을 기울인다.</summary>
        public void Tilt(Vector3 offset, Quaternion rot) { heldOffset = offset; heldRot = rot; }

        /// <summary>든 물건을 파괴하지 않고 넘겨준다.</summary>
        public GameObject Release() { var g = held; held = null; return g; }

        public void SetDirt(float dirt)
        {
            var c = Color.Lerp(new Color(.125f, .149f, .169f), new Color(.42f, .30f, .12f), dirt * .75f);
            foreach (var a in arms) Lib.Tint(a.T.gameObject, "Glove", c);
        }

        void Update()
        {
            bob += Time.deltaTime * 1.8f;
            if (busy == null && queue.Count > 0)
            {
                job = queue[0]; queue.RemoveAt(0);
                // 물건은 오른손으로 놓고, 왼쪽 멀리 있는 재료는 빈 왼손으로 집는다.
                busy = job.At.x < -.45f && !held ? arms[0] : arms[1];
                from = busy.Pos; t = 0; acted = false;
            }
            foreach (var a in arms)
            {
                Vector3 rest = Rest(a);
                if (a == busy)
                {
                    Vector3 dir = job.At - Shoulder(a); dir.y = 0; dir.Normalize();
                    Vector3 goal = job.At + Vector3.up * .075f - dir * .10f;
                    float reach = .15f / Speed, back = .13f / Speed;
                    // 큐가 밀려 있으면 쉬는 자세까지 돌아가지 않고 바로 다음으로 간다.
                    t += Time.deltaTime;
                    if (!acted)
                    {
                        float k = Ease.InOut(t / reach);
                        a.Pos = Vector3.Lerp(from, goal, k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * .05f;
                        if (t >= reach) { acted = true; t = 0; from = a.Pos; job.Do?.Invoke(); }
                    }
                    else
                    {
                        a.Pos = Vector3.Lerp(from, rest, Ease.InOut(t / back));
                        a.Vel = Vector3.zero;
                        if (t >= back || queue.Count > 0 && t > back * .25f) busy = null;
                    }
                }
                else a.Pos = Vector3.SmoothDamp(a.Pos, rest, ref a.Vel, .07f);
                Pose(a);
            }
            if (held)
            {
                var a = busy != null && busy == arms[0] && acted ? arms[0] : arms[1];
                var look = Quaternion.Euler(0, a.T.eulerAngles.y, 0);
                Vector3 p = a.T.position + a.T.forward * .1f + look * heldOffset;
                held.transform.position = Vector3.Lerp(held.transform.position, p, Ease.Damp(38));
                held.transform.rotation = Quaternion.Slerp(held.transform.rotation, look * heldRot, Ease.Damp(24));
            }
            arms[1].Grip.SetActive(held); arms[1].Open.SetActive(!held);
        }

        Vector3 Shoulder(Arm a) => cam.position + Quaternion.Euler(0, cam.eulerAngles.y, 0) * new Vector3(a.Side * .30f, -.32f, -.18f);

        void Pose(Arm a)
        {
            a.T.position = a.Pos;
            Vector3 d = a.Pos - Shoulder(a);
            float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg - a.Side * 14f;
            float pitch = Mathf.Clamp(Mathf.Atan2(-d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg, 8, 34);
            a.T.rotation = Quaternion.Slerp(a.T.rotation, Quaternion.Euler(pitch, yaw, 0), Ease.Damp(26));
        }
    }
}
