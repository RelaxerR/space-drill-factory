using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace SpaceDrillFactory.Editor
{
    public static class PrototypeProjectSetup
    {
        private const string MobileApplicationId = "com.relaxerrgames.spacedrillfactory";

        [MenuItem("Tools/Space Drill Factory/Apply prototype project settings")]
        public static void Configure()
        {
            PlayerSettings.companyName = "RelaxerR";
            PlayerSettings.productName = "Space Drill Factory";
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            PlayerSettings.allowedAutorotateToPortrait = true;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = false;
            PlayerSettings.allowedAutorotateToLandscapeRight = false;
            PlayerSettings.defaultScreenWidth = 900;
            PlayerSettings.defaultScreenHeight = 1600;
            PlayerSettings.defaultIsNativeResolution = false;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, MobileApplicationId);
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.iOS, MobileApplicationId);
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            EditorSettings.serializationMode = SerializationMode.ForceText;
            AssetDatabase.SaveAssets();
            Debug.Log("Space Drill Factory prototype project settings configured.");
        }

        // Explicitly invoked once when initializing a fresh checkout in batch mode.
        public static void Initialize()
        {
            Configure();
            GrayboxBuilder.Build();
        }
    }
}
