using System.Collections.Generic;
using UnityEngine;

namespace Foosball
{
    /// <summary>
    /// Local human player: mouse / touch / keyboard input translated into
    /// RodCommands. Drag on your half slides all your rods together
    /// (relative drag — no jumps); a quick tap, Space / F (P1) or Enter
    /// (P2) kicks; keys 1–4 (P1) / 7–0 (P2) select a single rod to move
    /// alone; Escape clears the selection. This controller only produces
    /// commands — GameManager validates and applies them. One instance per
    /// side (playerIndex 0 or 1).
    /// </summary>
    public class LocalPlayerController : MonoBehaviour, IPlayerController
    {
        public int playerIndex; // set in the Inspector (0 = Player1, 1 = Player2)
        public int PlayerIndex => playerIndex;
        public PlayerSide Side => (PlayerSide)playerIndex;
        public bool IsHuman => true;

        /// <summary>Current slide fraction (-1..1) — the HUD KICK button reads this so a kick keeps the rods where they are.</summary>
        public float SlideFraction { get; private set; }

        GameManager _gm;
        Camera _cam;
        bool _initialized;

        // Mouse / single-pointer drag state.
        bool _dragging;
        float _grabZ;
        float _grabFraction;
        float _downTime;
        Vector2 _downScreenPos;
        bool _mouseDown;

        // Multi-touch: fingerId -> drag state (local 2-player touch zones).
        class TouchDrag
        {
            public float grabZ;
            public float grabFraction;
            public float startTime;
            public Vector2 startScreenPos;
        }
        readonly Dictionary<int, TouchDrag> _touches = new Dictionary<int, TouchDrag>();

        int _selectedRod = -1; // -1 = all rods of the side, else a rod index 0..7

        // Rods of this side, in screen order for the select keys.
        int[] SideRods => playerIndex == 0 ? new[] { 0, 1, 3, 5 } : new[] { 7, 6, 4, 2 };

        public void Initialize(GameManager gameManager, int seed)
        {
            _gm = gameManager;
            _cam = Camera.main;
            _initialized = true;
        }

        public void Tick(float deltaTime)
        {
            if (!_initialized || !enabled) return;
            if (_gm.Phase != GamePhase.Playing) { CancelDrag(); return; }
            HandleKeyboard(deltaTime);
            HandleMouse();
            HandleTouch();
        }

        public void OnServeStarted(int servingSide)
        {
            CancelDrag();
            SlideFraction = 0f;
            _selectedRod = -1;
        }

        public void OnMatchEnded() => CancelDrag();

        /// <summary>HUD KICK button calls this (P1 only on touch devices).</summary>
        public void RequestKick()
        {
            if (!_initialized || _gm.Phase != GamePhase.Playing) return;
            SubmitSlideAndKick(true);
        }

        // ------------------------------------------------------------------
        // Keyboard
        // ------------------------------------------------------------------

        void HandleKeyboard(float deltaTime)
        {
            bool up = playerIndex == 0 ? Input.GetKey(KeyCode.W) : Input.GetKey(KeyCode.UpArrow);
            bool down = playerIndex == 0 ? Input.GetKey(KeyCode.S) : Input.GetKey(KeyCode.DownArrow);
            if (up || down)
            {
                float dir = up ? 1f : -1f;
                // Screen-up (+Z, away from the camera) is "up" for both sides.
                SetFraction(SlideFraction + dir * deltaTime * 1.4f * GameSettings.Sensitivity);
            }

            bool kickKey = playerIndex == 0
                ? (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.F))
                : (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter));
            if (kickKey) SubmitSlideAndKick(true);

            // Single-rod select: P1 keys 1-4 -> goalie/defence/midfield/attack; P2 keys 7,8,9,0.
            var rods = SideRods;
            KeyCode[] selectKeys = playerIndex == 0
                ? new[] { KeyCode.Alpha1, KeyCode.Alpha2, KeyCode.Alpha3, KeyCode.Alpha4 }
                : new[] { KeyCode.Alpha7, KeyCode.Alpha8, KeyCode.Alpha9, KeyCode.Alpha0 };
            for (int i = 0; i < 4; i++)
                if (Input.GetKeyDown(selectKeys[i])) _selectedRod = rods[i];
            if (Input.GetKeyDown(KeyCode.Escape)) _selectedRod = -1;
        }

        // ------------------------------------------------------------------
        // Mouse (single pointer)
        // ------------------------------------------------------------------

        void HandleMouse()
        {
            if (Input.GetMouseButtonDown(0))
            {
                _mouseDown = true;
                _downTime = Time.time;
                _downScreenPos = Input.mousePosition;
                TryGrab(Input.mousePosition, ref _dragging, ref _grabZ, ref _grabFraction);
            }
            else if (Input.GetMouseButton(0) && _mouseDown)
            {
                if (_dragging) DragTo(Input.mousePosition, _grabZ, _grabFraction);
            }
            else if (Input.GetMouseButtonUp(0) && _mouseDown)
            {
                _mouseDown = false;
                bool wasTap = Time.time - _downTime < 0.25f
                    && Vector2.Distance(Input.mousePosition, _downScreenPos) < 12f;
                if (_dragging)
                {
                    _dragging = false;
                    if (wasTap) SubmitSlideAndKick(true);
                }
                else if (wasTap)
                {
                    // Tap on empty table = kick (no drag started).
                    SubmitSlideAndKick(true);
                }
            }
        }

        // ------------------------------------------------------------------
        // Touch (multi-finger, half-screen zones for local 2-player)
        // ------------------------------------------------------------------

        void HandleTouch()
        {
            for (int i = 0; i < Input.touchCount; i++)
            {
                var t = Input.GetTouch(i);
                // Which side does this touch belong to? Left half = P1, right = P2.
                // In VsAI mode only P1 exists, so every touch is P1's.
                bool isP1Touch = _gm.Mode == GameMode.VsAI || t.position.x < Screen.width * 0.5f;
                if ((playerIndex == 0) != isP1Touch) continue;

                if (t.phase == TouchPhase.Began)
                {
                    bool dragging = false;
                    float grabZ = 0f, grabFraction = 0f;
                    TryGrab(t.position, ref dragging, ref grabZ, ref grabFraction);
                    _touches[t.fingerId] = new TouchDrag
                    {
                        grabZ = grabZ,
                        grabFraction = grabFraction,
                        startTime = Time.time,
                        startScreenPos = t.position
                    };
                    if (dragging) _touches[t.fingerId].grabZ = grabZ;
                    // Remember whether this touch is a live drag in the dict via a flag on grabZ sentinel:
                    // dragging touches keep updating; non-drag touches are tap candidates.
                    if (!dragging) _touches[t.fingerId].grabZ = float.NaN;
                }
                else if (t.phase == TouchPhase.Moved || t.phase == TouchPhase.Stationary)
                {
                    if (_touches.TryGetValue(t.fingerId, out var d) && !float.IsNaN(d.grabZ))
                        DragTo(t.position, d.grabZ, d.grabFraction);
                }
                else if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled)
                {
                    if (_touches.TryGetValue(t.fingerId, out var d))
                    {
                        bool wasTap = Time.time - d.startTime < 0.25f
                            && Vector2.Distance(t.position, d.startScreenPos) < 24f;
                        if (wasTap) SubmitSlideAndKick(true);
                        _touches.Remove(t.fingerId);
                    }
                }
            }
        }

        // ------------------------------------------------------------------
        // Shared pointer logic
        // ------------------------------------------------------------------

        bool TryGrab(Vector2 screenPos, ref bool dragging, ref float grabZ, ref float grabFraction)
        {
            dragging = false;
            if (!ScreenToTable(screenPos, out Vector3 tablePos)) return false;
            // Only grab on your own half of the table.
            if (playerIndex == 0 && tablePos.x > 0f) return false;
            if (playerIndex == 1 && tablePos.x < 0f) return false;
            dragging = true;
            grabZ = tablePos.z;
            grabFraction = SlideFraction;
            return true;
        }

        void DragTo(Vector2 screenPos, float grabZ, float grabFraction)
        {
            if (!ScreenToTable(screenPos, out Vector3 tablePos)) return;
            // Relative drag: rods follow the finger without jumping.
            SetFraction(grabFraction + (tablePos.z - grabZ) / 2.5f * GameSettings.Sensitivity);
        }

        void SetFraction(float fraction)
        {
            float clamped = Mathf.Clamp(fraction, -1f, 1f);
            if (Mathf.Approximately(clamped, SlideFraction)) return;
            SlideFraction = clamped;
            SubmitSlideAndKick(false);
        }

        void SubmitSlideAndKick(bool kick)
        {
            if (_gm == null) return;
            _gm.SubmitCommand(new RodCommand(playerIndex, SlideFraction, kick, _selectedRod, Time.time));
        }

        bool ScreenToTable(Vector2 screenPos, out Vector3 tablePos)
        {
            tablePos = Vector3.zero;
            if (_cam == null) _cam = Camera.main;
            if (_cam == null) return false;
            var ray = _cam.ScreenPointToRay(screenPos);
            // Pitch plane is Y = 0.
            if (Mathf.Abs(ray.direction.y) < 0.0001f) return false;
            float t = -ray.origin.y / ray.direction.y;
            if (t < 0f) return false;
            tablePos = ray.origin + ray.direction * t;
            return true;
        }

        void CancelDrag()
        {
            _dragging = false;
            _mouseDown = false;
            _touches.Clear();
        }
    }
}
