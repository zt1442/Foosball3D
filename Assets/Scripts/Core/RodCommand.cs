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
    [Serializable]
    public struct RodCommand
    {
        public int side;         // 0 = Player1, 1 = Player2
        public float slideFraction; // -1..1 target slide position (fraction of travel), applied to the side's rods
        public bool kick;        // swing the rods now
        public int rodIndex;     // -1 = all rods of the side, otherwise a single rod index (0..7)
        public float timestamp;  // Time.time when issued (for later net ordering)

        public RodCommand(int side, float slideFraction, bool kick, int rodIndex, float timestamp)
        {
            this.side = side;
            this.slideFraction = slideFraction;
            this.kick = kick;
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
