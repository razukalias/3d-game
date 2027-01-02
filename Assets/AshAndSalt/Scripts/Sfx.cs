using System.Collections.Generic;
using UnityEngine;

namespace AshAndSalt
{
    /// <summary>Plays everything you hear, from Resources/Audio, and keeps the subtitle for the line being spoken.</summary>
    public class Sfx : MonoBehaviour
    {
        struct Line { public string Speaker, Text, Clip; public float Seconds; }

        static Sfx me;
        static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();

        readonly Queue<Line> lines = new Queue<Line>();
        AudioSource effects, voice, ambience, heart, loopA, loopB;
        AudioSource[] music;
        float[] musicTarget;
        int musicNow;
        float voiceLeft, heartTarget = 0, duck = 1;
        bool muted;

        public static string Speaker { get; private set; } = "";
        public static string Subtitle { get; private set; } = "";
        public static bool Speaking => me != null && (me.voiceLeft > 0 || me.lines.Count > 0);

        public static void Create(GameObject owner)
        {
            me = owner.AddComponent<Sfx>();
            me.effects = me.Source(false);
            me.voice = me.Source(false);
            me.ambience = me.Source(true);
            me.heart = me.Source(true);
            me.loopA = me.Source(true);
            me.loopB = me.Source(true);
            me.music = new[] { me.Source(true), me.Source(true) };
            me.musicTarget = new float[2];
            Speaker = Subtitle = "";
        }

        AudioSource Source(bool loop)
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.loop = loop;
            s.spatialBlend = 0;
            return s;
        }

        static AudioClip Clip(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            if (!clips.TryGetValue(name, out AudioClip clip) || clip == null)
            {
                clip = Resources.Load<AudioClip>("Audio/" + name);
                clips[name] = clip;
                if (clip == null) Debug.LogWarning("Missing sound: " + name);
            }
            return clip;
        }

        public static void Play(string name, float volume = 1)
        {
            AudioClip clip = me == null ? null : Clip(name);
            if (clip != null) me.effects.PlayOneShot(clip, volume);
        }

        /// <summary>Queues a spoken line. Optional lines are skipped when somebody is already talking.</summary>
        public static void Say(string speaker, string text, string clip = null, bool optional = false)
        {
            if (me == null || optional && Speaking) return;
            AudioClip c = Clip(clip);
            me.lines.Enqueue(new Line { Speaker = speaker, Text = text, Clip = clip, Seconds = c != null ? c.length + 0.25f : 1.6f + text.Length * 0.05f });
        }

        public static void StopTalking()
        {
            if (me == null) return;
            me.lines.Clear();
            me.voice.Stop();
            me.voiceLeft = 0;
            Speaker = Subtitle = "";
        }

        public static void Music(string name, float volume = 0.5f)
        {
            if (me == null) return;
            me.musicTarget[me.musicNow] = 0;
            me.musicNow = 1 - me.musicNow;
            AudioClip clip = Clip(name);
            me.musicTarget[me.musicNow] = clip == null ? 0 : volume;
            if (clip == null) return;
            me.music[me.musicNow].clip = clip;
            me.music[me.musicNow].volume = 0;
            me.music[me.musicNow].Play();
        }

        public static void Ambience(string name, float volume = 0.6f) => Loop(me == null ? null : me.ambience, name, volume);
        public static void Heartbeat(float volume) { if (me != null) me.heartTarget = volume; }

        /// <summary>Two loops for the radio: static and the lullaby.</summary>
        public static void Radio(float noise, float song)
        {
            if (me == null) return;
            Loop(me.loopA, noise > 0 || song > 0 ? "SFX-AMB-06_Radio_Static" : null, noise);
            Loop(me.loopB, noise > 0 || song > 0 ? "MUS-ELENA-01_Lullaby_Clean" : null, song);
        }

        /// <summary>Total silence, for the moment the bowl is sealed.</summary>
        public static void Silence(bool on) { if (me != null) me.muted = on; }

        static void Loop(AudioSource s, string name, float volume)
        {
            if (s == null) return;
            AudioClip clip = Clip(name);
            if (clip == null) { s.Stop(); s.clip = null; return; }
            if (s.clip != clip) s.clip = clip;
            if (!s.isPlaying) s.Play();
            s.volume = volume;
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            AudioListener.volume = Mathf.MoveTowards(AudioListener.volume, muted ? 0 : 1, dt * (muted ? 20 : 2));
            duck = Mathf.MoveTowards(duck, voiceLeft > 0 ? 0.45f : 1, dt * 3);
            for (int i = 0; i < 2; i++)
            {
                music[i].volume = Mathf.MoveTowards(music[i].volume, musicTarget[i] * duck, dt * 0.7f);
                if (music[i].volume <= 0 && musicTarget[i] <= 0 && music[i].isPlaying) music[i].Stop();
            }
            if (heartTarget > 0 && !heart.isPlaying) Loop(heart, "SFX-AUX-02_Room14_Heartbeat", 0);
            heart.volume = Mathf.MoveTowards(heart.volume, heartTarget, dt);
            if (heartTarget <= 0 && heart.volume <= 0 && heart.isPlaying) heart.Stop();

            if (voiceLeft > 0 && (voiceLeft -= dt) > 0) return;
            if (lines.Count == 0) { Speaker = Subtitle = ""; return; }
            Line line = lines.Dequeue();
            Speaker = line.Speaker;
            Subtitle = line.Text;
            voiceLeft = line.Seconds;
            voice.clip = Clip(line.Clip);
            if (voice.clip != null) voice.Play();
        }

        void OnDestroy() => AudioListener.volume = 1;
    }
}
