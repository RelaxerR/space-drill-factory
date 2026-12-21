using System;
using SpaceDrill.Runtime;
using UnityEditor;
using UnityEngine;

namespace SpaceDrillFactory.Editor
{
    // Persist prefab references in the processed scene, including stripped mobile players.
    public static class CharacterBindings
    {
        const string Root = "Assets/SpaceDrillFactory/Art/3D/";

        public static void Install(GameObject camp)
        {
            var presentation = camp.GetComponent<CharacterPresentation>();
            if (!presentation) presentation = camp.AddComponent<CharacterPresentation>();
            presentation.Scientist = Load("Scientist/Scientist");
            presentation.HandDrill = Load("HandDrill/HandDrill");
            presentation.Relay = Load("Robots/RobotPenguin");
            presentation.Filter = Load("Robots/FilterPenguin");
        }

        static GameObject Load(string name)
        {
            string path = Root + name + ".prefab";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!prefab) throw new InvalidOperationException("Missing character prefab: " + path);
            return prefab;
        }
    }
}
