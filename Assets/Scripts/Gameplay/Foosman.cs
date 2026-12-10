using UnityEngine;

namespace Foosball
{
    /// <summary>
    /// Marker on each player figure (Foosman) — identifies which rod it
    /// belongs to so BallController can credit touches and kicks.
    /// </summary>
    public class Foosman : MonoBehaviour
    {
        public RodController rod;
        public int figureIndex;
    }
}
