using Unity.Netcode;
using UnityEngine;

namespace CargoClash
{
    /// <summary>
    /// The highland level's changing ground. It sits on the MatchDirector's network object and does nothing on a level
    /// without a <see cref="HighlandFacility"/>.
    ///
    /// The rope bridge from the middle island to the bottom island hangs on two big nails at its upper end: hammer both
    /// out (Interrupters; highlandNailHits each) and the bridge drops into the canyon for the rest of the half. The gravel
    /// road along the ridge gives way a segment at a time: a moment after someone steps onto a segment it falls, and stays
    /// down for the half. Everything is back at the start of each half. Every computer shows the bridge and the segments
    /// from the state here (HighlandFacility); falling with them is the host's canyon rule like any other fall.
    /// </summary>
    public sealed class HighlandMatch : NetworkBehaviour
    {
        public static HighlandMatch Instance { get; private set; }

        /// <summary>Hits each nail has taken this half (left, right).</summary>
        public readonly NetworkVariable<int> NailHitsLeft = new NetworkVariable<int>();
        public readonly NetworkVariable<int> NailHitsRight = new NetworkVariable<int>();
        /// <summary>One bit per gravel segment: it's fallen.</summary>
        public readonly NetworkVariable<int> FallenSegments = new NetworkVariable<int>();
        /// <summary>One bit per gravel segment: someone has stepped on it and it's about to go.</summary>
        public readonly NetworkVariable<int> CrackingSegments = new NetworkVariable<int>();

        private GameConfig config;
        private HighlandFacility facility;
        private double[] fallAt = new double[0];

        public bool BridgeDown => NailHitsLeft.Value >= config.highlandNailHits && NailHitsRight.Value >= config.highlandNailHits;
        public bool NailOut(int nail) => (nail == 0 ? NailHitsLeft.Value : NailHitsRight.Value) >= config.highlandNailHits;
        public bool SegmentDown(int segment) => (FallenSegments.Value & (1 << segment)) != 0;
        public bool SegmentCracking(int segment) => (CrackingSegments.Value & (1 << segment)) != 0;

        public override void OnNetworkSpawn()
        {
            config = GameConfig.Get();
            facility = HighlandFacility.Instance;
            if (facility == null) return;
            Instance = this;
            fallAt = new double[facility.collapseSegments.Length];
        }

        public override void OnNetworkDespawn()
        {
            if (Instance == this) Instance = null;
        }

        // ---- Host only ----

        /// <summary>A new half: the bridge hangs on both nails again, the road is whole and the zipline is free.</summary>
        public void ServerResetHalf()
        {
            NailHitsLeft.Value = 0;
            NailHitsRight.Value = 0;
            FallenSegments.Value = 0;
            CrackingSegments.Value = 0;
            for (int i = 0; i < fallAt.Length; i++) fallAt[i] = 0.0;
            facility.ResetTraversal();
        }

        /// <summary>
        /// A hammer came down (host): if a nail that's still in stands where it landed, it takes a hit. True if it hit one,
        /// so the swing doesn't also count against cargo behind it.
        /// </summary>
        public bool ServerHitNail(PlayerAvatar hitter, Vector3 aim)
        {
            if (BridgeDown || hitter.Side != Side.Interrupter) return false;
            int nail = facility.NailAt(hitter.transform.position, aim, config.smashRange + config.reachTolerance);
            if (nail < 0 || NailOut(nail)) return false;
            NetworkVariable<int> hits = nail == 0 ? NailHitsLeft : NailHitsRight;
            hits.Value++;
            AutoPilot.Log($"HIGHLAND_NAIL {(nail == 0 ? "L" : "R")} hits={hits.Value} by={hitter.DisplayName}");
            if (BridgeDown) AutoPilot.Log("HIGHLAND_BRIDGE down");
            return true;
        }

        private void FixedUpdate()
        {
            if (!IsServer || Instance != this) return;
            MatchDirector director = MatchDirector.Instance;
            if (director == null || director.Phase.Value != MatchPhase.Playing) return;
            double now = director.Now;

            // Someone standing on a whole segment sets it cracking; once its time is up, it goes.
            int cracking = CrackingSegments.Value;
            int fallen = FallenSegments.Value;
            foreach (PlayerAvatar avatar in PlayerAvatar.All)
            {
                if (avatar.KnockedOut.Value) continue;
                int segment = facility.SegmentUnder(avatar.transform.position);
                if (segment < 0 || (fallen & (1 << segment)) != 0 || (cracking & (1 << segment)) != 0) continue;
                cracking |= 1 << segment;
                fallAt[segment] = now + config.highlandCollapseDelay;
                AutoPilot.Log($"HIGHLAND_CRACK seg={segment + 1} by={avatar.DisplayName}");
            }
            for (int i = 0; i < fallAt.Length; i++)
            {
                if ((cracking & (1 << i)) == 0 || now < fallAt[i]) continue;
                cracking &= ~(1 << i);
                fallen |= 1 << i;
                AutoPilot.Log($"HIGHLAND_COLLAPSE seg={i + 1}");
            }
            if (cracking != CrackingSegments.Value) CrackingSegments.Value = cracking;
            if (fallen != FallenSegments.Value) FallenSegments.Value = fallen;
        }
    }
}
