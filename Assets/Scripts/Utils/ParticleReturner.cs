using System.Collections;
using UnityEngine;

namespace Foosball
{
    /// <summary>
    /// Returns a pooled ParticleSystem to its ParticlePool once the burst
    /// has finished emitting + living. Attached to every pre-placed burst
    /// system in the FxPool. Pure bookkeeping — no gameplay logic.
    /// </summary>
    public class ParticleReturner : MonoBehaviour
    {
        ParticlePool _pool;
        ParticleSystem _ps;
        Coroutine _routine;

        public void Arm(ParticlePool pool, ParticleSystem ps)
        {
            _pool = pool;
            _ps = ps;
            if (_routine != null) StopCoroutine(_routine);
            _routine = StartCoroutine(ReturnWhenDone());
        }

        IEnumerator ReturnWhenDone()
        {
            if (_ps == null) yield break;
            // Wait until the system stops emitting and all particles are dead.
            var main = _ps.main;
            float wait = main.duration + main.startLifetime.constantMax + 0.25f;
            yield return new WaitForSeconds(wait);
            _pool?.Release(_ps);
            _routine = null;
        }
    }
}
