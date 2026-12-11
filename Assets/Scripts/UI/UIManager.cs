using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace Foosball
{
    /// <summary>
    /// All UI: subscribes to GameEvents only — it never drives the game.
    /// Panels are pre-placed in the scene Canvas and toggled here. All
    /// dynamic text uses legacy UnityEngine.UI.Text (editable, never baked
    /// into images). Buttons are wired by SceneBuilder via PERSISTENT onClick
    /// listeners (UnityEventTools.AddPersistentListener), so they survive scene
    /// reloads and builds. Runtime-only AddListener wiring does NOT serialize
    /// and left every button dead in the WebGL build (fixed 2026-12-11).
    /// </summary>
    public class UIManager : MonoBehaviour
    {
        public static UIManager Instance { get; private set; }

        [Header("Panels (wired by SceneBuilder)")]
        public GameObject menuPanel;
        public GameObject modeSelectPanel;
        public GameObject howToPanel;
        public GameObject hudPanel;
        public GameObject pausePanel;
        public GameObject goalBannerPanel;
        public GameObject matchEndPanel;

        [Header("HUD texts")]
        public Text scoreP1Text;
        public Text scoreP2Text;
        public Text targetText;
        public Text countdownText;
        public Text shotClockText;
        public Image shotClockBar;
        public Text muteButtonText;
        public Text versionText;

        [Header("Banner / end texts")]
        public Text goalBannerText;
        public Text matchEndText;
        public Text winsText;

        [Header("Mode select state (wired by SceneBuilder buttons)")]
        public Text difficultyText;
        public Text matchLengthText;

        public int SelectedDifficulty { get; private set; } = 1;
        public int SelectedTargetScore { get; private set; } = 5;

        Coroutine _bannerRoutine;

        void Awake()
        {
            Instance = this;
            SelectedDifficulty = PlayerPrefs.GetInt("Foosball_Difficulty", 1);
            SelectedTargetScore = PlayerPrefs.GetInt("Foosball_TargetScore", 5);
        }

        void OnEnable()
        {
            GameEvents.PhaseChanged += OnPhaseChanged;
            GameEvents.ScoreChanged += OnScoreChanged;
            GameEvents.GoalScored += OnGoalScored;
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
            GameEvents.CountdownChanged -= OnCountdownChanged;
            GameEvents.MatchWon -= OnMatchWon;
            GameEvents.ShotClockChanged -= OnShotClockChanged;
            GameEvents.PausedChanged -= OnPausedChanged;
        }

        void Start()
        {
            UpdateModeSelectTexts();
            if (versionText != null) versionText.text = "Foosball 3D v0.1.0 — M2 vertical slice";
            UpdateWinsText();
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
        }

        void OnGoalScored(PlayerSide scorer, int scorerGoals, int otherGoals)
        {
            if (goalBannerPanel != null) goalBannerPanel.SetActive(true);
            if (goalBannerText != null)
                goalBannerText.text = (scorer == PlayerSide.Player1 ? "RED SCORES!" : "BLUE SCORES!")
                    + "  " + scorerGoals + " - " + otherGoals;
            if (_bannerRoutine != null) StopCoroutine(_bannerRoutine);
            _bannerRoutine = StartCoroutine(HideBannerAfter(1.4f));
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
            if (value > 0) countdownText.text = value.ToString();
            else countdownText.text = "GO!";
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
                matchEndText.text = (winner == PlayerSide.Player1 ? "RED WINS!" : "BLUE WINS!")
                    + "\n" + w0 + " - " + w1;
            }
            UpdateWinsText();
        }

        void OnShotClockChanged(float left, float frac)
        {
            if (shotClockBar != null)
            {
                shotClockBar.fillAmount = frac;
                shotClockBar.color = frac < 0.3f ? new Color(0.9f, 0.2f, 0.2f) : new Color(1f, 0.85f, 0.25f);
            }
            if (shotClockText != null) shotClockText.text = Mathf.CeilToInt(Mathf.Max(0f, left)).ToString() + "s";
        }

        void OnPausedChanged(bool paused)
        {
            if (pausePanel != null) pausePanel.SetActive(paused);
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
            SetActive(pausePanel, phase == GamePhase.Paused);
            if (phase != GamePhase.GoalCelebration) SetActive(goalBannerPanel, false);
            if (phase == GamePhase.Menu && countdownText != null) countdownText.gameObject.SetActive(false);
            if (phase == GamePhase.Countdown || phase == GamePhase.Serve || phase == GamePhase.Playing)
            {
                if (targetText != null)
                {
                    var gm = GameManager.Instance;
                    targetText.text = "First to " + (gm != null ? gm.TargetScore : 5);
                }
            }
        }

        static void SetActive(GameObject go, bool on)
        {
            if (go != null) go.SetActive(on);
        }

        // ------------------------------------------------------------------
        // Buttons (wired by SceneBuilder)
        // ------------------------------------------------------------------

        void PlayClick()
        {
            var gm = GameManager.Instance;
            if (gm != null && gm.audioManager != null) gm.audioManager.PlayClick();
        }

        public void OnPlayVsAIButton()
        {
            PlayClick();
            var gm = GameManager.Instance;
            if (gm == null) return;
            SaveModeSelectPrefs();
            gm.StartMatch(GameMode.VsAI, SelectedDifficulty, SelectedTargetScore);
        }

        public void OnPlay2PButton()
        {
            PlayClick();
            var gm = GameManager.Instance;
            if (gm == null) return;
            SaveModeSelectPrefs();
            gm.StartMatch(GameMode.Local2P, SelectedDifficulty, SelectedTargetScore);
        }

        public void OnModeSelectButton()
        {
            PlayClick();
            var gm = GameManager.Instance;
            if (gm == null) return;
            // Phase is set directly: ModeSelect is a menu-only phase.
            gm.SetMenuPhase(GamePhase.ModeSelect);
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
            var gm = GameManager.Instance;
            if (gm == null) return;
            gm.SetMenuPhase(GamePhase.Menu);
        }

        public void OnDifficultyButton()
        {
            PlayClick();
            SelectedDifficulty = (SelectedDifficulty + 1) % 3;
            UpdateModeSelectTexts();
        }

        public void OnMatchLengthButton()
        {
            PlayClick();
            SelectedTargetScore = SelectedTargetScore == 5 ? 10 : 5;
            UpdateModeSelectTexts();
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
            GameManager.Instance?.Rematch();
        }

        public void OnQuitToMenuButton()
        {
            PlayClick();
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
        }

        public void OnKickButton()
        {
            var gm = GameManager.Instance;
            if (gm == null) return;
            var local = gm.localControllers != null && gm.localControllers.Length > 0 ? gm.localControllers[0] : null;
            if (local != null && local.enabled) local.RequestKick();
        }

        public void UpdateMuteText(bool muted)
        {
            if (muteButtonText != null) muteButtonText.text = muted ? "SOUND: OFF" : "SOUND: ON";
        }

        void UpdateModeSelectTexts()
        {
            string[] names = { "Easy", "Normal", "Hard" };
            if (difficultyText != null) difficultyText.text = "Difficulty: " + names[Mathf.Clamp(SelectedDifficulty, 0, 2)];
            if (matchLengthText != null) matchLengthText.text = "First to " + SelectedTargetScore;
        }

        void UpdateWinsText()
        {
            if (winsText == null) return;
            int w = PlayerPrefs.GetInt("Foosball_Wins_" + SelectedDifficulty, 0);
            int l = PlayerPrefs.GetInt("Foosball_Losses_" + SelectedDifficulty, 0);
            winsText.text = "Vs AI record: " + w + "W - " + l + "L";
        }

        void SaveModeSelectPrefs()
        {
            PlayerPrefs.SetInt("Foosball_Difficulty", SelectedDifficulty);
            PlayerPrefs.SetInt("Foosball_TargetScore", SelectedTargetScore);
            PlayerPrefs.Save();
        }

        public void SetPower(float power)
        {
            // Reserved for a future power/aim indicator (Sling Puck parity).
        }
    }
}
