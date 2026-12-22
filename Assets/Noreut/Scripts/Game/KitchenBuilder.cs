using System;
using System.Collections.Generic;
using Noreut.Core;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Noreut
{
    /// <summary>layout.json을 읽어 가게를 조립한다. 에디터의 씬 생성 메뉴와 런타임이 같이 쓴다.</summary>
    public static class KitchenBuilder
    {
        public const string RootName = "Kitchen";
        public const float GrillTop = .936f, BoardTop = .931f;
        public static readonly Vector3[] Slots = MakeSlots();
        public static readonly Vector3[] BoardSpots = { new Vector3(.715f, BoardTop, -.107f), new Vector3(.9f, BoardTop, -.107f), new Vector3(1.085f, BoardTop, -.107f), new Vector3(.715f, BoardTop, .066f), new Vector3(.9f, BoardTop, .066f), new Vector3(1.085f, BoardTop, .066f) };

        /// <summary>구운 재료를 잠시 두는 대기 트레이의 칸.</summary>
        public static readonly Vector3[] RestSpots = { new Vector3(1.335f, .914f, -.135f), new Vector3(1.505f, .914f, -.135f), new Vector3(1.335f, .914f, .03f), new Vector3(1.505f, .914f, .03f), new Vector3(1.335f, .914f, .195f), new Vector3(1.505f, .914f, .195f) };

        /// <summary>음료 꼭지 아래 컵 자리. 순서는 Drinks.MakeTaps와 같다.</summary>
        public static readonly Vector3[] TapSpots = { new Vector3(1.435f, .946f, -.56f), new Vector3(1.425f, .956f, -.8f), new Vector3(1.425f, .956f, -1f) };
        /// <summary>벽 투입구 앞.</summary>
        public static readonly Vector3 TrashMouth = new Vector3(1.6f, 1.15f, .14f);

        static Vector3[] MakeSlots()
        {
            var v = new Vector3[8];
            for (int i = 0; i < 8; i++) v[i] = new Vector3(-.33f + .22f * (i % 4), GrillTop, i < 4 ? 0f : .23f);
            return v;
        }

        public static Transform Build()
        {
            var root = new GameObject(RootName).transform;
            var file = JsonUtility.FromJson<LayoutFile>(Lib.Load<TextAsset>("Data/layout").text);
            foreach (var it in file.items)
            {
                var go = Lib.Spawn(it.model, root, it.name);
                go.transform.localPosition = new Vector3(it.x, it.y, it.z);
                go.transform.localRotation = Quaternion.Euler(0, it.yaw, 0);
                go.transform.localScale = Vector3.one * it.scale;
                Setup(go, it.name);
            }
            for (int i = 0; i < Slots.Length; i++) Zone(root, "Slot" + i, Slots[i] + Vector3.up * .012f, new Vector3(.2f, .05f, .21f), TargetKind.Slot, i, "철판");
            for (int i = 0; i < BoardSpots.Length; i++) Zone(root, "BoardSpot" + i, BoardSpots[i] + Vector3.up * .03f, new Vector3(.18f, .08f, .168f), TargetKind.Board, i, "조립대");
            for (int i = 0; i < RestSpots.Length; i++) Zone(root, "Rest" + i, RestSpots[i] + Vector3.up * .02f, new Vector3(.165f, .06f, .16f), TargetKind.Rest, i, "대기 트레이");
            for (int i = 0; i < TapSpots.Length; i++) Zone(root, "Tap" + i, TapSpots[i] + new Vector3(.04f, .14f, 0), new Vector3(.26f, .38f, .19f), TargetKind.Tap, i, "음료 꼭지");
            if (Application.isPlaying) Merge(root);
            Lights(root);
            return root;
        }

        /// <summary>움직이지도 눌리지도 않는 집기를 한 덩어리로 묶어 그리는 횟수를 줄인다.</summary>
        static void Merge(Transform root)
        {
            var still = new List<GameObject>();
            foreach (Transform t in root)
            {
                if (t.GetComponent<Target>() || t.name == "Coffee" || t.name == "Dispenser" || t.name == "FireKnob" || t.name == "Tray") continue;
                foreach (var f in t.GetComponentsInChildren<MeshFilter>()) if (f.sharedMesh && f.sharedMesh.isReadable) still.Add(f.gameObject);
            }
            StaticBatchingUtility.Combine(still.ToArray(), root.gameObject);
        }

        static void Setup(GameObject go, string name)
        {
            if (name == "Src_Butter") { Clickable(go, TargetKind.Butter, "버터"); return; }
            if (name == "Src_Gloves") { Clickable(go, TargetKind.Gloves, "위생장갑"); return; }
            if (name == "Src_Paper") { Clickable(go, TargetKind.Paper, "포장지"); return; }
            if (name == "Cups") { Clickable(go, TargetKind.Cup, "컵"); return; }
            if (name == "Cans") { Clickable(go, TargetKind.Can, "콜라"); return; }
            if (name == "TimeClock") { Clickable(go, TargetKind.Clock, "출퇴근 기록기"); return; }
            if (name == "FireBox") { Clickable(go, TargetKind.Fire, "철판 불"); return; }
            if (name == "OpenSign") { Clickable(go, TargetKind.Sign, "팻말"); return; }
            if (name == "Trash") { Clickable(go, TargetKind.Trash, "쓰레기통"); return; }
            if (name == "Bag1" || name == "Bag2" || name == "Tablet") { Clickable(go, TargetKind.Delivery, "배달 픽업"); return; }
            if (name.StartsWith("Src_") && Enum.TryParse(name.Substring(4), out Ingredient ing)) Clickable(go, TargetKind.Source, Food.Name(ing)).Ingredient = ing;
        }

        static Target Clickable(GameObject go, TargetKind kind, string label)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            var box = go.AddComponent<BoxCollider>();
            if (rs.Length > 0)
            {
                // 회전한 물체도 딱 맞도록 로컬 공간에서 범위를 잰다.
                var min = Vector3.one * float.MaxValue; var max = -min;
                foreach (var r in rs)
                {
                    var b = r.localBounds;
                    for (int i = 0; i < 8; i++)
                    {
                        var p = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) * 2 - 1, (i >> 1 & 1) * 2 - 1, (i >> 2 & 1) * 2 - 1));
                        p = go.transform.InverseTransformPoint(r.transform.TransformPoint(p));
                        min = Vector3.Min(min, p); max = Vector3.Max(max, p);
                    }
                }
                box.center = (min + max) / 2; box.size = max - min;
            }
            var t = go.AddComponent<Target>();
            t.Kind = kind; t.Label = label;
            return t;
        }

        public static Target Zone(Transform root, string name, Vector3 pos, Vector3 size, TargetKind kind, int index, string label)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.transform.localPosition = pos;
            go.AddComponent<BoxCollider>().size = size;
            var t = go.AddComponent<Target>();
            t.Kind = kind; t.Index = index; t.Label = label;
            return t;
        }

        static void Lights(Transform root)
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(.66f, .72f, .80f);
            RenderSettings.ambientEquatorColor = new Color(.56f, .54f, .50f);
            RenderSettings.ambientGroundColor = new Color(.52f, .49f, .45f);
            RenderSettings.skybox = Lib.Mat("Sky");

            Spot(root, "KeyLight", new Vector3(-.75f, 2.75f, -.35f), new Vector3(.05f, .9f, .15f), new Color(1, .95f, .87f), 2.2f, 85, true);
            Spot(root, "FillLight", new Vector3(1.1f, 2.6f, .35f), new Vector3(.45f, .9f, .1f), new Color(1, .97f, .92f), 1.1f, 80, true);
            Spot(root, "CustomerLight", new Vector3(0, 2.55f, .4f), new Vector3(0, 1.4f, 1.7f), new Color(1, .97f, .92f), 1.6f, 110, false);
            // 매장 천장 조명은 아래로만 비춘다. 실시간 그림자는 주방 조명만 만든다.
            foreach (var at in new[] { new Vector3(0, 2.8f, -1.1f), new Vector3(-1.3f, 2.8f, 2f), new Vector3(1.3f, 2.8f, 2f), new Vector3(-1.3f, 2.8f, 3.6f), new Vector3(1.3f, 2.8f, 3.6f) })
                Spot(root, "CeilingLight", at, new Vector3(at.x, 0, at.z), new Color(1, .96f, .9f), at.z < 0 ? .9f : 1.8f, 150, false);

            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.transform.SetParent(root, false);
            sun.type = LightType.Directional; sun.color = new Color(1f, .96f, .88f); sun.intensity = 1.1f;
            sun.transform.rotation = Quaternion.Euler(42, 155, 0);
            sun.shadows = LightShadows.Soft;

            var probe = new GameObject("Reflection").AddComponent<ReflectionProbe>();
            probe.transform.SetParent(root, false);
            probe.transform.localPosition = new Vector3(0, 1.5f, .3f);
            probe.size = new Vector3(5.6f, 3.2f, 9.4f); probe.center = new Vector3(0, 0, 1.1f); probe.boxProjection = true;
            probe.resolution = 256; probe.hdr = true;
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
            probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            probe.clearFlags = ReflectionProbeClearFlags.Skybox;
            if (Application.isPlaying) probe.RenderProbe(); // 조명과 가게가 다 놓인 뒤에 찍어야 금속이 검게 나오지 않는다
        }

        /// <summary>품질에 맞춰 조명과 그림자 수를 줄인다. 매우 낮음은 후처리가 없으니 환경광을 올려 사람과 매장이 어두워지지 않게 한다.</summary>
        public static void Tune(int quality, float brightness)
        {
            var found = GameObject.Find(RootName);
            if (!found) return;
            bool lite = quality == 0; float gain = lite ? Mathf.Pow(2, brightness) : 1;
            RenderSettings.ambientSkyColor = (lite ? new Color(.74f, .74f, .74f) : new Color(.66f, .72f, .80f)) * gain;
            RenderSettings.ambientEquatorColor = (lite ? new Color(.78f, .76f, .73f) : new Color(.56f, .54f, .50f)) * gain;
            RenderSettings.ambientGroundColor = (lite ? new Color(.68f, .66f, .63f) : new Color(.52f, .49f, .45f)) * gain;
            foreach (var l in found.GetComponentsInChildren<Light>(true))
            {
                bool key = l.name == "KeyLight", people = l.name == "CustomerLight";
                l.enabled = !lite || key || people;
                if (key) l.intensity = lite ? 1.5f * gain : 2.2f;
                if (people) l.intensity = lite ? 1.2f * gain : 1.6f;
                var soft = quality > 2 ? LightShadows.Soft : LightShadows.Hard;
                l.shadows = lite ? LightShadows.None : key ? soft : quality > 3 && l.name == "FillLight" || quality > 1 && l.name == "Sun" ? soft : LightShadows.None;
            }
        }

        static void Spot(Transform root, string name, Vector3 pos, Vector3 at, Color c, float intensity, float angle, bool shadows)
        {
            var l = new GameObject(name).AddComponent<Light>();
            l.transform.SetParent(root, false);
            l.transform.localPosition = pos;
            l.transform.rotation = Quaternion.LookRotation(at - pos, Vector3.forward);
            l.type = LightType.Spot; l.color = c; l.intensity = intensity; l.range = 7;
            l.spotAngle = angle; l.innerSpotAngle = angle * .55f;
            l.shadows = shadows ? LightShadows.Soft : LightShadows.None;
            l.shadowStrength = .85f; l.shadowNearPlane = .1f;
        }

        public static VolumeProfile FillProfile(VolumeProfile p)
        {
            var tone = p.Add<Tonemapping>(true); tone.mode.value = TonemappingMode.ACES;
            var bloom = p.Add<Bloom>(true); bloom.threshold.value = 1.4f; bloom.intensity.value = .15f; bloom.scatter.value = .65f;
            var col = p.Add<ColorAdjustments>(true); col.postExposure.value = .2f; col.contrast.value = 8; col.saturation.value = 10; col.colorFilter.value = Color.white; col.hueShift.value = 0;
            var vig = p.Add<Vignette>(true); vig.intensity.value = .24f; vig.smoothness.value = .5f;
            return p;
        }

        /// <summary>씬에 저장된 옛 후처리 값이 남아 있어도 항상 코드의 값을 쓴다.</summary>
        public static void EnsureVolume(Transform root)
        {
            var v = UnityEngine.Object.FindFirstObjectByType<Volume>();
            if (!v)
            {
                v = new GameObject("PostFX").AddComponent<Volume>();
                v.transform.SetParent(root, false);
            }
            v.isGlobal = true;
            v.profile = FillProfile(ScriptableObject.CreateInstance<VolumeProfile>());
        }
    }
}
