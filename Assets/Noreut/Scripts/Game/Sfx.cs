using System.Collections.Generic;
using UnityEngine;

namespace Noreut
{
    public sealed class Sfx : MonoBehaviour
    {
        static Sfx me;
        AudioSource[] pool;
        AudioSource sizzle, music, ambience;
        int next;
        float sizzleTarget;

        public static Sfx Create(Transform parent)
        {
            me = new GameObject("Audio").AddComponent<Sfx>();
            me.transform.SetParent(parent, false);
            me.pool = new AudioSource[12];
            for (int i = 0; i < me.pool.Length; i++) { me.pool[i] = me.gameObject.AddComponent<AudioSource>(); me.pool[i].playOnAwake = false; }
            me.sizzle = me.Loop("sizzle", 0); me.music = me.Loop("music", 0); me.ambience = me.Loop("ambience", 0);
            ApplyVolumes();
            return me;
        }

        AudioSource Loop(string clip, float vol)
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.clip = Lib.Load<AudioClip>("Audio/" + clip); s.loop = true; s.volume = vol; s.Play();
            return s;
        }

        public static void Play(string clip, float vol = .7f, float pitch = 1, float vary = .06f)
        {
            if (!me) return;
            var s = me.pool[me.next++ % me.pool.Length];
            s.clip = Lib.Load<AudioClip>("Audio/" + clip);
            s.volume = vol * Options.Now.effects; s.pitch = pitch + Random.Range(-vary, vary);
            s.Play();
        }

        public static void Sizzle(int items) { if (me) me.sizzleTarget = items == 0 ? 0 : .16f + .07f * Mathf.Min(items, 7); }

        public static void ApplyVolumes()
        {
            var o = Options.Now;
            AudioListener.volume = o.master;
            if (!me) return;
            me.music.volume = .37f * o.music; me.ambience.volume = .5f * o.ambience;
        }

        void OnApplicationFocus(bool on) => AudioListener.volume = on || !Options.Now.muteUnfocused ? Options.Now.master : 0;

        void Update() => sizzle.volume = Mathf.Lerp(sizzle.volume, Time.timeScale == 0 ? 0 : sizzleTarget * Options.Now.effects, 1 - Mathf.Exp(-6 * Time.unscaledDeltaTime));
    }
}
