using UnityEngine;

namespace Foosball
{
    /// <summary>
    /// Player-facing settings, persisted in PlayerPrefs (schema v1).
    /// Static store: loaded once, every setter saves immediately so a
    /// crash/restart never loses a change. Match options (difficulty,
    /// length, best-of-3, shot clock) are read by GameManager at match
    /// start, so changing them mid-match applies to the NEXT match;
    /// volumes / quality / sensitivity / VFX / shake apply live.
    /// Keys keep the pre-settings names for difficulty/target/mute so
    /// existing saves carry over.
    /// </summary>
    public static class GameSettings
    {
        public const int SchemaVersion = 1;

        // Defaults (also used by ResetToDefaults).
        public const float DefaultMasterVolume = 1f;
        public const float DefaultMusicVolume = 0.8f;
        public const float DefaultSfxVolume = 1f;
        public const int DefaultDifficulty = 1;      // Normal
        public const int DefaultTargetScore = 5;
        public const float DefaultSensitivity = 1f;
        public const int DefaultQuality = 1;         // Medium
        public const int DefaultShotClockPreset = 1; // Standard 10s/15s

        static bool _loaded;
        static float _masterVolume, _musicVolume, _sfxVolume, _sensitivity;
        static bool _muted, _bestOfThree, _shotClockEnabled, _vfxEnabled, _screenShake;
        static int _difficulty, _targetScore, _quality, _shotClockPreset;

        static void EnsureLoaded()
        {
            if (_loaded) return;
            ReloadFromPrefs();
        }

        /// <summary>Drop the cache and re-read PlayerPrefs (simulates an app restart; also used after Reset).</summary>
        public static void ReloadFromPrefs()
        {
            _masterVolume = Mathf.Clamp01(PlayerPrefs.GetFloat("Foosball_MasterVolume", DefaultMasterVolume));
            _musicVolume = Mathf.Clamp01(PlayerPrefs.GetFloat("Foosball_MusicVolume", DefaultMusicVolume));
            _sfxVolume = Mathf.Clamp01(PlayerPrefs.GetFloat("Foosball_SfxVolume", DefaultSfxVolume));
            _muted = PlayerPrefs.GetInt("Foosball_Muted", 0) == 1;
            _difficulty = Mathf.Clamp(PlayerPrefs.GetInt("Foosball_Difficulty", DefaultDifficulty), 0, 2);
            _targetScore = PlayerPrefs.GetInt("Foosball_TargetScore", DefaultTargetScore) == 10 ? 10 : 5;
            _bestOfThree = PlayerPrefs.GetInt("Foosball_BestOfThree", 0) == 1;
            _shotClockEnabled = PlayerPrefs.GetInt("Foosball_ShotClockEnabled", 1) == 1;
            _shotClockPreset = Mathf.Clamp(PlayerPrefs.GetInt("Foosball_ShotClockPreset", DefaultShotClockPreset), 0, 2);
            _sensitivity = Mathf.Clamp(PlayerPrefs.GetFloat("Foosball_Sensitivity", DefaultSensitivity), 0.5f, 1.5f);
            _quality = Mathf.Clamp(PlayerPrefs.GetInt("Foosball_Quality", DefaultQuality), 0, 2);
            _vfxEnabled = PlayerPrefs.GetInt("Foosball_VfxEnabled", 1) == 1;
            _screenShake = PlayerPrefs.GetInt("Foosball_ScreenShake", 1) == 1;
            _loaded = true;
        }

        public static void ResetToDefaults()
        {
            MasterVolume = DefaultMasterVolume;
            MusicVolume = DefaultMusicVolume;
            SfxVolume = DefaultSfxVolume;
            Muted = false;
            Difficulty = DefaultDifficulty;
            TargetScore = DefaultTargetScore;
            BestOfThree = false;
            ShotClockEnabled = true;
            ShotClockPreset = DefaultShotClockPreset;
            Sensitivity = DefaultSensitivity;
            Quality = DefaultQuality;
            VfxEnabled = true;
            ScreenShake = true;
            PlayerPrefs.SetInt("Foosball_SettingsVersion", SchemaVersion);
            PlayerPrefs.Save();
        }

        public static float MasterVolume
        {
            get { EnsureLoaded(); return _masterVolume; }
            set { EnsureLoaded(); _masterVolume = Mathf.Clamp01(value); PlayerPrefs.SetFloat("Foosball_MasterVolume", _masterVolume); PlayerPrefs.Save(); }
        }
        public static float MusicVolume
        {
            get { EnsureLoaded(); return _musicVolume; }
            set { EnsureLoaded(); _musicVolume = Mathf.Clamp01(value); PlayerPrefs.SetFloat("Foosball_MusicVolume", _musicVolume); PlayerPrefs.Save(); }
        }
        public static float SfxVolume
        {
            get { EnsureLoaded(); return _sfxVolume; }
            set { EnsureLoaded(); _sfxVolume = Mathf.Clamp01(value); PlayerPrefs.SetFloat("Foosball_SfxVolume", _sfxVolume); PlayerPrefs.Save(); }
        }
        public static bool Muted
        {
            get { EnsureLoaded(); return _muted; }
            set { EnsureLoaded(); _muted = value; PlayerPrefs.SetInt("Foosball_Muted", value ? 1 : 0); PlayerPrefs.Save(); }
        }
        public static int Difficulty
        {
            get { EnsureLoaded(); return _difficulty; }
            set { EnsureLoaded(); _difficulty = Mathf.Clamp(value, 0, 2); PlayerPrefs.SetInt("Foosball_Difficulty", _difficulty); PlayerPrefs.Save(); }
        }
        public static int TargetScore
        {
            get { EnsureLoaded(); return _targetScore; }
            set { EnsureLoaded(); _targetScore = value == 10 ? 10 : 5; PlayerPrefs.SetInt("Foosball_TargetScore", _targetScore); PlayerPrefs.Save(); }
        }
        public static bool BestOfThree
        {
            get { EnsureLoaded(); return _bestOfThree; }
            set { EnsureLoaded(); _bestOfThree = value; PlayerPrefs.SetInt("Foosball_BestOfThree", value ? 1 : 0); PlayerPrefs.Save(); }
        }
        public static bool ShotClockEnabled
        {
            get { EnsureLoaded(); return _shotClockEnabled; }
            set { EnsureLoaded(); _shotClockEnabled = value; PlayerPrefs.SetInt("Foosball_ShotClockEnabled", value ? 1 : 0); PlayerPrefs.Save(); }
        }
        /// <summary>0 = Short (5s/8s), 1 = Standard ITSF (10s/15s), 2 = Long (15s/25s).</summary>
        public static int ShotClockPreset
        {
            get { EnsureLoaded(); return _shotClockPreset; }
            set { EnsureLoaded(); _shotClockPreset = Mathf.Clamp(value, 0, 2); PlayerPrefs.SetInt("Foosball_ShotClockPreset", _shotClockPreset); PlayerPrefs.Save(); }
        }
        public static float Sensitivity
        {
            get { EnsureLoaded(); return _sensitivity; }
            set { EnsureLoaded(); _sensitivity = Mathf.Clamp(value, 0.5f, 1.5f); PlayerPrefs.SetFloat("Foosball_Sensitivity", _sensitivity); PlayerPrefs.Save(); }
        }
        /// <summary>0 = Low, 1 = Medium, 2 = High.</summary>
        public static int Quality
        {
            get { EnsureLoaded(); return _quality; }
            set { EnsureLoaded(); _quality = Mathf.Clamp(value, 0, 2); PlayerPrefs.SetInt("Foosball_Quality", _quality); PlayerPrefs.Save(); }
        }
        public static bool VfxEnabled
        {
            get { EnsureLoaded(); return _vfxEnabled; }
            set { EnsureLoaded(); _vfxEnabled = value; PlayerPrefs.SetInt("Foosball_VfxEnabled", value ? 1 : 0); PlayerPrefs.Save(); }
        }
        public static bool ScreenShake
        {
            get { EnsureLoaded(); return _screenShake; }
            set { EnsureLoaded(); _screenShake = value; PlayerPrefs.SetInt("Foosball_ScreenShake", value ? 1 : 0); PlayerPrefs.Save(); }
        }

        /// <summary>Shot-clock seconds for a rod under the current preset (5-rods get the shorter limit).</summary>
        public static float ShotClockSeconds(bool fiveRod)
        {
            switch (ShotClockPreset)
            {
                case 0: return fiveRod ? 5f : 8f;
                case 2: return fiveRod ? 15f : 25f;
                default: return fiveRod ? 10f : 15f;
            }
        }

        /// <summary>
        /// Apply the graphics quality live. The project ships two URP quality
        /// levels (Mobile / PC); Low uses Mobile with no AA, Medium uses PC
        /// with 2x AA, High uses PC with 4x AA + longer shadow distance +
        /// anisotropic filtering — three visibly distinct tiers.
        /// </summary>
        public static void ApplyQuality()
        {
            int q = Quality;
            int levels = QualitySettings.names != null ? QualitySettings.names.Length : 1;
            int level = q == 0 ? 0 : Mathf.Min(1, levels - 1);
            if (QualitySettings.GetQualityLevel() != level)
                QualitySettings.SetQualityLevel(level, true);
            QualitySettings.antiAliasing = q == 0 ? 0 : (q == 1 ? 2 : 4);
            QualitySettings.shadowDistance = q == 0 ? 15f : (q == 1 ? 30f : 50f);
            QualitySettings.anisotropicFiltering = q == 2
                ? AnisotropicFiltering.ForceEnable : AnisotropicFiltering.Enable;
            QualitySettings.pixelLightCount = q == 0 ? 1 : 2;
        }
    }
}
