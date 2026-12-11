using System;
using System.Collections.Generic;
using UnityEngine;

namespace Foosball
{
    /// <summary>
    /// The ONE command pipeline for the game (Command pattern).
    /// Every slide/kick — local player, AI, or (later) network — is a
    /// RodCommand fed into GameManager.SubmitCommand. The core never knows
    /// where a command came from. This is the multiplayer seam: a
    /// NetworkPlayerController just submits RodCommands received from the
    /// wire.
    /// </summary>
    /// <summary>
    /// Kick rotation, named from the kicking player's own viewpoint:
    /// Clockwise is that player's attacking/forward swing (toward the
    /// opponent goal); AntiClockwise is the reverse/backward swing used
    /// for traps and backward passes. The values are deliberately signed
    /// so the same field works for both sides and over a future network
    /// transport without either side needing a different convention.
    /// </summary>
    public enum KickDirection
    {
        AntiClockwise = -1,
        Clockwise = 1,
    }

    [Serializable]
    public struct RodCommand
    {
        public int side;         // 0 = Player1, 1 = Player2
        public float slideFraction; // -1..1 target slide position (fraction of travel), applied to the side's rods
        public bool kick;        // swing the rods now
        public int kickDirection; // +1 clockwise/forward, -1 anti-clockwise/reverse (see KickDirection)
        public int rodIndex;     // -1 = all rods of the side, otherwise a single rod index (0..7)
        public float timestamp;  // Time.time when issued (for later net ordering)

        public RodCommand(int side, float slideFraction, bool kick, int rodIndex, float timestamp,
            int kickDirection = (int)KickDirection.Clockwise)
        {
            this.side = side;
            this.slideFraction = slideFraction;
            this.kick = kick;
            this.kickDirection = kickDirection < 0
                ? (int)KickDirection.AntiClockwise
                : (int)KickDirection.Clockwise;
            this.rodIndex = rodIndex;
            this.timestamp = timestamp;
        }
    }

    /// <summary>
    /// Small FIFO for commands. GameManager drains it in FixedUpdate so all
    /// gameplay mutations happen on the fixed physics step (determinism).
    /// </summary>
    public class CommandQueue
    {
        readonly Queue<RodCommand> _queue = new Queue<RodCommand>();

        public int Count => _queue.Count;
        public void Enqueue(RodCommand cmd) => _queue.Enqueue(cmd);
        public bool TryDequeue(out RodCommand cmd)
        {
            if (_queue.Count == 0) { cmd = default; return false; }
            cmd = _queue.Dequeue();
            return true;
        }
        public void Clear() => _queue.Clear();
    }
}
