using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace SpaceDrillFactory.Art3D
{
    public static class FactoryShellImport
    {
        private const string Folder = "Assets/SpaceDrillFactory/Art/3D/FactoryShells/";
        private const string Graybox = "Assets/SpaceDrillFactory/Prefabs/Graybox/";

        [MenuItem("Tools/Space Drill Factory/Art/Import factory shells")]
        public static void ImportAndVerify()
        {
            Material material = ImportPalette();
            ImportShell("ReceiverShell", material);
            ImportShell("PurifierBase", material);
            AssetDatabase.SaveAssets();
            Verify();
        }

        private static Material ImportPalette()
        {
            string path = Folder + "spacebits_texture.png";
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            Require(importer != null, "Missing KayKit color atlas importer.");
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = true;
            importer.maxTextureSize = 256;
            importer.mipmapEnabled = true;
            importer.filterMode = FilterMode.Bilinear;
            importer.wrapMode = TextureWrapMode.Clamp;
            // A small color atlas avoids visible block compression across the UV swatches.
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();

            string materialPath = Folder + "FactoryShellPalette.mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (material == null)
            {
                material = new Material(Shader.Find("Standard")) { name = "FactoryShellPalette" };
                AssetDatabase.CreateAsset(material, materialPath);
            }
            material.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            material.color = Color.white;
            material.SetFloat("_Metallic", 0f);
            material.SetFloat("_Glossiness", .3f);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static void ImportShell(string name, Material material)
        {
            string path = Folder + name + ".obj";
            var importer = AssetImporter.GetAtPath(path) as ModelImporter;
            Require(importer != null, "Missing OBJ importer: " + path);
            importer.globalScale = 1;
            importer.useFileScale = false;
            importer.addCollider = false;
            importer.importAnimation = false;
            importer.importBlendShapes = false;
            importer.importNormals = ModelImporterNormals.Import;
            importer.importTangents = ModelImporterTangents.None;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.isReadable = false;
            importer.SaveAndReimport();

            var raw = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Require(raw != null, "Failed to load imported model " + name);
            MeshFilter[] meshes = raw.GetComponentsInChildren<MeshFilter>();
            Require(meshes.Length == 1 && meshes[0].sharedMesh != null, name + " must import as one mesh.");
            Require(meshes[0].transform.localToWorldMatrix == Matrix4x4.identity, name + " imported with unexpected model transform.");
            var root = new GameObject(name);
            try
            {
                root.AddComponent<MeshFilter>().sharedMesh = meshes[0].sharedMesh;
                root.AddComponent<MeshRenderer>().sharedMaterial = material;
                PrefabUtility.SaveAsPrefabAsset(root, Folder + name + ".prefab", out bool saved);
                Require(saved, "Failed to save " + name + ".prefab");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        public static void Verify()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            GameObject receiver = Spawn(Graybox + "Receiver.prefab");
            GameObject purifier = Spawn(Graybox + "Purifier.prefab");
            GameObject receiverShell = Spawn(Folder + "ReceiverShell.prefab");
            GameObject purifierBase = Spawn(Folder + "PurifierBase.prefab");

            ReceiverShellVerification.Verify(receiverShell, receiver);
            PurifierBaseVerification.Verify(purifierBase, purifier);
            CheckSharedPalette(receiverShell, purifierBase);
            ReplaceRendering(receiver, "Bin", receiverShell);
            ReplaceRendering(purifier, "Base", purifierBase);
            Debug.Log("MAC02/MAC05: saved station shells imported; replacement rendering, socket and actor validation passed.");

            string output = Environment.GetEnvironmentVariable("SDF_FACTORY_SHELL_PREVIEW_DIR");
            if (!string.IsNullOrEmpty(output))
            {
                Directory.CreateDirectory(output);
                Capture(output, receiver, purifier);
            }
        }

        private static void CheckSharedPalette(GameObject receiver, GameObject purifier)
        {
            Material palette = receiver.GetComponent<MeshRenderer>().sharedMaterial;
            Require(palette != null && palette == purifier.GetComponent<MeshRenderer>().sharedMaterial &&
                AssetDatabase.Contains(palette) && palette.shader.name == "Standard" && palette.shader.isSupported,
                "Station shells must share the supported Standard palette.");
            var texture = palette.mainTexture as Texture2D;
            Require(texture != null && AssetDatabase.Contains(texture) && texture.width == 256 && texture.height == 256,
                "KayKit atlas must import at 256×256.");
            foreach (GameObject model in new[] { receiver, purifier })
            {
                Mesh mesh = model.GetComponent<MeshFilter>().sharedMesh;
                Require(mesh != null && AssetDatabase.Contains(mesh) && mesh.subMeshCount == 1 &&
                    mesh.HasVertexAttribute(VertexAttribute.TexCoord0) && mesh.HasVertexAttribute(VertexAttribute.Normal),
                    "Expected persistent UV-mapped mesh with one submesh: " + model.name);
                Debug.Log($"{model.name}: {mesh.vertexCount} imported vertices, {mesh.GetIndexCount(0) / 3} triangles, one shared material.");
            }
        }

        private static void ReplaceRendering(GameObject actor, string originalPart, GameObject shell)
        {
            var old = actor.transform.Find(originalPart).GetComponent<MeshRenderer>();
            Material material = old.sharedMaterial;
            int colliders = actor.GetComponentsInChildren<Collider>().Length;
            old.enabled = false;
            Mount(shell, actor.transform);
            Require(old.sharedMaterial == material && actor.GetComponentsInChildren<Collider>().Length == colliders,
                "Art replacement must retain actor material reference and collision layout: " + actor.name);
        }

        private static GameObject Spawn(string path)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Require(prefab != null, "Missing prefab: " + path);
            return (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        }

        private static void Mount(GameObject model, Transform socket)
        {
            model.transform.SetParent(socket, false);
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            model.transform.localScale = Vector3.one;
        }

        private static void Capture(string output, GameObject receiver, GameObject purifier)
        {
            receiver.transform.position = Vector3.right * 1.2f;
            purifier.transform.position = Vector3.left * 1.2f;
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.transform.localScale = Vector3.one * 8;
            ground.transform.position = Vector3.down * 0.015f;
            var floor = new Material(Shader.Find("Standard")) { color = new Color(.31f, .46f, .58f) };
            floor.SetFloat("_Glossiness", .12f);
            ground.GetComponent<Renderer>().sharedMaterial = floor;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.26f, .30f, .36f);
            Light(new Vector3(4, 7, 5), new Color(1, .96f, .9f), .76f, true);
            Light(new Vector3(-5, 4, 3), new Color(.83f, .92f, 1), .28f, false);
            Light(new Vector3(2, 5, -5), Color.white, .34f, false);
            var camera = new GameObject("Station preview camera").AddComponent<Camera>();
            camera.orthographic = true;
            camera.allowHDR = false;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = floor.color;
            Frame(camera, new Vector3(0, .65f, 0), new Vector3(2, 3.7f, 7), 1.6f);
            Render(camera, Path.Combine(output, "station-shells.png"));

            Mount(Spawn(Graybox + "IceCube.prefab"), receiver.transform.Find("Input"));
            Mount(Spawn(Graybox + "IceCube.prefab"), purifier.transform.Find("Input"));
            Mount(Spawn(Graybox + "Mineral.prefab"), purifier.transform.Find("Output"));
            Frame(camera, new Vector3(0, .5f, 0), new Vector3(0, 9, 6.3f), 1.8f);
            Render(camera, Path.Combine(output, "station-shells-gameplay.png"));
            UnityEngine.Object.DestroyImmediate(floor);
        }

        private static void Light(Vector3 direction, Color color, float intensity, bool shadows)
        {
            var light = new GameObject("Preview directional light").AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = color;
            light.intensity = intensity;
            light.shadows = shadows ? LightShadows.Soft : LightShadows.None;
            light.transform.rotation = Quaternion.LookRotation(-direction);
        }

        private static void Frame(Camera camera, Vector3 target, Vector3 offset, float size)
        {
            camera.transform.position = target + offset;
            camera.transform.LookAt(target);
            camera.orthographicSize = size;
        }

        private static void Render(Camera camera, string path)
        {
            var target = new RenderTexture(1600, 1050, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            var pixels = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            RenderTexture previous = RenderTexture.active;
            try
            {
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                pixels.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                pixels.Apply();
                File.WriteAllBytes(path, pixels.EncodeToPNG());
                Debug.Log("Saved Unity preview: " + path);
            }
            finally
            {
                camera.targetTexture = null;
                RenderTexture.active = previous;
                UnityEngine.Object.DestroyImmediate(pixels);
                UnityEngine.Object.DestroyImmediate(target);
            }
        }

        private static void Require(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }
    }
}
