using UnityEngine;

namespace CargoClash
{
    /// <summary>
    /// Plays the character's animations. It runs on every computer from replicated state, so nothing
    /// here affects the rules. The models are Astra's (CrewModel, from Tools/blender/make_crew.py): one
    /// per body type, each with the porters' and the wreckers' clothes on the same skeleton and its own
    /// copy of the clips, dressed in the player's CrewLook. The state machines are
    /// Assets/Game/Animation/Crew_*.controller.
    /// </summary>
    [RequireComponent(typeof(PlayerAvatar))]
    public sealed class CharacterVisual : MonoBehaviour
    {
        private const int UpperBodyLayer = 1;
        private const int UpperCarry = 1;
        private const int UpperSmash = 2;
        private const int UpperToss = 3;
        private const int UpperCarryBig = 4;
        private const int UpperFlinch = 6;
        private const int UpperReadyHammer = 7;
        private const int UpperReadyVacuum = 8;
        private const int UpperBlast = 9;
        private const int UpperCharge = 10;
        private const int UpperSlam = 11;
        /// <summary>Astra's cases: the carry clips for the tobacco carton, the cash case and the gold case.</summary>
        private const int UpperCarryTobacco = 12;
        private const int UpperCarryCash = 13;
        private const int UpperCarryGold = 14;
        private const int MoodCheer = 1;
        private const int MoodGrumble = 2;

        /// <summary>Where the blow lands in the Smash clip, as a fraction of its length.</summary>
        private const float SwingHitTime = 0.55f;
        /// <summary>Where the air comes out in the Blast clip, as a fraction of its length.</summary>
        private const float BlastTime = 0.18f;
        /// <summary>Where it starts coming down, for the sound of it going through the air.</summary>
        private const float SwingWhooshTime = 0.36f;
        private const float TossSeconds = 0.36f;
        private const float KnockedClipSeconds = 1.5f;

        private static readonly int SpeedParam = Animator.StringToHash("Speed");
        private static readonly int RateParam = Animator.StringToHash("Rate");
        private static readonly int CarryParam = Animator.StringToHash("Carry");
        private static readonly int DashParam = Animator.StringToHash("Dash");
        private static readonly int KnockedParam = Animator.StringToHash("Knocked");
        private static readonly int KnockedRateParam = Animator.StringToHash("KnockedRate");
        private static readonly int MoodParam = Animator.StringToHash("Mood");
        private static readonly int UpperPoseParam = Animator.StringToHash("UpperPose");
        private static readonly int SmashState = Animator.StringToHash("Smash");
        private static readonly int BlastState = Animator.StringToHash("Blast");
        private static readonly int OutParam = Animator.StringToHash("Out");
        private static readonly int LocomotionState = Animator.StringToHash("Locomotion");

        [Header("Model")]
        public Transform pivot;
        [Tooltip("One per body type. Only the one this player picked is switched on.")]
        public CrewModel[] crews;

        private PlayerAvatar avatar;
        private GameConfig config;
        private CrewModel look;
        /// <summary>The dressed crew model now showing, for props held in its hands.</summary>
        internal CrewModel Look => look;
        private Animator animator;
        private CrewModel dressedModel;
        private CrewLook dressedLook;
        private Vector3 lastPosition;
        private float lastYaw;
        private float smoothedSpeed;
        private float bank;
        private float stretch;
        private float squash;
        private float upperWeight;
        private float starsAngle;
        private float knockedAt;
        private float tossUntil;
        private float lastSwingCycle;
        private bool colorsApplied;
        private bool wasKnockedDown;
        private bool bodyHidden;
        private CargoItem lastCarried;
        private float nextWispAt;
        private bool wasSucking;
        private int inspectState;
        private float lastInspectTime;
        private int upperPose;

        /// <summary>How far through a swing the character is, from 0 to 1. The first-person hands follow this.</summary>
        public float SwingCycle { get; private set; }

        /// <summary>Collectors wear the porters' clothes. Outside a match everyone does.</summary>
        private bool WearsPorter => MatchDirector.Instance == null || avatar.Side == Side.Collector;

        /// <summary>What this player's sleeves look like now, for the first-person arms.</summary>
        public Material SleeveMaterial => look == null ? null : WearsPorter ? look.porterSleeve : look.wreckerSleeve;

        /// <summary>Where the vacuum's air goes in and out, for the effects. On your own computer, that's the one in your hands.</summary>
        private Vector3 VacuumMouth
        {
            get
            {
                FirstPersonRig rig = FirstPersonRig.Instance;
                if (avatar == PlayerAvatar.Local && rig != null && rig.ShowsTool) return rig.VacuumMouthWorld;
                return look.handRight.position + transform.forward * 0.5f + Vector3.up * 0.1f;
            }
        }

        private Vector3 VacuumAim => avatar == PlayerAvatar.Local ? avatar.LookDirection : transform.forward;

        /// <summary>True while the inspect clip (F) is showing on this character.</summary>
        public bool ShowsInspect => inspectState != 0;

        public bool HasCargoMarkers => look != null && look.caseMarker != null && look.lidMarker != null;

        /// <summary>
        /// Where the clip has the case right now (cargo_actions.py): between the hands in a carry clip, or wherever the
        /// inspect puts it. False when no clip is placing one.
        /// </summary>
        public bool CaseMarker(out Vector3 position, out Quaternion rotation)
        {
            position = default;
            rotation = Quaternion.identity;
            if (!HasCargoMarkers) return false;
            bool carrying = upperWeight > 0.5f && (upperPose == UpperCarryTobacco || upperPose == UpperCarryCash || upperPose == UpperCarryGold);
            if (!carrying && inspectState == 0) return false;
            position = look.caseMarker.position;
            rotation = look.caseMarker.rotation;
            return true;
        }

        /// <summary>How far the clip has the lid open, as a turn from the case's own frame.</summary>
        public Quaternion LidTurn => Quaternion.Inverse(look.caseMarker.rotation) * look.lidMarker.rotation;

        /// <summary>Halfway between the hands.</summary>
        public Vector3 HandsMiddle => (look.handLeft.position + look.handRight.position) * 0.5f;

        /// <summary>Where held cargo goes for anyone watching: between the hands, against the belly.</summary>
        public Vector3 CarryPoint(float cargoHalfDepth)
        {
            Vector3 hands = (look.handLeft.position + look.handRight.position) * 0.5f;
            return hands + transform.forward * (cargoHalfDepth - 0.05f);
        }

        private void Awake()
        {
            avatar = GetComponent<PlayerAvatar>();
            config = GameConfig.Get();
            lastPosition = transform.position;
            lastYaw = transform.eulerAngles.y;
            UseLook(BodyType.Medium);
        }

        /// <summary>Switches on this player's body type. The host sets it before spawning, so it's known from the start.</summary>
        private void UseLook(BodyType body)
        {
            CrewModel next = crews[0];
            foreach (CrewModel candidate in crews)
            {
                if (candidate.body == body) next = candidate;
            }
            foreach (CrewModel other in crews)
            {
                if (other.gameObject.activeSelf != (other == next)) other.gameObject.SetActive(other == next);
            }
            look = next;
            animator = next.animator;
            animator.SetFloat(KnockedRateParam, KnockedClipSeconds / config.knockdownSeconds);
            bodyHidden = false;
            ApplyShadows(false);
        }

        private void Update()
        {
            if (!avatar.IsSpawned) return;
            if (look.body != avatar.Body) UseLook(avatar.Body);
            if (dressedModel != look || !dressedLook.Equals(avatar.Look))
            {
                dressedModel = look;
                dressedLook = avatar.Look;
                look.Dress(dressedLook);
            }
            float deltaTime = Mathf.Max(Time.deltaTime, 0.0001f);

            Vector3 moved = transform.position - lastPosition;
            moved.y = 0f;
            lastPosition = transform.position;
            smoothedSpeed = Mathf.MoveTowards(smoothedSpeed, moved.magnitude / deltaTime, 40f * deltaTime);

            CargoItem carried = avatar.CarriedCargo;
            bool coCarrying = carried != null && carried.Definition.requiredCarriers > 1;
            bool knockedDown = avatar.IsKnockedDown;
            if (knockedDown && !wasKnockedDown) knockedAt = Time.time;
            if (wasKnockedDown && !knockedDown) squash = 1f;
            wasKnockedDown = knockedDown;

            float topSpeed = avatar.RunSpeed * (carried != null ? carried.Definition.carrySpeedMultiplier : 1f);
            float speed = Mathf.Clamp01(smoothedSpeed / topSpeed);
            float pace = Mathf.Max(0.55f, smoothedSpeed / avatar.RunSpeed);
            animator.SetFloat(SpeedParam, speed, 0.05f, deltaTime);
            animator.SetFloat(RateParam, Mathf.Lerp(1f, look.runRate * pace, speed));
            animator.SetInteger(CarryParam, coCarrying ? 2 : carried != null ? 1 : 0);
            animator.SetBool(DashParam, avatar.IsDashing);
            animator.SetBool(KnockedParam, knockedDown);
            animator.SetBool(OutParam, avatar.KnockedOut.Value);
            animator.SetInteger(MoodParam, CurrentMood());

            UpdateInspect();
            UpdateUpperBody(carried, coCarrying, knockedDown, deltaTime);
            UpdateSuction();
        }

        /// <summary>
        /// F with cargo: Astra's clip for what's inside, on the whole body, from the moment the owner started it (so
        /// someone joining late sees it where it's got to). Its things happen at the times written with the clip.
        /// </summary>
        private void UpdateInspect()
        {
            CargoItem target = avatar.InspectedCargo;
            float time = avatar.InspectTime;
            bool on = target != null && target.Definition.Inspectable && time >= 0f && time < target.Definition.inspect.seconds &&
                !avatar.IsKnockedDown && !avatar.IsDashing;
            if (!on)
            {
                if (inspectState == 0) return;
                inspectState = 0;
                look.ShowProp(-1);
                if (!avatar.IsKnockedDown && !avatar.IsDashing) animator.CrossFadeInFixedTime(LocomotionState, 0.15f, 0);
                return;
            }

            CargoDefinition definition = target.Definition;
            int state = Animator.StringToHash(definition.inspectState);
            if (inspectState != state)
            {
                inspectState = state;
                lastInspectTime = time;
                animator.CrossFadeInFixedTime(state, 0.1f, 0, time);
            }
            else if (!animator.IsInTransition(0))
            {
                // Put back on the owner's moment if it has drifted, say after a hitch.
                AnimatorStateInfo info = animator.GetCurrentAnimatorStateInfo(0);
                if (info.shortNameHash == state && Mathf.Abs(info.normalizedTime * info.length - time) > 0.2f)
                    animator.PlayInFixedTime(state, 0, time);
            }
            look.ShowProp((int)definition.kind);
            PlayInspectMoments(definition.inspect, target, time);
            lastInspectTime = time;
        }

        private bool Reached(float moment, float time) => moment >= 0f && lastInspectTime < moment && time >= moment;

        private void PlayInspectMoments(InspectTimes times, CargoItem target, float time)
        {
            Vector3 casePosition = look.caseMarker.position;
            bool mine = avatar == PlayerAvatar.Local;
            if (Reached(times.land, time))
            {
                // Set down, not dropped: no dust, which would also be right in front of the camera in third person.
                GameAudio.PlayAt("drop", casePosition, 0.5f);
                squash = Mathf.Max(squash, 0.15f);
            }
            if (Reached(times.land + 0.05f, time) || Reached(times.lidOpen, time)) GameAudio.PlayAt("clunk", casePosition, 0.45f);
            if (Reached(times.@out, time)) GameAudio.PlayAt("whoosh", casePosition, 0.3f);
            if (Reached(times.notes, time))
            {
                Vector3 hand = look.handRight.position;
                FxBurst.PlayNotes(hand + transform.forward * 0.1f, transform.forward * 0.8f + Vector3.up * 0.9f - transform.right * 0.2f);
                GameAudio.PlayAt("coins", hand, 0.45f);
            }
            if (Reached(times.puff, time))
            {
                Transform head = look.starsBone != null ? look.starsBone.parent : look.handRight;
                Vector3 mouth = head.position + transform.forward * 0.28f - Vector3.up * 0.12f;
                FxBurst.PlaySmoke(mouth, transform.forward);
                GameAudio.PlayAt("whoosh", mouth, 0.25f);
            }
            if (Reached(times.back, time) || Reached(times.shut, time)) GameAudio.PlayAt("clunk", casePosition, 0.4f);
            if (Reached(times.caught, time) && mine) GameAudio.Play("pickup", 0.4f);
        }

        private void UpdateSuction()
        {
            bool sucking = avatar.Sucking.Value;
            if (avatar == PlayerAvatar.Local && sucking != wasSucking) GameAudio.SetLoop(sucking ? "suck" : null, 0.32f);
            wasSucking = sucking;
            if (!sucking || Time.time < nextWispAt) return;
            nextWispAt = Time.time + 0.025f;
            FxBurst.PlaySuction(VacuumMouth, VacuumAim);
        }

        /// <summary>Holding a tool the way you would in this half of the match, between the whistles and with nothing else in your hands.</summary>
        private bool ToolOut(CargoItem carried, bool knockedDown)
        {
            MatchDirector director = MatchDirector.Instance;
            if (director == null || carried != null || knockedDown || Time.time < tossUntil) return false;
            MatchPhase phase = director.Phase.Value;
            return phase == MatchPhase.Playing || phase == MatchPhase.HalfIntro;
        }

        /// <summary>The upper-body layer covers carrying and smashing, so the legs can keep running below it.</summary>
        private void UpdateUpperBody(CargoItem carried, bool coCarrying, bool knockedDown, float deltaTime)
        {
            if (carried != lastCarried)
            {
                squash = Mathf.Max(squash, 0.5f);
                bool rescued = lastCarried != null && lastCarried.State.Value == CargoState.Rescued;
                if (carried == null && rescued && lastCarried.Definition.requiredCarriers == 1)
                    tossUntil = Time.time + TossSeconds;
                lastCarried = carried;
            }

            // A ram is all in the base layer, so it shows through. So does the inspect, which moves the whole body.
            int pose = 0;
            if (!knockedDown && !avatar.IsDashing && inspectState == 0)
            {
                if (avatar.IsStaggered) pose = UpperFlinch;
                else if (carried != null && !coCarrying) pose = CarryPose(carried.Definition);
                else if (Time.time < tossUntil) pose = UpperToss;
                else if (ToolOut(carried, knockedDown))
                {
                    if (avatar.Side == Side.Collector) pose = avatar.Swinging.Value ? UpperBlast : UpperReadyVacuum;
                    else if (avatar.IsSlamming) pose = UpperSlam;
                    else if (avatar.IsCharging) pose = UpperCharge;
                    else pose = avatar.Swinging.Value ? UpperSmash : UpperReadyHammer;
                }
            }
            if (pose != 0)
            {
                animator.SetInteger(UpperPoseParam, pose);
                upperPose = pose;
            }

            float target = pose != 0 ? 1f : 0f;
            float speed = knockedDown || inspectState != 0 ? 30f : pose != 0 ? 12f : 6f;
            upperWeight = Mathf.MoveTowards(upperWeight, target, speed * deltaTime);
            animator.SetLayerWeight(UpperBodyLayer, upperWeight);

            if (pose == UpperSmash) CheckSwingLanding();
            else if (pose == UpperBlast) CheckBlast();
            else
            {
                lastSwingCycle = 0f;
                SwingCycle = 0f;
            }
        }

        private static int CarryPose(CargoDefinition definition)
        {
            switch (definition.kind)
            {
                // A plank rests on both palms, the way the cigarette carton does.
                case CargoKind.Tobacco:
                case CargoKind.Plank: return UpperCarryTobacco;
                case CargoKind.Cash: return UpperCarryCash;
                case CargoKind.Gold: return UpperCarryGold;
                default: return definition.size == CargoSize.Small ? UpperCarry : UpperCarryBig;
            }
        }

        /// <summary>The air comes out, whether or not it gets anyone. That part is up to the host.</summary>
        private void CheckBlast()
        {
            AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(UpperBodyLayer);
            if (state.shortNameHash != BlastState) return;
            float cycle = Mathf.Repeat(state.normalizedTime, 1f);
            SwingCycle = cycle;
            bool fired = lastSwingCycle < BlastTime && cycle >= BlastTime;
            lastSwingCycle = cycle;
            if (!fired) return;

            Vector3 mouth = VacuumMouth;
            FxBurst.PlayBlast(mouth, VacuumAim);
            GameAudio.PlayAt("blast", mouth, 0.8f);
            squash = Mathf.Max(squash, 0.2f);
            if (avatar == PlayerAvatar.Local) FollowCamera.Kick(-1.3f);
        }

        /// <summary>Sound and debris happen when the blow lands, not whenever durability ticks down.</summary>
        private void CheckSwingLanding()
        {
            AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(UpperBodyLayer);
            if (state.shortNameHash != SmashState) return;
            float cycle = Mathf.Repeat(state.normalizedTime, 1f);
            SwingCycle = cycle;
            if (lastSwingCycle < SwingWhooshTime && cycle >= SwingWhooshTime) GameAudio.PlayAt("swing", transform.position, 0.5f);
            bool landed = lastSwingCycle < SwingHitTime && cycle >= SwingHitTime;
            lastSwingCycle = cycle;
            if (!landed) return;

            squash = Mathf.Max(squash, 0.35f);
            if (avatar == PlayerAvatar.Local) FollowCamera.Kick(1.1f);

            // Whether it hurt someone is up to the host, and the effects come when it says so.
            if (avatar.HitTarget != null) return;

            CargoItem target = avatar.SmashTarget;
            if (target == null || target.State.Value != CargoState.Ground) return;

            // On the side of the cargo facing the hammer, so the flash isn't hidden inside it.
            Vector3 toHammer = transform.position - target.transform.position;
            toHammer.y = 0f;
            Vector3 away = toHammer.sqrMagnitude > 0.001f ? toHammer.normalized : transform.forward;
            Vector3 hit = target.transform.position + Vector3.up * (target.Height * 0.3f) + away * target.Radius;
            target.Bump(-away);
            GameAudio.PlayAt("smash", hit);
            FxBurst.Play(hit, target.Definition.chipColor, 8);
            FxBurst.PlayFlash(hit + Vector3.up * 0.1f, Color.white, 0.75f);
            if (avatar == PlayerAvatar.Local) FollowCamera.Kick(0.6f);
            FollowCamera.Shake(hit, avatar == PlayerAvatar.Local ? 0.42f : 0.18f);
        }

        private int CurrentMood()
        {
            MatchDirector director = MatchDirector.Instance;
            if (director == null) return 0;
            MatchPhase phase = director.Phase.Value;
            if (phase == MatchPhase.HalfOutro) return avatar.Side == Side.Collector ? MoodCheer : MoodGrumble;
            if (phase != MatchPhase.Results) return 0;

            int mine = avatar.Team == Team.Orange ? director.OrangeScore.Value : director.BlueScore.Value;
            int theirs = avatar.Team == Team.Orange ? director.BlueScore.Value : director.OrangeScore.Value;
            return mine >= theirs ? MoodCheer : MoodGrumble;
        }

        private void LateUpdate()
        {
            if (!avatar.IsSpawned) return;
            ApplyTeamColor();
            UpdateBodyHidden();
            UpdatePivot();
            UpdateGear();
            UpdateFace();
            HangFromZipline();
        }

        // Left upper arm, forearm, hand, then the same on the right, of the look they were found on.
        private Transform[] hangArms;
        private CrewModel hangArmsOf;
        private float hangLift;
        private Vector3 pivotHome;
        private bool pivotHomeKnown;

        /// <summary>
        /// Riding the highland's zipline: each hand on one of the trolley's two wooden grips (left hand, left grip), over
        /// whatever the clip has the arms doing; the legs keep the idle or run below. Done after the animator, on the arm
        /// bones themselves: each arm reaches from its shoulder to its grip, the elbow out to the side, the wrist straight.
        /// The trolley hangs at the same height for everyone, so a body whose arms don't reach the grips hangs that much
        /// higher (the model only; the player stays where the rules have them), going up and coming down in a moment.
        /// </summary>
        private void HangFromZipline()
        {
            bool riding = avatar.IsOnZipline && look != null;
            if (!riding && hangLift == 0f) return;
            if (!pivotHomeKnown)
            {
                pivotHome = pivot.localPosition;
                pivotHomeKnown = true;
            }
            Vector3 up = Vector3.up;
            Vector3 leftGrip = default, rightGrip = default;
            HighlandFacility site = HighlandFacility.Instance;
            bool gripping = riding && FindHangArms() && site != null && site.ZiplineGripsFor(avatar, out leftGrip, out rightGrip);

            // How much higher the body has to hang for both hands to reach with the arms nearly straight. The bones still
            // hang from last frame's raised pivot, so take that off first.
            float wanted = 0f;
            if (gripping)
                for (int side = 0; side < 2; side++)
                {
                    Transform upper = hangArms[side * 3], lower = hangArms[side * 3 + 1], hand = hangArms[side * 3 + 2];
                    Vector3 shoulder = upper.position - up * hangLift;
                    float reach = 0.97f * (Vector3.Distance(upper.position, lower.position) + Vector3.Distance(lower.position, hand.position));
                    Vector3 to = WristFor(side == 0 ? leftGrip : rightGrip, shoulder, hand) - shoulder;
                    float across = new Vector2(to.x, to.z).magnitude;
                    wanted = Mathf.Max(wanted, across < reach ? to.y - Mathf.Sqrt(reach * reach - across * across) : to.y);
                }
            hangLift = Mathf.MoveTowards(hangLift, Mathf.Clamp(wanted, 0f, 1f), 2.5f * Time.deltaTime);
            pivot.localPosition = pivotHome + (pivot.parent != null ? pivot.parent.InverseTransformVector(up * hangLift) : up * hangLift);
            if (!gripping) return;

            Vector3 right = Vector3.ProjectOnPlane(avatar.transform.right, up).normalized;
            Vector3 back = -Vector3.ProjectOnPlane(avatar.transform.forward, up).normalized;
            for (int side = 0; side < 2; side++)
            {
                Transform upper = hangArms[side * 3], lower = hangArms[side * 3 + 1], hand = hangArms[side * 3 + 2];
                Vector3 shoulder = upper.position;
                float a = Vector3.Distance(shoulder, lower.position);
                float b = Vector3.Distance(lower.position, hand.position);
                Vector3 to = WristFor(side == 0 ? leftGrip : rightGrip, shoulder, hand) - shoulder;
                float d = Mathf.Clamp(to.magnitude, Mathf.Abs(a - b) + 0.001f, (a + b) * 0.999f);
                Vector3 along = to.normalized;
                Vector3 wrist = shoulder + along * d;
                // Hanging from a bar, the elbows go out to the sides and a little back.
                Vector3 bend = Vector3.ProjectOnPlane((side == 0 ? -right : right) + back * 0.35f, along).normalized;
                float toElbow = (a * a - b * b + d * d) / (2f * d);
                Vector3 elbow = shoulder + along * toElbow + bend * Mathf.Sqrt(Mathf.Max(a * a - toElbow * toElbow, 0f));
                AimBone(upper, lower.position - shoulder, elbow - shoulder);
                AimBone(lower, hand.position - lower.position, wrist - lower.position);
                Transform knuckles = FarthestChild(hand);
                if (knuckles != null) AimBone(hand, knuckles.position - hand.position, wrist - lower.position);
            }

            // The grip sits in the palm, a little past the wrist (where the hand bone starts) along the arm.
            static Vector3 WristFor(Vector3 grip, Vector3 shoulder, Transform hand)
            {
                Transform knuckles = FarthestChild(hand);
                float palm = knuckles != null ? 0.75f * Vector3.Distance(hand.position, knuckles.position) : 0.07f;
                return grip - (grip - shoulder).normalized * palm;
            }

            static Transform FarthestChild(Transform bone)
            {
                Transform farthest = null;
                float best = 0f;
                foreach (Transform child in bone)
                {
                    float distance = (child.position - bone.position).sqrMagnitude;
                    if (distance > best) { best = distance; farthest = child; }
                }
                return farthest;
            }

            static void AimBone(Transform bone, Vector3 currentAlong, Vector3 wanted)
            {
                if (currentAlong.sqrMagnitude < 1e-6f || wanted.sqrMagnitude < 1e-6f) return;
                bone.rotation = Quaternion.FromToRotation(currentAlong, wanted) * bone.rotation;
            }
        }

        private bool FindHangArms()
        {
            if (hangArmsOf == look && hangArms != null) return hangArms.Length == 6;
            hangArmsOf = look;
            Transform[] bones = look.GetComponentsInChildren<Transform>(true);
            Transform Bone(string name) => System.Array.Find(bones, b => b.name == name);
            hangArms = new[]
            {
                Bone("LeftUpperArm"), Bone("LeftLowerArm"), look.handLeft != null ? look.handLeft : Bone("LeftHand"),
                Bone("RightUpperArm"), Bone("RightLowerArm"), look.handRight != null ? look.handRight : Bone("RightHand"),
            };
            if (System.Array.Exists(hangArms, b => b == null)) hangArms = new Transform[0];
            return hangArms.Length == 6;
        }

        /// <summary>In first person your own body would be in the way, but it still casts its shadow.</summary>
        private void UpdateBodyHidden()
        {
            bool hide = avatar == PlayerAvatar.Local && FollowCamera.HidesLocalBody;
            if (hide == bodyHidden) return;
            bodyHidden = hide;
            ApplyShadows(hide);
        }

        private void ApplyShadows(bool shadowOnly)
        {
            UnityEngine.Rendering.ShadowCastingMode mode = shadowOnly
                ? UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly
                : UnityEngine.Rendering.ShadowCastingMode.On;
            foreach (Renderer part in look.renderers) part.shadowCastingMode = mode;
        }

        /// <summary>A little extra life on top of the clips: lean into turns, stretch in a ram, squash on impacts.</summary>
        private void UpdatePivot()
        {
            float deltaTime = Mathf.Max(Time.deltaTime, 0.0001f);
            float yaw = transform.eulerAngles.y;
            float turnRate = Mathf.DeltaAngle(lastYaw, yaw) / deltaTime;
            lastYaw = yaw;
            float run = Mathf.Clamp01(smoothedSpeed / avatar.RunSpeed);
            bank = Mathf.MoveTowards(bank, Mathf.Clamp(-turnRate * 0.035f, -16f, 16f) * run, 90f * deltaTime);
            pivot.localRotation = Quaternion.Euler(0f, 0f, avatar.IsKnockedDown ? 0f : bank);

            stretch = Mathf.MoveTowards(stretch, avatar.IsDashing ? 0.14f : 0f, 2f * deltaTime);
            squash = Mathf.MoveTowards(squash, 0f, 3.5f * deltaTime);
            float wobble = Mathf.Sin(squash * 9f) * squash * 0.2f;
            pivot.localScale = new Vector3(1f + wobble - stretch, 1f - wobble + stretch, 1f + wobble);
        }

        private void ApplyTeamColor()
        {
            if (colorsApplied) return;
            colorsApplied = true;
            if (avatar.Team == Team.Orange) return;
            foreach (CrewModel each in crews)
            {
                foreach (Renderer part in each.renderers)
                {
                    Material[] slots = part.sharedMaterials;
                    for (int i = 0; i < slots.Length; i++)
                    {
                        if (slots[i] == config.orangeMaterial) slots[i] = config.blueMaterial;
                        else if (slots[i] == config.orangeFabric && config.orangeFabric != null) slots[i] = config.blueFabric;
                    }
                    part.sharedMaterials = slots;
                }
            }
        }

        private void UpdateGear()
        {
            // The sides swap at half-time, and everyone changes into the other company's clothes.
            look.Wear(WearsPorter);

            // Both hands are busy with the cargo during an inspect, the crate's too.
            bool toolOut = inspectState == 0 && !avatar.IsOnZipline && ToolOut(avatar.CarriedCargo, avatar.IsKnockedDown);
            bool interrupter = avatar.Side == Side.Interrupter;
            if (look.hammer.activeSelf != (toolOut && interrupter)) look.hammer.SetActive(toolOut && interrupter);
            if (look.vacuum.activeSelf != (toolOut && !interrupter)) look.vacuum.SetActive(toolOut && !interrupter);

            // Flicker during the short immunity after getting up, so attackers can see it.
            bool visible = avatar.IsKnockedDown || !avatar.IsImmune || Mathf.Repeat(Time.time * 9f, 1f) > 0.35f;
            foreach (Renderer part in look.renderers)
            {
                if (part.enabled != visible) part.enabled = visible;
            }
        }

        private void UpdateFace()
        {
            bool dizzy = avatar.IsKnockedDown && Time.time - knockedAt > 0.3f;
            if (look.dizzyStars.activeSelf != dizzy) look.dizzyStars.SetActive(dizzy);
            if (!dizzy) return;
            starsAngle += 300f * Time.deltaTime;
            look.starsBone.localRotation *= Quaternion.AngleAxis(starsAngle, Vector3.up);
        }
    }
}
