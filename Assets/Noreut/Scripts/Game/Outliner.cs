using System.Collections.Generic;
using UnityEngine;

namespace Noreut
{
    /// <summary>물체 하나에 빛나는 테두리를 두른다. 조금씩 넓은 껍질을 겹쳐 바깥으로 갈수록 옅어진다. 가리킨 물건용과 도우미용으로 하나씩 만들어 쓴다.</summary>
    public sealed class Outliner
    {
        const string Tag = "Outline";
        static readonly int ColorId = Shader.PropertyToID("_Color"), WidthId = Shader.PropertyToID("_Width");
        static readonly Dictionary<Mesh, Mesh> smooth = new Dictionary<Mesh, Mesh>();

        static readonly float[] Wide = { 1.6f, 3.5f, 6f, 9f, 12.5f, 16f }, Alpha = { 1f, .62f, .4f, .24f, .13f, .05f };
        readonly Material[] shells = new Material[Wide.Length + 1]; // 맨 앞은 물체 자리를 찍는 재질
        Material[] few;
        bool ready;
        readonly List<GameObject> parts = new List<GameObject>();
        GameObject target;
        int count;

        public Outliner()
        {
            var shader = Lib.Load<Shader>("Shaders/Outline");
            if (!shader) return;
            for (int i = 0; i < shells.Length; i++) shells[i] = new Material(shader) { renderQueue = 2980 + i }; // 안쪽부터 그린다
            shells[0].SetFloat("_Width", 0); shells[0].SetFloat("_Bias", .002f); shells[0].SetFloat("_Mask", 0);
            shells[0].SetFloat("_Comp", (float)UnityEngine.Rendering.CompareFunction.Always);
            few = new[] { shells[0], shells[1], shells[2], shells[4] };
            ready = true;
        }

        public void Style(Color c, float width)
        {
            if (!ready) return;
            for (int i = 0; i < Wide.Length; i++)
            {
                var k = c; k.a = c.a * Alpha[i];
                shells[i + 1].SetColor(ColorId, k); shells[i + 1].SetFloat(WidthId, Wide[i] * width * Screen.height / 1080f);
            }
        }

        /// <summary>윤곽선을 두를 물체. null이면 지운다.</summary>
        public void Show(GameObject go)
        {
            if (!ready) return;
            // 토스트처럼 재료가 쌓여 모양이 바뀌면 다시 만든다.
            int now = go ? Count(go) : 0;
            if (go == target && now == count) return;
            foreach (var p in parts) if (p) { p.SetActive(false); Object.Destroy(p); }
            parts.Clear();
            target = go; count = now;
            if (!go) return;
            foreach (var r in go.GetComponentsInChildren<Renderer>()) if (r.name != Tag) Add(r);
        }

        static readonly List<Renderer> found = new List<Renderer>();
        static int Count(GameObject go)
        {
            go.GetComponentsInChildren(found);
            int n = 0;
            foreach (var r in found) if (r.name != Tag) n++;
            return n;
        }

        void Add(Renderer r)
        {
            var o = new GameObject(Tag);
            o.transform.SetParent(r.transform, false);
            Renderer made; Mesh mesh;
            if (r is SkinnedMeshRenderer skin)
            {
                var s = o.AddComponent<SkinnedMeshRenderer>();
                mesh = Smooth(skin.sharedMesh); s.sharedMesh = mesh; s.bones = skin.bones; s.rootBone = skin.rootBone; s.localBounds = skin.localBounds;
                made = s;
            }
            else if (r.TryGetComponent<MeshFilter>(out var f) && f.sharedMesh)
            {
                mesh = Smooth(f.sharedMesh);
                o.AddComponent<MeshFilter>().sharedMesh = mesh;
                made = o.AddComponent<MeshRenderer>();
            }
            else { Object.Destroy(o); return; }
            // 메시를 한 덩어리로 합쳐 두었으므로 남는 재질은 같은 모양을 한 번씩 더 그린다.
            made.sharedMaterials = Options.Now.quality < 2 ? few : shells; // 낮은 품질에서는 겹을 절반만 그린다
            made.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; made.receiveShadows = false;
            parts.Add(o);
        }

        /// <summary>윤곽선용 메시를 미리 만들어 둔다.</summary>
        public static void Prepare(Renderer r)
        {
            var m = r is SkinnedMeshRenderer s ? s.sharedMesh : r.TryGetComponent<MeshFilter>(out var f) ? f.sharedMesh : null;
            if (m) Smooth(m);
        }

        /// <summary>각진 모서리에서 윤곽선이 끊기지 않게, 같은 자리 꼭짓점의 법선을 평균 내고 한 덩어리로 합친 사본.</summary>
        static Mesh Smooth(Mesh m)
        {
            if (smooth.TryGetValue(m, out var done) && done) return done;
            if (!m.isReadable) return m;
            var v = m.vertices; var n = m.normals;
            if (n.Length != v.Length) return m;
            var sum = new Dictionary<Vector3Int, Vector3>();
            Vector3Int Key(Vector3 p) => Vector3Int.RoundToInt(p * 10000);
            for (int i = 0; i < v.Length; i++) { var k = Key(v[i]); sum.TryGetValue(k, out var a); sum[k] = a + n[i]; }
            for (int i = 0; i < v.Length; i++) { var a = sum[Key(v[i])]; if (a.sqrMagnitude > 1e-6f) n[i] = a.normalized; }
            var copy = Object.Instantiate(m);
            copy.name = m.name + " outline"; copy.normals = n;
            var all = m.triangles; copy.subMeshCount = 1; copy.triangles = all;
            return smooth[m] = copy;
        }
    }
}
