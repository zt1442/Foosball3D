using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Foosball
{
    /// <summary>
    /// Local human player: touch / mouse / keyboard input translated into
    /// RodCommands. One instance per side (playerIndex 0 or 1); this
    /// controller only produces commands — GameManager validates and
    /// applies them through the one command pipeline.
    ///
    /// Controls (polish round 2):
    ///  - Touch/mouse: drag UP/DOWN anywhere on the table (VsAI) or on
    ///    your screen half (local 2P: P1 right, P2 left) to slide your
    ///    rods following the finger. Dragging never kicks; the two
    ///    on-screen buttons kick clockwise (forward) and anti-clockwise
    ///    (reverse). Touches that start on UI buttons are ignored here,
    ///    so one finger can drag while another taps a kick button.
    ///  - PC Player 1: Up/Down arrows (or W/S) slide; Right arrow =
    ///    clockwise kick; Left arrow = anti-clockwise kick; Space/F also
    ///    clockwise. Keys 1-4 select a single rod; Escape clears.
    ///  - PC Player 2 (local 2P): I/K (or Numpad 8/2) slide; L =
    ///    clockwise kick; J = anti-clockwise kick; Enter also clockwise.
    ///    Keys 7-0 select a single rod; Escape clears.
    /// Clockwise/anti-clockwise are named from the kicking player's own
    /// viewpoint: clockwise attacks toward the opponent goal,
    /// anti-clockwise strikes backward for traps and backward passes.
    /// </summary>
    public class LocalPlayerController : MonoBehaviour, IPlayerController
    {
        public int playerIndex; // set in the Inspector (0 = Player1, 1 = Player2)
        public int PlayerIndex => playerIndex;
        public PlayerSide Side => (PlayerSide)playerIndex;
        public bool IsHuman => true;

        /// <summary>Current slide fraction (-1..1). +1 is screen-down (+Z, toward the camera).</summary>
        public float SlideFraction { get; private set; }
        /// <summary>Selected single rod, or -1 for all of this side's rods.</summary>
        public int SelectedRod => _selectedRod;
        /// <summary>True while a table drag (not a UI touch) is active.</summary>
        public bool IsDragging => _dragging || _touches.Count > 0;

        GameManager _gm;
        bool _initialized;

        // Mouse / single-pointer drag state (Player 1 only).
        bool _dragging;
        bool _mouseDown;
        bool _mouseIgnored; // press started on UI — never becomes a table drag
        Vector2 _grabScreenPos;
        float _grabFraction;

        // Multi-touch: fingerId -> drag state. UI-started fingers are not
        // added, so kick buttons work while another finger drags.
        class TouchDrag
        {
            public Vector2 grabScreenPos;
            public float grabFraction;
        }
        readonly Dictionary<int, TouchDrag> _touches = new Dictionary<int, TouchDrag>();

        int _selectedRod = -1; // -1 = all rods of the side, else a rod index 0..7

        // Rods of this side, in goalie/defence/midfield/attack order.
        int[] SideRods => playerIndex == 0 ? new[] { 0, 1, 3, 5 } : new[] { 7, 6, 4, 2 };

        public void Initialize(GameManager gameManager, int seed)
        {
            _gm = gameManager;
            _initialized = true;
        }

        public void Tick(float deltaTime)
        {
            if (!_initialized || !enabled) return;
            if (_gm.Phase != GamePhase.Playing) { CancelDrag(); return; }
            HandleKeyboard(deltaTime);
            if (playerIndex == 0) HandleMouse();
            HandleTouch();
        }

        public void OnServeStarted(int servingSide)
        {
            CancelDrag();
            SlideFraction = 0f;
            _selectedRod = -1;
        }

        public void OnMatchEnded() => CancelDrag();

        /// <summary>On-screen kick buttons call this with +1 clockwise or -1 anti-clockwise.</summary>
        public void RequestKick(int kickDirection)
        {
            if (!_initialized || _gm.Phase != GamePhase.Playing) return;
            SubmitSlideAndKick(true, kickDirection);
        }

        /// <summary>Clockwise/forward kick (kept for existing callers).</summary>
        public void RequestKick() => RequestKick((int)KickDirection.Clockwise);

        // ------------------------------------------------------------------
        // Keyboard
        // ------------------------------------------------------------------

        void HandleKeyboard(float deltaTime)
        {
            bool up, down, clockwise, antiClockwise;
            if (playerIndex == 0)
            {
                up = Input.GetKey(KeyCode.UpArrow) || Input.GetKey(KeyCode.W);
                down = Input.GetKey(KeyCode.DownArrow) || Input.GetKey(KeyCode.S);
                clockwise = Input.GetKeyDown(KeyCode.RightArrow)
                    || Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.F);
                antiClockwise = Input.GetKeyDown(KeyCode.LeftArrow);
            }
            else
            {
                up = Input.GetKey(KeyCode.I) || Input.GetKey(KeyCode.Keypad8);
                down = Input.GetKey(KeyCode.K) || Input.GetKey(KeyCode.Keypad2);
                clockwise = Input.GetKeyDown(KeyCode.L)
                    || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter);
                antiClockwise = Input.GetKeyDown(KeyCode.J);
            }
            ApplyKeyboardState(up, down, clockwise, antiClockwise, deltaTime);

            var rods = SideRods;
            KeyCode[] selectKeys = playerIndex == 0
                ? new[] { KeyCode.Alpha1, KeyCode.Alpha2, KeyCode.Alpha3, KeyCode.Alpha4 }
                : new[] { KeyCode.Alpha7, KeyCode.Alpha8, KeyCode.Alpha9, KeyCode.Alpha0 };
            for (int i = 0; i < 4; i++)
                if (Input.GetKeyDown(selectKeys[i])) _selectedRod = rods[i];
            if (Input.GetKeyDown(KeyCode.Escape)) _selectedRod = -1;
        }

        /// <summary>
        /// The keyboard translation itself, separated from Input polling so
        /// the QA harness can drive the exact mapping logic. Screen-up
        /// decreases the slide fraction (+Z is toward the camera, i.e.
        /// screen-down), so the rods move the way the key points.
        /// </summary>
        public void ApplyKeyboardState(bool up, bool down, bool clockwiseKick,
            bool antiClockwiseKick, float deltaTime)
        {
            if (!_initialized || _gm == null || _gm.Phase != GamePhase.Playing) return;
            if (up != down)
            {
                float dir = up ? -1f : 1f;
                SetFraction(SlideFraction + dir * deltaTime * 1.4f * GameSettings.Sensitivity);
            }
            if (clockwiseKick) SubmitSlideAndKick(true, (int)KickDirection.Clockwise);
            else if (antiClockwiseKick) SubmitSlideAndKick(true, (int)KickDirection.AntiClockwise);
        }

        // ------------------------------------------------------------------
        // Mouse (Player 1 single pointer)
        // ------------------------------------------------------------------

        void HandleMouse()
        {
            if (Input.GetMouseButtonDown(0))
            {
                _mouseDown = true;
                _mouseIgnored = IsPointerOverUi(-1);
                _dragging = !_mouseIgnored && IsInDragZone(Input.mousePosition, Screen.width);
                if (_dragging) BeginDrag(Input.mousePosition, out _grabScreenPos, out _grabFraction);
            }
            else if (Input.GetMouseButton(0) && _mouseDown)
            {
                if (_dragging)
                    SetFraction(FractionForDrag(Input.mousePosition, _grabScreenPos, _grabFraction, Screen.height));
            }
            else if (Input.GetMouseButtonUp(0) && _mouseDown)
            {
                // Releasing a drag never kicks — kicks are explicit buttons/keys.
                _mouseDown = false;
                _mouseIgnored = false;
                _dragging = false;
            }
        }

        // ------------------------------------------------------------------
        // Touch (multi-finger; drag + kick button at the same time)
        // ------------------------------------------------------------------

        void HandleTouch()
        {
            for (int i = 0; i < Input.touchCount; i++)
            {
                var t = Input.GetTouch(i);
                if (t.phase == TouchPhase.Began)
                {
                    // A finger that starts on a kick/pause button belongs to
                    // the UI. Do not track it as a drag, and its release
                    // must not kick either.
                    if (IsPointerOverUi(t.fingerId)) continue;
                    if (!IsInDragZone(t.position, Screen.width)) continue;
                    BeginDrag(t.position, out Vector2 grabPos, out float grabFraction);
                    _touches[t.fingerId] = new TouchDrag
                    {
                        grabScreenPos = grabPos,
                        grabFraction = grabFraction,
                    };
                }
                else if (t.phase == TouchPhase.Moved || t.phase == TouchPhase.Stationary)
                {
                    if (_touches.TryGetValue(t.fingerId, out var d))
                        SetFraction(FractionForDrag(t.position, d.grabScreenPos, d.grabFraction, Screen.height));
                }
                else if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled)
                {
                    _touches.Remove(t.fingerId); // release never kicks
                }
            }
        }

        static bool IsPointerOverUi(int fingerId)
        {
            var es = EventSystem.current;
            if (es == null) return false;
            return fingerId < 0
                ? es.IsPointerOverGameObject()
                : es.IsPointerOverGameObject(fingerId);
        }

        /// <summary>
        /// VsAI: the whole table is the drag area. Local 2P: each player
        /// drags on their own screen half — Player 1's goal is on the
        /// right of the screen, Player 2's on the left.
        /// </summary>
        bool IsInDragZone(Vector2 screenPos, float screenWidth)
        {
            if (_gm == null || _gm.Mode == GameMode.VsAI) return playerIndex == 0;
            bool rightHalf = screenPos.x >= screenWidth * 0.5f;
            return playerIndex == 0 ? rightHalf : !rightHalf;
        }

        void BeginDrag(Vector2 screenPos, out Vector2 grabScreenPos, out float grabFraction)
        {
            grabScreenPos = screenPos;
            grabFraction = SlideFraction;
        }

        /// <summary>
        /// Relative vertical drag: rods follow the finger up/down with no
        /// jump. A drag of ~45% of the screen height covers the full
        /// slide range at sensitivity 1. Screen-up decreases the fraction
        /// (+Z is screen-down), matching the keyboard.
        /// </summary>
        float FractionForDrag(Vector2 screenPos, Vector2 grabScreenPos,
            float grabFraction, float screenHeight)
        {
            float pixelsForFullRange = Mathf.Max(120f, screenHeight * 0.45f);
            float deltaFraction = -(screenPos.y - grabScreenPos.y) / pixelsForFullRange;
            return grabFraction + deltaFraction * GameSettings.Sensitivity;
        }

        // Pointer-drag entry points used by the QA harness to drive the
        // exact drag translation (screen coordinates + screen size).
        public bool BeginPointerDrag(Vector2 screenPos, Vector2 screenSize)
        {
            if (!_initialized || _gm == null || _gm.Phase != GamePhase.Playing) return false;
            if (!IsInDragZone(screenPos, screenSize.x)) return false;
            _dragging = true;
            BeginDrag(screenPos, out _grabScreenPos, out _grabFraction);
            return true;
        }

        public void UpdatePointerDrag(Vector2 screenPos, Vector2 screenSize)
        {
            if (!_dragging) return;
            SetFraction(FractionForDrag(screenPos, _grabScreenPos, _grabFraction, screenSize.y));
        }

        public void EndPointerDrag() => _dragging = false;

        void SetFraction(float fraction)
        {
            float clamped = Mathf.Clamp(fraction, -1f, 1f);
            if (Mathf.Approximately(clamped, SlideFraction)) return;
            SlideFraction = clamped;
            SubmitSlideAndKick(false, (int)KickDirection.Clockwise);
        }

        void SubmitSlideAndKick(bool kick, int kickDirection)
        {
            if (_gm == null) return;
            _gm.SubmitCommand(new RodCommand(playerIndex, SlideFraction, kick,
                _selectedRod, Time.time, kickDirection));
        }

        void CancelDrag()
        {
            _dragging = false;
            _mouseDown = false;
            _mouseIgnored = false;
            _touches.Clear();
        }
    }
}
