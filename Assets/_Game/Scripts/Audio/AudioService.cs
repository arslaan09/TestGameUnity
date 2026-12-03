using System.Collections;
using StandingWave.Core;
using UnityEngine;

namespace StandingWave.Audio
{
    public enum Sfx { UiBlip, UiConfirm, Hurt, Kill, Shard, Perfect, HarmonyUp, Slam, Chime, Dash, Pick, Boss, Win, Lose, Thud, Shatter }

    /// <summary>
    /// Builds every sound at load (spread across frames), owns a 24-voice pool and the layered music loop.
    /// Persists across scenes (created by the Boot scene).
    /// </summary>
    public sealed class AudioService : MonoBehaviour
    {
        public static AudioService Instance { get; private set; }
        const int Voices = 24;

        public bool Ready { get; private set; }
        public readonly BeatClock Beat = new BeatClock();

        AudioClip[] notes;
        AudioClip[] sfx;
        AudioClip[] layers;                 // pad, bass, arp, drums, lead
        AudioSource[] pool;
        AudioSource[] music;
        float[] layerTarget = new float[5];
        float[] layerVol = new float[5];
        int nextVoice;
        float lastNoteTime;
        public float Master = 1f, MusicVol = 0.7f, SfxVol = 0.9f;
        public float NoteHzMs; // diagnostics

        void Awake()
        {
            if (Instance != null) { Destroy(gameObject); return; }
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        public static AudioService Create()
        {
            var go = new GameObject("AudioService");
            go.AddComponent<AudioListenerGuard>();
            return go.AddComponent<AudioService>();
        }

        public void ApplySettings(SettingsData s) { Master = s.master; MusicVol = s.music; SfxVol = s.sfx; }

        public IEnumerator Build()
        {
            notes = new AudioClip[Synth.NoteCount];
            for (int i = 0; i < notes.Length; i++)
            {
                notes[i] = ToClip("note" + i, Synth.Pluck(Synth.NoteFreq(i)));
                if (i % 4 == 3) yield return null;
            }
            sfx = new AudioClip[System.Enum.GetValues(typeof(Sfx)).Length];
            sfx[(int)Sfx.UiBlip] = ToClip("blip", Synth.Blip(880));
            sfx[(int)Sfx.UiConfirm] = ToClip("confirm", Synth.Jingle(new[] { 5, 7, 10 }, 0.06, 0.3));
            sfx[(int)Sfx.Hurt] = ToClip("hurt", Synth.Thud());
            sfx[(int)Sfx.Kill] = ToClip("kill", Synth.Blip(1320, 0.12));
            sfx[(int)Sfx.Shard] = ToClip("shard", Synth.Blip(1760, 0.06));
            sfx[(int)Sfx.Perfect] = ToClip("perfect", Synth.Jingle(new[] { 10, 12 }, 0.05, 0.25));
            sfx[(int)Sfx.HarmonyUp] = ToClip("harmonyup", Synth.Jingle(new[] { 5, 7, 9, 12 }, 0.07, 0.4));
            sfx[(int)Sfx.Slam] = ToClip("slam", Synth.Kick());
            sfx[(int)Sfx.Chime] = ToClip("chime", Synth.Pluck(Synth.NoteFreq(12), 0.5, 7));
            sfx[(int)Sfx.Dash] = ToClip("dash", Synth.Hat());
            sfx[(int)Sfx.Pick] = ToClip("pick", Synth.Jingle(new[] { 7, 10, 12, 14 }, 0.07, 0.5));
            sfx[(int)Sfx.Boss] = ToClip("boss", Synth.Jingle(new[] { 0, 0, 3, 0, 5 }, 0.2, 1.0));
            sfx[(int)Sfx.Win] = ToClip("win", Synth.Jingle(new[] { 5, 7, 9, 10, 12, 14 }, 0.14, 1.2));
            sfx[(int)Sfx.Lose] = ToClip("lose", Synth.Jingle(new[] { 9, 7, 5, 3, 0 }, 0.18, 1.0));
            sfx[(int)Sfx.Thud] = ToClip("thud", Synth.Thud());
            sfx[(int)Sfx.Shatter] = ToClip("shatter", Synth.Snare());
            yield return null;

            layers = new AudioClip[5];
            layers[0] = ToClip("pad", Synth.Pad()); yield return null;
            layers[1] = ToClip("bass", Synth.Bass()); yield return null;
            layers[2] = ToClip("arp", Synth.Arp()); yield return null;
            layers[3] = ToClip("drums", Synth.Drums()); yield return null;
            layers[4] = ToClip("lead", Synth.Lead()); yield return null;

            pool = new AudioSource[Voices];
            for (int i = 0; i < Voices; i++)
            {
                var go = new GameObject("Voice" + i);
                go.transform.SetParent(transform);
                var a = go.AddComponent<AudioSource>();
                a.playOnAwake = false; a.spatialBlend = 0f;
                var rv = go.AddComponent<AudioReverbFilter>();
                rv.reverbPreset = AudioReverbPreset.Room;
                pool[i] = a;
            }
            music = new AudioSource[layers.Length];
            for (int i = 0; i < layers.Length; i++)
            {
                var go = new GameObject("Music" + i);
                go.transform.SetParent(transform);
                var a = go.AddComponent<AudioSource>();
                a.clip = layers[i]; a.loop = true; a.playOnAwake = false; a.volume = 0f;
                music[i] = a;
            }
            Ready = true;
        }

        static AudioClip ToClip(string name, float[] data)
        {
            var c = AudioClip.Create(name, data.Length, 1, Synth.Rate, false);
            c.SetData(data, 0);
            return c;
        }

        // ---------- playback ----------

        AudioSource NextVoice()
        {
            for (int i = 0; i < Voices; i++)
            {
                var a = pool[(nextVoice + i) % Voices];
                if (!a.isPlaying) { nextVoice = (nextVoice + i + 1) % Voices; return a; }
            }
            var s = pool[nextVoice]; nextVoice = (nextVoice + 1) % Voices;   // steal oldest
            return s;
        }

        public void PlaySfx(Sfx id, float volume = 1f, float pitch = 1f)
        {
            if (!Ready) return;
            var a = NextVoice();
            a.pitch = pitch; a.volume = volume * SfxVol * Master;
            a.clip = sfx[(int)id]; a.Play();
        }

        /// <summary>Impact note: index from the cell, loudness from energy. Rate limited to keep polyphony readable.</summary>
        public void PlayNote(int cellIndex, float energy01)
        {
            if (!Ready || Time.unscaledTime - lastNoteTime < 0.035f) return;
            lastNoteTime = Time.unscaledTime;
            var a = NextVoice();
            a.pitch = 1f; a.volume = Mathf.Clamp01(0.15f + energy01 * 0.85f) * 0.9f * SfxVol * Master;
            a.clip = notes[Mathf.Abs(cellIndex) % notes.Length]; a.Play();
        }

        public void PlayNoteScheduled(int idx, double dsp, float vol = 0.8f)
        {
            if (!Ready) return;
            var a = NextVoice();
            a.pitch = 1f; a.volume = vol * SfxVol * Master; a.clip = notes[Mathf.Abs(idx) % notes.Length];
            a.PlayScheduled(dsp);
        }

        // ---------- music ----------

        public void StartMusic(double bpm)
        {
            if (!Ready) return;
            StopMusic();
            double start = AudioSettings.dspTime + 0.15;
            for (int i = 0; i < music.Length; i++)
            {
                music[i].pitch = (float)(bpm / 96.0);
                music[i].timeSamples = 0;
                music[i].PlayScheduled(start);
            }
            Beat.Start(start, bpm);
        }

        public void SetTempo(double bpm)
        {
            if (!Ready) return;
            Beat.Retempo(AudioSettings.dspTime, bpm);
            foreach (var m in music) m.pitch = (float)(bpm / 96.0);
        }

        public void StopMusic()
        {
            if (music == null) return;
            foreach (var m in music) m.Stop();
            for (int i = 0; i < layerVol.Length; i++) { layerVol[i] = 0f; layerTarget[i] = 0f; }
        }

        public void SetIntensity(int harmony, int movement)
        {
            layerTarget[0] = 1f;
            layerTarget[1] = (harmony >= 2 || movement >= 3) ? 1f : 0f;
            layerTarget[2] = (harmony >= 3 || movement >= 5) ? 1f : 0f;
            layerTarget[3] = (movement >= 2 || harmony >= 2) ? 1f : 0f;
            layerTarget[4] = (harmony >= 4 || movement >= 8) ? 1f : 0f;
        }

        public void SetMusicDuck(float duck) => this.duck = duck;
        float duck = 1f;

        void Update()
        {
            if (!Ready || music == null) return;
            float[] gain = { 0.55f, 0.6f, 0.45f, 0.7f, 0.5f };
            for (int i = 0; i < music.Length; i++)
            {
                layerVol[i] = Mathf.MoveTowards(layerVol[i], layerTarget[i], Time.unscaledDeltaTime * 0.7f);
                music[i].volume = layerVol[i] * gain[i] * MusicVol * Master * duck;
            }
        }
    }

    /// <summary>Ensures a listener exists when a scene has none (menus before the camera loads).</summary>
    public sealed class AudioListenerGuard : MonoBehaviour { }
}
