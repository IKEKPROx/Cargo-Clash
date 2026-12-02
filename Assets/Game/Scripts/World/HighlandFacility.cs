using System;
using UnityEngine;
using UnityEngine.AI;

namespace CargoClash
{
    /// <summary>
    /// The highland (the team's 山地 V73, 独立建模/山地_v73_场景精修): five rock platforms in a canyon under a mountain road,
    /// with the crashed truck up on the road. This is the scene's half of the level. The long ladder from the ladder
    /// platform up to the road goes both ways; the zipline only takes people down, from the road to its lower station,
    /// one at a time. Both start by walking into them, like the airport's ladder (PlayerAvatar, BotBrain.Steer).
    ///
    /// The canyon has no floor to stand on: whoever drops below <see cref="voidHeight"/> is knocked out (the host,
    /// PlayerAvatar.ServerTrackHighlandFall), and cargo that drops below it is lost and scores for nobody (here, host only).
    /// The routes and heights are measured from the model by CargoClashBuilder.Highland.
    ///
    /// The rope bridge and the gravel road change during a half (<see cref="HighlandMatch"/>, on the host): this shows
    /// them on every computer from that state. A nail that's been hammered out leaves its hole, the bridge without its
    /// nails swings down and hangs from its far end, and a gravel segment shakes while it cracks, then drops away. The
    /// zipline's trolley rides down the cable with whoever is on it.
    /// </summary>
    public sealed class HighlandFacility : MonoBehaviour, ITraversalSite
    {
        public static HighlandFacility Instance { get; private set; }

        [Header("Ladder")]
        [Tooltip("Standing on the ladder platform at its foot.")]
        public Vector3 ladderLow;
        [Tooltip("The rungs at the bottom and the top.")]
        public Vector3 ladderShaftLow;
        public Vector3 ladderShaftHigh;
        [Tooltip("Standing on the road at its top.")]
        public Vector3 ladderHigh;
        public float ladderEntryRadius = 1.2f;

        [Header("Zipline")]
        [Tooltip("Standing on the start deck by the road.")]
        public Vector3 ziplineMouth;
        [Tooltip("Where the feet go while hanging from the cable, from the start to the end.")]
        public Vector3[] ziplineRoute = Array.Empty<Vector3>();
        public float ziplineEntryRadius = 1.0f;

        [Tooltip("The trolley on the cable, and where it hangs from over the feet of whoever rides it.")]
        public Transform ziplineHandle;
        public Vector3 ziplineHandleOffset = new Vector3(0f, 2.55f, 0f);
        [Tooltip("The middles of the trolley's two wooden grips, one each side of the cable, from the trolley's origin " +
                 "(measured from its mesh when the level is built): where a rider's hands go.")]
        public Vector3[] ziplineGrips = Array.Empty<Vector3>();

        [Header("Rope bridge")]
        [Tooltip("The two nails at the bridge's upper end, left and right; the hammer has to land near one.")]
        public Transform[] bridgeNails = Array.Empty<Transform>();
        [Tooltip("What drops with the bridge: its planks (with their collider) and its ropes.")]
        public Transform[] bridgeParts = Array.Empty<Transform>();
        [Tooltip("The bridge swings down round this point at its far end.")]
        public Vector3 bridgeHinge;
        public Vector3 bridgeHingeAxis = Vector3.right;
        public float nailRadius = 1.1f;

        [Header("Gravel road")]
        [Tooltip("The segments, in order along the road; each carries its own colliders.")]
        public Transform[] collapseSegments = Array.Empty<Transform>();
        [Tooltip("Each segment's footprint from above (centre x, z, and half sizes), to tell who stands on it.")]
        public Bounds[] segmentAreas = Array.Empty<Bounds>();

        [Tooltip("Cut out of the bots' map while its part is gone: the bridge's deck, then each gravel segment in order.")]
        public NavMeshObstacle bridgeBlock;
        public NavMeshObstacle[] segmentBlocks = Array.Empty<NavMeshObstacle>();

        [Header("The canyon")]
        [Tooltip("Below this height there's nothing left to land on.")]
        public float voidHeight = -12f;

        private GameConfig config;
        private Vector3[] upRoute;
        private Vector3[] downRoute;
        private Vector3[] slideRoute;
        private double ziplineBusyUntil;
        private Vector3 handleHome;
        private Quaternion[] bridgeHome = Array.Empty<Quaternion>();
        private Vector3[] bridgeHomePosition = Array.Empty<Vector3>();
        private Vector3[] segmentHome = Array.Empty<Vector3>();
        private float[] segmentDrop = Array.Empty<float>();
        private float bridgeSwing;
        private readonly Collider[] touching = new Collider[12];

        /// <summary>The road's height at the top of the ladder.</summary>
        public float RoadHeight => ladderHigh.y;

        private void Awake()
        {
            Instance = this;
            config = GameConfig.Get();
            upRoute = new[] { ladderLow, ladderShaftLow, ladderShaftHigh, ladderHigh + Vector3.up * 0.03f };
            downRoute = new[] { ladderHigh, ladderShaftHigh, ladderShaftLow, ladderLow + Vector3.up * 0.03f };
            slideRoute = new Vector3[ziplineRoute.Length + 1];
            slideRoute[0] = ziplineMouth;
            Array.Copy(ziplineRoute, 0, slideRoute, 1, ziplineRoute.Length);
            if (ziplineHandle != null) handleHome = ziplineHandle.position;
            bridgeHome = Array.ConvertAll(bridgeParts, part => part.rotation);
            bridgeHomePosition = Array.ConvertAll(bridgeParts, part => part.position);
            segmentHome = Array.ConvertAll(collapseSegments, segment => segment.position);
            segmentDrop = new float[collapseSegments.Length];
        }

        // ---- What everyone sees ----

        private void LateUpdate()
        {
            HighlandMatch rules = HighlandMatch.Instance;
            ShowZipline();
            if (rules == null) return;

            for (int i = 0; i < bridgeNails.Length; i++)
                if (bridgeNails[i] != null && bridgeNails[i].gameObject.activeSelf == rules.NailOut(i)) bridgeNails[i].gameObject.SetActive(!rules.NailOut(i));
            // Bots stop planning over ground that's gone (a carved hole in their map), and plan over it again next half.
            if (bridgeBlock != null && bridgeBlock.enabled != rules.BridgeDown) bridgeBlock.enabled = rules.BridgeDown;
            for (int i = 0; i < segmentBlocks.Length && i < collapseSegments.Length; i++)
            {
                bool gone = rules.SegmentDown(i);
                if (segmentBlocks[i] != null && segmentBlocks[i].enabled != gone) segmentBlocks[i].enabled = gone;
            }

            // The bridge swings down round its far end once both nails are out, and hangs there.
            float target = rules.BridgeDown ? 82f : 0f;
            if (!Mathf.Approximately(bridgeSwing, target))
            {
                bridgeSwing = rules.BridgeDown ? Mathf.MoveTowards(bridgeSwing, target, (25f + bridgeSwing * 3f) * Time.deltaTime) : 0f;
                Quaternion turn = Quaternion.AngleAxis(bridgeSwing, bridgeHingeAxis);
                for (int i = 0; i < bridgeParts.Length; i++)
                    bridgeParts[i].SetPositionAndRotation(bridgeHinge + turn * (bridgeHomePosition[i] - bridgeHinge), turn * bridgeHome[i]);
                Physics.SyncTransforms();
            }

            // A cracking segment shakes; a fallen one drops away fast and is gone for the half.
            for (int i = 0; i < collapseSegments.Length; i++)
            {
                Transform segment = collapseSegments[i];
                bool down = rules.SegmentDown(i);
                if (down) segmentDrop[i] += (4f + segmentDrop[i] * 2.5f) * Time.deltaTime;
                else segmentDrop[i] = 0f;
                Vector3 shake = rules.SegmentCracking(i)
                    ? new Vector3(Mathf.Sin(Time.time * 53f + i), Mathf.Sin(Time.time * 61f + i * 2f) * 0.5f, Mathf.Sin(Time.time * 47f + i * 3f)) * 0.035f
                    : Vector3.zero;
                bool gone = segmentDrop[i] > 40f;
                if (segment.gameObject.activeSelf == gone) segment.gameObject.SetActive(!gone);
                // Only touch a segment that's moving: re-placing still colliders every frame makes physics re-file them.
                Vector3 place = segmentHome[i] + shake + Vector3.down * segmentDrop[i];
                if (!gone && (segment.position - place).sqrMagnitude > 1e-8f) segment.position = place;
            }
        }

        /// <summary>The trolley rides with the nearest rider on the cable, and runs back up to the start when nobody's on it.</summary>
        private void ShowZipline()
        {
            if (ziplineHandle == null) return;
            Vector3 target = handleHome;
            foreach (PlayerAvatar avatar in PlayerAvatar.All)
            {
                if (!avatar.IsOnZipline) continue;
                target = avatar.transform.position + ziplineHandleOffset;
                break;
            }
            bool riding = target != handleHome;
            ziplineHandle.position = riding ? target : Vector3.MoveTowards(ziplineHandle.position, handleHome, 9f * Time.deltaTime);
        }

        /// <summary>
        /// Where this rider's hands hold the trolley: its two grips, with the trolley over the rider the way
        /// <see cref="ShowZipline"/> puts it (worked out from the rider, so it doesn't matter which LateUpdate runs first).
        /// </summary>
        public bool ZiplineGripsFor(PlayerAvatar rider, out Vector3 left, out Vector3 right)
        {
            left = right = Vector3.zero;
            if (rider == null || ziplineGrips.Length < 2) return false;
            Vector3 origin = rider.transform.position + ziplineHandleOffset;
            Vector3 a = origin + ziplineGrips[0];
            Vector3 b = origin + ziplineGrips[1];
            bool aOnTheRight = Vector3.Dot(a - b, rider.transform.right) > 0f;
            left = aOnTheRight ? b : a;
            right = aOnTheRight ? a : b;
            return true;
        }

        /// <summary>The nail nearest to where a hammer aimed this way from here would land, or -1.</summary>
        public int NailAt(Vector3 feet, Vector3 aim, float reach)
        {
            int best = -1;
            float bestDistance = nailRadius;
            // The hammer comes down along where you look, from about chest height: it has to pass near the nail.
            Vector3 from = feet + Vector3.up * 1.1f;
            Vector3 direction = aim.normalized;
            for (int i = 0; i < bridgeNails.Length; i++)
            {
                Vector3 offset = bridgeNails[i].position - from;
                float along = Vector3.Dot(offset, direction);
                if (along < -0.2f || along > reach + nailRadius) continue;
                float distance = (offset - direction * Mathf.Clamp(along, 0f, reach)).magnitude;
                if (distance < bestDistance) { bestDistance = distance; best = i; }
            }
            return best;
        }

        /// <summary>The gravel segment whose footprint this person stands on, or -1.</summary>
        public int SegmentUnder(Vector3 feet)
        {
            for (int i = 0; i < segmentAreas.Length; i++)
            {
                Bounds area = segmentAreas[i];
                if (feet.y < area.min.y - 0.4f || feet.y > area.max.y + 0.6f) continue;
                // Standing on it: one of this segment's own pieces of gravel touches a small ball just under the feet. The
                // pieces are lumpy and overlap, which a single ray can slip between; the ball also stays clear of someone
                // falling past the segment's side.
                if (Mathf.Abs(feet.x - area.center.x) > area.extents.x || Mathf.Abs(feet.z - area.center.z) > area.extents.z) continue;
                int count = Physics.OverlapSphereNonAlloc(feet + Vector3.down * 0.12f, 0.3f, touching, GameLayers.LevelMask, QueryTriggerInteraction.Ignore);
                for (int k = 0; k < count; k++)
                    if (touching[k].transform.IsChildOf(collapseSegments[i])) return i;
            }
            return -1;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>Cargo that went over the edge is gone (host only).</summary>
        private void FixedUpdate()
        {
            MatchDirector director = MatchDirector.Instance;
            if (director == null || !director.IsSpawned || !director.IsServer) return;
            for (int i = CargoItem.All.Count - 1; i >= 0; i--)
            {
                CargoItem cargo = CargoItem.All[i];
                // Only while a half is played: after it the helicopter carries the bed (and what's in it) off over the
                // canyon, and nothing left lying about counts any more.
                if (director.Phase.Value != MatchPhase.Playing) break;
                if (cargo == null || !cargo.IsSpawned || cargo.IsResolved || cargo.transform.position.y > voidHeight) continue;
                AutoPilot.Log($"LOST {cargo.Definition.kind} into the canyon at=({cargo.transform.position.x:0},{cargo.transform.position.z:0})");
                cargo.ServerLose();
            }
        }

        public bool InVoid(Vector3 feet) => feet.y < voidHeight;

        /// <summary>Ground under this point, not far below the height someone is at now: a step here isn't over the edge.</summary>
        public bool HasFooting(Vector3 point, float fromHeight) =>
            Physics.Raycast(new Vector3(point.x, fromHeight + 1.2f, point.z), Vector3.down, 4.5f, GameLayers.LevelMask, QueryTriggerInteraction.Ignore);

        // ---- The ladder and the zipline ----

        public AirportUse FindTraversal(Vector3 feet, Vector3 movement)
        {
            if (movement.sqrMagnitude < 0.05f) return AirportUse.None;
            Vector3 heading = movement.normalized;
            if (Entered(ladderLow, ladderShaftLow, ladderEntryRadius, 0.40f)) return AirportUse.LadderUp;
            if (Entered(ladderHigh, ladderShaftHigh, ladderEntryRadius, 0.40f)) return AirportUse.LadderDown;
            return Entered(ziplineMouth, ziplineRoute[0], ziplineEntryRadius, 0.60f) ? AirportUse.ZiplineDown : AirportUse.None;

            bool Entered(Vector3 entry, Vector3 target, float radius, float angleThreshold)
            {
                Vector3 offset = feet - entry;
                Vector3 into = Flat(target - entry).normalized;
                return Mathf.Abs(offset.y) < 0.45f && Flat(offset).sqrMagnitude <= radius * radius
                    && Mathf.Abs(Vector3.Dot(offset, Vector3.Cross(Vector3.up, into))) < 0.90f
                    && Vector3.Dot(heading, (into - Flat(offset) / radius).normalized) > angleThreshold
                    && Vector3.Dot(heading, into) > 0.25f;
            }
        }

        public bool CanReach(AirportUse use, Vector3 feet)
        {
            Vector3 entry;
            float radius;
            switch (use)
            {
                case AirportUse.LadderUp: entry = ladderLow; radius = ladderEntryRadius; break;
                case AirportUse.LadderDown: entry = ladderHigh; radius = ladderEntryRadius; break;
                case AirportUse.ZiplineDown: entry = ziplineMouth; radius = ziplineEntryRadius; break;
                default: return false;
            }
            float reach = radius + 0.55f;
            return Mathf.Abs(entry.y - feet.y) < 0.65f && Flat(entry - feet).sqrMagnitude <= reach * reach;
        }

        public bool TryEntryTarget(Vector3 feet, out Vector3 into)
        {
            Vector3 found = default;
            float best = 2.2f;
            Check(ladderLow, ladderShaftLow);
            Check(ladderHigh, ladderShaftHigh);
            Check(ziplineMouth, ziplineRoute[0]);
            into = found;
            return best < 2.2f;

            void Check(Vector3 entry, Vector3 target)
            {
                float distance = Flat(entry - feet).magnitude;
                if (Mathf.Abs(entry.y - feet.y) > 0.8f || distance >= best) return;
                best = distance;
                found = entry + Flat(target - entry).normalized;
            }
        }

        public Vector3[] Route(AirportUse use) => use switch
        {
            AirportUse.LadderUp => upRoute,
            AirportUse.LadderDown => downRoute,
            _ => slideRoute,
        };

        public float TravelSpeed(AirportUse use) => use == AirportUse.ZiplineDown ? config.highlandZiplineSpeed : config.highlandLadderSpeed;

        public float TravelSeconds(AirportUse use, Vector3 start)
        {
            float distance = 0f;
            foreach (Vector3 point in Route(use))
            {
                distance += Vector3.Distance(start, point);
                start = point;
            }
            return distance / TravelSpeed(use);
        }

        /// <summary>The zipline has one trolley: one rider at a time (host only). The ladder takes anyone.</summary>
        public bool ServerReserveTraversal(AirportUse use, double now, float seconds)
        {
            if (use != AirportUse.ZiplineDown) return true;
            if (now < ziplineBusyUntil) return false;
            ziplineBusyUntil = now + seconds;
            return true;
        }

        public void ResetTraversal() => ziplineBusyUntil = 0.0;

        public bool IsOneWayDrop(AirportUse use) => use == AirportUse.ZiplineDown;

        private static Vector3 Flat(Vector3 value) => new Vector3(value.x, 0f, value.z);
    }
}
