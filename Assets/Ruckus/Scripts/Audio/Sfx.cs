using System.Collections.Generic;
using UnityEngine;

namespace Ruckus
{
    /// <summary>Pooled sound effects + music with crossfade. Clips live in Resources/Audio.</summary>
    public class Sfx : MonoBehaviour
    {
        static Sfx I;
        readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        readonly Dictionary<string, List<AudioClip>> variants = new Dictionary<string, List<AudioClip>>();

        bool Pick(string name, out AudioClip c)
        {
            if (variants.TryGetValue(name, out var list) && list.Count > 0)
            {
                // never the same take twice in a row
                int i = Random.Range(0, list.Count);
                if (list.Count > 1 && lastPick.TryGetValue(name, out int last) && i == last) i = (i + 1 + Random.Range(0, list.Count - 1)) % list.Count;
                lastPick[name] = i;
                c = list[i];
                return true;
            }
            return clips.TryGetValue(name, out c);
        }
        readonly List<AudioSource> pool = new List<AudioSource>();
        AudioSource musicA, musicB;
        bool musicBattle;
        bool musicOn;
        float musicFade = 1f;
        readonly Dictionary<string, float> lastPlayed = new Dictionary<string, float>();
        readonly Dictionary<string, int> lastPick = new Dictionary<string, int>();
        static readonly string[] HeroTag = { "tok", "vol", "sir" };

        /// <summary>The hero's own take on a sound when the pack has one (Tokmak: drums, Voltaj: guitar, Siren: the bat), else the plain one.</summary>
        public static void Play3DHero(string name, int hero, Vector3 pos, float vol = 1f, float pitchVar = 0.04f)
        {
            if (I != null && hero >= 0 && hero < HeroTag.Length)
            {
                string n = name + "_" + HeroTag[hero];
                if (I.variants.ContainsKey(n)) { Play3D(n, pos, vol, pitchVar); return; }
            }
            Play3D(name, pos, vol, pitchVar);
        }

        void Awake()
        {
            I = this;
            DontDestroyOnLoad(gameObject);
            foreach (var c in Resources.LoadAll<AudioClip>("Audio")) clips[c.name] = c;
            foreach (var kv in clips)
            {
                int k = kv.Key.IndexOf("__", System.StringComparison.Ordinal);
                string baseName = k > 0 ? kv.Key.Substring(0, k) : kv.Key;
                if (!variants.TryGetValue(baseName, out var list)) variants[baseName] = list = new List<AudioClip>();
                list.Add(kv.Value);
            }
            for (int i = 0; i < 28; i++) pool.Add(NewSource());
            musicA = gameObject.AddComponent<AudioSource>();
            musicB = gameObject.AddComponent<AudioSource>();
            foreach (var m in new[] { musicA, musicB }) { m.loop = true; m.playOnAwake = false; m.volume = 0; m.spatialBlend = 0; m.priority = 0; }
        }

        void Start() { PlayMusic(false); }

        AudioSource NewSource()
        {
            var go = new GameObject("sfx");
            go.transform.SetParent(transform, false);
            var s = go.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.rolloffMode = AudioRolloffMode.Linear;
            s.minDistance = 4f;
            s.maxDistance = 45f;
            s.dopplerLevel = 0;
            return s;
        }

        AudioSource Free()
        {
            foreach (var s in pool) if (!s.isPlaying) return s;
            var n = NewSource();
            if (pool.Count < 48) pool.Add(n);
            return n;
        }

        // effects sit well under the music
        static float SfxVol => (Game.Settings != null ? Game.Settings.sfx : 1f) * 0.5f;
        static float MusicVol => Game.Settings != null ? Game.Settings.music : 0.6f;

        public static void Play2D(string name, float vol = 1f, float pitch = 1f)
        {
            if (I == null || !I.Pick(name, out var c)) return;
            if (!I.RateOk(name)) return;
            var s = I.Free();
            s.spatialBlend = 0;
            s.clip = c;
            s.volume = vol * SfxVol;
            s.pitch = pitch;
            s.Play();
        }

        public static void Play3D(string name, Vector3 pos, float vol = 1f, float pitchVar = 0.08f)
        {
            if (I == null || !I.Pick(name, out var c)) return;
            if (!I.RateOk(name)) return;
            var cam = CameraRig.I != null ? CameraRig.I.transform.position : pos;
            if ((cam - pos).sqrMagnitude > 60f * 60f) return;
            var s = I.Free();
            s.transform.position = pos;
            s.spatialBlend = 0.85f;
            s.clip = c;
            s.volume = vol * SfxVol;
            s.pitch = 1f + Random.Range(-pitchVar, pitchVar);
            s.Play();
        }

        bool RateOk(string name)
        {
            float now = Time.unscaledTime;
            if (lastPlayed.TryGetValue(name, out float t) && now - t < 0.025f) return false;
            lastPlayed[name] = now;
            return true;
        }

        public static void PlayMusic(bool battle)
        {
            if (I == null) return;
            if (I.musicOn && I.musicBattle == battle) return;
            I.musicOn = true;
            I.musicBattle = battle;
            if (!I.Pick(battle ? "music_battle" : "music_menu", out var c)) return;
            // swap A/B for crossfade
            var tmp = I.musicA; I.musicA = I.musicB; I.musicB = tmp;
            I.musicA.clip = c;
            I.musicA.volume = 0;
            I.musicA.Play();
            I.musicFade = 0;
        }

        public static void ApplyVolumes() { }

        void Update()
        {
            musicFade = Mathf.MoveTowards(musicFade, 1f, Time.unscaledDeltaTime / 1.5f);
            float target = MusicVol * (musicBattle ? 0.55f : 0.7f);
            musicA.volume = target * musicFade;
            musicB.volume = target * (1f - musicFade);
            if (musicFade >= 1f && musicB.isPlaying) musicB.Stop();
        }
    }
}
