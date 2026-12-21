using System;
using System.IO;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SpaceDrillFactory.Editor
{
    // Run explicitly in a graphics-capable batch editor to document the real graybox.
    public static class GrayboxPreview
    {
        public static void Capture()
        {
            if (!Application.isBatchMode)
                throw new InvalidOperationException("Run Capture in batch mode.");

            GrayboxBuilder.Build();
            EditorSceneManager.OpenScene("Assets/SpaceDrillFactory/Scenes/Graybox.unity", OpenSceneMode.Single);
            var local = GameObject.Find("Main Camera").GetComponent<Camera>();
            var overview = GameObject.Find("Overview").GetComponent<Camera>();
            var folder = Path.Combine(Directory.GetCurrentDirectory(), "docs", "graybox");
            Directory.CreateDirectory(folder);

            Render(local, Path.Combine(folder, "local.png"));
            Render(overview, Path.Combine(folder, "overview.png"));

            foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects())
            {
                if (root.name == "IceLayer" || root.name == "Ring" || root.name == "Camp")
                    root.SetActive(false);
                else if (root.name == "OceanStage")
                    root.SetActive(true);
            }

            local.transform.position += Vector3.forward * 5;
            Render(local, Path.Combine(folder, "ocean.png"));
            Debug.Log("Graybox preview: three camera frames saved.");
        }

        private static void Render(Camera camera, string destination)
        {
            var texture = new RenderTexture(900, 1600, 24, RenderTextureFormat.ARGB32);
            var pixels = new Texture2D(900, 1600, TextureFormat.RGB24, false);
            var previousTarget = camera.targetTexture;
            var previousActive = RenderTexture.active;
            try
            {
                camera.targetTexture = texture;
                camera.Render();
                RenderTexture.active = texture;
                pixels.ReadPixels(new Rect(0, 0, 900, 1600), 0, 0);
                pixels.Apply();
                File.WriteAllBytes(destination, pixels.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = previousActive;
                camera.targetTexture = previousTarget;
                UnityEngine.Object.DestroyImmediate(pixels);
                UnityEngine.Object.DestroyImmediate(texture);
            }
        }
    }
}
