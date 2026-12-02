using UnityEngine;

namespace CargoClash
{
    /// <summary>
    /// A level's fixed routes that carry people along by themselves once they walk into them: the airport's ladder and
    /// duct, the highland's ladder and zipline. PlayerAvatar moves its owner along the route the host allowed, and the
    /// bots walk into the entries the same way (BotBrain.Steer). The kinds of route are <see cref="AirportUse"/>, which
    /// was the airport's first and keeps its name.
    /// </summary>
    public interface ITraversalSite
    {
        /// <summary>Walking with this heading from these feet has just started a route, or None.</summary>
        AirportUse FindTraversal(Vector3 feet, Vector3 movement);

        /// <summary>The host's check that someone standing here could start this route.</summary>
        bool CanReach(AirportUse use, Vector3 feet);

        /// <summary>For the bots: a point a step into the nearest entry, if one is close.</summary>
        bool TryEntryTarget(Vector3 feet, out Vector3 into);

        Vector3[] Route(AirportUse use);
        float TravelSpeed(AirportUse use);
        float TravelSeconds(AirportUse use, Vector3 start);

        /// <summary>One at a time where it matters (host only).</summary>
        bool ServerReserveTraversal(AirportUse use, double now, float seconds);
        void ResetTraversal();

        /// <summary>
        /// A route that only goes one way and takes one at a time: waiting your turn at its mouth, you don't walk on into
        /// it (the duct, the zipline).
        /// </summary>
        bool IsOneWayDrop(AirportUse use);
    }

    public static class TraversalSites
    {
        /// <summary>This level's routes, or null on a level without any.</summary>
        public static ITraversalSite Current =>
            AirportFacility.Instance != null ? AirportFacility.Instance : (ITraversalSite)HighlandFacility.Instance;
    }
}
