using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CargoClash
{
    /// <summary>What a body type is good at. Each player picks one before the match.</summary>
    [Serializable]
    public struct BodyStats
    {
        public int maxHealth;
        [Tooltip("Times the normal running speed. Carrying and tools slow everyone down by the same share.")]
        public float speed;
        [Tooltip("Times the normal damage of every hit this body gives: hammer, blast, slam and ram.")]
        public float damage;

        public BodyStats(int maxHealth, float speed, float damage)
        {
            this.maxHealth = maxHealth;
            this.speed = speed;
            this.damage = damage;
        }
    }

    /// <summary>All gameplay tuning in one asset, so numbers can change without touching code.</summary>
    [CreateAssetMenu(menuName = "Cargo Clash/Game Config")]
    public sealed class GameConfig : ScriptableObject
    {
        private static GameConfig instance;

        public static GameConfig Get()
        {
            if (instance == null) instance = Resources.Load<GameConfig>("GameConfig");
            return instance;
        }

        public LevelInfo Level(int index) => levels[Mathf.Clamp(index, 0, levels.Length - 1)];

        [Header("Scenes")]
        public string titleScene = "CargoRover";

        [Header("Levels")]
        [Tooltip("In the order the level select shows them. The first one is the tutorial.")]
        public LevelInfo[] levels;

        [Header("Match")]
        public int maxPlayers = 6;
        public int teamSize = 3;
        public float halfSeconds = 60f;
        [Tooltip("The music speeds up and the timer turns red for this long at the end of a half.")]
        public float finalStretchSeconds = 15f;
        public float halfIntroSeconds = 4f;
        [Tooltip("Seconds between two side swaps the host asks for in one half, so a double tap doesn't undo itself.")]
        public float sideSwapCooldown = 3f;
        [Tooltip("With longer halves than a level was made for, how many seconds after a piece is saved, smashed or lost a new one turns up in an empty spot.")]
        public float refillDelay = 6f;

        [Header("Ruin Courtyard")]
        public float ruinUseRange = 2.4f;
        public float ruinRestoreSeconds = 2f;
        [Tooltip("Blasts of a collector's blower that knock a ruin wall down, 1 to 3 (the replicated state holds two partly blown stages).")]
        public int ruinBlastsToBreak = 3;
        public float ruinWallSwitchCooldown = 1f;
        public float ruinThrowRange = 5f;
        public float ruinPatchRadius = 1.4f;
        public float ruinPatchSeconds = 6f;
        public float ruinPatchSpeed = .7f;
        public float ruinLadderSeconds = 16f;
        public float ruinClimbSeconds = 1.6f;
        public float ruinPickupSeconds = 12f;
        public float ruinBoostSeconds = 2.5f;
        public float ruinBoostReadySeconds = 5f;
        public float ruinLandingWaitSeconds = 2f;
        public float ruinPitReturnHeight = -6f;
        public float ruinDepotHeight = 3.8f;
        public float ruinDropCreditSeconds = 15f;
        [Tooltip("Ruin Courtyard far blur, in metres from the camera. The play area is at most about 140 m across.")]
        public float ruinFarBlurStart = 95f;
        public float ruinFarBlurEnd = 320f;
        [Range(.5f, 1.5f)] public float ruinFarBlurRadius = .9f;

        [Header("Helicopter")]
        [Tooltip("It starts flying in this long before it arrives over the truck.")]
        public float helicopterApproachSeconds = 12f;
        [Tooltip("The warning banner shows this long before the half ends.")]
        public float helicopterWarningSeconds = 10f;
        [Tooltip("It arrives this long after time runs out, so the camera has time to reach the truck.")]
        public float helicopterArrivalDelay = 1.2f;
        [Tooltip("If the cargo runs out early, it arrives this long after the half ends.")]
        public float helicopterHurrySeconds = 3f;
        // Astra's lift (运输载具_v07): the hook comes down, the four slings go tight, the box clears the
        // truck before it levels off, then it is carried away. Her suggested times.
        public float helicopterLowerSeconds = 1.5f;
        public float helicopterClipSeconds = 0.7f;
        [Tooltip("The first 30% of it lifts the box straight up off the truck, the rest levels it and winds in the cable.")]
        public float helicopterLiftSeconds = 2f;
        public float helicopterLeaveSeconds = 4f;

        [Header("Movement")]
        public float runSpeed = 6.5f;
        public float turnDegreesPerSecond = 900f;
        [Tooltip("People closer than this ease apart, so no one's view ends up inside someone else.")]
        public float personalSpace = 0.95f;
        public float personalSpacePush = 3.5f;

        [Header("Body types")]
        [Tooltip("Short and stocky: slow, but tough and hits hard.")]
        public BodyStats shortBody = new BodyStats(140, 0.86f, 1.3f);
        [Tooltip("In between on everything.")]
        public BodyStats mediumBody = new BodyStats(100, 1f, 1f);
        [Tooltip("Tall and lanky: quick, but fragile and hits softer.")]
        public BodyStats tallBody = new BodyStats(75, 1.14f, 0.82f);
        [Tooltip("The bodies bots take on each team, in the order they're added.")]
        public BodyType[] bodyOrder = { BodyType.Medium, BodyType.Short, BodyType.Tall };

        [Header("Bots")]
        [Tooltip("How fast bots move, as a share of a person's speed. At full speed, with no hesitation and fighting every chance they got, they left a person little to do.")]
        [Range(0.5f, 1f)] public float botSpeed = 0.88f;
        [Tooltip("Seconds between a bot's decisions, at least and at most: how long it takes to notice things.")]
        public Vector2 botThinkSeconds = new Vector2(0.3f, 0.55f);
        [Tooltip("The chance that a bot that could go after someone (ram, hammer, blast, slam) does, decided afresh every few seconds for each enemy. Otherwise it gets on with the cargo.")]
        [Range(0f, 1f)] public float botAggression = 0.6f;
        [Tooltip("How much of botAggression applies to people, compared with other bots, so the player isn't everyone's target.")]
        [Range(0f, 1f)] public float botHumanTargeting = 0.6f;
        [Tooltip("Seconds between a bot's chances to charge a slam at someone close, at least and at most, and the chance it takes one.")]
        public Vector2 botSlamEverySeconds = new Vector2(8f, 15f);
        [Range(0f, 1f)] public float botSlamChance = 0.35f;

        [Header("Looking around")]
        public float eyeHeight = 1.28f;
        [Tooltip("Degrees the view turns for each pixel the mouse moves. Each player scales this in the pause menu.")]
        public float lookDegreesPerPixel = 0.1f;
        [Tooltip("How fast the arrow keys and the right stick turn the view.")]
        public float keyTurnDegreesPerSecond = 150f;
        public float maxLookUp = 70f;
        public float maxLookDown = 78f;
        [Tooltip("How far off the middle of the view cargo can be and still count as being aimed at, measured sideways. The size of the cargo adds to this.")]
        public float aimDegrees = 34f;

        [Header("Inspecting cargo (F)")]
        [Tooltip("Stepping round to the front of the goose crate before opening it.")]
        public float inspectApproachSeconds = 0.3f;
        [Tooltip("The crate can be opened when it leans no further than this off upright.")]
        public float inspectMaxTilt = 20f;
        [Tooltip("Over the shoulder, the camera swings round this far to watch you from the front, and comes in this close.")]
        public float inspectOrbitDegrees = 150f;
        public float inspectOrbitDistance = 2.5f;

        [Header("Ram")]
        public float ramCooldown = 3f;
        [Tooltip("Cooldown for the smaller team when teams are uneven. Level 1 has no items to compensate with.")]
        public float ramCooldownSmallTeam = 2f;
        public float ramDuration = 0.28f;
        public float ramSpeed = 15f;
        public float ramHitRadius = 1.5f;

        [Header("Hitting people")]
        [Tooltip("How close someone has to be for the hammer to reach them, from the middle of one person to the middle of the other.")]
        public float hitRange = 2.1f;
        [Tooltip("How far off the middle of the view someone can be and still get hit by the hammer.")]
        public float hitAimDegrees = 38f;
        [Tooltip("How long a hit stops someone from moving or doing anything.")]
        public float hitStaggerSeconds = 0.4f;
        public float hitPushSpeed = 6f;
        [Tooltip("Hits in a row that knock someone down, each coming within hitComboSeconds of the last.")]
        public int hitsToKnockDown = 2;
        public float hitComboSeconds = 2.5f;

        [Header("Health")]
        [Tooltip("Each body type's health is in its BodyStats. These damages are for a medium body, scaled by the attacker's.")]
        public int hammerDamage = 34;
        public int blastDamage = 25;
        public int slamDamage = 60;
        public int ramDamage = 20;
        [Tooltip("How long someone stays down after losing all their health, before they come back at their own side's start.")]
        public float respawnSeconds = 3f;

        [Header("Knockdown")]
        public float knockdownSeconds = 1.5f;
        public float immuneSeconds = 2f;
        public float knockbackSpeed = 8f;

        [Header("Collectors' vacuum: blast")]
        [Tooltip("How far a blast reaches, from the middle of one person to the middle of the other.")]
        public float blastRange = 3.2f;
        [Tooltip("A blast has to be aimed better than the hammer, because it reaches farther.")]
        public float blastAimDegrees = 24f;
        public float blastPushSpeed = 9f;
        [Tooltip("One blast. Should match the Blast clip's length in make_crew.py.")]
        public float blastCycleSeconds = 0.55f;
        [Tooltip("From clicking until the air comes out. Should match the Blast clip.")]
        public float blastFirstSeconds = 0.1f;

        [Header("Collectors' vacuum: suction")]
        public float suckRange = 8f;
        [Tooltip("How far off the middle of the view it pulls, as well as the size of the cargo.")]
        public float suckAimDegrees = 22f;
        public float suckSpeedSmall = 7f;
        public float suckSpeedMedium = 3.5f;
        [Tooltip("Cargo this close to the person sucking it, edge to feet, goes into their hands.")]
        public float suckGrabRange = 0.9f;
        public float suckPersonRange = 6f;
        public float suckPersonSpeed = 3.5f;
        [Tooltip("How close it pulls someone before they stop coming.")]
        public float suckPersonStop = 1.6f;
        public float suckMoveMultiplier = 0.6f;

        [Header("Interrupters' hammer: charged slam")]
        public float chargeSeconds = 0.7f;
        public float chargeMoveMultiplier = 0.55f;
        [Tooltip("The whole slam, from letting go until the hammer is back up. Should match the Slam clip.")]
        public float slamSeconds = 0.5f;
        [Tooltip("From letting go until it lands. Should match the Slam clip.")]
        public float slamLandSeconds = 0.14f;
        [Tooltip("How far in front of the person the middle of the slam is.")]
        public float slamReach = 1.5f;
        public float slamRadius = 2f;
        [Tooltip("How many ordinary hammer swings a slam is worth against cargo.")]
        public float slamCargoSwings = 3f;

        [Header("Interaction")]
        public float pickupRange = 1.6f;
        public float smashRange = 1.8f;
        [Tooltip("Allowance when the host checks a reach, because it sees people slightly later than their owners do.")]
        public float reachTolerance = 0.6f;
        [Tooltip("Roughly how far behind someone on another computer sees everyone else. When they hit someone, the host allows for both having moved that long.")]
        public float lagCompensationSeconds = 0.3f;
        [Tooltip("The most that allowance can add to a reach, in metres.")]
        public float maxLagCompensation = 2.5f;
        [Tooltip("Scales every cargo type's smash time. Playtesting tunes this before individual values.")]
        public float smashTimeMultiplier = 1f;
        [Tooltip("One swing of the hammer. Should match the Smash clip's length in make_crew.py.")]
        public float smashSwingSeconds = 0.5f;
        [Tooltip("From starting to swing until the first hit. Should match where the hit lands in the Smash clip.")]
        public float smashFirstHitSeconds = 0.275f;

        [Header("River level")]
        [Tooltip("Times the speed Astra suggests for cargo drifting down the river (RiverFlowPath.suggestedCargoSpeed).")]
        public float riverFlowScale = 1f;
        [Tooltip("How fast floating cargo catches up with the current, in metres per second each second.")]
        public float riverFlowAcceleration = 1.6f;
        [Tooltip("Running speed while wading through a ford.")]
        public float wadeSpeedMultiplier = 0.6f;
        [Tooltip("How long a plank stays in the catcher before the water takes it.")]
        public float plankSeconds = 60f;
        [Tooltip("How far from an empty slot in the catcher someone can stand and still push a plank into it.")]
        public float plankInsertRange = 3.5f;
        [Tooltip("The plank people carry from the huts to the catcher. It is carried like cargo but never scores.")]
        public CargoDefinition plank;

        [Header("Airport level")]
        [Tooltip("The warehouse sends its first piece out onto B03 this long into each half.")]
        [Min(0f)] public float airportDispatchStart = 0.8f;
        [Tooltip("The last piece leaves the warehouse by this share of the half; the rest are spread evenly before it.")]
        [Range(0.25f, 0.85f)] public float airportDispatchFraction = 0.68f;
        [Tooltip("Never closer together than this many seconds, however short the half.")]
        [Min(0.2f)] public float airportDispatchMinGap = 0.9f;
        [Tooltip("How fast B03 carries people and loose cargo, in metres per second.")]
        public float airportBeltSpeed = 1.8f;
        [Tooltip("How fast loose cargo on B03 catches up with it, in metres per second each second. It has to beat the " +
                 "cases' friction on the belt (about 12 a second here), or they creep along at a fraction of its speed.")]
        public float airportBeltPull = 40f;
        [Tooltip("Climbing the ladder, up or down, in metres per second.")]
        public float airportLadderSpeed = 3.2f;
        [Tooltip("Sliding down the D1 duct, in metres per second.")]
        public float airportDuctSpeed = 5f;
        [Tooltip("How fast the iron door swings.")]
        public float airportDoorDegreesPerSecond = 340f;
        [Tooltip("Falling this far from the upper deck onto anything but the belt knocks you out.")]
        public float airportLethalDrop = 2.65f;
        [Tooltip("Times botAggression for Interrupter bots on the airport. They start by the warehouse mouth and the " +
                 "ladder, the way the carriers come, and the carry to H01 is long, so at full aggression they catch nearly " +
                 "every carrier. People aren't affected.")]
        [Range(0f, 1f)] public float airportInterrupterAggression = 0.35f;
        [Tooltip("The share of each two seconds Interrupter bots on the airport keep swinging at cargo; they pause the rest.")]
        [Range(0.2f, 1f)] public float airportInterrupterSmashShare = 0.35f;
        [Tooltip("Times how keen bots on the airport are to go for the goose crate: Collectors to start carrying it (it only " +
                 "goes up the long parking ramp at half speed, which costs them most of a half), Interrupters to start smashing it.")]
        [Range(0f, 1f)] public float airportLargeCargoInterest = 0.3f;

        [Header("Highland level")]
        [Tooltip("Metres a second up or down the highland's long ladder between the ladder platform and the road (18 m).")]
        public float highlandLadderSpeed = 3.6f;
        [Tooltip("Metres a second down the zipline from the road to its lower station, along the cable.")]
        public float highlandZiplineSpeed = 11f;
        [Tooltip("Hammer blows to knock each of the rope bridge's two nails out. With both out the bridge drops for the rest of the half.")]
        [Min(1)] public int highlandNailHits = 3;
        [Tooltip("Seconds after someone steps onto a gravel road segment before it gives way.")]
        public float highlandCollapseDelay = 1.2f;

        [Header("Cargo")]
        public CargoDefinition[] cargo;
        [Tooltip("Ruin-only Astra cargo definitions. Kinds sharing a size share its authored 10/30/100 spawn slots.")]
        public CargoDefinition[] ruinCargo;
        [Tooltip("Cargo looks damaged once its durability falls to this.")]
        public float damagedBelow = 0.67f;
        [Tooltip("Cargo looks nearly destroyed once its durability falls to this.")]
        public float wreckedBelow = 0.34f;

        [Header("Prefabs")]
        public GameObject avatarPrefab;
        public GameObject directorPrefab;
        public GameObject rosterPrefab;

        [Header("Art")]
        public Material orangeMaterial;
        public Material blueMaterial;
        [Tooltip("The team colour with Astra's canvas weave, only on the clothes' bodies (they have the UVs for it). Swapped like the plain ones.")]
        public Material orangeFabric;
        public Material blueFabric;
        public Material particleMaterial;
        public Material puffMaterial;
        public Material flashMaterial;
        [Tooltip("Astra's play-money note, for the notes thrown in the cash inspect.")]
        public Material noteMaterial;

        [Header("Input")]
        public InputActionAsset inputActions;

        public BodyStats Stats(BodyType body)
        {
            switch (body)
            {
                case BodyType.Short: return shortBody;
                case BodyType.Tall: return tallBody;
                default: return mediumBody;
            }
        }

        public int DamageOf(Weapon weapon)
        {
            switch (weapon)
            {
                case Weapon.Blast: return blastDamage;
                case Weapon.Slam: return slamDamage;
                case Weapon.Ram: return ramDamage;
                default: return hammerDamage;
            }
        }

        /// <summary>
        /// Half length for this run: the level's own if it has one (the river's halves are 3 minutes), otherwise the
        /// usual. AutoPilot shortens it for automated tests.
        /// </summary>
        public float EffectiveHalfSeconds
        {
            get
            {
                if (AutoPilot.HalfSecondsOverride > 0f) return AutoPilot.HalfSecondsOverride;
                // The host picked a length on the level select; everyone reads it from the roster.
                SessionRoster roster = SessionRoster.Instance;
                if (roster != null && roster.HalfMinutes.Value > 0) return roster.HalfMinutes.Value * 60f;
                LevelLayout layout = LevelLayout.Instance;
                return layout != null && layout.halfSeconds > 0f ? layout.halfSeconds : halfSeconds;
            }
        }

        public const int MinHalfMinutes = 1;
        public const int MaxHalfMinutes = 5;

        /// <summary>
        /// How much longer than the level was made for this match's halves are, at least 1. The cargo is laid out for the
        /// level's own length; longer halves get more of it, refilled as the field empties (MatchDirector).
        /// </summary>
        public float LengthFactor
        {
            get
            {
                LevelLayout layout = LevelLayout.Instance;
                float designed = layout != null && layout.halfSeconds > 0f ? layout.halfSeconds : halfSeconds;
                return Mathf.Max(1f, EffectiveHalfSeconds / Mathf.Max(1f, designed));
            }
        }

        public float EffectiveSmashMultiplier => AutoPilot.SmashScaleOverride > 0f ? AutoPilot.SmashScaleOverride : smashTimeMultiplier;

        /// <summary>From the helicopter's arrival until it has flown off with the box.</summary>
        public float HelicopterWorkSeconds => helicopterLowerSeconds + helicopterClipSeconds + helicopterLiftSeconds + helicopterLeaveSeconds;
    }
}
