using UnityEngine;

namespace Noreut
{
    /// <summary>파티클을 코드로 만든다.</summary>
    static class Fx
    {
        static ParticleSystem Make(Transform parent, string mat)
        {
            var go = new GameObject("Fx");
            go.SetActive(false);
            go.transform.SetParent(parent, false);
            var p = go.AddComponent<ParticleSystem>();
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = Lib.Mat(mat);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return p;
        }

        public static ParticleSystem Smoke(Transform parent, Vector3 pos)
        {
            var p = Make(parent, "FxSmoke");
            p.transform.localPosition = pos + Vector3.up * .02f;
            p.transform.localRotation = Quaternion.Euler(-90, 0, 0);
            var m = p.main; m.startLifetime = new ParticleSystem.MinMaxCurve(1.1f, 1.9f); m.startSpeed = new ParticleSystem.MinMaxCurve(.1f, .2f); m.startSize = new ParticleSystem.MinMaxCurve(.05f, .1f); m.startRotation = new ParticleSystem.MinMaxCurve(0, 6.28f); m.simulationSpace = ParticleSystemSimulationSpace.World; m.maxParticles = 60;
            var s = p.shape; s.shapeType = ParticleSystemShapeType.Circle; s.radius = .045f;
            var v = p.velocityOverLifetime; v.enabled = true; v.space = ParticleSystemSimulationSpace.World; v.x = new ParticleSystem.MinMaxCurve(0); v.z = new ParticleSystem.MinMaxCurve(0); v.y = new ParticleSystem.MinMaxCurve(.14f);
            var z = p.sizeOverLifetime; z.enabled = true; z.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, .5f, 1, 2.6f));
            Fade(p, .25f);
            var e = p.emission; e.rateOverTime = 0;
            p.gameObject.SetActive(true);
            return p;
        }

        public static void Rate(ParticleSystem p, float rate, Color c)
        {
            var e = p.emission; e.rateOverTime = rate;
            var m = p.main; m.startColor = c;
        }

        public static ParticleSystem Burst(Transform parent, string mat, Color c, float size, float gravity)
        {
            var p = Make(parent, mat);
            var m = p.main; m.startLifetime = new ParticleSystem.MinMaxCurve(.35f, .8f); m.startSpeed = new ParticleSystem.MinMaxCurve(.25f, .8f); m.startSize = new ParticleSystem.MinMaxCurve(size * .5f, size); m.startColor = c; m.gravityModifier = gravity * .3f; m.simulationSpace = ParticleSystemSimulationSpace.World;
            var s = p.shape; s.shapeType = ParticleSystemShapeType.Hemisphere; s.radius = .04f; s.rotation = new Vector3(-90, 0, 0);
            var e = p.emission; e.rateOverTime = 0;
            Fade(p, .02f);
            p.gameObject.SetActive(true);
            return p;
        }

        static void Fade(ParticleSystem p, float inTime)
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, inTime), new GradientAlphaKey(0, 1) });
            var c = p.colorOverLifetime; c.enabled = true; c.color = g;
        }
    }
}
