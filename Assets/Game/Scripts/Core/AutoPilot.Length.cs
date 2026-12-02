using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace CargoClash
{
    /// <summary>
    /// The match length and the side swap, on any level:
    /// -ccHalfMinutes N picks N-minute halves the way the level select does (RoomService.SelectedMinutes, shared through the
    /// roster), and checks the half really lasts that long and that the longer half refills cargo.
    /// -ccSwapAt S has the host swap sides S seconds into the first half, the way the pause card's button does, and checks
    /// who collects before and after, that the clock kept running, that nobody kept hold of cargo, and that the second half
    /// starts with the other team collecting than the first ended with.
    /// </summary>
    public sealed partial class AutoPilot
    {
        private int halfMinutes;
        private float swapAt = -1f;

        private IEnumerator CheckMatchLength()
        {
            while (MatchDirector.Instance == null || !MatchDirector.Instance.IsSpawned || MatchDirector.Instance.Phase.Value != MatchPhase.Playing)
                yield return null;
            MatchDirector match = MatchDirector.Instance;
            GameConfig config = GameConfig.Get();
            SessionRoster roster = SessionRoster.Instance;
            Log($"LENGTH minutes={roster.HalfMinutes.Value} seconds={config.EffectiveHalfSeconds:0} factor={config.LengthFactor:0.00}");
            Expect(roster.HalfMinutes.Value == halfMinutes, $"the roster carries the picked length ({roster.HalfMinutes.Value} of {halfMinutes} minutes)");
            Expect(Mathf.Approximately(config.EffectiveHalfSeconds, halfMinutes * 60f), "the half lasts what was picked");
            Expect(Mathf.Abs(match.SecondsLeft - halfMinutes * 60f) < 2f, $"the clock starts at the picked length ({match.SecondsLeft:0})");
        }

        private IEnumerator SwapSidesMidHalf()
        {
            while (MatchDirector.Instance == null || !MatchDirector.Instance.IsSpawned || MatchDirector.Instance.Phase.Value != MatchPhase.Playing
                   || MatchDirector.Instance.Half.Value != 1)
                yield return null;
            MatchDirector match = MatchDirector.Instance;
            if (!match.IsServer)
            {
                Log("SWAP test skipped: the host swaps.");
                yield break;
            }
            double startedAt = match.Now;
            while (match.Now - startedAt < swapAt && match.Phase.Value == MatchPhase.Playing) yield return null;
            if (match.Phase.Value != MatchPhase.Playing)
            {
                Log("SWAP untested: the half ended first");
                yield break;
            }
            Team before = match.CollectorTeam.Value;
            PlayerAvatar someone = PlayerAvatar.All.Count > 0 ? PlayerAvatar.All[0] : null;
            Side sideBefore = someone != null ? someone.Side : Side.Collector;
            float leftBefore = match.SecondsLeft;
            // Who held what: right after the swap a bot may already have picked up something else, which is fine.
            List<(PlayerAvatar who, CargoItem what)> heldBefore = new List<(PlayerAvatar, CargoItem)>();
            foreach (PlayerAvatar avatar in PlayerAvatar.All) if (avatar.CarriedCargo != null) heldBefore.Add((avatar, avatar.CarriedCargo));

            match.ServerSwapSides();
            yield return null;
            Expect(match.CollectorTeam.Value == before.Other(), $"the host's swap hands collecting to {before.Other()}");
            Expect(someone == null || someone.Side != sideBefore, "everyone's job changes with it");
            Expect(match.Phase.Value == MatchPhase.Playing && Mathf.Abs(match.SecondsLeft - leftBefore) < 1f, "the clock keeps running");
            int stillHeld = 0;
            foreach ((PlayerAvatar who, CargoItem what) in heldBefore) if (who != null && who.CarriedCargo == what) stillHeld++;
            Expect(stillHeld == 0, $"whatever was carried is put down ({heldBefore.Count} were carrying, {stillHeld} still are)");
            match.ServerSwapSides();
            Expect(match.CollectorTeam.Value == before.Other(), "a second press straight away doesn't swap back");

            Team endedWith = match.CollectorTeam.Value;
            while (match.Half.Value != 2 || match.Phase.Value != MatchPhase.Playing) yield return null;
            Expect(match.CollectorTeam.Value == endedWith.Other(), "the second half starts with the other team collecting");
        }
    }
}
