using System;
using System.Collections.Generic;
using UnityEngine;

namespace PrefabPlacer
{
    [Serializable]
    public class PrefabFolder
    {
        public string name = "New Folder";
        public List<GameObject> prefabs = new List<GameObject>();
        public bool isExpanded = true;
    }

    [CreateAssetMenu(fileName = "PrefabCollection", menuName = "PrefabPlacer/Prefab Collection")]
    public class PrefabCollection : ScriptableObject
    {
        public List<PrefabFolder> folders = new List<PrefabFolder>();

        public PrefabFolder CreateFolder(string folderName = "New Folder")
        {
            var folder = new PrefabFolder { name = folderName };
            folders.Add(folder);
            return folder;
        }

        public void RemoveFolder(PrefabFolder folder)
        {
            folders.Remove(folder);
        }

        public void AddPrefabToFolder(PrefabFolder folder, GameObject prefab)
        {
            if (prefab != null && !folder.prefabs.Contains(prefab))
                folder.prefabs.Add(prefab);
        }

        public void RemovePrefabFromFolder(PrefabFolder folder, GameObject prefab)
        {
            folder.prefabs.Remove(prefab);
        }
    }
}
