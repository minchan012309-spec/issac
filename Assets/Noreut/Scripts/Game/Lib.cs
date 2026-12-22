using System;
using System.Collections.Generic;
using UnityEngine;

namespace Noreut
{
    /// <summary>Resources에서 모델·재질·텍스처를 꺼내 쓰는 창구.</summary>
    public static class Lib
    {
        static readonly Dictionary<string, UnityEngine.Object> cache = new Dictionary<string, UnityEngine.Object>();
        public static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        public static readonly int BaseMap = Shader.PropertyToID("_BaseMap");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { cache.Clear(); lite = false; }

        public static T Load<T>(string path) where T : UnityEngine.Object
        {
            string key = typeof(T).Name + path;
            if (cache.TryGetValue(key, out var o) && o) return (T)o;
            var a = Resources.Load<T>(path);
            if (!a) Debug.LogError($"[토스트게임] 리소스를 찾을 수 없음: {path}");
            cache[key] = a;
            return a;
        }

        static bool lite;
        /// <summary>매우 낮음에서는 반사와 그림자 계산이 없는 가벼운 재질을 쓴다. 이름이 같아 바꿔 끼워도 나머지 코드는 그대로다.</summary>
        public static Material Mat(string name)
        {
            if (lite) { var m = Resources.Load<Material>("MaterialsLite/" + name); if (m) return m; }
            return Load<Material>("Materials/" + name);
        }

        public static void UseLite(bool on)
        {
            if (lite == on) return;
            lite = on;
            string from = on ? "Materials/" : "MaterialsLite/";
            foreach (var r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var ms = r.sharedMaterials; bool changed = false;
                for (int i = 0; i < ms.Length; i++)
                {
                    if (!ms[i] || Resources.Load<Material>(from + ms[i].name) != ms[i]) continue;
                    var m = Mat(ms[i].name);
                    if (m && m != ms[i]) { ms[i] = m; changed = true; }
                }
                if (changed) r.sharedMaterials = ms;
            }
        }
        public static Texture2D Tex(string name) => Load<Texture2D>("Textures/" + name);

        /// <summary>FBX를 생성하고, FBX 안의 재질 이름과 같은 프로젝트 재질로 바꿔 끼운다.</summary>
        public static GameObject Spawn(string model, Transform parent, string rename = null)
        {
            var prefab = Load<GameObject>("Models/" + model);
            var root = new GameObject(rename ?? model);
            root.transform.SetParent(parent, false);
            if (!prefab) return root;
            var go = UnityEngine.Object.Instantiate(prefab, root.transform, false);
            go.name = model;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var ms = r.sharedMaterials;
                for (int i = 0; i < ms.Length; i++)
                    if (ms[i]) { var m = Mat(CleanName(ms[i].name)); if (m) ms[i] = m; }
                r.sharedMaterials = ms;
            }
            return root;
        }

        static string CleanName(string n)
        {
            n = n.Replace(" (Instance)", "");
            int dot = n.LastIndexOf('.');
            return dot > 0 && int.TryParse(n.Substring(dot + 1), out _) ? n.Substring(0, dot) : n;
        }

        public static void SwapMaterial(GameObject go, string from, string to)
        {
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var ms = r.sharedMaterials;
                for (int i = 0; i < ms.Length; i++) if (ms[i] && ms[i].name == from) ms[i] = Mat(to);
                r.sharedMaterials = ms;
            }
        }

        public static void Tint(GameObject go, string material, Color c)
        {
            var block = new MaterialPropertyBlock();
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                for (int i = 0; i < r.sharedMaterials.Length; i++)
                    if (r.sharedMaterials[i] && r.sharedMaterials[i].name == material)
                    {
                        r.GetPropertyBlock(block, i);
                        block.SetColor(BaseColor, c);
                        r.SetPropertyBlock(block, i);
                    }
        }
    }

    [Serializable] public class LayoutItem { public string name, model; public float x, y, z, yaw, scale; }
    [Serializable] public class LayoutFile { public LayoutItem[] items; }

    public enum TargetKind { Source, Slot, Board, Paper, Trash, Gloves, Butter, Customer, Delivery, Cup, Can, Tap, Clock, Fire, Sign, Rest }

    /// <summary>클릭할 수 있는 것.</summary>
    public sealed class Target : MonoBehaviour
    {
        public TargetKind Kind;
        public Core.Ingredient Ingredient;
        public int Index;
        public string Label;
    }

    public static class Ease
    {
        public static float InOut(float t) { t = Mathf.Clamp01(t); return t * t * (3 - 2 * t); }
        public static float OutBack(float t) { t = Mathf.Clamp01(t) - 1; return 1 + 2.7f * t * t * t + 1.7f * t * t; }
        public static float Damp(float k) => 1 - Mathf.Exp(-k * Time.deltaTime);
    }
}
