using System;
using System.Collections.Generic;
using System.Linq;
using CargoClash;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>
/// The highland level: the team's 山地 V73 (独立建模/山地_v73_场景精修, its 打开说明_美术精修与接入.md). Their match package
/// (CargoClash_MountainV73_游戏接入.unitypackage) is imported as it is into Assets/CargoClash_MountainV73 and
/// Assets/CargoClash_MountainV73_Match; its MountainV73_Match prefab (unpacked into the scene) already carries the LevelLayout (20 cargo spots, three
/// starts a side, the delivery zone and the bed), the colliders on the Level layer and the truck's boxes. This builds the
/// playable scene around one instance of it, on this branch's match setup: camera, HUD, helicopter, the ladder and the
/// zipline (HighlandFacility), the bots' map and links, the minimap and the level card.
///
/// The rope bridge (hammer its two nails out and it drops) and the gravel road (each segment gives way a moment after
/// someone steps on it) are in HighlandMatch, on the director's network object; this hands HighlandFacility their parts.
///
/// Run on its own with Tools > Cargo Clash > Build Highland Level (-executeMethod CargoClashBuilder.BuildHighlandLevel),
/// which touches nothing but the highland, the level list and Build Settings. Then Apply Crew Appearance and Apply Menu
/// Pages, as for the other levels. When the team sends a new package, import it over the old one (same GUIDs) and run
/// this again.
/// </summary>
public static partial class CargoClashBuilder
{
    public const string HighlandSceneName = "LevelHighland";
    private const string HighlandScenePath = SceneDir + "/" + HighlandSceneName + ".unity";
    private const string HighlandPrefab = "Assets/CargoClash_MountainV73_Match/MountainV73_Match.prefab";
    private const string HighlandMapPath = TextureDir + "/Highland_Map.png";
    private const string HighlandCardName = "Card_Highland";
    // Hanging from the zipline's trolley, the feet are this far under the cable: its bar hangs 0.77 m under the cable,
    // and the raised fists are about 2 m over the feet.
    private const float HighlandHang = 2.8f;

    [MenuItem("Tools/Cargo Clash/Build Highland Level")]
    public static void BuildHighlandLevel()
    {
        modelMaterials = null;
        AddHighlandRulesToDirector();
        BuildHighlandScene();
        GameConfig config = LoadOrCreate<GameConfig>(ResourcesDir + "/GameConfig.asset");
        config.levels = BuildLevelList();
        EditorUtility.SetDirty(config);
        AssetDatabase.SaveAssets();
        UpdateBuildScenes(config);
        // The camera rig and the helicopter remake the model materials with their first finishes; put the refined ones back.
        CargoClashVisualRefinement.ApplyMaterialFinishes();
        Debug.Log("[Builder] Highland level built. Run Apply Crew Appearance and Apply Menu Pages next.");
    }

    /// <summary>The director's network object carries each level's rules; the highland's join the river's and the airport's.</summary>
    private static void AddHighlandRulesToDirector()
    {
        string path = PrefabDir + "/MatchDirector.prefab";
        GameObject director = PrefabUtility.LoadPrefabContents(path);
        if (director.GetComponent<HighlandMatch>() == null) director.AddComponent<HighlandMatch>();
        PrefabUtility.SaveAsPrefabAsset(director, path);
        PrefabUtility.UnloadPrefabContents(director);
    }

    private static void BuildHighlandScene()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(HighlandPrefab);
        if (prefab == null) throw new InvalidOperationException("[Builder] Highland: import CargoClash_MountainV73_游戏接入.unitypackage first.");
        PlayerSettings.bakeCollisionMeshes = true;

        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        AddHighlandLight();
        BuildPlayerCamera();

        Transform root = Group("Highland", null);
        GameObject level = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root);
        // Unpacked: the builder moves spots and the truck's bed, and a new team package means building this scene again.
        PrefabUtility.UnpackPrefabInstance(level, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        level.name = "Mountain V73";
        Physics.SyncTransforms();
        Transform Mark(string name) => level.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name)
            ?? throw new InvalidOperationException("[Builder] Highland: the model has no " + name);
        LevelLayout layout = level.GetComponent<LevelLayout>();

        HighlandFacility facility = new GameObject("Highland Rules").AddComponent<HighlandFacility>();
        facility.transform.SetParent(root, false);
        WireHighlandLadder(facility, Mark("Anchor_Ladder_Bottom").position, Mark("Anchor_Ladder_Top").position);
        WireHighlandZipline(facility, Mark("Anchor_Zipline_Start").position, Mark("Anchor_Zipline_End").position,
            Mark("Interact_Zipline_Cable").GetComponent<MeshFilter>());
        facility.ziplineHandle = Mark("Interact_Zipline_Handle");
        // The trolley's origin is its wheel on the cable, straight over the rider's feet.
        facility.ziplineHandleOffset = Vector3.up * HighlandHang;
        MeasureZiplineGrips(facility, Mark("Anchor_Zipline_Start").position, Mark("Anchor_Zipline_End").position);
        WireHighlandBridge(facility, Mark);
        WireHighlandGravel(facility, level);
        // The platforms' rock bodies reach far down, but nobody stands lower than the lowest spot (the bottom island) or
        // the far end of the gravel road; well under that there is only the canyon.
        float lowest = layout.smallSpots.Concat(layout.mediumSpots).Concat(layout.largeSpots).Min(spot => spot.position.y);
        foreach (Collider gravel in level.GetComponentsInChildren<Collider>(true).Where(c => c.name.StartsWith("CollisionSource_Gravel_", StringComparison.Ordinal)))
            lowest = Mathf.Min(lowest, gravel.bounds.max.y);
        facility.voidHeight = lowest - 8f;
        Debug.Log($"[Builder] Highland: lowest footing {lowest:0.0}, the canyon takes anyone below {facility.voidHeight:0.0}.");

        FitHighlandSpots(layout);
        BakeHighlandNavMesh();
        ReachHighlandSpots(layout);
        AddHighlandLinks(root, facility);
        CheckHighlandLayout(layout, facility);

        Transform bed = HighlandBedPivot(Mark("Wreck_CargoBed"), layout);
        BuildExtraction(bed);
        SetHighlandHelicopterPath(bed);
        miniMapSize = new Vector2(300f, Mathf.Round(300f * layout.mapArea.height / layout.mapArea.width));
        BuildHud();
        miniMapSize = DefaultMiniMapSize;
        GameObject events = new GameObject("EventSystem", typeof(UnityEngine.EventSystems.EventSystem), typeof(UnityEngine.EventSystems.StandaloneInputModule));
        events.transform.SetAsLastSibling();
        EditorSceneManager.SaveScene(scene, HighlandScenePath);

        layout.mapPicture = RenderHighlandMap(layout.mapArea);
        EditorUtility.SetDirty(layout);
        RenderHighlandCard(layout);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, HighlandScenePath);
    }

    /// <summary>The team's own light for this map (MountainV73Preview): a warm sun over the canyon and a blue-grey haze.</summary>
    private static void AddHighlandLight()
    {
        AddDaylight();
        Light sun = Object.FindAnyObjectByType<Light>();
        // Their sun shines from Blender (-52, -74, 98) toward the middle; Blender's x is mirrored and its y is Unity's z.
        sun.transform.rotation = Quaternion.LookRotation(new Vector3(-52f, -98f, 74f).normalized, Vector3.up);
        sun.intensity = 1.35f;
        sun.color = new Color(1f, 0.96f, 0.90f);
        sun.shadowStrength = 0.75f;
        RenderSettings.ambientLight = new Color(0.65f, 0.70f, 0.75f);
        RenderSettings.skybox = SkyMaterial();
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogDensity = 0.0027f;
        RenderSettings.fogColor = new Color(0.64f, 0.73f, 0.78f);
    }

    // ---- The ladder and the zipline ----

    /// <summary>
    /// The ladder stands under the road's edge. Which way is off it at the top is measured (the side with the road's
    /// landing a step away); people climb facing that way, so they stand at its foot on the other side.
    /// </summary>
    private static void WireHighlandLadder(HighlandFacility facility, Vector3 bottom, Vector3 top)
    {
        Vector3 Off(Vector3 anchor)
        {
            Vector3 sum = Vector3.zero;
            for (int i = 0; i < 24; i++)
            {
                Vector3 direction = Quaternion.Euler(0f, i * 15f, 0f) * Vector3.forward;
                if (FloorNear(anchor + direction * 0.9f, anchor.y, out _) && FloorNear(anchor + direction * 1.5f, anchor.y, out _))
                    sum += direction;
            }
            if (sum.sqrMagnitude < 0.01f) throw new InvalidOperationException($"[Builder] Highland: no ground beside the ladder at {anchor}");
            return new Vector3(sum.x, 0f, sum.z).normalized;
        }
        Vector3 offHigh = Off(top);
        Vector3 offLow = -offHigh;
        if (!FloorNear(bottom + offLow * 0.95f, bottom.y, out float lowFloor))
            throw new InvalidOperationException($"[Builder] Highland: no ground to stand on at the ladder's foot {bottom + offLow * 0.95f}");
        FloorNear(top + offHigh * 0.95f, top.y, out float highFloor);
        Vector3 shaft = bottom + offLow * 0.35f;
        facility.ladderLow = new Vector3(bottom.x, lowFloor, bottom.z) + offLow * 0.95f;
        facility.ladderShaftLow = new Vector3(shaft.x, lowFloor + 0.05f, shaft.z);
        facility.ladderShaftHigh = new Vector3(shaft.x, highFloor + 0.08f, shaft.z);
        facility.ladderHigh = new Vector3(top.x, highFloor, top.z) + offHigh * 0.95f;
        Debug.Log($"[Builder] Highland ladder: foot {facility.ladderLow:F2} (off {offLow:F2}), top {facility.ladderHigh:F2} (off {offHigh:F2}), " +
                  $"climb {highFloor - lowFloor:0.0} m");
    }

    /// <summary>
    /// The zipline's route is the cable itself: its mesh sampled along its length, with the feet hanging under it, never
    /// below the ground. It starts on the deck by the road and ends standing on the lower station.
    /// </summary>
    /// <summary>
    /// The trolley's two wooden grips hang at the ends of its bar, below everything else on it: one each side of the
    /// cable. Their middles, from the trolley's origin, are where a third-person rider's hands go
    /// (<see cref="CharacterVisual"/>'s zipline hang).
    /// </summary>
    private static void MeasureZiplineGrips(HighlandFacility facility, Vector3 start, Vector3 end)
    {
        Transform trolley = facility.ziplineHandle;
        Vector3 side = Vector3.Cross(Vector3.up, Vector3.ProjectOnPlane(end - start, Vector3.up).normalized);
        List<Vector3> points = new List<Vector3>();
        foreach (MeshFilter part in trolley.GetComponentsInChildren<MeshFilter>(true))
            if (part.sharedMesh != null)
                points.AddRange(part.sharedMesh.vertices.Select(v => part.transform.TransformPoint(v)));
        if (points.Count == 0) throw new InvalidOperationException("[Builder] Highland: the zipline trolley has no mesh.");
        float bottom = points.Min(p => p.y);
        Vector3 Grip(float sign)
        {
            // The grips are round bars under 10 cm thick, so what's within 12 cm of the bottom on one side is that grip.
            Vector3[] grip = points.Where(p => p.y < bottom + 0.12f && Vector3.Dot(p - trolley.position, side) * sign > 0.05f).ToArray();
            if (grip.Length == 0) throw new InvalidOperationException("[Builder] Highland: the zipline trolley has no grip on one side.");
            Bounds box = new Bounds(grip[0], Vector3.zero);
            foreach (Vector3 p in grip) box.Encapsulate(p);
            return box.center - trolley.position;
        }
        facility.ziplineGrips = new[] { Grip(-1f), Grip(1f) };
        Debug.Log($"[Builder] Highland zipline grips: {facility.ziplineGrips[0]:F2} and {facility.ziplineGrips[1]:F2} from the trolley's origin, " +
                  $"{Vector3.Distance(facility.ziplineGrips[0], facility.ziplineGrips[1]):F2} m apart, {HighlandHang + facility.ziplineGrips[0].y:F2} m over the rider's feet.");
    }

    private static void WireHighlandZipline(HighlandFacility facility, Vector3 start, Vector3 end, MeshFilter cable)
    {
        Vector3 flat = new Vector3(end.x - start.x, 0f, end.z - start.z);
        float length = flat.magnitude;
        Vector3 along = flat / length;
        const int bins = 24;
        float[] heights = new float[bins + 1];
        int[] counts = new int[bins + 1];
        Matrix4x4 toWorld = cable.transform.localToWorldMatrix;
        foreach (Vector3 vertex in cable.sharedMesh.vertices)
        {
            Vector3 point = toWorld.MultiplyPoint3x4(vertex);
            int bin = Mathf.Clamp(Mathf.RoundToInt(Vector3.Dot(point - start, along) / length * bins), 0, bins);
            heights[bin] += point.y;
            counts[bin]++;
        }

        List<Vector3> route = new List<Vector3>();
        for (int i = 1; i <= bins; i++)
        {
            if (counts[i] == 0) continue;
            Vector3 onCable = start + along * (length * i / bins);
            onCable.y = heights[i] / counts[i];
            Vector3 feet = onCable - Vector3.up * HighlandHang;
            if (Physics.Raycast(onCable, Vector3.down, out RaycastHit ground, HighlandHang + 0.5f, 1 << GameLayers.Level, QueryTriggerInteraction.Ignore))
                feet.y = Mathf.Max(feet.y, ground.point.y + 0.04f);
            route.Add(feet);
        }
        // Off the trolley at the lower station: the first ground under the cable's end or a little on along it.
        RaycastHit landing = default;
        bool landed = false;
        for (float on = 0f; on <= 3f && !landed; on += 0.25f)
            landed = Physics.Raycast(end + along * on + Vector3.up * 0.2f, Vector3.down, out landing, 6f, 1 << GameLayers.Level, QueryTriggerInteraction.Ignore)
                     && landing.normal.y > 0.7f;
        if (!landed) throw new InvalidOperationException("[Builder] Highland: no ground under the zipline's end");
        route.Add(landing.point + Vector3.up * 0.03f);

        if (!Physics.Raycast(start - along * 1.0f + Vector3.up * 0.5f, Vector3.down, out RaycastHit deck, 6f, 1 << GameLayers.Level, QueryTriggerInteraction.Ignore))
            throw new InvalidOperationException("[Builder] Highland: no deck behind the zipline's start");
        facility.ziplineMouth = deck.point;
        Vector3 first = start + along * 0.3f - Vector3.up * HighlandHang;
        first.y = Mathf.Max(first.y, deck.point.y + 0.05f);
        route.Insert(0, first);
        facility.ziplineRoute = route.ToArray();
        float travelled = 0f;
        for (int i = 1; i < route.Count; i++) travelled += Vector3.Distance(route[i - 1], route[i]);
        Debug.Log($"[Builder] Highland zipline: mouth {facility.ziplineMouth:F2}, {route.Count} points, {travelled:0.0} m, " +
                  $"drop {facility.ziplineMouth.y - landing.point.y:0.0} m, ends {landing.point:F2}");
    }

    /// <summary>
    /// The rope bridge: two nails at its upper end (on the middle island), and its planks with their collider and its
    /// ropes, which swing down round the far end on the bottom island once both nails are out.
    /// </summary>
    private static void WireHighlandBridge(HighlandFacility facility, Func<string, Transform> mark)
    {
        Transform nails = mark("Interact_WoodBridge_Nails");
        Transform left = mark("Anchor_WoodBridge_Nail_L");
        Transform right = mark("Anchor_WoodBridge_Nail_R");
        // One nail mesh holds both; give each its own object to hide, cut from the nail mesh by side.
        facility.bridgeNails = new[] { SplitNail(nails, left, right, "Nail L"), SplitNail(nails, right, left, "Nail R") };
        nails.GetComponent<MeshRenderer>().enabled = false;

        Transform planks = mark("Interact_WoodBridge_Planks");
        Transform ropes = mark("Interact_WoodBridge_Ropes");
        facility.bridgeParts = new[] { planks, ropes };
        // The deck as a hole in the bots' map while the bridge hangs down (off until then).
        Bounds deckBounds = planks.GetComponent<Renderer>().bounds;
        facility.bridgeBlock = Carver("Bridge Gone", deckBounds, facility.transform);
        Vector3 upper = (left.position + right.position) * 0.5f;
        // The far end, where it stays tied on: the deck's vertices furthest from the nails, at their own height.
        Mesh deckMesh = planks.GetComponent<MeshFilter>().sharedMesh;
        Vector3[] deckPoints = deckMesh.vertices.Select(v => planks.TransformPoint(v)).ToArray();
        Vector3 flatUpper = new Vector3(upper.x, 0f, upper.z);
        float farthest = deckPoints.Max(p => Vector3.Distance(new Vector3(p.x, 0f, p.z), flatUpper));
        Vector3[] farEnd = deckPoints.Where(p => Vector3.Distance(new Vector3(p.x, 0f, p.z), flatUpper) > farthest - 1.2f).ToArray();
        Vector3 far = farEnd.Aggregate(Vector3.zero, (sum, p) => sum + p) / farEnd.Length;
        far.y = farEnd.Max(p => p.y);
        Vector3 along = new Vector3(far.x - upper.x, 0f, far.z - upper.z).normalized;
        facility.bridgeHinge = far;
        // Turning about this axis by a positive angle swings the near end down.
        facility.bridgeHingeAxis = Vector3.Cross(Vector3.up, along).normalized;
        Vector3 probe = Quaternion.AngleAxis(30f, facility.bridgeHingeAxis) * (upper - far);
        if (probe.y > (upper - far).y) facility.bridgeHingeAxis = -facility.bridgeHingeAxis;
        Debug.Log($"[Builder] Highland bridge: nails {left.position:F1} / {right.position:F1}, hinge {facility.bridgeHinge:F1}, " +
                  $"length {Vector3.Distance(new Vector3(upper.x, 0, upper.z), new Vector3(far.x, 0, far.z)):0.0} m");
    }

    /// <summary>
    /// A copy of the nail mesh with only this nail's half: every triangle goes to whichever anchor is nearer, measured
    /// across the ground in the world (the model's own axes are Blender's, with its z up).
    /// </summary>
    private static Transform SplitNail(Transform nails, Transform anchor, Transform other, string name)
    {
        MeshFilter source = nails.GetComponent<MeshFilter>();
        Mesh mesh = source.sharedMesh;
        Vector3[] vertices = mesh.vertices;
        List<int> kept = new List<int>();
        int[] triangles = mesh.triangles;
        Vector2 mine = new Vector2(anchor.position.x, anchor.position.z);
        Vector2 theirs = new Vector2(other.position.x, other.position.z);
        for (int i = 0; i < triangles.Length; i += 3)
        {
            Vector3 centre = nails.TransformPoint((vertices[triangles[i]] + vertices[triangles[i + 1]] + vertices[triangles[i + 2]]) / 3f);
            Vector2 flat = new Vector2(centre.x, centre.z);
            if ((flat - mine).sqrMagnitude <= (flat - theirs).sqrMagnitude) kept.AddRange(new[] { triangles[i], triangles[i + 1], triangles[i + 2] });
        }
        Debug.Log($"[Builder] Highland {name}: {kept.Count / 3} of {triangles.Length / 3} nail triangles.");
        Mesh part = Object.Instantiate(mesh);
        part.name = "Highland_" + name.Replace(" ", "");
        part.subMeshCount = 1;
        part.SetTriangles(kept, 0);
        string path = SceneDir + "/" + part.name + ".asset";
        AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(part, path);
        GameObject piece = new GameObject(name);
        piece.transform.SetParent(nails, false);
        piece.AddComponent<MeshFilter>().sharedMesh = part;
        piece.AddComponent<MeshRenderer>().sharedMaterials = nails.GetComponent<MeshRenderer>().sharedMaterials;
        piece.layer = nails.gameObject.layer;
        GameObject marker = new GameObject(name + " Point");
        marker.transform.SetParent(piece.transform, false);
        marker.transform.position = anchor.position;
        if (kept.Count == 0) Debug.LogError($"[Builder] Highland: no nail triangles near {anchor.name}");
        // HighlandFacility aims at the nail itself, which is the anchor, so the piece's own origin goes there.
        piece.transform.position = anchor.position;
        part.vertices = Array.ConvertAll(part.vertices, v => v - piece.transform.localPosition);
        part.RecalculateBounds();
        EditorUtility.SetDirty(part);
        marker.transform.localPosition = Vector3.zero;
        return piece.transform;
    }

    /// <summary>
    /// The gravel road's twelve segments, each with its own colliders. Each one's footprint from above is its colliders'
    /// bounds, to tell who's standing on it.
    /// </summary>
    private static void WireHighlandGravel(HighlandFacility facility, GameObject level)
    {
        Transform[] segments = level.GetComponentsInChildren<Transform>(true)
            .Where(t => t.name.StartsWith("Interact_CollapseRoad_Seg", StringComparison.Ordinal)).OrderBy(t => t.name).ToArray();
        facility.collapseSegments = segments;
        facility.segmentAreas = segments.Select(segment =>
        {
            Collider[] colliders = segment.GetComponentsInChildren<Collider>(true);
            Bounds area = colliders[0].bounds;
            foreach (Collider collider in colliders) area.Encapsulate(collider.bounds);
            return area;
        }).ToArray();
        facility.segmentBlocks = facility.segmentAreas.Select((area, i) => Carver($"Gravel {i + 1} Gone", area, facility.transform)).ToArray();
        Debug.Log($"[Builder] Highland gravel road: {segments.Length} segments.");
    }

    /// <summary>A box that carves its footprint out of the bots' map while it's switched on; off to start with.</summary>
    private static NavMeshObstacle Carver(string name, Bounds area, Transform parent)
    {
        GameObject block = new GameObject(name);
        block.transform.SetParent(parent, false);
        block.transform.position = area.center;
        NavMeshObstacle obstacle = block.AddComponent<NavMeshObstacle>();
        obstacle.shape = NavMeshObstacleShape.Box;
        obstacle.size = new Vector3(area.size.x, Mathf.Max(area.size.y, 2f), area.size.z);
        obstacle.carving = true;
        obstacle.carveOnlyStationary = false;
        obstacle.enabled = false;
        return obstacle;
    }

    /// <summary>Ground at about this height a little above or below the point.</summary>
    private static bool FloorNear(Vector3 point, float height, out float floor)
    {
        floor = height;
        if (!Physics.Raycast(new Vector3(point.x, height + 1.2f, point.z), Vector3.down, out RaycastHit hit, 2.4f,
                1 << GameLayers.Level, QueryTriggerInteraction.Ignore) || hit.normal.y < 0.7f || Mathf.Abs(hit.point.y - height) > 0.6f)
            return false;
        floor = hit.point.y;
        return true;
    }

    // ---- Cargo spots ----

    /// <summary>
    /// The team's spots hold each case's middle a hair above the ground, sized for the game's cases. A spot where the
    /// largest case of its size would cut into the scenery (the gravel ramp's side beside the west terrace) gets knocked
    /// out of it at the start and drops through the ledge, so it moves to the nearest clear place on the same ground.
    /// </summary>
    private static void FitHighlandSpots(LevelLayout layout)
    {
        GameConfig config = LoadOrCreate<GameConfig>(ResourcesDir + "/GameConfig.asset");
        Vector3 Largest(CargoSize size)
        {
            Vector3 most = Vector3.zero;
            foreach (CargoDefinition definition in config.cargo.Where(d => d.size == size))
                most = Vector3.Max(most, definition.prefab.GetComponent<CargoItem>().HalfExtents);
            return most;
        }
        Physics.SyncTransforms();
        int moved = 0;
        foreach ((CargoSize size, Transform[] spots) in new[] { (CargoSize.Small, layout.smallSpots), (CargoSize.Medium, layout.mediumSpots), (CargoSize.Large, layout.largeSpots) })
        {
            Vector3 half = Largest(size);
            foreach (Transform spot in spots)
            {
                if (Clear(spot.position, spot.rotation)) continue;
                float floor = spot.position.y - half.y;
                Vector3 found = default;
                bool fixedUp = false;
                for (float radius = 0.25f; radius <= 2.5f && !fixedUp; radius += 0.25f)
                    for (int i = 0; i < 16 && !fixedUp; i++)
                    {
                        Vector3 candidate = spot.position + Quaternion.Euler(0f, i * 22.5f, 0f) * Vector3.forward * radius;
                        if (!Physics.Raycast(candidate + Vector3.up, Vector3.down, out RaycastHit ground, 1.6f, 1 << GameLayers.Level, QueryTriggerInteraction.Ignore)
                            || ground.normal.y < 0.85f || Mathf.Abs(ground.point.y - floor) > 0.3f) continue;
                        candidate.y = ground.point.y + half.y + 0.01f;
                        if (!Clear(candidate, spot.rotation)) continue;
                        found = candidate;
                        fixedUp = true;
                    }
                if (!fixedUp)
                {
                    Debug.LogError($"[Builder] Highland: {spot.name} cuts into the scenery and there's no clear ground near it.");
                    continue;
                }
                Debug.Log($"[Builder] Highland: {spot.name} cut into the scenery; moved {Vector3.Distance(spot.position, found):0.00} m to {found:F2}.");
                spot.position = found;
                moved++;
            }

            bool Clear(Vector3 centre, Quaternion turn) =>
                !Physics.CheckBox(centre + Vector3.up * 0.04f, half * 0.97f, turn, 1 << GameLayers.Level, QueryTriggerInteraction.Ignore);
        }
        Debug.Log($"[Builder] Highland: {moved} cargo spots moved clear of the scenery.");
    }

    /// <summary>
    /// After the bots' map is baked: a spot the map has cut off from the truck (Spawn_Small_10, tucked between the gravel
    /// ramp's foot and rocks on the west terrace) moves to the nearest flat place a bot can carry it home from.
    /// </summary>
    private static void ReachHighlandSpots(LevelLayout layout)
    {
        NavMeshHit truck = default;
        bool found = false;
        for (float x = -1f; x <= 1f && !found; x += 0.25f)
            for (float z = -1f; z <= 1f && !found; z += 0.25f)
            {
                Vector3 probe = layout.truckZone.TransformPoint(new Vector3(x * layout.truckZoneHalfSize.x, 0f, z * layout.truckZoneHalfSize.y));
                found = NavMesh.SamplePosition(probe, out truck, 0.6f, NavMesh.AllAreas) && layout.InTruckZone(truck.position);
            }
        if (!found) return;
        NavMeshPath path = new NavMeshPath();
        bool Reaches(Vector3 point) => NavMesh.SamplePosition(point, out NavMeshHit at, 0.8f, NavMesh.AllAreas)
            && Mathf.Abs(at.position.y - point.y) < 0.6f
            && NavMesh.CalculatePath(at.position, truck.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete;

        foreach (Transform spot in layout.smallSpots.Concat(layout.mediumSpots).Concat(layout.largeSpots))
        {
            if (Reaches(spot.position)) continue;
            float floor = spot.position.y;
            Vector3 best = default;
            bool moved = false;
            for (float radius = 0.5f; radius <= 6f && !moved; radius += 0.5f)
                for (int i = 0; i < 24 && !moved; i++)
                {
                    Vector3 candidate = spot.position + Quaternion.Euler(0f, i * 15f, 0f) * Vector3.forward * radius;
                    if (!Physics.Raycast(candidate + Vector3.up, Vector3.down, out RaycastHit ground, 1.6f, 1 << GameLayers.Level, QueryTriggerInteraction.Ignore)
                        || ground.normal.y < 0.9f || Mathf.Abs(ground.point.y - (floor - 0.12f)) > 0.35f) continue;
                    candidate.y = spot.position.y + (ground.point.y - (floor - 0.12f));
                    if (Physics.CheckBox(candidate + Vector3.up * 0.04f, new Vector3(0.45f, 0.13f, 0.27f), spot.rotation, 1 << GameLayers.Level, QueryTriggerInteraction.Ignore)) continue;
                    if (!Reaches(candidate)) continue;
                    best = candidate;
                    moved = true;
                }
            if (!moved)
            {
                Debug.LogError($"[Builder] Highland: {spot.name} is cut off from the truck and nothing near it isn't.");
                continue;
            }
            Debug.Log($"[Builder] Highland: {spot.name} was cut off from the truck; moved {Vector3.Distance(spot.position, best):0.0} m to {best:F2}.");
            spot.position = best;
        }
    }

    // ---- The bots' map ----

    private static void BakeHighlandNavMesh()
    {
        Physics.SyncTransforms();
        GameObject navigation = new GameObject("Navigation");
        NavMeshSurface surface = navigation.AddComponent<NavMeshSurface>();
        surface.collectObjects = CollectObjects.All;
        surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
        surface.layerMask = 1 << GameLayers.Level;
        surface.BuildNavMesh();
        string navPath = SceneDir + "/" + HighlandSceneName + "_NavMesh.asset";
        AssetDatabase.DeleteAsset(navPath);
        AssetDatabase.CreateAsset(surface.navMeshData, navPath);
    }

    /// <summary>The ladder (both ways) and the zipline (down only), costed about as long as they take, like the airport's.</summary>
    private static void AddHighlandLinks(Transform root, HighlandFacility facility)
    {
        GameConfig config = LoadOrCreate<GameConfig>(ResourcesDir + "/GameConfig.asset");
        float ladder = Vector3.Distance(facility.ladderLow, facility.ladderShaftLow) + Vector3.Distance(facility.ladderShaftLow, facility.ladderShaftHigh)
            + Vector3.Distance(facility.ladderShaftHigh, facility.ladderHigh);
        float zipline = Vector3.Distance(facility.ziplineMouth, facility.ziplineRoute[0]);
        for (int i = 1; i < facility.ziplineRoute.Length; i++) zipline += Vector3.Distance(facility.ziplineRoute[i - 1], facility.ziplineRoute[i]);

        Transform links = Group("Bot Links", root);
        AddLink("Ladder", facility.ladderLow, facility.ladderHigh, true, ladder / config.highlandLadderSpeed);
        AddLink("Zipline", facility.ziplineMouth, facility.ziplineRoute[facility.ziplineRoute.Length - 1], false, zipline / config.highlandZiplineSpeed);

        void AddLink(string name, Vector3 from, Vector3 to, bool bothWays, float seconds)
        {
            if (NavMesh.SamplePosition(from, out NavMeshHit onFrom, 1.2f, NavMesh.AllAreas)) from = onFrom.position;
            else Debug.LogError($"[Builder] Highland: the {name} start {from} isn't on the bots' map.");
            if (NavMesh.SamplePosition(to, out NavMeshHit onTo, 1.2f, NavMesh.AllAreas)) to = onTo.position;
            else Debug.LogError($"[Builder] Highland: the {name} end {to} isn't on the bots' map.");
            NavMeshLink link = new GameObject(name + " Link").AddComponent<NavMeshLink>();
            link.transform.SetParent(links, true);
            link.startPoint = from;
            link.endPoint = to;
            link.width = 0f;
            link.area = AirportFacility.TraversalArea;
            link.bidirectional = bothWays;
            link.autoUpdate = false;
            link.costModifier = Mathf.Max(1f, seconds * 5.5f / Vector3.Distance(from, to));
        }
    }

    /// <summary>
    /// Every start and cargo spot can walk to the truck on the bots' map, and the two crates for two can get there without
    /// the ladder or the zipline. Problems are logged as errors, so a build run shows them.
    /// </summary>
    private static void CheckHighlandLayout(LevelLayout layout, HighlandFacility facility)
    {
        List<string> problems = new List<string>();
        // Somewhere on the road inside the delivery zone, not on the truck's roof.
        NavMeshHit truck = default;
        bool onRoad = false;
        for (float x = -1f; x <= 1f && !onRoad; x += 0.25f)
            for (float z = -1f; z <= 1f && !onRoad; z += 0.25f)
            {
                Vector3 probe = layout.truckZone.TransformPoint(new Vector3(x * layout.truckZoneHalfSize.x, 0f, z * layout.truckZoneHalfSize.y));
                onRoad = NavMesh.SamplePosition(probe, out truck, 0.6f, NavMesh.AllAreas) && Mathf.Abs(truck.position.y - layout.truckZone.position.y) < 0.6f
                         && layout.InTruckZone(truck.position);
            }
        if (!onRoad)
        {
            Debug.LogError("[Builder] Highland: no part of the delivery zone is on the bots' map.");
            return;
        }
        Debug.Log($"[Builder] Highland: the bots deliver at {truck.position:F1}.");
        int walkOnly = NavMesh.AllAreas & ~(1 << AirportFacility.TraversalArea);
        NavMeshPath path = new NavMeshPath();
        float longest = 0f;
        string longestName = "";
        foreach (Transform spot in layout.collectorSpawns.Concat(layout.interrupterSpawns).Concat(layout.smallSpots)
                     .Concat(layout.mediumSpots).Concat(layout.largeSpots))
        {
            bool large = layout.largeSpots.Contains(spot);
            if (!NavMesh.SamplePosition(spot.position, out NavMeshHit from, 2f, NavMesh.AllAreas))
            {
                problems.Add(spot.name + " is off the bots' map");
                continue;
            }
            if (!NavMesh.CalculatePath(from.position, truck.position, large ? walkOnly : NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete)
            {
                problems.Add(spot.name + (large ? " can't be carried to the truck without the ladder" : " can't reach the truck"));
                continue;
            }
            float length = PathLength(path);
            if (length > longest) { longest = length; longestName = spot.name; }
        }
        // The zipline really saves the way down, and the ladder the way up.
        NavMesh.SamplePosition(facility.ziplineMouth, out NavMeshHit mouth, 2f, NavMesh.AllAreas);
        NavMesh.SamplePosition(facility.ziplineRoute[facility.ziplineRoute.Length - 1], out NavMeshHit station, 2f, NavMesh.AllAreas);
        float withLine = NavMesh.CalculatePath(mouth.position, station.position, NavMesh.AllAreas, path) ? PathLength(path) : -1f;
        float without = NavMesh.CalculatePath(mouth.position, station.position, walkOnly, path) && path.status == NavMeshPathStatus.PathComplete ? PathLength(path) : -1f;
        Debug.Log($"[Builder] Highland checks: longest walk to the truck {longest:0} m ({longestName}); road to the zipline's lower station " +
                  $"{withLine:0} m by zipline, {without:0} m on foot.");
        if (problems.Count == 0) Debug.Log("[Builder] Highland layout: every start and spot reaches the truck.");
        else Debug.LogError("[Builder] Highland layout: " + string.Join("; ", problems));
    }

    // ---- The helicopter ----

    /// <summary>
    /// The team's bed comes out of Blender turned on its side (its own up points along the road), and the helicopter lifts
    /// a bed by its own up. Like the river's, it goes inside an upright pivot on the bed's floor, facing the way its lifting
    /// eyes run, and the helicopter lifts the pivot. The match's bed point (MatchBedOrigin, a child of the bed) rides along.
    /// </summary>
    private static Transform HighlandBedPivot(Transform bed, LevelLayout layout)
    {
        Transform Eye(string corner) => bed.Find("Wreck_LiftAnchor_" + corner);
        Vector3 front = (Eye("FL").position + Eye("FR").position - Eye("RL").position - Eye("RR").position) * 0.5f;
        front.y = 0f;
        Renderer body = bed.GetComponent<Renderer>();
        Vector3 floor = new Vector3(bed.position.x, body != null ? body.bounds.min.y + 0.22f : bed.position.y, bed.position.z);
        Transform pivot = Group("BedPivot", bed.parent);
        pivot.SetPositionAndRotation(floor, Quaternion.LookRotation(-front.normalized, Vector3.up));
        bed.SetParent(pivot, true);
        Debug.Log($"[Builder] Highland bed pivot at {pivot.position:F2}, facing {pivot.forward:F2}; bed point {(layout.bedOrigin != null ? layout.bedOrigin.position.ToString("F2") : "none")}");
        return pivot;
    }

    /// <summary>
    /// The helicopter comes in from the far side of the canyon, lifts the bed off the road and leaves back over the
    /// canyon, watched from out over the drop.
    /// </summary>
    private static void SetHighlandHelicopterPath(Transform bed)
    {
        HelicopterExtraction extraction = Object.FindAnyObjectByType<HelicopterExtraction>();
        Transform Eye(string corner) => bed.GetComponentsInChildren<Transform>(true).First(t => t.name == "Wreck_LiftAnchor_" + corner);
        extraction.bedClips = new[]
        {
            bed.InverseTransformPoint(Eye("FL").position), bed.InverseTransformPoint(Eye("FR").position),
            bed.InverseTransformPoint(Eye("RL").position), bed.InverseTransformPoint(Eye("RR").position),
        };
        Debug.Log($"[Builder] Highland bed clips: {string.Join(" ", extraction.bedClips.Select(c => c.ToString("F2")))}");
        extraction.pathStart = new Vector3(40f, 10f, 150f);
        extraction.pathControlA = new Vector3(26f, 4f, 85f);
        extraction.pathControlB = new Vector3(8f, 1f, 30f);
        extraction.leaveDirection = new Vector3(-0.35f, 0f, 1f);
        extraction.shotOffset = new Vector3(15f, 8f, 18f);
        extraction.shotLookHeight = 4f;
    }

    // ---- Pictures ----

    /// <summary>The minimap: the map area from straight above, the canyon (north) at the top. No haze.</summary>
    private static Texture2D RenderHighlandMap(Rect area)
    {
        bool fog = RenderSettings.fog;
        RenderSettings.fog = false;
        List<Renderer> hidden = new List<Renderer>();
        foreach (Renderer renderer in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude))
        {
            bool haze = renderer.sharedMaterials.Any(m => m != null && (m.name.Contains("Mist") || m.name.Contains("Vista")));
            if (!renderer.enabled || !haze) continue;
            renderer.enabled = false;
            hidden.Add(renderer);
        }
        int height = 460;
        int width = Mathf.RoundToInt(height * area.width / area.height);
        Texture2D picture = null;
        for (int take = 0; take < 2; take++)
        {
            GameObject cameraObject = new GameObject("MapCamera");
            Camera camera = cameraObject.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = area.height * 0.5f;
            camera.aspect = area.width / area.height;
            camera.transform.SetPositionAndRotation(new Vector3(area.center.x, 120f, area.center.y), Quaternion.LookRotation(Vector3.down, Vector3.forward));
            camera.nearClipPlane = 1f;
            camera.farClipPlane = 200f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.55f, 0.62f, 0.66f);
            camera.cullingMask = ~((1 << GameLayers.ViewModel) | (1 << GameLayers.Preview));
            picture = RenderToPng(camera, width, height, HighlandMapPath);
            Object.DestroyImmediate(cameraObject);
        }
        RenderSettings.fog = fog;
        foreach (Renderer renderer in hidden) renderer.enabled = true;

        TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(HighlandMapPath);
        importer.textureType = TextureImporterType.Default;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.mipmapEnabled = false;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(HighlandMapPath);
    }

    /// <summary>The level select card: the canyon and its platforms from out over the drop, with the full load of cargo.</summary>
    private static void RenderHighlandCard(LevelLayout layout)
    {
        Transform props = Group("CardProps", null);
        CargoKind[] smallKinds = { CargoKind.Tobacco, CargoKind.Cash };
        for (int i = 0; i < layout.smallSpots.Length; i++) PlaceOnSpot(smallKinds[i % 2], layout.smallSpots[i]);
        foreach (Transform spot in layout.mediumSpots) PlaceOnSpot(CargoKind.Gold, spot);
        foreach (Transform spot in layout.largeSpots) PlaceOnSpot(CargoKind.Art, spot);

        // In batch mode the first picture in a newly built scene comes out in the wrong colours; the second, from a new
        // camera (RenderToPng adds camera data), is right.
        for (int take = 0; take < 2; take++)
        {
            GameObject cameraObject = new GameObject("CardCamera");
            Camera camera = cameraObject.AddComponent<Camera>();
            camera.fieldOfView = 42f;
            camera.aspect = 928f / 500f;
            camera.transform.position = new Vector3(42f, 44f, 98f);
            camera.transform.LookAt(new Vector3(-12f, 6f, 26f), Vector3.up);
            camera.nearClipPlane = 0.5f;
            camera.farClipPlane = 900f;
            camera.clearFlags = CameraClearFlags.Skybox;
            camera.cullingMask = ~((1 << GameLayers.ViewModel) | (1 << GameLayers.Preview));
            RenderToPng(camera, 928, 500, $"{UiDir}/{HighlandCardName}.png");
            Object.DestroyImmediate(cameraObject);
        }
        Object.DestroyImmediate(props.gameObject);
        UiSprite(HighlandCardName, mipmaps: true);

        void PlaceOnSpot(CargoKind kind, Transform spot)
        {
            if (!Physics.Raycast(spot.position + Vector3.up * 0.5f, Vector3.down, out RaycastHit ground, 3f, 1 << GameLayers.Level, QueryTriggerInteraction.Ignore)) return;
            PlaceStillCargo(kind, props, ground.point, spot.rotation.eulerAngles.y);
        }
    }
}
