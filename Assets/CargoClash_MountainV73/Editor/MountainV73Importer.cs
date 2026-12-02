using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

public sealed class MountainV73Importer : AssetPostprocessor
{
    public const string Root = "Assets/CargoClash_MountainV73/";
    private bool IsModel => assetPath == Root + "Models/Mountain_Environment.fbx" ||
                            assetPath == Root + "Models/Mountain_Interactables.fbx" ||
                            assetPath == Root + "Models/Mountain_AccidentTruck.fbx" ||
                            assetPath == Root + "Models/Mountain_CargoPreview.fbx";
    public override uint GetVersion() => 3;

    private void OnPreprocessModel()
    {
        if (!IsModel) return;
        var model = (ModelImporter)assetImporter;
        model.importAnimation = false;
        model.importCameras = false;
        model.importLights = false;
        model.importBlendShapes = false;
        model.preserveHierarchy = true;
        model.isReadable = true;
        model.addCollider = false;
        model.meshCompression = ModelImporterMeshCompression.Off;
        model.importNormals = ModelImporterNormals.Import;
        model.importTangents = ModelImporterTangents.None;
        model.generateSecondaryUV = false;
        model.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
    }

    private void OnPreprocessTexture()
    {
        bool micro = assetPath == Root + "Textures/MountainMicro.png";
        if (!micro && assetPath != Root + "Textures/MountainAtlas.png") return;
        var tex = (TextureImporter)assetImporter;
        tex.textureType = TextureImporterType.Default;
        tex.sRGBTexture = !micro;
        tex.wrapMode = micro ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
        tex.mipmapEnabled = true;
        tex.filterMode = FilterMode.Trilinear;
        tex.maxTextureSize = micro ? 256 : 4096;
        tex.textureCompression = TextureImporterCompression.Uncompressed;
        tex.alphaSource = TextureImporterAlphaSource.None;
    }

    private void OnPostprocessModel(GameObject scene)
    {
        if (!IsModel) return;
        foreach (var mesh in scene.GetComponentsInChildren<MeshFilter>(true))
        {
            if (!mesh.name.StartsWith("CollisionSource_", StringComparison.Ordinal)) continue;
            mesh.GetComponent<MeshRenderer>().enabled = false;
            var collider = mesh.gameObject.AddComponent<MeshCollider>();
            collider.sharedMesh = mesh.sharedMesh;
        }
        foreach (var tree in scene.GetComponentsInChildren<Transform>(true))
        {
            if (!tree.name.StartsWith("Tree_", StringComparison.Ordinal) || tree.name.Length != 7) continue;
            var near = tree.Find("LOD0_" + tree.name).GetComponentsInChildren<Renderer>(true);
            var far = tree.Find("LOD1_" + tree.name).GetComponentsInChildren<Renderer>(true);
            foreach (var renderer in near.Concat(far)) renderer.enabled = true;
            var group = tree.gameObject.AddComponent<LODGroup>();
            group.SetLODs(new[] { new LOD(.10f, near), new LOD(.002f, far) });
            group.RecalculateBounds();
        }
    }
}
