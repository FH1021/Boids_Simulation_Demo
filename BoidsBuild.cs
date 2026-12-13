using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Command-line entry point: creates the demo scene and builds a Windows x64 player.
/// </summary>
public static class BoidsBuild
{
    private const string ScenePath = "Assets/Scenes/BoidsScene.unity";

    public static void Build()
    {
        PrepareScene();

        string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        string buildDirectory = Path.Combine(projectRoot, "Build");
        string executablePath = Path.Combine(buildDirectory, "BoidsSimulation.exe");
        Directory.CreateDirectory(buildDirectory);

        PlayerSettings.productName = "Boids 群体行为模拟";
        PlayerSettings.companyName = "WorkBuddy";
        PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Standalone, "com.workbuddy.boidssimulation");
        PlayerSettings.defaultScreenWidth = 1280;
        PlayerSettings.defaultScreenHeight = 720;
        PlayerSettings.resizableWindow = true;
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
        PlayerSettings.runInBackground = true;
        PlayerSettings.colorSpace = ColorSpace.Linear;
        PlayerSettings.SetScriptingBackend(BuildTargetGroup.Standalone, ScriptingImplementation.Mono2x);

        BuildPlayerOptions options = new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = executablePath,
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        };

        BuildReport report = BuildPipeline.BuildPlayer(options);
        string summary = string.Format(
            "BUILD RESULT: {0} | ERRORS: {1} | WARNINGS: {2} | SIZE: {3} bytes | OUTPUT: {4}",
            report.summary.result,
            report.summary.totalErrors,
            report.summary.totalWarnings,
            report.summary.totalSize,
            executablePath
        );
        Debug.Log(summary);

        if (report.summary.result != BuildResult.Succeeded)
            throw new Exception("Unity build failed: " + report.summary.result);
    }

    private static void AssignMaterials(BoidFlock flock)
    {
        const string folder = "Assets/Materials";
        if (!AssetDatabase.IsValidFolder(folder))
            AssetDatabase.CreateFolder("Assets", "Materials");

        Color[] palette =
        {
            new Color(0.30f, 0.86f, 1.00f),
            new Color(0.68f, 0.58f, 1.00f),
            new Color(1.00f, 0.72f, 0.38f),
            new Color(0.42f, 1.00f, 0.72f)
        };

        Material[] bodies = new Material[palette.Length];
        Material[] trails = new Material[palette.Length];

        for (int i = 0; i < palette.Length; i++)
        {
            bodies[i] = GetOrCreateMaterial(
                folder + "/BoidBody_" + i + ".mat",
                new[] { "Standard", "Unlit/Color" },
                palette[i],
                1.5f
            );
            trails[i] = GetOrCreateMaterial(
                folder + "/BoidTrail_" + i + ".mat",
                new[] { "Particles/Alpha Blended", "Unlit/Color", "Sprites/Default" },
                Color.white,
                0f
            );
        }

        flock.bodyMaterialAssets = bodies;
        flock.trailMaterialAssets = trails;
        flock.lineMaterialAsset = GetOrCreateMaterial(
            folder + "/BoundaryLine.mat",
            new[] { "Particles/Alpha Blended", "Unlit/Color", "Sprites/Default" },
            Color.white,
            0f
        );
        flock.coreMaterialAsset = GetOrCreateMaterial(
            folder + "/Core.mat",
            new[] { "Unlit/Color", "Standard" },
            new Color(0.35f, 0.92f, 1f),
            0f
        );
        flock.fieldMaterialAsset = GetOrCreateMaterial(
            folder + "/Field.mat",
            new[] { "Unlit/Color", "Standard" },
            new Color(1f, 0.26f, 0.4f),
            0f
        );
    }

    private static Material GetOrCreateMaterial(string path, string[] shaderNames, Color color, float emission)
    {
        Shader shader = null;
        foreach (string shaderName in shaderNames)
        {
            shader = Shader.Find(shaderName);
            if (shader != null)
                break;
        }

        if (shader == null)
            throw new Exception("No usable shader found for material: " + path);

        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, path);
        }
        else
        {
            material.shader = shader;
        }

        material.color = color;
        if (emission > 0f && material.HasProperty("_EmissionColor"))
        {
            material.SetColor("_EmissionColor", color * emission);
            material.EnableKeyword("_EMISSION");
        }

        EditorUtility.SetDirty(material);
        return material;
    }

    private static void PrepareScene()
    {
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.16f, 0.20f, 0.32f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = new Color(0.015f, 0.028f, 0.075f);
        RenderSettings.fogDensity = 0.012f;

        GameObject cameraObject = new GameObject("Main Camera");
        cameraObject.tag = "MainCamera";
        cameraObject.transform.position = new Vector3(0f, 8f, -27f);
        cameraObject.transform.LookAt(new Vector3(0f, 0.5f, 0f));

        Camera camera = cameraObject.AddComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.012f, 0.024f, 0.065f);
        camera.fieldOfView = 55f;
        camera.nearClipPlane = 0.1f;
        camera.farClipPlane = 200f;

        cameraObject.AddComponent<AudioListener>();
        BoidCameraRig rig = cameraObject.AddComponent<BoidCameraRig>();
        rig.orbitRadius = 27f;
        rig.orbitHeight = 8f;
        rig.orbitSpeed = 4f;

        GameObject keyLightObject = new GameObject("Key Light");
        keyLightObject.transform.rotation = Quaternion.Euler(52f, -35f, 0f);
        Light keyLight = keyLightObject.AddComponent<Light>();
        keyLight.type = LightType.Directional;
        keyLight.color = new Color(0.82f, 0.9f, 1f);
        keyLight.intensity = 1.25f;

        GameObject fillLightObject = new GameObject("Fill Light");
        fillLightObject.transform.position = new Vector3(0f, 6f, 0f);
        Light fillLight = fillLightObject.AddComponent<Light>();
        fillLight.type = LightType.Point;
        fillLight.color = new Color(0.35f, 0.6f, 1f);
        fillLight.intensity = 1.4f;
        fillLight.range = 42f;

        GameObject flockObject = new GameObject("Boid Flock");
        BoidFlock flock = flockObject.AddComponent<BoidFlock>();
        flock.boidCount = 180;
        flock.worldRadius = 12f;
        flock.minSpeed = 2.2f;
        flock.maxSpeed = 5.2f;
        flock.maxForce = 2.6f;
        flock.perceptionRadius = 3.2f;
        flock.separationRadius = 1.25f;
        flock.alignmentWeight = 1.0f;
        flock.cohesionWeight = 0.85f;
        flock.separationWeight = 1.7f;
        flock.boundsWeight = 2.4f;
        flock.interactionRadiusPixels = 220f;
        flock.interactionWeight = 3.2f;
        flock.swirlWeight = 0.22f;
        flock.noiseStrength = 0.12f;
        flock.seed = 20261213;

        AssignMaterials(flock);

        string sceneDirectory = Path.Combine(Application.dataPath, "Scenes");
        Directory.CreateDirectory(sceneDirectory);

        bool saved = EditorSceneManager.SaveScene(scene, ScenePath);
        if (!saved)
            throw new Exception("Failed to save scene: " + ScenePath);

        EditorBuildSettings.scenes = new[]
        {
            new EditorBuildSettingsScene(ScenePath, true)
        };

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
    }
}
