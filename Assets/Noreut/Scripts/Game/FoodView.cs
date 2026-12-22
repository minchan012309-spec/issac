using System.Collections.Generic;
using Noreut.Core;
using UnityEngine;

namespace Noreut
{
    /// <summary>구워지는 재료 하나의 겉모습. 양면 텍스처를 익힘에 맞춰 바꾼다.</summary>
    public sealed class FoodView : MonoBehaviour
    {
        public const int Stages = 10;
        public GrillItem Item;
        Transform pivot;
        readonly List<(Renderer r, int slot, int side)> faces = new List<(Renderer, int, int)>();
        readonly int[] shown = { -1, -1 };
        bool shownCabbage;
        Transform corn;
        MaterialPropertyBlock block;
        float flip = 1f, spin, fromSpin, drop = 1f, dropFrom;

        public static string Model(Ingredient i) => i.ToString().ToLowerInvariant();

        public static float Height(Ingredient i)
        {
            switch (i)
            {
                case Ingredient.Bread: return .021f;
                case Ingredient.Egg: return .013f;
                case Ingredient.Ham: return .0055f;
                case Ingredient.Bacon: return .009f;
                case Ingredient.Bulgogi: return .015f;
                case Ingredient.Cabbage: return .04f; // 공처럼 봉긋해서 위에 덮는 것이 살짝 눌러앉는다
                case Ingredient.Cheese: return .004f;
                case Ingredient.Pickle: return .007f;
                case Ingredient.Corn: return .011f;
                case Ingredient.Tomato: return .008f;
                case Ingredient.Hashbrown: return .014f;
                case Ingredient.Chicken: return .017f;
                default: return .002f;
            }
        }

        public static FoodView Create(GrillItem item, Transform parent)
        {
            var go = new GameObject("Food_" + item.Kind);
            go.transform.SetParent(parent, false);
            var v = go.AddComponent<FoodView>();
            v.Item = item;
            v.block = new MaterialPropertyBlock();
            float h = Height(item.Kind);
            v.pivot = new GameObject("Pivot").transform;
            v.pivot.SetParent(go.transform, false);
            v.pivot.localPosition = Vector3.up * h / 2;
            var m = Lib.Spawn(Model(item.Kind), v.pivot);
            m.transform.localPosition = Vector3.down * h / 2;
            foreach (var r in m.GetComponentsInChildren<Renderer>())
            {
                var ms = r.sharedMaterials;
                for (int i = 0; i < ms.Length; i++)
                {
                    if (!ms[i]) continue;
                    if (ms[i].name == item.Kind + "B") v.faces.Add((r, i, 0));      // 처음 바닥에 닿는 면
                    else if (ms[i].name == item.Kind + "A") v.faces.Add((r, i, 1));
                }
            }
            v.spin = item.DownSide == 0 ? 0 : 180;
            v.Refresh();
            return v;
        }

        public void PlayFlip() { fromSpin = spin; spin += 180; flip = 0; }
        public void PlayDrop(float height = .06f) { dropFrom = height; drop = 0; }

        static int Stage(float cook) => Mathf.Clamp(Mathf.RoundToInt(cook / .24f), 0, Stages - 1);

        void Refresh()
        {
            if (Item.WithCorn && !corn)
            {
                // 계란에 콕콕 박힌 옥수수. 뒤집어도 보이게 양면에 붙인다.
                corn = Lib.Spawn("corn", pivot).transform; corn.localPosition = Vector3.up * .002f;
                var under = Lib.Spawn("corn", pivot).transform; under.localPosition = Vector3.down * .002f; under.localRotation = Quaternion.Euler(180, 40, 0);
            }
            bool cabbageChanged = shownCabbage != Item.WithCabbage;
            shownCabbage = Item.WithCabbage;
            for (int side = 0; side < 2; side++)
            {
                int s = Stage(Item.Cook[side]);
                if (s == shown[side] && !cabbageChanged) continue;
                shown[side] = s;
                string tex = (Item.Kind == Ingredient.Egg && Item.WithCabbage ? "eggcab" : Model(Item.Kind)) + "_" + s;
                foreach (var f in faces)
                {
                    if (f.side != side) continue;
                    f.r.GetPropertyBlock(block, f.slot);
                    block.SetTexture(Lib.BaseMap, Lib.Tex(tex));
                    f.r.SetPropertyBlock(block, f.slot);
                }
            }
        }

        void Update()
        {
            Refresh();
            float h = Height(Item.Kind) / 2, y = h;
            if (flip < 1)
            {
                flip = Mathf.Min(1, flip + Time.deltaTime / .34f);
                y += Mathf.Sin(flip * Mathf.PI) * .11f;
            }
            if (drop < 1)
            {
                drop = Mathf.Min(1, drop + Time.deltaTime / .13f);
                y += dropFrom * (1 - drop * drop);
            }
            pivot.localPosition = Vector3.up * y;
            pivot.localRotation = Quaternion.Euler(Mathf.Lerp(fromSpin, spin, flip < 1 ? Ease.InOut(flip) : 1), 0, 0);
        }
    }

    /// <summary>조립대(또는 손) 위의 토스트 겉모습.</summary>
    public sealed class ToastView : MonoBehaviour
    {
        public Toast Toast = new Toast();
        int shown;
        float top, squash, dome = -1; // dome: 맨 위가 둥근 양배추일 때 그 바닥 높이
        Transform stack, wrapped;

        public float Top => top;

        public static ToastView Create(Transform parent, Vector3 localPos)
        {
            var v = new GameObject("Toast").AddComponent<ToastView>();
            v.transform.SetParent(parent, false);
            v.transform.localPosition = localPos;
            v.stack = new GameObject("Stack").transform;
            v.stack.SetParent(v.transform, false);
            return v;
        }

        /// <summary>재료를 뺀 뒤 남은 것으로 다시 쌓는다.</summary>
        public void Rebuild()
        {
            foreach (Transform t in stack) { t.gameObject.SetActive(false); Destroy(t.gameObject); }
            shown = 0; top = 0; dome = -1; Sync();
        }

        public void Sync()
        {
            for (; shown < Toast.Layers.Count; shown++)
            {
                var l = Toast.Layers[shown];
                // 계란에 섞은 양배추는 계란 텍스처에 이미 보인다.
                if (l.Kind == Ingredient.Cabbage && shown > 0 && Toast.Layers[shown - 1].Grilled != null && Toast.Layers[shown - 1].Grilled.WithCabbage) continue;
                if (l.Kind == Ingredient.Corn && shown > 0 && (Toast.Layers[shown - 1].Grilled?.WithCorn ?? shown > 1 && Toast.Layers[shown - 2].Grilled != null && Toast.Layers[shown - 2].Grilled.WithCorn)) continue;
                Transform t;
                if (l.Grilled != null) t = FoodView.Create(l.Grilled, stack).transform;
                else if (l.Kind == Ingredient.Sugar) t = Lib.Spawn(dome >= 0 ? "sugar_dome" : "sugar", stack).transform;
                else if (Food.IsSauce(l.Kind))
                {
                    var go = Lib.Spawn(dome >= 0 ? "sauce_dome" : "sauce", stack);
                    Lib.SwapMaterial(go, "SauceSweet", l.Kind == Ingredient.Ketchup ? "SauceKetchup" : l.Kind == Ingredient.Mayo ? "SauceMayo" : l.Kind == Ingredient.SpicySauce ? "SauceSpicy" : l.Kind == Ingredient.French ? "SauceFrench" : l.Kind == Ingredient.Mustard ? "SauceMustard" : "SauceSweet");
                    t = go.transform;
                }
                else t = Lib.Spawn(FoodView.Model(l.Kind), stack).transform;
                // 소스와 설탕은 양배추를 타고 흐르고, 다른 재료는 꼭대기에 얹힌다.
                bool sauce = Food.IsSauce(l.Kind);
                float y = dome < 0 || l.Kind == Ingredient.Bread ? top : sauce ? dome : top + .008f;
                t.localPosition = new Vector3(Random.Range(-.003f, .003f), y, Random.Range(-.003f, .003f));
                t.localRotation = Quaternion.Euler(0, Food.IsSauce(l.Kind) ? shown * 67 : Random.Range(-6f, 6f), 0);
                if (l.Kind == Ingredient.Cabbage) dome = y; else if (!sauce) dome = -1;
                if (l.Kind != Ingredient.Bread && !sauce) top = y;
                top += FoodView.Height(l.Kind);
                squash = 1;
            }
            if (Toast.Wrapped && !wrapped)
            {
                stack.gameObject.SetActive(false);
                wrapped = Lib.Spawn("wrapped", transform).transform;
                foreach (var ab in new[] { "BreadA", "BreadB" })
                    foreach (var r in wrapped.GetComponentsInChildren<Renderer>())
                        for (int i = 0; i < r.sharedMaterials.Length; i++)
                            if (r.sharedMaterials[i].name == ab) { var b = new MaterialPropertyBlock(); b.SetTexture(Lib.BaseMap, Lib.Tex("bread_4")); r.SetPropertyBlock(b, i); }
                squash = 1;
            }
        }

        void Update()
        {
            squash = Mathf.MoveTowards(squash, 0, Time.deltaTime * 5);
            float s = Mathf.Sin(squash * Mathf.PI) * .12f;
            transform.localScale = new Vector3(1 + s * .5f, 1 - s, 1 + s * .5f);
        }
    }
}
