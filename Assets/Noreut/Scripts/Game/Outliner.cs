using System.Collections.Generic;
using UnityEngine;

namespace Noreut
{
    /// <summary>물체 하나에 윤곽선을 두른다. 가리킨 물건용과 도우미용으로 하나씩 만들어 쓴다.</summary>
    public sealed class Outliner
    {
        const string Tag = "Outline";
        static readonly int ColorId = Shader.PropertyToID("_Color"), WidthId = Shader.PropertyToID("_Width");
        static readonly Dictionary<Mesh, Mesh> smooth = new Dictionary<Mesh, Mesh>();

        readonly Material material;
        readonly List<GameObject> parts = new List<GameObject>();
        GameObject target;
        int count;

        public Outliner()
        {
            var shader = Lib.Load<Shader>("Shaders/Outline");
            if (shader) material = new Material(shader);
        }

        public void Style(Color c, float width)
        {
            if (!material) return;
            material.SetColor(ColorId, c); material.SetFloat(WidthId, width * Screen.height / 1080f);
        }

        /// <summary>윤곽선을 두를 물체. null이면 지운다.</summary>
        public void Show(GameObject go)
        {
            if (!material) return;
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
                mesh = skin.sharedMesh; s.sharedMesh = mesh; s.bones = skin.bones; s.rootBone = skin.rootBone; s.updateWhenOffscreen = true;
                made = s;
            }
            else if (r.TryGetComponent<MeshFilter>(out var f) && f.sharedMesh)
            {
                mesh = Smooth(f.sharedMesh);
                o.AddComponent<MeshFilter>().sharedMesh = mesh;
                made = o.AddComponent<MeshRenderer>();
            }
            else { Object.Destroy(o); return; }
            var ms = new Material[Mathf.Max(1, mesh.subMeshCount)];
            for (int i = 0; i < ms.Length; i++) ms[i] = material;
            made.sharedMaterials = ms;
            made.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; made.receiveShadows = false;
            parts.Add(o);
        }

        /// <summary>각진 모서리에서 윤곽선이 끊기지 않게, 같은 자리 꼭짓점의 법선을 평균 낸 사본.</summary>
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
            return smooth[m] = copy;
        }
    }
}
