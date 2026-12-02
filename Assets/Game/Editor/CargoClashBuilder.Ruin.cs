using CargoClash;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// The Maya ruins scene (LevelRuinCourtyard) comes from ChenHaoyu311's branch codex/ruin-v10-layout, which builds most of the
/// level at run time (RuinCourtyard). Its scene was first made from an older tutorial scene, so it can lack parts the
/// other levels' cameras have gained since. This brings it level with them without touching the ruin's own objects.
/// After it, run Apply Crew Appearance and Apply Menu Pages, as for every level.
/// </summary>
public static partial class CargoClashBuilder
{
    private const string RuinScenePath = "Assets/Game/Scenes/" + RuinCourtyard.SceneName + ".unity";

    [MenuItem("Tools/Cargo Clash/Fit Ruin Scene")]
    public static void FitRuinScene()
    {
        var scene = EditorSceneManager.OpenScene(RuinScenePath);
        var rig = Object.FindAnyObjectByType<FirstPersonRig>(FindObjectsInactive.Include);
        if (rig == null) throw new System.InvalidOperationException("[Builder] Ruin: no FirstPersonRig in " + RuinScenePath);

        // The first-person cargo inspect (step 15) needs the medium body's arms under the rig.
        if (rig.inspectArms == null)
        {
            BuildInspectArms(rig);
            Debug.Log("[Builder] Ruin: added the inspect arms to the first-person rig.");
        }
        // Building a crew model remakes the Fleet_*/Crew_* materials with their first-pass finishes; put the refined ones back.
        CargoClashVisualRefinement.ApplyMaterialFinishes();
        EditorUtility.SetDirty(rig);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[Builder] Ruin scene fitted.");
    }
}
