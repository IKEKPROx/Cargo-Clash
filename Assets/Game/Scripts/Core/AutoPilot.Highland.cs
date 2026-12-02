using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CargoClash
{
    /// <summary>
    /// -ccHighlandTest, with -ccMode practice -ccLevel 4: the host tries the highland's ladder and zipline with real key
    /// presses and checks them, drops into the canyon and throws a case after it, hammers the rope bridge's nails out
    /// and stands on the gravel road until it gives way, then lets the bots finish the match. The
    /// bots stand still while it runs (BotsIdle).
    /// </summary>
    public sealed partial class AutoPilot
    {
        private bool highlandTest;

        private IEnumerator TestTheHighland()
        {
            while (MatchDirector.Instance == null || !MatchDirector.Instance.IsSpawned || MatchDirector.Instance.Phase.Value != MatchPhase.Playing
                   || PlayerAvatar.Local == null || HighlandFacility.Instance == null)
                yield return null;
            MatchDirector match = MatchDirector.Instance;
            PlayerAvatar player = PlayerAvatar.Local;
            HighlandFacility facility = HighlandFacility.Instance;
            if (!player.IsServer)
            {
                Log("HIGHLAND test skipped: it runs on the host.");
                yield break;
            }
            BotsIdle = true;
            DrivesInput = true;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            foreach (InputDevice device in InputSystem.devices) InputSystem.DisableDevice(device);
            Keyboard keyboard = InputSystem.AddDevice<Keyboard>("HighlandTestKeyboard");
            keyboard.MakeCurrent();

            LevelLayout layout = LevelLayout.Instance;
            int total = 0;
            foreach (CargoItem cargo in CargoItem.All) total += cargo.Definition.value;
            Log($"HIGHLAND cargo={CargoItem.All.Count} total={total} road={facility.RoadHeight:0.00} void={facility.voidHeight:0.0}");
            Expect(CargoItem.All.Count == 20 && total == 500, $"a full room plays the team's full load (20 pieces, 500; got {CargoItem.All.Count}, {total})");
            Expect(layout.InTruckZone(layout.truckZone.position), "the delivery zone counts on the road");
            Expect(!layout.InTruckZone(layout.truckZone.position + Vector3.down * 6f), "under the road doesn't count");

            // The ladder, up and down, with a case in hand.
            CargoItem gold = CargoItem.All.Find(c => c.State.Value == CargoState.Ground && c.Definition.requiredCarriers == 1);
            Expect(gold != null && gold.ServerTryGrab(player), "can hold a case before climbing");
            yield return new WaitForSeconds(0.2f);
            yield return Traverse(AirportUse.LadderUp, facility.ladderLow, facility.ladderShaftLow);
            Shot("highland-ladder-top");
            Expect(gold != null && player.CarriedCargo == gold, "the case stays in hand up the ladder");
            Expect(player.transform.position.y > facility.RoadHeight - 0.3f, "the ladder comes out on the road");
            yield return Traverse(AirportUse.LadderDown, facility.ladderHigh, facility.ladderShaftHigh);
            Expect(gold != null && player.CarriedCargo == gold, "the case stays in hand down the ladder");
            if (gold != null && player.CarriedCargo == gold) gold.ServerRelease(player);
            yield return new WaitForSeconds(0.2f);

            // The zipline, down only.
            yield return Traverse(AirportUse.ZiplineDown, facility.ziplineMouth, facility.ziplineRoute[0]);
            Shot("highland-zipline-end");
            Expect(!player.KnockedOut.Value, "riding the zipline down is safe");
            Vector3 station = facility.ziplineRoute[facility.ziplineRoute.Length - 1];
            Vector3 back = facility.ziplineMouth - station;
            back.y = 0f;
            player.TeleportRpc(station, Quaternion.LookRotation(back));
            yield return new WaitForSeconds(0.2f);
            bool started = false;
            for (float until = Time.time + 1.2f; Time.time < until;)
            {
                SendKeys(keyboard, Key.W);
                yield return null;
                started |= player.IsTravellingAirport;
            }
            SendKeys(keyboard);
            Expect(!started && player.transform.position.y < station.y + 1.5f, "the zipline can't be ridden back up");

            // Over the edge: someone who drops into the canyon is out, and so is a case.
            CargoItem thrown = CargoItem.All.Find(c => c.State.Value == CargoState.Ground && c.Definition.requiredCarriers == 1);
            if (thrown != null)
            {
                Vector3 drop = new Vector3(facility.ziplineMouth.x + 3f, facility.voidHeight - 1f, (facility.ziplineMouth.z + station.z) * 0.5f);
                thrown.transform.position = drop;
                thrown.GetComponent<Rigidbody>().position = drop;
                for (float until = Time.time + 1.5f; Time.time < until && thrown.State.Value != CargoState.Lost;) yield return null;
                Expect(thrown.State.Value == CargoState.Lost, "a case that falls into the canyon is lost");
            }
            Vector3 overEdge = new Vector3(facility.ziplineMouth.x + 3f, facility.voidHeight + 6f, (facility.ziplineMouth.z + station.z) * 0.5f);
            player.TeleportRpc(overEdge, Quaternion.identity);
            for (float until = Time.time + 4f; Time.time < until && !player.KnockedOut.Value;) yield return null;
            Expect(player.KnockedOut.Value && player.Health.Value == 0, "falling into the canyon knocks you out");
            Shot("highland-fell");
            for (float until = Time.time + 6f; Time.time < until && player.KnockedOut.Value;) yield return null;
            Expect(!player.KnockedOut.Value && player.transform.position.y > facility.voidHeight + 5f, "and you come back on the road");

            HighlandMatch rules = HighlandMatch.Instance;
            Expect(rules != null && !rules.BridgeDown, "the rope bridge starts on its nails");

            // The gravel road: step on a segment and it gives way a moment later.
            if (rules != null && facility.collapseSegments.Length > 0)
            {
                int segment = facility.collapseSegments.Length / 2;
                Vector3 onIt = facility.segmentAreas[segment].center;
                if (Physics.Raycast(onIt + Vector3.up * 3f, Vector3.down, out RaycastHit top, 6f, GameLayers.LevelMask))
                {
                    onIt = top.point;
                    Log($"HIGHLAND gravel aim: hit {top.collider.name} (parent {top.collider.transform.parent?.name}) at {top.point:F2}");
                }
                while (player.IsKnockedDown || player.IsStaggered || player.KnockedOut.Value) yield return null;
                player.TeleportRpc(onIt + Vector3.up * 0.05f, player.transform.rotation);
                for (float until = Time.time + 0.6f; Time.time < until && !rules.SegmentCracking(segment);) yield return null;
                if (!rules.SegmentCracking(segment))
                {
                    Vector3 feet = player.transform.position;
                    bool hit = Physics.Raycast(feet + Vector3.up, Vector3.down, out RaycastHit under, 1.8f, GameLayers.LevelMask, QueryTriggerInteraction.Ignore);
                    Log($"HIGHLAND gravel debug: target={onIt:F2} feet={feet:F2} under={(hit ? under.collider.name + " y=" + under.point.y.ToString("F2") + " seg?" + under.collider.transform.IsChildOf(facility.collapseSegments[segment]) : "none")} " +
                        $"area={facility.segmentAreas[segment].center:F2}/{facility.segmentAreas[segment].extents:F2} found={facility.SegmentUnder(feet)} segPos={facility.collapseSegments[segment].position:F2} active={facility.collapseSegments[segment].gameObject.activeInHierarchy}");
                }
                Expect(rules.SegmentCracking(segment), $"standing on gravel segment {segment + 1} sets it cracking");
                Expect(!rules.SegmentDown(segment), "it doesn't go at once");
                for (float until = Time.time + 4f; Time.time < until && !rules.SegmentDown(segment);) yield return null;
                Expect(rules.SegmentDown(segment), "a moment later it gives way");
                for (float until = Time.time + 5f; Time.time < until && !player.KnockedOut.Value;) yield return null;
                Expect(player.KnockedOut.Value, "and whoever stood on it falls into the canyon");
                Shot("highland-gravel-down");
            }

            // The bots play the rest of the half; the next half starts with the road whole again.
            BotsIdle = false;
            DrivesInput = false;
            SendKeys(keyboard);
            while (match.Half.Value != 2 || match.Phase.Value != MatchPhase.Playing) yield return null;
            Expect(rules == null || (!rules.BridgeDown && rules.FallenSegments.Value == 0 && rules.CrackingSegments.Value == 0),
                "the bridge and the road are back for the second half");

            // The rope bridge, now the test player is an Interrupter: hammer both nails out and it drops.
            if (rules != null && player.Side == Side.Interrupter)
            {
                BotsIdle = true;
                DrivesInput = true;
                Mouse mouse = InputSystem.AddDevice<Mouse>("HighlandTestMouse");
                mouse.MakeCurrent();
                for (int nail = 0; nail < facility.bridgeNails.Length; nail++)
                {
                    Vector3 at = facility.bridgeNails[nail].position;
                    Vector3 toBridge = facility.bridgeHinge - at;
                    toBridge.y = 0f;
                    Vector3 stand = at - toBridge.normalized * 1.3f;
                    if (Physics.Raycast(stand + Vector3.up * 2f, Vector3.down, out RaycastHit ground, 5f, GameLayers.LevelMask)) stand = ground.point;
                    while (player.IsKnockedDown || player.IsStaggered || player.KnockedOut.Value) yield return null;
                    player.TeleportRpc(stand + Vector3.up * 0.03f, Quaternion.LookRotation(Vector3.ProjectOnPlane(at - stand, Vector3.up)));
                    yield return new WaitForSeconds(0.25f);
                    for (float until = Time.time + 6f; Time.time < until && !rules.NailOut(nail);)
                    {
                        SendMouse(mouse, Vector2.zero, true, false);
                        yield return null;
                    }
                    SendMouse(mouse, Vector2.zero, false, false);
                    Expect(rules.NailOut(nail), $"the hammer knocks nail {nail + 1} out ({(nail == 0 ? rules.NailHitsLeft.Value : rules.NailHitsRight.Value)} hits)");
                }
                Expect(rules.BridgeDown, "with both nails out the bridge drops");
                yield return new WaitForSeconds(2.5f);
                Shot("highland-bridge-down");
                BotsIdle = false;
                DrivesInput = false;
            }
            else Log("HIGHLAND bridge part skipped: the test player isn't an Interrupter in the second half");
            Log("HIGHLAND test done");

            IEnumerator Traverse(AirportUse use, Vector3 from, Vector3 toward)
            {
                while (player.IsKnockedDown || player.IsStaggered || player.KnockedOut.Value) yield return null;
                Vector3 facing = Vector3.ProjectOnPlane(toward - from, Vector3.up);
                player.TeleportRpc(from + Vector3.up * 0.03f, Quaternion.LookRotation(facing));
                yield return new WaitForSeconds(0.17f);
                for (float until = Time.time + 0.55f; Time.time < until && !player.IsTravellingAirport;)
                {
                    SendKeys(keyboard, Key.W);
                    yield return null;
                }
                SendKeys(keyboard);
                Expect(player.IsTravellingAirport, $"walking into it starts {use} without pressing anything");
                Vector3[] route = facility.Route(use);
                yield return new WaitForSeconds(facility.TravelSeconds(use, from) + 0.45f);
                Expect(Vector3.Distance(player.transform.position, route[route.Length - 1]) < 0.55f, $"{use} gets to the other end");
            }
        }
    }
}
