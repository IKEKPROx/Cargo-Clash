using System.Linq;
using CargoClash;
using UnityEngine;

[DisallowMultipleComponent, RequireComponent(typeof(LevelLayout))]
public sealed class MountainSmallCrewCargo : MonoBehaviour
{
    private void Awake()
    {
        var roster = SessionRoster.Instance;
        if (roster != null) SetForRoster(GetComponent<LevelLayout>(), roster.CountTeam(Team.Orange), roster.CountTeam(Team.Blue));
    }

    public static void SetForRoster(LevelLayout layout, int orange, int blue)
    {
        // Both halves use the same reachable score pool when one of the two teams has only one carrier.
        if (orange + blue != 3 || Mathf.Min(orange, blue) != 1)
        {
            layout.kindSpots = System.Array.Empty<KindSpots>();
            return;
        }
        layout.kindSpots = new[]
        {
            new KindSpots { kind = CargoKind.Tobacco, spots = layout.smallSpots.Where((_, i) => i % 2 == 0).ToArray() },
            new KindSpots { kind = CargoKind.Cash, spots = layout.smallSpots.Where((_, i) => i % 2 == 1).ToArray() },
            new KindSpots { kind = CargoKind.Gold, spots = layout.mediumSpots }
        };
    }
}
