using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace Foosball
{
    /// <summary>
    /// All UI: subscribes to GameEvents only for game state; panels are
    /// pre-placed in the scene Canvas and toggled here. Buttons, sliders
    /// and toggles are wired by SceneBuilder via PERSISTENT listeners
    /// (UnityEventTools.AddPersistentListener), so they survive scene
    /// reloads and builds — runtime-only AddListener wiring does NOT
    /// serialize and left every button dead in the WebGL build (bug 9).
    ///
    /// Settings screen (menu + pause): volumes/mute, difficulty, match
    /// length, best-of-3, shot clock on/off + length, sensitivity,
    /// graphics quality, VFX, screen shake, reset to defaults. Values go
    /// through GameSettings (PlayerPrefs); volumes/quality/sensitivity
    /// apply live, match options apply at the next match start.
    /// </summary>
    public class UIManager : MonoBehaviour
    {
        public static UIManager Instance { get; private set; }

        [Header("Panels (wired by SceneBuilder)")]
        public GameObject menuPanel;
        public GameObject modeSelectPanel;
        public GameObject howToPanel;
        public GameObject settingsPanel;
        public GameObject hudPanel;
        public GameObject pausePanel;
        public GameObject goalBannerPanel;
        public GameObject matchEndPanel;

        [Header("HUD texts")]
        public Text scoreP1Text;
        public Text scoreP2Text;
        public Text scoreP1Label;
        public Text scoreP2Label;
        public Text controlsHintText;
        public GameObject p1KickControls;
        public GameObject p2KickControls;
        public Text targetText;
        public Text seriesText;
        public Text countdownText;
        public Text shotClockText;
        public Image shotClockBar;
        public GameObject shotClockGroup;
        public Text muteButtonText;
        public Text versionText;

        [Header("Banner / end texts")]
        public Text goalBannerText;
        public Text matchEndText;
        public Text winsText;

        [Header("Mode select state")]
        public Text difficultyText;
        public Text matchLengthText;
        public Text bestOfThreeText;

        [Header("Settings controls (wired by SceneBuilder)")]
        public Slider masterVolumeSlider;
        public Slider musicVolumeSlider;
        public Slider sfxVolumeSlider;
        public Slider sensitivitySlider;
        public Text masterVolumeValue;
        public Text musicVolumeValue;
        public Text sfxVolumeValue;
        public Text sensitivityValue;
        public Toggle muteToggle;
        public Toggle bestOfThreeToggle;
        public Toggle shotClockToggle;
        public Toggle vfxToggle;
        public Toggle screenShakeToggle;
        public Text shotClockLengthText;
        public Image[] difficultyButtonImages = new Image[3];
        public Image[] matchLengthButtonImages = new Image[2];
        public Image[] qualityButtonImages = new Image[3];

        public int SelectedDifficulty => GameSettings.Difficulty;
        public int SelectedTargetScore => GameSettings.TargetScore;
        public bool SettingsOpen => settingsPanel != null && settingsPanel.activeSelf;

        static readonly Color SelectedColor = new Color(0.85f, 0.65f, 0.20f);
        static readonly Color UnselectedColor = new Color(0.20f, 0.22f, 0.30f);

        Coroutine _bannerRoutine;
        bool _settingsFromPause;
        bool _refreshingSettings;

        void Awake()
        {
            Instance = this;
        }

        void OnEnable()
        {
            GameEvents.PhaseChanged += OnPhaseChanged;
            GameEvents.ScoreChanged += OnScoreChanged;
            GameEvents.GoalScored += OnGoalScored;
            GameEvents.GameWon += OnGameWon;
            GameEvents.CountdownChanged += OnCountdownChanged;
            GameEvents.MatchWon += OnMatchWon;
            GameEvents.ShotClockChanged += OnShotClockChanged;
            GameEvents.PausedChanged += OnPausedChanged;
        }

        void OnDisable()
        {
            GameEvents.PhaseChanged -= OnPhaseChanged;
            GameEvents.ScoreChanged -= OnScoreChanged;
            GameEvents.GoalScored -= OnGoalScored;
            GameEvents.GameWon -= OnGameWon;
            GameEvents.CountdownChanged -= OnCountdownChanged;
            GameEvents.MatchWon -= OnMatchWon;
            GameEvents.ShotClockChanged -= OnShotClockChanged;
            GameEvents.PausedChanged -= OnPausedChanged;
        }

        void Start()
        {
            GameSettings.ApplyQuality();
            RefreshSettingsUI();
            UpdateModeSelectTexts();
            if (versionText != null) versionText.text = "Foosball 3D v0.3.0 — two-way kicks + board detail";
            UpdateWinsText();
            UpdateMuteText(GameSettings.Muted);
            ShowPanel(GamePhase.Menu);
        }

        // ------------------------------------------------------------------
        // Events
        // ------------------------------------------------------------------

        void OnPhaseChanged(GamePhase phase) => ShowPanel(phase);

        void OnScoreChanged(int side, int goals)
        {
            if (side == 0 && scoreP1Text != null) scoreP1Text.text = goals.ToString();
            if (side == 1 && scoreP2Text != null) scoreP2Text.text = goals.ToString();
            UpdateSeriesText();
        }

        void OnGoalScored(PlayerSide scorer, int scorerGoals, int otherGoals)
        {
            ShowBanner((scorer == PlayerSide.Player1 ? "RED SCORES!" : "BLUE SCORES!")
                + "  " + scorerGoals + " - " + otherGoals, 1.4f);
        }

        void OnGameWon(PlayerSide winner, int games0, int games1)
        {
            ShowBanner((winner == PlayerSide.Player1 ? "RED WINS THE GAME!" : "BLUE WINS THE GAME!")
                + "\nSeries  " + games0 + " - " + games1, 2.0f);
            UpdateSeriesText();
        }

        void ShowBanner(string text, float seconds)
        {
            if (goalBannerPanel != null) goalBannerPanel.SetActive(true);
            if (goalBannerText != null) goalBannerText.text = text;
            if (_bannerRoutine != null) StopCoroutine(_bannerRoutine);
            _bannerRoutine = StartCoroutine(HideBannerAfter(seconds));
        }

        IEnumerator HideBannerAfter(float seconds)
        {
            yield return new WaitForSeconds(seconds);
            if (goalBannerPanel != null) goalBannerPanel.SetActive(false);
            _bannerRoutine = null;
        }

        void OnCountdownChanged(int value)
        {
            if (countdownText == null) return;
            countdownText.text = value > 0 ? value.ToString() : "GO!";
            countdownText.gameObject.SetActive(true);
            if (_bannerRoutine != null) StopCoroutine(_bannerRoutine);
            _bannerRoutine = StartCoroutine(HideCountdownAfter(value == 0 ? 0.6f : 0.9f));
        }

        IEnumerator HideCountdownAfter(float seconds)
        {
            yield return new WaitForSeconds(seconds);
            if (countdownText != null) countdownText.gameObject.SetActive(false);
            _bannerRoutine = null;
        }

        void OnMatchWon(PlayerSide winner)
        {
            if (matchEndText != null)
            {
                var gm = GameManager.Instance;
                int w0 = gm != null ? gm.Goals[0] : 0;
                int w1 = gm != null ? gm.Goals[1] : 0;
                string text = (winner == PlayerSide.Player1 ? "RED WINS!" : "BLUE WINS!")
                    + "\n" + w0 + " - " + w1;
                if (gm != null && gm.BestOfThree)
                    text += "\nSeries  " + gm.GamesWon[0] + " - " + gm.GamesWon[1];
                matchEndText.text = text;
            }
            UpdateWinsText();
        }

        void OnShotClockChanged(float left, float frac)
        {
            bool on = left >= 0f;
            if (shotClockGroup != null) shotClockGroup.SetActive(on);
            if (!on) return;
            if (shotClockBar != null)
            {
                shotClockBar.fillAmount = frac;
                shotClockBar.color = frac < 0.3f ? new Color(0.9f, 0.2f, 0.2f) : new Color(1f, 0.85f, 0.25f);
            }
            if (shotClockText != null) shotClockText.text = Mathf.CeilToInt(Mathf.Max(0f, left)).ToString() + "s";
        }

        void OnPausedChanged(bool paused)
        {
            if (pausePanel != null) pausePanel.SetActive(paused && !SettingsOpen);
        }

        // ------------------------------------------------------------------
        // Panels
        // ------------------------------------------------------------------

        void ShowPanel(GamePhase phase)
        {
            SetActive(menuPanel, phase == GamePhase.Menu);
            SetActive(modeSelectPanel, phase == GamePhase.ModeSelect);
            SetActive(hudPanel, phase == GamePhase.Countdown || phase == GamePhase.Serve
                || phase == GamePhase.Playing || phase == GamePhase.GoalCelebration || phase == GamePhase.Paused);
            SetActive(matchEndPanel, phase == GamePhase.MatchEnd);
            SetActive(pausePanel, phase == GamePhase.Paused && !SettingsOpen);
            if (phase == GamePhase.Menu || phase == GamePhase.MatchEnd)
                SetActive(settingsPanel, false);
            if (phase != GamePhase.GoalCelebration) SetActive(goalBannerPanel, false);
            if (phase == GamePhase.Menu && countdownText != null) countdownText.gameObject.SetActive(false);
            UpdateKickControls(phase);
            if (phase == GamePhase.Countdown || phase == GamePhase.Serve || phase == GamePhase.Playing)
            {
                var gm = GameManager.Instance;
                if (targetText != null)
                    targetText.text = "First to " + (gm != null ? gm.TargetScore : GameSettings.TargetScore)
                        + (gm != null && gm.BestOfThree ? "  •  Best of 3" : "");
                UpdateSeriesText();
                if (shotClockGroup != null && gm != null) shotClockGroup.SetActive(gm.ShotClockEnabled);
            }
        }

        /// <summary>
        /// P1's clockwise/anti-clockwise pair is always in the HUD; P2's
        /// mirrored pair appears only in local 2-player. Score labels and
        /// the drag hint follow the mode so the HUD never lies about who
        /// is who.
        /// </summary>
        void UpdateKickControls(GamePhase phase)
        {
            var gm = GameManager.Instance;
            bool local2P = gm != null && gm.Mode == GameMode.Local2P;
            bool gameplay = phase == GamePhase.Countdown || phase == GamePhase.Serve
                || phase == GamePhase.Playing || phase == GamePhase.GoalCelebration
                || phase == GamePhase.Paused;
            SetActive(p1KickControls, gameplay);
            SetActive(p2KickControls, gameplay && local2P);
            if (scoreP1Label != null) scoreP1Label.text = "RED  •  YOU";
            if (scoreP2Label != null) scoreP2Label.text = local2P ? "BLUE  •  P2" : "BLUE  •  CPU";
            if (controlsHintText != null)
                controlsHintText.text = local2P
                    ? "P2 drag left  •  P1 drag right  •  buttons kick"
                    : "Drag up/down: rods  •  gold = forward  •  teal = backward";
        }

        void UpdateSeriesText()
        {
            if (seriesText == null) return;
            var gm = GameManager.Instance;
            bool show = gm != null && gm.BestOfThree;
            seriesText.gameObject.SetActive(show);
            if (show) seriesText.text = "Games  " + gm.GamesWon[0] + " - " + gm.GamesWon[1];
        }

        static void SetActive(GameObject go, bool on)
        {
            if (go != null) go.SetActive(on);
        }

        // ------------------------------------------------------------------
        // Menu / match buttons (persistent listeners wired by SceneBuilder)
        // ------------------------------------------------------------------

        void PlayClick()
        {
            var gm = GameManager.Instance;
            if (gm != null && gm.audioManager != null) gm.audioManager.PlayClick();
        }

        public void OnPlayVsAIButton()
        {
            PlayClick();
            GameManager.Instance?.StartMatch(GameMode.VsAI, GameSettings.Difficulty,
                GameSettings.TargetScore, GameSettings.BestOfThree);
        }

        public void OnPlay2PButton()
        {
            PlayClick();
            GameManager.Instance?.StartMatch(GameMode.Local2P, GameSettings.Difficulty,
                GameSettings.TargetScore, GameSettings.BestOfThree);
        }

        public void OnModeSelectButton()
        {
            PlayClick();
            UpdateModeSelectTexts();
            GameManager.Instance?.SetMenuPhase(GamePhase.ModeSelect);
        }

        public void OnHowToButton()
        {
            PlayClick();
            if (howToPanel != null) howToPanel.SetActive(true);
        }

        public void OnHowToCloseButton()
        {
            PlayClick();
            if (howToPanel != null) howToPanel.SetActive(false);
        }

        public void OnModeSelectBackButton()
        {
            PlayClick();
            GameManager.Instance?.SetMenuPhase(GamePhase.Menu);
        }

        public void OnDifficultyButton()
        {
            PlayClick();
            GameSettings.Difficulty = (GameSettings.Difficulty + 1) % 3;
            UpdateModeSelectTexts();
            RefreshSettingsUI();
        }

        public void OnMatchLengthButton()
        {
            PlayClick();
            GameSettings.TargetScore = GameSettings.TargetScore == 5 ? 10 : 5;
            UpdateModeSelectTexts();
            RefreshSettingsUI();
        }

        public void OnBestOfThreeButton()
        {
            PlayClick();
            GameSettings.BestOfThree = !GameSettings.BestOfThree;
            UpdateModeSelectTexts();
            RefreshSettingsUI();
        }

        public void OnPauseButton()
        {
            PlayClick();
            GameManager.Instance?.TogglePause();
        }

        public void OnResumeButton()
        {
            PlayClick();
            GameManager.Instance?.TogglePause();
        }

        public void OnRestartButton()
        {
            PlayClick();
            var gm = GameManager.Instance;
            if (gm == null) return;
            if (gm.Phase == GamePhase.Paused) gm.TogglePause(); // unfreeze first
            gm.Rematch();
        }

        public void OnQuitToMenuButton()
        {
            PlayClick();
            SetActive(settingsPanel, false);
            GameManager.Instance?.QuitToMenu();
        }

        public void OnRematchButton()
        {
            PlayClick();
            GameManager.Instance?.Rematch();
        }

        public void OnMainMenuButton()
        {
            PlayClick();
            GameManager.Instance?.QuitToMenu();
        }

        public void OnMuteButton()
        {
            var audio = GameManager.Instance != null ? GameManager.Instance.audioManager : null;
            if (audio == null) return;
            audio.ToggleMute();
            UpdateMuteText(audio.IsMuted);
            RefreshSettingsUI();
        }

        void KickFor(int player, int kickDirection)
        {
            var gm = GameManager.Instance;
            if (gm == null || gm.localControllers == null
                || player < 0 || player >= gm.localControllers.Length) return;
            var local = gm.localControllers[player];
            if (local != null && local.enabled) local.RequestKick(kickDirection);
        }

        // Persistent-listener targets for the four on-screen kick buttons.
        public void OnKickClockwiseButton() => KickFor(0, (int)KickDirection.Clockwise);
        public void OnKickAntiClockwiseButton() => KickFor(0, (int)KickDirection.AntiClockwise);
        public void OnP2KickClockwiseButton() => KickFor(1, (int)KickDirection.Clockwise);
        public void OnP2KickAntiClockwiseButton() => KickFor(1, (int)KickDirection.AntiClockwise);

        /// <summary>Legacy single-button handler: clockwise/forward kick.</summary>
        public void OnKickButton() => OnKickClockwiseButton();

        public void UpdateMuteText(bool muted)
        {
            if (muteButtonText != null) muteButtonText.text = muted ? "SOUND: OFF" : "SOUND: ON";
        }

        // ------------------------------------------------------------------
        // Settings screen
        // ------------------------------------------------------------------

        public void OnSettingsButton()
        {
            PlayClick();
            var gm = GameManager.Instance;
            _settingsFromPause = gm != null && gm.Phase == GamePhase.Paused;
            RefreshSettingsUI();
            SetActive(settingsPanel, true);
            if (_settingsFromPause) SetActive(pausePanel, false);
            else SetActive(menuPanel, false); // no menu ghosting behind settings
        }

        public void OnSettingsBackButton()
        {
            PlayClick();
            SetActive(settingsPanel, false);
            var gm = GameManager.Instance;
            if (_settingsFromPause && gm != null && gm.Phase == GamePhase.Paused)
                SetActive(pausePanel, true);
            else if (gm == null || gm.Phase == GamePhase.Menu)
                SetActive(menuPanel, true);
            UpdateModeSelectTexts();
            UpdateWinsText();
        }

        public void OnResetSettingsButton()
        {
            PlayClick();
            GameSettings.ResetToDefaults();
            ApplyLiveSettings();
            RefreshSettingsUI();
            UpdateModeSelectTexts();
            UpdateMuteText(GameSettings.Muted);
        }

        public void OnMasterVolumeChanged(float value)
        {
            if (_refreshingSettings) return;
            GameSettings.MasterVolume = value;
            ApplyVolumes();
            UpdateSettingsValueTexts();
        }

        public void OnMusicVolumeChanged(float value)
        {
            if (_refreshingSettings) return;
            GameSettings.MusicVolume = value;
            ApplyVolumes();
            UpdateSettingsValueTexts();
        }

        public void OnSfxVolumeChanged(float value)
        {
            if (_refreshingSettings) return;
            GameSettings.SfxVolume = value;
            ApplyVolumes();
            UpdateSettingsValueTexts();
        }

        public void OnSensitivityChanged(float value)
        {
            if (_refreshingSettings) return;
            GameSettings.Sensitivity = value;
            GameManager.Instance?.ApplySensitivity();
            UpdateSettingsValueTexts();
        }

        public void OnMuteToggleChanged(bool value)
        {
            if (_refreshingSettings) return;
            var audio = GameManager.Instance != null ? GameManager.Instance.audioManager : null;
            if (audio != null) audio.SetMuted(value);
            else GameSettings.Muted = value;
            UpdateMuteText(value);
        }

        public void OnBestOfThreeToggleChanged(bool value)
        {
            if (_refreshingSettings) return;
            GameSettings.BestOfThree = value;
            UpdateModeSelectTexts();
        }

        public void OnShotClockToggleChanged(bool value)
        {
            if (_refreshingSettings) return;
            GameSettings.ShotClockEnabled = value;
        }

        public void OnVfxToggleChanged(bool value)
        {
            if (_refreshingSettings) return;
            GameSettings.VfxEnabled = value;
        }

        public void OnScreenShakeToggleChanged(bool value)
        {
            if (_refreshingSettings) return;
            GameSettings.ScreenShake = value;
        }

        /// <summary>Segmented difficulty buttons (int persistent listener).</summary>
        public void OnSetDifficulty(int difficulty)
        {
            PlayClick();
            GameSettings.Difficulty = difficulty;
            UpdateModeSelectTexts();
            RefreshSettingsUI();
        }

        /// <summary>Segmented match-length buttons: 0 = first to 5, 1 = first to 10.</summary>
        public void OnSetMatchLength(int index)
        {
            PlayClick();
            GameSettings.TargetScore = index == 1 ? 10 : 5;
            UpdateModeSelectTexts();
            RefreshSettingsUI();
        }

        /// <summary>Segmented quality buttons: 0 Low, 1 Medium, 2 High (applies live).</summary>
        public void OnSetQuality(int quality)
        {
            PlayClick();
            GameSettings.Quality = quality;
            GameSettings.ApplyQuality();
            RefreshSettingsUI();
        }

        public void OnShotClockLengthButton()
        {
            PlayClick();
            GameSettings.ShotClockPreset = (GameSettings.ShotClockPreset + 1) % 3;
            RefreshSettingsUI();
        }

        void ApplyVolumes()
        {
            var gm = GameManager.Instance;
            if (gm != null && gm.audioManager != null) gm.audioManager.ApplyVolumes();
        }

        void ApplyLiveSettings()
        {
            ApplyVolumes();
            GameSettings.ApplyQuality();
            GameManager.Instance?.ApplySensitivity();
        }

        /// <summary>Push GameSettings values into every settings control + selected-state colours.</summary>
        public void RefreshSettingsUI()
        {
            _refreshingSettings = true;
            try
            {
                if (masterVolumeSlider != null) masterVolumeSlider.value = GameSettings.MasterVolume;
                if (musicVolumeSlider != null) musicVolumeSlider.value = GameSettings.MusicVolume;
                if (sfxVolumeSlider != null) sfxVolumeSlider.value = GameSettings.SfxVolume;
                if (sensitivitySlider != null) sensitivitySlider.value = GameSettings.Sensitivity;
                if (muteToggle != null) muteToggle.isOn = GameSettings.Muted;
                if (bestOfThreeToggle != null) bestOfThreeToggle.isOn = GameSettings.BestOfThree;
                if (shotClockToggle != null) shotClockToggle.isOn = GameSettings.ShotClockEnabled;
                if (vfxToggle != null) vfxToggle.isOn = GameSettings.VfxEnabled;
                if (screenShakeToggle != null) screenShakeToggle.isOn = GameSettings.ScreenShake;
                Highlight(difficultyButtonImages, GameSettings.Difficulty);
                Highlight(matchLengthButtonImages, GameSettings.TargetScore == 10 ? 1 : 0);
                Highlight(qualityButtonImages, GameSettings.Quality);
                if (shotClockLengthText != null)
                {
                    string[] names = { "Short (5s / 8s)", "Standard (10s / 15s)", "Long (15s / 25s)" };
                    shotClockLengthText.text = names[GameSettings.ShotClockPreset];
                }
                UpdateSettingsValueTexts();
            }
            finally { _refreshingSettings = false; }
        }

        static void Highlight(Image[] images, int selected)
        {
            if (images == null) return;
            for (int i = 0; i < images.Length; i++)
                if (images[i] != null)
                    images[i].color = i == selected ? SelectedColor : UnselectedColor;
        }

        void UpdateSettingsValueTexts()
        {
            if (masterVolumeValue != null) masterVolumeValue.text = Mathf.RoundToInt(GameSettings.MasterVolume * 100f) + "%";
            if (musicVolumeValue != null) musicVolumeValue.text = Mathf.RoundToInt(GameSettings.MusicVolume * 100f) + "%";
            if (sfxVolumeValue != null) sfxVolumeValue.text = Mathf.RoundToInt(GameSettings.SfxVolume * 100f) + "%";
            if (sensitivityValue != null) sensitivityValue.text = GameSettings.Sensitivity.ToString("0.00") + "x";
        }

        void UpdateModeSelectTexts()
        {
            string[] names = { "Easy", "Normal", "Hard" };
            if (difficultyText != null) difficultyText.text = "Difficulty: " + names[GameSettings.Difficulty];
            if (matchLengthText != null) matchLengthText.text = "First to " + GameSettings.TargetScore;
            if (bestOfThreeText != null) bestOfThreeText.text = "Best of 3: " + (GameSettings.BestOfThree ? "ON" : "OFF");
            UpdateWinsText();
        }

        void UpdateWinsText()
        {
            if (winsText == null) return;
            int w = PlayerPrefs.GetInt("Foosball_Wins_" + GameSettings.Difficulty, 0);
            int l = PlayerPrefs.GetInt("Foosball_Losses_" + GameSettings.Difficulty, 0);
            winsText.text = "Vs AI record: " + w + "W - " + l + "L";
        }

        public void SetPower(float power)
        {
            // Reserved for a future power/aim indicator (Sling Puck parity).
        }
    }
}
