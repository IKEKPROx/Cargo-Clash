using System;
using System.Linq;
using System.IO;
using CargoClash;
using Unity.Netcode;
using UnityEditor;
using UnityEngine;

public static class MountainNetworkAssets
{
    [MenuItem("Tools/Cargo Clash/Mountain V73/Refresh official network prefab IDs")]
    public static void Refresh()
    {
        var config=GameConfig.Get();
        var prefabs=new[]{config.rosterPrefab,config.directorPrefab,config.avatarPrefab,config.plank.prefab}
            .Concat(config.cargo.Select(kind=>kind.prefab)).Distinct();
        foreach(var prefab in prefabs)
        {
            string path=AssetDatabase.GetAssetPath(prefab);
            uint current=prefab.GetComponent<NetworkObject>().PrefabIdHash;
            // Loading a prefab can fix the in-memory value while the text asset on disk still contains zero.
            if(current!=0 && File.ReadLines(path).Any(line=>line.Trim()=="GlobalObjectIdHash: "+current)) continue;
            AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport|ImportAssetOptions.ForceUpdate);
            var asset=AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var net=asset.GetComponent<NetworkObject>();
            if(net.PrefabIdHash==0) net.SendMessage("OnValidate",SendMessageOptions.RequireReceiver);
            if(net.PrefabIdHash==0) throw new InvalidOperationException("Netcode could not assign a prefab identifier to "+path);
            EditorUtility.SetDirty(net);
            PrefabUtility.SavePrefabAsset(asset);
            AssetDatabase.ForceReserializeAssets(new[]{path},ForceReserializeAssetsOptions.ReserializeAssets);
            if(!File.ReadLines(path).Any(line=>line.Trim()=="GlobalObjectIdHash: "+net.PrefabIdHash))
                throw new InvalidOperationException("Network prefab identifier was not saved to "+path);
            Debug.Log("MOUNTAIN_REFRESHED_NETWORK_PREFAB "+asset.name+" "+net.PrefabIdHash);
        }
        AssetDatabase.SaveAssets();
    }
}
