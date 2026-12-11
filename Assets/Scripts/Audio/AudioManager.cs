using UnityEngine;
using UnityEngine.Audio;

namespace Foosball
{
    /// <summary>
    /// Sound: subscribes to GameEvents only. All clips are synthesized at
    /// runtime (original sounds — no audio files, no licensed assets):
    /// kick "thock" (noise burst + low thump), wall bounce (click), goal
    /// whistle + cheer (two-tone sweep + noise swell), UI click, countdown
    /// beeps, win jingle, and a soft crowd-ambience loop. The mixer asset
    /// (FoosballMixer: Master / Music / SFX / UI + MasterVolume) is created
    /// by MixerBuilder; the 8 SFX sources + 1 music source are pre-placed
    /// on this object and wired in the Inspector.
    /// </summary>
    public class AudioManager : MonoBehaviour
    {
        public static AudioManager Instance { get; private set; }

        [Header("Scene refs (wired by SceneBuilder)")]
        public AudioMixer mixer;
        public AudioMixerGroup musicGroup;
        public AudioMixerGroup sfxGroup;
        public AudioMixerGroup uiGroup;
        public AudioSource musicSource;

        public bool IsMuted { get; private set; }

        AudioSource[] _sfxSources = new AudioSource[0];
        AudioClip _kickClip, _bounceClip, _goalClip, _clickClip, _countClip, _goClip, _winClip, _ambienceClip;
        int _nextSfx;

        void Awake()
        {
            Instance = this;
            _sfxSources = GetComponents<AudioSource>();
            IsMuted = GameSettings.Muted;
            BuildClips();
            ApplyVolumes();
            if (musicSource != null && _ambienceClip != null)
            {
                musicSource.clip = _ambienceClip;
                musicSource.loop = true;
                musicSource.volume = 0.25f * GameSettings.MusicVolume;
                musicSource.Play();
            }
        }

        void OnEnable()
        {
            GameEvents.BallImpacted += OnBallImpacted;
            GameEvents.BallKicked += OnBallKicked;
            GameEvents.GoalScored += OnGoalScored;
            GameEvents.MatchWon += OnMatchWon;
            GameEvents.CountdownChanged += OnCountdownChanged;
        }

        void OnDisable()
        {
            GameEvents.BallImpacted -= OnBallImpacted;
            GameEvents.BallKicked -= OnBallKicked;
            GameEvents.GoalScored -= OnGoalScored;
            GameEvents.MatchWon -= OnMatchWon;
            GameEvents.CountdownChanged -= OnCountdownChanged;
        }

        // ------------------------------------------------------------------
        // Events
        // ------------------------------------------------------------------

        void OnBallImpacted(Vector3 pos, float strength)
        {
            Play(_bounceClip, 0.3f + 0.7f * strength, sfxGroup);
        }

        void OnBallKicked(Vector3 pos)
        {
            Play(_kickClip, 0.9f, sfxGroup);
        }

        void OnGoalScored(PlayerSide scorer, int scorerGoals, int otherGoals)
        {
            Play(_goalClip, 1f, sfxGroup);
        }

        void OnMatchWon(PlayerSide winner)
        {
            Play(_winClip, 1f, sfxGroup);
        }

        void OnCountdownChanged(int value)
        {
            Play(value == 0 ? _goClip : _countClip, 0.8f, uiGroup);
        }

        // ------------------------------------------------------------------
        // Public API
        // ------------------------------------------------------------------

        public void PlayClick() => Play(_clickClip, 0.7f, uiGroup);

        public void Play(AudioClip clip, float volume = 1f, AudioMixerGroup group = null)
        {
            if (clip == null || _sfxSources == null || _sfxSources.Length == 0) return;
            // Round-robin over the pre-placed SFX sources (skip musicSource).
            for (int i = 0; i < _sfxSources.Length; i++)
            {
                var src = _sfxSources[_nextSfx % _sfxSources.Length];
                _nextSfx++;
                if (src == musicSource) continue;
                if (!src.isPlaying)
                {
                    src.outputAudioMixerGroup = group ?? sfxGroup;
                    src.PlayOneShot(clip, volume);
                    return;
                }
            }
            // All busy: steal the next one.
            var steal = _sfxSources[_nextSfx % _sfxSources.Length];
            if (steal != musicSource)
            {
                steal.outputAudioMixerGroup = group ?? sfxGroup;
                steal.PlayOneShot(clip, volume);
            }
        }

        public void ToggleMute()
        {
            SetMuted(!IsMuted);
        }

        public void SetMuted(bool muted)
        {
            IsMuted = muted;
            GameSettings.Muted = muted;
            ApplyVolumes();
        }

        /// <summary>
        /// Apply master/music/SFX volumes + mute live. Master goes through
        /// the mixer's exposed MasterVolume (dB); Music/SFX use their
        /// exposed mixer params when present and always also scale the
        /// source volumes, so the sliders work even on a mixer asset that
        /// predates the extra exposed parameters.
        /// </summary>
        public void ApplyVolumes()
        {
            IsMuted = GameSettings.Muted;
            if (mixer != null)
            {
                float masterDb = IsMuted || GameSettings.MasterVolume <= 0.001f
                    ? -80f : Mathf.Log10(GameSettings.MasterVolume) * 20f;
                mixer.SetFloat("MasterVolume", masterDb);
            }
            // Music/SFX: mixer param when exposed, else source-volume scale
            // (never both — that would square the slider).
            bool musicViaMixer = SetMixerDb("MusicVolume", GameSettings.MusicVolume);
            bool sfxViaMixer = SetMixerDb("SfxVolume", GameSettings.SfxVolume);
            SetMixerDb("UiVolume", GameSettings.SfxVolume);
            if (musicSource != null)
                musicSource.volume = 0.25f * (musicViaMixer ? 1f : GameSettings.MusicVolume);
            if (_sfxSources != null)
                foreach (var src in _sfxSources)
                    if (src != null && src != musicSource)
                        src.volume = sfxViaMixer ? 1f : GameSettings.SfxVolume;
        }

        bool SetMixerDb(string param, float linear)
        {
            float ignored;
            if (mixer == null || !mixer.GetFloat(param, out ignored)) return false;
            mixer.SetFloat(param, linear <= 0.001f ? -80f : Mathf.Log10(linear) * 20f);
            return true;
        }

        /// <summary>Current mixer dB for a param (QA / diagnostics); false if not exposed.</summary>
        public bool TryGetMixerDb(string param, out float db)
        {
            db = 0f;
            return mixer != null && mixer.GetFloat(param, out db);
        }

        // ------------------------------------------------------------------
        // Procedural clips (44.1 kHz mono, synthesized — no audio files)
        // ------------------------------------------------------------------

        void BuildClips()
        {
            _kickClip = ToneBurst("Kick", 0.09f, f => 160f * (1f - f) + 60f, 0.9f, 0.35f);
            _bounceClip = ToneBurst("Bounce", 0.05f, f => 900f, 0.5f, 0.2f);
            _goalClip = ToneBurst("Goal", 0.7f, f => f < 0.25f ? 880f : 1318f, 0.7f, 0.15f);
            _clickClip = ToneBurst("Click", 0.05f, f => 1200f, 0.6f, 0f);
            _countClip = ToneBurst("Count", 0.12f, f => 660f, 0.7f, 0f);
            _goClip = ToneBurst("Go", 0.25f, f => 990f, 0.8f, 0f);
            _winClip = Arpeggio("Win", new[] { 523f, 659f, 784f, 1046f }, 0.14f);
            _ambienceClip = NoiseLoop("Ambience", 2f, 0.12f);
        }

        /// <summary>Sine tone with a frequency ramp and exponential decay. noiseMix blends in white noise (thock).</summary>
        AudioClip ToneBurst(string name, float duration, System.Func<float, float> freqAt, float volume, float noiseMix)
        {
            int rate = 44100;
            int n = Mathf.CeilToInt(rate * duration);
            float[] data = new float[n];
            var rng = new System.Random(name.GetHashCode());
            float phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / n;
                float freq = freqAt(t);
                phase += 2f * Mathf.PI * freq / rate;
                float env = Mathf.Exp(-6f * t);
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0) * noiseMix * Mathf.Exp(-25f * t);
                data[i] = (Mathf.Sin(phase) * (1f - noiseMix) + noise) * env * volume;
            }
            var clip = AudioClip.Create(name, n, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        AudioClip Arpeggio(string name, float[] freqs, float noteDuration)
        {
            int rate = 44100;
            int per = Mathf.CeilToInt(rate * noteDuration);
            int n = per * freqs.Length;
            float[] data = new float[n];
            for (int i = 0; i < n; i++)
            {
                int note = i / per;
                float t = (float)(i % per) / per;
                float env = Mathf.Exp(-3f * t);
                data[i] = Mathf.Sin(2f * Mathf.PI * freqs[note] * i / rate) * env * 0.6f;
            }
            var clip = AudioClip.Create(name, n, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        AudioClip NoiseLoop(string name, float duration, float volume)
        {
            int rate = 44100;
            int n = Mathf.CeilToInt(rate * duration);
            float[] data = new float[n];
            var rng = new System.Random(1234);
            float last = 0f;
            for (int i = 0; i < n; i++)
            {
                // Brown-ish noise: heavily smoothed white noise + slow swell.
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                last = last * 0.98f + white * 0.02f;
                float swell = 0.7f + 0.3f * Mathf.Sin(2f * Mathf.PI * i / n);
                data[i] = last * 8f * volume * swell;
            }
            // Crossfade the loop ends so it loops cleanly.
            int fade = rate / 10;
            for (int i = 0; i < fade; i++)
            {
                float k = (float)i / fade;
                data[i] *= k;
                data[n - 1 - i] *= k;
            }
            // Non-streamed: SetData is illegal on a streamed clip (a clip
            // created with stream=true must supply a PCM read callback).
            // The 2 s ambience loop is small; loading it fully is fine.
            var clip = AudioClip.Create(name, n, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
