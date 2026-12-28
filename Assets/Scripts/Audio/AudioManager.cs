using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace EveryoneBelongsHere.Audio
{
    /// <summary>
    /// Lightweight audio controller with procedural placeholder SFX/ambience clips
    /// and dual-source ambience crossfading. Checks Resources/Audio/{id} first so
    /// real recordings can replace placeholders without code changes.
    /// </summary>
    public sealed class AudioManager : MonoBehaviour
    {
        private const int SampleRate = 22050;

        private static AudioManager _instance;
        public static AudioManager Instance => EnsureInstance();

        private AudioSource _sfxSource;
        private AudioSource _voiceSource;
        private AudioSource _ambienceA;
        private AudioSource _ambienceB;
        private bool _usingA = true;
        private Coroutine _crossfadeRoutine;
        private string _currentAmbienceId;

        private readonly Dictionary<string, AudioClip> _clipCache = new Dictionary<string, AudioClip>(StringComparer.OrdinalIgnoreCase);

        public string CurrentAmbienceId => _currentAmbienceId;
        public bool IsAmbiencePlaying => (_usingA ? _ambienceA : _ambienceB) != null &&
                                         (_usingA ? _ambienceA : _ambienceB).isPlaying;

        public static AudioManager EnsureInstance()
        {
            if (_instance != null) return _instance;

            _instance = FindAnyObjectByType<AudioManager>();
            if (_instance != null) return _instance;

            var go = new GameObject("[AudioManager]");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<AudioManager>();
            return _instance;
        }

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }
            _instance = this;
            if (Application.isPlaying)
                DontDestroyOnLoad(gameObject);

            _sfxSource = CreateSource("SFX", loop: false, volume: 0.7f);
            _voiceSource = CreateSource("Voice", loop: false, volume: 1.0f);
            _ambienceA = CreateSource("AmbienceA", loop: true, volume: 0f);
            _ambienceB = CreateSource("AmbienceB", loop: true, volume: 0f);
        }

        private AudioSource CreateSource(string label, bool loop, float volume)
        {
            var child = new GameObject(label);
            child.transform.SetParent(transform, false);
            var src = child.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = loop;
            src.volume = volume;
            src.spatialBlend = 0f;
            return src;
        }

        public void PlaySfx(string id, float volume = 1f)
        {
            if (string.IsNullOrWhiteSpace(id)) return;
            AudioClip clip = GetOrCreateClip(id);
            if (clip == null) return;
            _sfxSource.PlayOneShot(clip, Mathf.Clamp01(volume));
        }

        /// <summary>
        /// Plays an Animal-Crossing-style pitch-varied voice syllable unique to the speaking character.
        /// </summary>
        public void PlayVoiceBlip(string characterId, float volume = 0.35f)
        {
            string key = string.IsNullOrWhiteSpace(characterId)
                ? "voice_teacher"
                : $"voice_{characterId.Trim().ToLowerInvariant()}";

            AudioClip clip = GetOrCreateClip(key);
            if (clip == null) return;

            _voiceSource.pitch = UnityEngine.Random.Range(0.93f, 1.07f);
            _voiceSource.PlayOneShot(clip, Mathf.Clamp01(volume));
        }

        public void CrossfadeAmbience(string id, float duration = 0.8f, float targetVolume = 0.35f)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                StopAmbience(duration);
                return;
            }

            if (string.Equals(_currentAmbienceId, id, StringComparison.OrdinalIgnoreCase) && IsAmbiencePlaying)
                return;

            AudioClip clip = GetOrCreateClip(id);
            if (clip == null) return;

            _currentAmbienceId = id;
            AudioSource incoming = _usingA ? _ambienceB : _ambienceA;
            AudioSource outgoing = _usingA ? _ambienceA : _ambienceB;
            _usingA = !_usingA;

            incoming.clip = clip;
            incoming.volume = 0f;
            incoming.Play();

            if (_crossfadeRoutine != null)
                StopCoroutine(_crossfadeRoutine);
            _crossfadeRoutine = StartCoroutine(FadeRoutine(outgoing, incoming, Mathf.Max(0.01f, duration), targetVolume));
        }

        public void StopAmbience(float duration = 0.5f)
        {
            _currentAmbienceId = null;
            AudioSource active = _usingA ? _ambienceA : _ambienceB;
            AudioSource inactive = _usingA ? _ambienceB : _ambienceA;
            inactive.Stop();

            if (_crossfadeRoutine != null)
                StopCoroutine(_crossfadeRoutine);
            _crossfadeRoutine = StartCoroutine(FadeRoutine(active, null, Mathf.Max(0.01f, duration), 0f));
        }

        private IEnumerator FadeRoutine(AudioSource outgoing, AudioSource incoming, float duration, float targetVolume)
        {
            float startOut = outgoing != null ? outgoing.volume : 0f;
            float elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                if (outgoing != null)
                    outgoing.volume = Mathf.Lerp(startOut, 0f, t);
                if (incoming != null)
                    incoming.volume = Mathf.Lerp(0f, targetVolume, t);
                yield return null;
            }

            if (outgoing != null)
            {
                outgoing.volume = 0f;
                outgoing.Stop();
            }
            if (incoming != null)
                incoming.volume = targetVolume;

            _crossfadeRoutine = null;
        }

        public AudioClip GetOrCreateClip(string id)
        {
            if (_clipCache.TryGetValue(id, out AudioClip cached))
                return cached;

            AudioClip loaded = Resources.Load<AudioClip>($"Audio/{id}");
            if (loaded != null)
            {
                _clipCache[id] = loaded;
                return loaded;
            }

            AudioClip procedural = id.ToLowerInvariant() switch
            {
                "bell" => CreateBellClip(),
                "knock" => CreateKnockClip(),
                "blip" => CreateBlipClip(),
                "footsteps" => CreateFootstepsClip(),
                "desk_scrape" => CreateDeskScrapeClip(),
                "whisper" => CreateWhisperClip(),
                "glance_pop" => CreateGlancePopClip(),
                "chalk_write" => CreateChalkWriteClip(),
                "voice_teacher" => CreateVoiceSyllableClip("voice_teacher", baseFreq: 320f, warmth: 0.30f, bend: 1.04f),
                "voice_yuma" => CreateVoiceSyllableClip("voice_yuma", baseFreq: 395f, warmth: 0.10f, bend: 0.94f),
                "voice_student_a" => CreateVoiceSyllableClip("voice_student_a", baseFreq: 485f, warmth: 0.22f, bend: 1.08f),
                "voice_student_b" => CreateVoiceSyllableClip("voice_student_b", baseFreq: 245f, warmth: 0.45f, bend: 0.97f),
                "voice_student_c" => CreateVoiceSyllableClip("voice_student_c", baseFreq: 350f, warmth: 0.25f, bend: 0.96f),
                "voice_thought" => CreateVoiceSyllableClip("voice_thought", baseFreq: 280f, warmth: 0.05f, bend: 0.98f),
                "chatter" or "classroom_ambience" => CreateRoomAmbienceClip(id, lowPassFactor: 0.14f, baseFreq: 110f),
                "corridor_ambience" => CreateRoomAmbienceClip(id, lowPassFactor: 0.08f, baseFreq: 85f),
                _ => id.StartsWith("voice_", StringComparison.OrdinalIgnoreCase)
                    ? CreateVoiceSyllableClip(id, baseFreq: 340f, warmth: 0.2f, bend: 1.0f)
                    : CreateBlipClip()
            };

            _clipCache[id] = procedural;
            return procedural;
        }

        private static AudioClip CreateBellClip()
        {
            float duration = 1.6f;
            int samples = Mathf.CeilToInt(SampleRate * duration);
            float[] data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)SampleRate;
                float freq = t < 0.55f ? 659.25f : 554.37f; // E5 -> C#5 school chime
                float localT = t < 0.55f ? t : t - 0.55f;
                float env = Mathf.Exp(-localT * 3.8f) * Mathf.Min(1f, localT * 60f);
                float tone = Mathf.Sin(2f * Mathf.PI * freq * t) * 0.7f
                           + Mathf.Sin(2f * Mathf.PI * freq * 2f * t) * 0.25f;
                data[i] = tone * env * 0.35f;
            }
            return BuildClip("proc_bell", data);
        }

        private static AudioClip CreateKnockClip()
        {
            float duration = 0.7f;
            int samples = Mathf.CeilToInt(SampleRate * duration);
            float[] data = new float[samples];
            float[] hits = { 0.02f, 0.22f, 0.42f };

            foreach (float hit in hits)
            {
                int start = Mathf.RoundToInt(hit * SampleRate);
                int len = Mathf.RoundToInt(0.09f * SampleRate);
                for (int j = 0; j < len && start + j < samples; j++)
                {
                    float lt = j / (float)SampleRate;
                    float env = Mathf.Exp(-lt * 48f);
                    float thud = Mathf.Sin(2f * Mathf.PI * 145f * lt) * 0.7f
                               + Mathf.Sin(2f * Mathf.PI * 290f * lt) * 0.3f;
                    data[start + j] += thud * env * 0.55f;
                }
            }
            return BuildClip("proc_knock", data);
        }

        private static AudioClip CreateChalkWriteClip()
        {
            float duration = 0.36f;
            int samples = Mathf.CeilToInt(SampleRate * duration);
            float[] data = new float[samples];
            float[] strokeStarts = { 0.01f, 0.13f, 0.25f };
            float strokeLen = 0.085f;
            uint rng = 0x51A7E221u;
            float prevRaw = 0f;
            float smooth = 0f;

            foreach (float st in strokeStarts)
            {
                int start = Mathf.RoundToInt(st * SampleRate);
                int len = Mathf.RoundToInt(strokeLen * SampleRate);
                for (int j = 0; j < len && start + j < samples; j++)
                {
                    rng = rng * 1664525u + 1013904223u;
                    float raw = ((rng >> 8) / 8388608f) - 1f;
                    // Differentiate once for subtle chalk scrape, then smooth to keep it warm and cozy
                    float hp = raw - prevRaw * 0.72f;
                    prevRaw = raw;
                    smooth = Mathf.Lerp(smooth, hp, 0.42f);

                    float u = j / (float)len;
                    float env = Mathf.Sin(u * Mathf.PI);
                    env *= env;
                    data[start + j] += smooth * env * 0.18f;
                }
            }
            return BuildClip("proc_chalk_write", data);
        }

        private static AudioClip CreateBlipClip()
        {
            float duration = 0.045f;
            int samples = Mathf.CeilToInt(SampleRate * duration);
            float[] data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)SampleRate;
                float env = (1f - t / duration) * Mathf.Min(1f, t * 250f);
                data[i] = Mathf.Sin(2f * Mathf.PI * 520f * t) * env * 0.22f;
            }
            return BuildClip("proc_blip", data);
        }

        private static AudioClip CreateFootstepsClip()
        {
            float duration = 1.1f;
            int samples = Mathf.CeilToInt(SampleRate * duration);
            float[] data = new float[samples];
            float[] steps = { 0.05f, 0.35f, 0.65f, 0.92f };
            var rng = new System.Random(42);

            foreach (float step in steps)
            {
                int start = Mathf.RoundToInt(step * SampleRate);
                int len = Mathf.RoundToInt(0.07f * SampleRate);
                for (int j = 0; j < len && start + j < samples; j++)
                {
                    float lt = j / (float)SampleRate;
                    float env = Mathf.Exp(-lt * 55f);
                    float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                    float low = Mathf.Sin(2f * Mathf.PI * 95f * lt);
                    data[start + j] += (low * 0.6f + noise * 0.25f) * env * 0.3f;
                }
            }
            return BuildClip("proc_footsteps", data);
        }

        private static AudioClip CreateRoomAmbienceClip(string id, float lowPassFactor, float baseFreq)
        {
            float duration = 2.0f;
            int samples = Mathf.CeilToInt(SampleRate * duration);
            float[] data = new float[samples];
            var rng = new System.Random(id.GetHashCode());
            float lp = 0f;

            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)SampleRate;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = Mathf.Lerp(lp, white, lowPassFactor);
                float hum = Mathf.Sin(2f * Mathf.PI * baseFreq * t) * 0.08f;
                // Gentle loop-safe envelope at boundaries
                float edge = Mathf.Min(1f, Mathf.Min(i, samples - 1 - i) / 400f);
                data[i] = (lp * 0.25f + hum) * edge;
            }
            return BuildClip($"proc_{id}", data);
        }

        private static AudioClip CreateVoiceSyllableClip(string id, float baseFreq, float warmth, float bend)
        {
            float duration = 0.065f;
            int samples = Mathf.CeilToInt(SampleRate * duration);
            float[] data = new float[samples];
            float phase = 0f;

            for (int i = 0; i < samples; i++)
            {
                float u = i / (float)samples;
                float freq = Mathf.Lerp(baseFreq, baseFreq * bend, u);
                phase += 2f * Mathf.PI * freq / SampleRate;
                float env = Mathf.Sin(u * Mathf.PI) * Mathf.Min(1f, u * 10f);
                float fundamental = Mathf.Sin(phase);
                float harmonic = Mathf.Sin(phase * 2f) * warmth + Mathf.Sin(phase * 3f) * (warmth * 0.4f);
                data[i] = (fundamental * 0.7f + harmonic * 0.3f) * env * 0.65f;
            }
            return BuildClip($"proc_{id}", data);
        }

        private static AudioClip CreateDeskScrapeClip()
        {
            float duration = 0.28f;
            int samples = Mathf.CeilToInt(SampleRate * duration);
            float[] data = new float[samples];
            var rng = new System.Random(101);
            float lp = 0f;

            for (int i = 0; i < samples; i++)
            {
                float u = i / (float)samples;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = Mathf.Lerp(lp, white, 0.18f);
                float creak = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(130f, 95f, u) * (i / (float)SampleRate)) * 0.25f;
                float env = Mathf.Sin(u * Mathf.PI);
                data[i] = (lp * 0.45f + creak) * env * 0.32f;
            }
            return BuildClip("proc_desk_scrape", data);
        }

        private static AudioClip CreateWhisperClip()
        {
            float duration = 0.32f;
            int samples = Mathf.CeilToInt(SampleRate * duration);
            float[] data = new float[samples];
            var rng = new System.Random(202);
            float lp = 0f;

            for (int i = 0; i < samples; i++)
            {
                float u = i / (float)samples;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = Mathf.Lerp(lp, white, 0.28f);
                // Two soft hushed syllables ("psst-psst")
                float syl = Mathf.Pow(Mathf.Abs(Mathf.Sin(u * Mathf.PI * 2f)), 1.4f);
                data[i] = (white - lp) * syl * 0.18f;
            }
            return BuildClip("proc_whisper", data);
        }

        private static AudioClip CreateGlancePopClip()
        {
            float duration = 0.05f;
            int samples = Mathf.CeilToInt(SampleRate * duration);
            float[] data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float u = i / (float)samples;
                float freq = Mathf.Lerp(260f, 440f, u);
                float env = Mathf.Sin(u * Mathf.PI);
                data[i] = Mathf.Sin(2f * Mathf.PI * freq * (i / (float)SampleRate)) * env * 0.16f;
            }
            return BuildClip("proc_glance_pop", data);
        }

        private static AudioClip BuildClip(string name, float[] samples)
        {
            var clip = AudioClip.Create(name, samples.Length, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
