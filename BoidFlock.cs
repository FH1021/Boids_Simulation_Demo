using System;
using UnityEngine;

/// <summary>
/// Boids flocking simulation: separation, alignment, cohesion, soft spherical bounds,
/// procedural drift and a mouse-controlled attraction/repulsion field.
/// </summary>
public class BoidFlock : MonoBehaviour
{
    [Header("Flock")]
    [Range(20, 500)] public int boidCount = 180;
    public float worldRadius = 12f;
    public float minSpeed = 2.2f;
    public float maxSpeed = 5.2f;
    public float maxForce = 2.6f;
    public int seed = 20261213;

    [Header("Rules")]
    public float perceptionRadius = 3.2f;
    public float separationRadius = 1.25f;
    public float alignmentWeight = 1.0f;
    public float cohesionWeight = 0.85f;
    public float separationWeight = 1.7f;
    public float boundsWeight = 2.4f;

    [Header("Interaction")]
    public float interactionRadiusPixels = 220f;
    public float interactionWeight = 3.2f;
    public float swirlWeight = 0.22f;
    public float noiseStrength = 0.12f;

    [Header("Materials")]
    public Material[] bodyMaterialAssets;
    public Material[] trailMaterialAssets;
    public Material lineMaterialAsset;
    public Material coreMaterialAsset;
    public Material fieldMaterialAsset;

    private Vector3[] positions;
    private Vector3[] velocities;
    private Vector3[] accelerations;
    private Transform[] boidTransforms;
    private TrailRenderer[] boidTrails;

    private Mesh boidMesh;
    private Color[] palette;
    private Material[] bodyMaterials;
    private Material[] trailMaterials;
    private Material lineMaterial;

    private Transform visualRoot;
    private Transform boundaryRoot;
    private Transform predatorRoot;
    private Renderer predatorRenderer;
    private Light predatorLight;
    private LineRenderer fieldRing;
    private Camera mainCamera;
    private Vector2 mouseScreen;
    private Vector3 predatorPosition;

    private System.Random rng;
    private bool paused;
    private bool attracting;
    private float simulationTime;

    private Font uiFont;
    private GUIStyle titleStyle;
    private GUIStyle bodyStyle;
    private GUIStyle hintStyle;
    private bool stylesReady;

    private void Awake()
    {
        Application.targetFrameRate = 60;
        mainCamera = Camera.main;
        rng = new System.Random(seed);
        CreateSharedResources();
        InitializeFlock();
        CreateBoundary();
        CreateCore();
        CreatePredator();
    }

    private void Update()
    {
        HandleInput();

        if (paused)
            return;

        if (mainCamera == null)
            mainCamera = Camera.main;

        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        simulationTime += dt;

        UpdatePredator();
        Simulate(dt);
        ApplyTransforms();
    }

    private void HandleInput()
    {
        if (Input.GetKeyDown(KeyCode.Space))
            paused = !paused;

        if (Input.GetKeyDown(KeyCode.R))
            InitializeFlock();

        if (Input.GetKeyDown(KeyCode.UpArrow))
            ChangeBoidCount(20);

        if (Input.GetKeyDown(KeyCode.DownArrow))
            ChangeBoidCount(-20);

        attracting = Input.GetMouseButton(0);
    }

    private void ChangeBoidCount(int delta)
    {
        int next = Mathf.Clamp(boidCount + delta, 20, 500);
        if (next == boidCount)
            return;

        boidCount = next;
        InitializeFlock();
    }

    private void InitializeFlock()
    {
        if (visualRoot != null)
            Destroy(visualRoot.gameObject);

        rng = new System.Random(seed + boidCount * 7);
        visualRoot = new GameObject("Boids").transform;
        visualRoot.SetParent(transform, false);

        positions = new Vector3[boidCount];
        velocities = new Vector3[boidCount];
        accelerations = new Vector3[boidCount];
        boidTransforms = new Transform[boidCount];
        boidTrails = new TrailRenderer[boidCount];

        for (int i = 0; i < boidCount; i++)
        {
            positions[i] = RandomPointInSphere(worldRadius * 0.7f);
            velocities[i] = RandomDirection() * RandomRange(minSpeed, maxSpeed);
        }

        for (int i = 0; i < boidCount; i++)
        {
            int colorIndex = i % palette.Length;
            GameObject boid = new GameObject("Boid_" + i.ToString("000"));
            boid.transform.SetParent(visualRoot, false);
            boid.transform.position = positions[i];

            MeshFilter filter = boid.AddComponent<MeshFilter>();
            filter.sharedMesh = boidMesh;

            MeshRenderer renderer = boid.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = bodyMaterials[colorIndex];

            TrailRenderer trail = boid.AddComponent<TrailRenderer>();
            trail.time = 0.55f;
            trail.minVertexDistance = 0.08f;
            trail.startWidth = 0.11f;
            trail.endWidth = 0f;
            trail.sharedMaterial = trailMaterials[colorIndex];
            trail.startColor = new Color(palette[colorIndex].r, palette[colorIndex].g, palette[colorIndex].b, 0.7f);
            trail.endColor = new Color(palette[colorIndex].r, palette[colorIndex].g, palette[colorIndex].b, 0f);
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            trail.receiveShadows = false;

            boidTransforms[i] = boid.transform;
            boidTrails[i] = trail;
        }

        predatorPosition = Vector3.zero;
        simulationTime = 0f;
    }

    private void UpdatePredator()
    {
        Vector2 mouse = Input.mousePosition;
        if (mouse.x < 0f || mouse.x > Screen.width || mouse.y < 0f || mouse.y > Screen.height)
            mouse = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);

        mouseScreen = mouse;

        Color fieldColor = attracting
            ? new Color(0.20f, 1f, 0.52f)
            : new Color(1f, 0.45f, 0.15f);

        if (predatorRenderer != null)
            predatorRenderer.material.color = fieldColor;

        if (predatorLight != null)
            predatorLight.color = fieldColor;

        if (fieldRing != null)
        {
            fieldRing.startColor = fieldColor;
            fieldRing.endColor = fieldColor;
        }
    }

    private void Simulate(float dt)
    {
        float perceptionSqr = perceptionRadius * perceptionRadius;
        float separationSqr = separationRadius * separationRadius;
        float softBoundary = worldRadius * 0.72f;
        float radiusPixels = interactionRadiusPixels * Screen.height / 720f;
        float affectedDepthSum = 0f;
        int affectedCount = 0;

        for (int i = 0; i < boidCount; i++)
        {
            Vector3 position = positions[i];
            Vector3 velocity = velocities[i];
            Vector3 separation = Vector3.zero;
            Vector3 alignment = Vector3.zero;
            Vector3 cohesion = Vector3.zero;
            int neighborCount = 0;
            int separationCount = 0;

            for (int j = 0; j < boidCount; j++)
            {
                if (i == j)
                    continue;

                Vector3 delta = positions[j] - position;
                float sqrDist = delta.sqrMagnitude;
                if (sqrDist > perceptionSqr || sqrDist < 0.000001f)
                    continue;

                neighborCount++;
                alignment += velocities[j];
                cohesion += positions[j];

                if (sqrDist < separationSqr)
                {
                    separation -= delta / sqrDist;
                    separationCount++;
                }
            }

            Vector3 acceleration = Vector3.zero;

            if (neighborCount > 0)
            {
                alignment /= neighborCount;
                cohesion /= neighborCount;

                acceleration += Steer(alignment, velocity) * alignmentWeight;
                acceleration += Steer(cohesion - position, velocity) * cohesionWeight;
            }

            if (separationCount > 0)
            {
                separation /= separationCount;
                acceleration += Steer(separation, velocity) * separationWeight;
            }

            float distanceFromCenter = position.magnitude;
            if (distanceFromCenter > softBoundary)
            {
                float t = Mathf.InverseLerp(softBoundary, worldRadius, distanceFromCenter);
                Vector3 inward = position.sqrMagnitude > 0.0001f ? -position.normalized : Vector3.zero;
                acceleration += Steer(inward, velocity) * boundsWeight * Mathf.Lerp(0.6f, 3.2f, t);
            }

            if (mainCamera != null)
            {
                Vector3 screenPoint = mainCamera.WorldToScreenPoint(position);
                if (screenPoint.z > 0f)
                {
                    Vector2 screenDelta = new Vector2(screenPoint.x - mouseScreen.x, screenPoint.y - mouseScreen.y);
                    float pixelDistance = screenDelta.magnitude;

                    if (pixelDistance < radiusPixels)
                    {
                        float strength = 1f - pixelDistance / radiusPixels;

                        Vector3 screenDirection;
                        if (screenDelta.sqrMagnitude > 1f)
                        {
                            screenDirection = mainCamera.transform.right * screenDelta.x +
                                              mainCamera.transform.up * screenDelta.y;
                        }
                        else
                        {
                            screenDirection = mainCamera.transform.right;
                        }

                        Vector3 desiredDirection = attracting ? -screenDirection.normalized : screenDirection.normalized;
                        acceleration += Steer(desiredDirection, velocity) * interactionWeight * strength * strength;

                        affectedDepthSum += screenPoint.z;
                        affectedCount++;
                    }
                }
            }

            Vector3 radial = position.sqrMagnitude > 0.001f ? position.normalized : Vector3.up;
            acceleration += Vector3.Cross(radial, Vector3.up) * swirlWeight;

            float phase = i * 0.73f;
            Vector3 noise = new Vector3(
                Mathf.Sin(simulationTime * 0.9f + phase),
                Mathf.Cos(simulationTime * 1.1f + phase * 1.37f),
                Mathf.Sin(simulationTime * 0.7f + phase * 0.61f)
            );
            acceleration += noise * noiseStrength;

            accelerations[i] = Vector3.ClampMagnitude(acceleration, maxForce * 4f);
        }

        for (int i = 0; i < boidCount; i++)
        {
            Vector3 velocity = velocities[i] + accelerations[i] * dt;
            float speed = velocity.magnitude;

            if (speed > maxSpeed)
                velocity = velocity / speed * maxSpeed;
            else if (speed < minSpeed)
                velocity = velocity / Mathf.Max(speed, 0.0001f) * minSpeed;

            Vector3 position = positions[i] + velocity * dt;
            float distance = position.magnitude;

            if (distance > worldRadius)
            {
                position = position / distance * worldRadius;
                Vector3 normal = position.normalized;
                float outward = Vector3.Dot(velocity, normal);
                if (outward > 0f)
                    velocity -= 2f * outward * normal;
            }

            positions[i] = position;
            velocities[i] = velocity;
        }

        UpdateFieldVisual(radiusPixels, affectedDepthSum, affectedCount);
    }

    private void UpdateFieldVisual(float radiusPixels, float affectedDepthSum, int affectedCount)
    {
        if (mainCamera == null)
            return;

        float depth = affectedCount > 0
            ? affectedDepthSum / affectedCount
            : Vector3.Distance(mainCamera.transform.position, Vector3.zero);

        predatorPosition = mainCamera.ScreenToWorldPoint(
            new Vector3(mouseScreen.x, mouseScreen.y, depth)
        );

        if (predatorRoot != null)
            predatorRoot.position = predatorPosition;

        if (fieldRing == null)
            return;

        float frustumHeight = 2f * depth * Mathf.Tan(mainCamera.fieldOfView * 0.5f * Mathf.Deg2Rad);
        float worldRadius = radiusPixels / Mathf.Max(Screen.height, 1f) * frustumHeight;

        fieldRing.transform.position = predatorPosition;
        fieldRing.transform.rotation = mainCamera.transform.rotation;
        fieldRing.transform.localScale = Vector3.one * worldRadius;
        fieldRing.startWidth = worldRadius * 0.05f;
        fieldRing.endWidth = worldRadius * 0.05f;
    }

    private void ApplyTransforms()
    {
        for (int i = 0; i < boidCount; i++)
        {
            Transform t = boidTransforms[i];
            t.position = positions[i];
            t.rotation = Quaternion.LookRotation(velocities[i].normalized, Vector3.up);
        }
    }

    private Vector3 Steer(Vector3 desiredDirection, Vector3 velocity)
    {
        Vector3 desired = desiredDirection.sqrMagnitude > 0.000001f
            ? desiredDirection.normalized * maxSpeed
            : Vector3.zero;

        return Vector3.ClampMagnitude(desired - velocity, maxForce);
    }

    private void CreateSharedResources()
    {
        if (boidMesh != null)
            return;

        boidMesh = CreateDartMesh();

        palette = new Color[]
        {
            new Color(0.30f, 0.86f, 1.00f),
            new Color(0.68f, 0.58f, 1.00f),
            new Color(1.00f, 0.72f, 0.38f),
            new Color(0.42f, 1.00f, 0.72f)
        };

        Shader bodyShader = FindFirstAvailableShader("Standard", "Unlit/Color", "Sprites/Default");
        Shader softShader = FindFirstAvailableShader("Particles/Alpha Blended", "Unlit/Color", "Sprites/Default");

        bool useBodyAssets = bodyMaterialAssets != null &&
                             bodyMaterialAssets.Length >= palette.Length &&
                             AllAssigned(bodyMaterialAssets, palette.Length);
        bool useTrailAssets = trailMaterialAssets != null &&
                              trailMaterialAssets.Length >= palette.Length &&
                              AllAssigned(trailMaterialAssets, palette.Length);

        bodyMaterials = new Material[palette.Length];
        trailMaterials = new Material[palette.Length];

        for (int i = 0; i < palette.Length; i++)
        {
            Material body = useBodyAssets
                ? bodyMaterialAssets[i]
                : CreateRuntimeMaterial(bodyShader, "BoidBody_" + i);

            if (!useBodyAssets)
            {
                body.color = palette[i];
                if (body.HasProperty("_EmissionColor"))
                {
                    body.SetColor("_EmissionColor", palette[i] * 1.5f);
                    body.EnableKeyword("_EMISSION");
                }
            }
            bodyMaterials[i] = body;

            Material trail = useTrailAssets
                ? trailMaterialAssets[i]
                : CreateRuntimeMaterial(softShader, "BoidTrail_" + i);

            if (!useTrailAssets)
                trail.color = Color.white;

            trailMaterials[i] = trail;
        }
    }

    private static bool AllAssigned(Material[] materials, int count)
    {
        for (int i = 0; i < count; i++)
            if (materials[i] == null)
                return false;

        return true;
    }

    private static Shader FindFirstAvailableShader(params string[] names)
    {
        foreach (string name in names)
        {
            Shader shader = Shader.Find(name);
            if (shader != null)
                return shader;
        }

        return Shader.Find("Hidden/InternalErrorShader");
    }

    private static Material CreateRuntimeMaterial(Shader shader, string name)
    {
        if (shader == null)
            shader = Shader.Find("Hidden/InternalErrorShader");

        Material material = new Material(shader);
        material.name = name;
        return material;
    }

    private Mesh CreateDartMesh()
    {
        Mesh mesh = new Mesh();
        mesh.name = "BoidDart";

        Vector3[] vertices =
        {
            new Vector3(0f, 0f, 0.62f),
            new Vector3(-0.22f, 0f, -0.36f),
            new Vector3(0.22f, 0f, -0.36f),
            new Vector3(0f, 0.15f, -0.18f),
            new Vector3(0f, -0.15f, -0.18f)
        };

        int[] triangles =
        {
            0, 3, 1,
            0, 2, 3,
            0, 1, 4,
            0, 4, 2,
            1, 3, 4,
            3, 2, 4
        };

        mesh.vertices = vertices;
        mesh.triangles = triangles;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    private void CreateBoundary()
    {
        if (boundaryRoot != null)
            Destroy(boundaryRoot.gameObject);

        boundaryRoot = new GameObject("World Boundary").transform;
        boundaryRoot.SetParent(transform, false);

        if (lineMaterialAsset != null)
        {
            lineMaterial = lineMaterialAsset;
        }
        else
        {
            lineMaterial = CreateRuntimeMaterial(
                FindFirstAvailableShader("Particles/Alpha Blended", "Unlit/Color", "Sprites/Default"),
                "BoundaryLine"
            );
            lineMaterial.color = Color.white;
        }

        Color ringColor = new Color(0.35f, 0.88f, 1f, 0.65f);
        CreateRing("Ring_XY", 0, ringColor);
        CreateRing("Ring_XZ", 1, ringColor);
        CreateRing("Ring_YZ", 2, ringColor);
    }

    private void CreateRing(string name, int axis, Color color)
    {
        GameObject ring = new GameObject(name);
        ring.transform.SetParent(boundaryRoot, false);

        LineRenderer line = ring.AddComponent<LineRenderer>();
        line.useWorldSpace = false;
        line.loop = true;
        line.positionCount = 120;
        line.startWidth = 0.035f;
        line.endWidth = 0.035f;
        line.startColor = color;
        line.endColor = color;
        line.sharedMaterial = lineMaterial;
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        line.receiveShadows = false;

        for (int i = 0; i < line.positionCount; i++)
        {
            float angle = i / (float)line.positionCount * Mathf.PI * 2f;
            float x = Mathf.Cos(angle) * worldRadius;
            float y = Mathf.Sin(angle) * worldRadius;

            if (axis == 0)
                line.SetPosition(i, new Vector3(x, y, 0f));
            else if (axis == 1)
                line.SetPosition(i, new Vector3(x, 0f, y));
            else
                line.SetPosition(i, new Vector3(0f, x, y));
        }
    }

    private void CreateCore()
    {
        GameObject core = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        core.name = "Flock Core";
        core.transform.SetParent(transform, false);
        core.transform.localScale = Vector3.one * 0.42f;
        RemoveCollider(core);

        Material material = coreMaterialAsset != null
            ? coreMaterialAsset
            : CreateRuntimeMaterial(FindFirstAvailableShader("Unlit/Color", "Standard"), "CoreMaterial");

        if (coreMaterialAsset == null)
            material.color = new Color(0.35f, 0.92f, 1f);

        core.GetComponent<Renderer>().sharedMaterial = material;

        Light light = core.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = new Color(0.35f, 0.92f, 1f);
        light.intensity = 2.2f;
        light.range = 14f;
    }

    private void CreatePredator()
    {
        predatorRoot = new GameObject("Interaction Field").transform;
        predatorRoot.SetParent(transform, false);

        GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        sphere.name = "Field Sphere";
        sphere.transform.SetParent(predatorRoot, false);
        sphere.transform.localScale = Vector3.one * 0.62f;
        RemoveCollider(sphere);

        Material material = fieldMaterialAsset != null
            ? Instantiate(fieldMaterialAsset)
            : CreateRuntimeMaterial(FindFirstAvailableShader("Unlit/Color", "Standard"), "FieldMaterial");

        material.name = "FieldMaterial";
        material.color = new Color(1f, 0.26f, 0.4f);
        predatorRenderer = sphere.GetComponent<Renderer>();
        predatorRenderer.material = material;

        predatorLight = sphere.AddComponent<Light>();
        predatorLight.type = LightType.Point;
        predatorLight.color = new Color(1f, 0.26f, 0.4f);
        predatorLight.intensity = 3f;
        predatorLight.range = 10f;

        GameObject ring = new GameObject("Field Radius Ring");
        ring.transform.SetParent(transform, false);

        fieldRing = ring.AddComponent<LineRenderer>();
        fieldRing.useWorldSpace = false;
        fieldRing.loop = true;
        fieldRing.positionCount = 96;
        fieldRing.startWidth = 0.08f;
        fieldRing.endWidth = 0.08f;
        fieldRing.sharedMaterial = lineMaterial;
        fieldRing.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        fieldRing.receiveShadows = false;

        Color ringColor = new Color(1f, 0.26f, 0.4f, 0.9f);
        fieldRing.startColor = ringColor;
        fieldRing.endColor = ringColor;

        for (int i = 0; i < fieldRing.positionCount; i++)
        {
            float angle = i / (float)fieldRing.positionCount * Mathf.PI * 2f;
            fieldRing.SetPosition(i, new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f));
        }
    }

    private static void RemoveCollider(GameObject target)
    {
        Collider collider = target.GetComponent<Collider>();
        if (collider != null)
            Destroy(collider);
    }

    private Vector3 RandomPointInSphere(float radius)
    {
        Vector3 point;
        int guard = 0;
        do
        {
            point = new Vector3(RandomRange(-1f, 1f), RandomRange(-1f, 1f), RandomRange(-1f, 1f));
            guard++;
        }
        while (point.sqrMagnitude > 1f && guard < 64);

        if (point.sqrMagnitude < 0.0001f)
            point = Vector3.right;

        return point.normalized * radius;
    }

    private Vector3 RandomDirection()
    {
        double u = rng.NextDouble() * 2.0 - 1.0;
        double theta = rng.NextDouble() * Math.PI * 2.0;
        double r = Math.Sqrt(Math.Max(0.0, 1.0 - u * u));
        return new Vector3((float)(r * Math.Cos(theta)), (float)u, (float)(r * Math.Sin(theta))).normalized;
    }

    private float RandomRange(float min, float max)
    {
        return min + (float)rng.NextDouble() * (max - min);
    }

    private void OnGUI()
    {
        EnsureStyles();

        Rect panel = new Rect(18f, 18f, 500f, 170f);
        Color previous = GUI.color;
        GUI.color = new Color(0.01f, 0.04f, 0.10f, 0.84f);
        GUI.DrawTexture(panel, Texture2D.whiteTexture);
        GUI.color = previous;

        float x = panel.x + 16f;
        float width = panel.width - 32f;

        GUI.Label(new Rect(x, panel.y + 12f, width, 28f), "BOIDS · 群体行为模拟", titleStyle);

        string status = paused ? "已暂停" : (attracting ? "聚拢模式" : "自由群集");
        GUI.Label(
            new Rect(x, panel.y + 48f, width, 24f),
            string.Format("个体：{0}    帧率：{1:F0} FPS    状态：{2}", boidCount, 1f / Mathf.Max(Time.unscaledDeltaTime, 0.0001f), status),
            bodyStyle
        );

        GUI.Label(new Rect(x, panel.y + 76f, width, 24f), "规则：分离 / 对齐 / 聚合  +  球形边界  +  屏幕空间力场", bodyStyle);
        GUI.Label(new Rect(x, panel.y + 104f, width, 56f), "鼠标移动：驱散（圆环范围内）    按住左键：聚拢    右键拖动：旋转视角\n空格：暂停    R：重置    ↑↓：增减个体", hintStyle);
    }

    private void EnsureStyles()
    {
        if (stylesReady && uiFont != null)
            return;

        if (uiFont == null)
        {
            try
            {
                uiFont = Font.CreateDynamicFontFromOSFont("Microsoft YaHei", 16);
            }
            catch (Exception)
            {
                uiFont = null;
            }

            if (uiFont == null)
                uiFont = GUI.skin.font;
        }

        titleStyle = new GUIStyle(GUI.skin.label)
        {
            font = uiFont,
            fontSize = 20,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft
        };
        titleStyle.normal.textColor = new Color(0.55f, 0.92f, 1f);

        bodyStyle = new GUIStyle(GUI.skin.label)
        {
            font = uiFont,
            fontSize = 14,
            alignment = TextAnchor.MiddleLeft
        };
        bodyStyle.normal.textColor = new Color(0.88f, 0.94f, 1f);

        hintStyle = new GUIStyle(bodyStyle)
        {
            fontSize = 12,
            wordWrap = true
        };
        hintStyle.normal.textColor = new Color(0.68f, 0.78f, 0.9f);

        stylesReady = true;
    }

    private void OnDestroy()
    {
        if (boidMesh != null)
            Destroy(boidMesh);
    }
}
