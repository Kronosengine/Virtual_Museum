using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Полноэкранный (edge-to-edge 100%) 3D-осмотр любого экспоната по клавише C:
// - Настоящая светлая архитектурная 3D-студия (слой 30) с тёплым направленным солнцем справа,
//   мягкими реальными тенями на подиум, диагональными солнечными лучами и отражениями!
// - Экспонат строго по центру экрана (никаких боковых текстовых окон — описание живёт на F).
// - В правом нижнем углу — аккуратные подсказки управления в стиле Cassette Futurism (поддерживают клик и клавиатуру).
public class ExhibitViewer3D : MonoBehaviour
{
    private const int StudioLayer = 30;

    private static ExhibitViewer3D instance;

    public static bool IsOpen => instance != null && instance.active;
    public static int LastClosedAtFrame { get; private set; } = -1;

    private bool active;
    private Transform studioRoot;
    private Transform pivot;
    private Transform studioFloorRoot;
    private Transform sunShaftsRoot;
    private Camera studioCam;
    private ReflectionProbe studioProbe;
    private RenderTexture rt;
    private GameObject clonedModel;
    private Texture2D sunRayTex;

    private string exhibitTitle = "";
    private string exhibitAuthor = "";

    private float yaw = -26f, targetYaw = -26f;
    private float pitch = 14f, targetPitch = 14f;
    private float distance = 3.15f, targetDistance = 3.15f;
    private bool autoRotate = true;
    private bool dragging;
    private Vector2 lastMouse;

    private GUIStyle bigTitleStyle, tagStyle, authorStyle;
    private readonly List<MuseumUITheme.ControlHint> hudHints = new List<MuseumUITheme.ControlHint>(6);

    static ExhibitViewer3D EnsureInstance()
    {
        if (instance != null) return instance;
        GameObject go = new GameObject("ExhibitViewer3D");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<ExhibitViewer3D>();
        return instance;
    }

    void EnsureStudio()
    {
        if (studioRoot != null) return;

        GameObject rootGo = new GameObject("ExhibitStudioRig");
        rootGo.transform.SetParent(transform, false);
        rootGo.transform.position = new Vector3(0f, -4500f, 0f);
        studioRoot = rootGo.transform;

        GameObject pivGo = new GameObject("ExhibitPivot");
        pivGo.transform.SetParent(studioRoot, false);
        pivot = pivGo.transform;

        GameObject camGo = new GameObject("ExhibitStudioCam");
        camGo.transform.SetParent(studioRoot, false);
        studioCam = camGo.AddComponent<Camera>();
        studioCam.enabled = false;
        studioCam.clearFlags = CameraClearFlags.SolidColor;
        studioCam.backgroundColor = new Color(0.795f, 0.768f, 0.722f, 1f); // мягкий тёплый известняк (без пересвета!)
        studioCam.cullingMask = 1 << StudioLayer;
        studioCam.fieldOfView = 30f;
        studioCam.nearClipPlane = 0.05f;
        studioCam.farClipPlane = 80f;
        studioCam.allowHDR = false;                                        // убирает линейный пересвет пола в чистый белый!

        // 1. ГЛАВНОЕ ТЁПЛОЕ СОЛНЦЕ СПРАВА-СВЕРХУ С ВЫРАЗИТЕЛЬНОЙ МЯГКОЙ ТЕНЬЮ НА ПОДИУМ И ПОЛ
        Light keySun = MakeStudioLight("StudioSunRight", Quaternion.Euler(34f, -58f, 0f), new Color(1.00f, 0.92f, 0.78f), 1.18f);
        keySun.shadows = LightShadows.Soft;
        keySun.shadowStrength = 0.68f;
        keySun.shadowBias = 0.015f;
        keySun.shadowNormalBias = 0.12f;
        keySun.shadowResolution = LightShadowResolution.VeryHigh;

        // 2. Деликатный прохладный заполняющий свет слева (даёт объём без выжигания теней)
        MakeStudioLight("StudioSkyFillLeft", Quaternion.Euler(24f, 122f, 0f), new Color(0.76f, 0.85f, 0.98f), 0.28f);

        // 3. Мягкий золотистый контровой рим-свет сзади-справа для контура экспоната
        MakeStudioLight("StudioWarmRim", Quaternion.Euler(14f, -148f, 0f), new Color(1.00f, 0.84f, 0.60f), 0.36f);

        // 4. Светлая галерейная студия: матовый каменный пол-тенеприёмник + подиум (откалиброваны без пересвета!)
        BuildGalleryStage();

        // 5. Тонкие диагональные солнечные лучи справа сверху
        BuildSunbeamShafts();

        // 6. Студийный ReflectionProbe (мягкие тёплые отражения для золота и дерева)
        GameObject probeGo = new GameObject("StudioProbe");
        probeGo.transform.SetParent(studioRoot, false);
        probeGo.transform.localPosition = new Vector3(0f, 0.4f, 0f);
        studioProbe = probeGo.AddComponent<ReflectionProbe>();
        studioProbe.mode = ReflectionProbeMode.Realtime;
        studioProbe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
        studioProbe.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
        studioProbe.cullingMask = 1 << StudioLayer;
        studioProbe.clearFlags = ReflectionProbeClearFlags.SolidColor;
        studioProbe.backgroundColor = new Color(0.80f, 0.77f, 0.72f, 1f);
        studioProbe.size = new Vector3(14f, 14f, 14f);
        studioProbe.resolution = 128;
        studioProbe.intensity = 0.85f;
        studioProbe.boxProjection = false;
    }

    void BuildGalleryStage()
    {
        GameObject stageGo = new GameObject("StudioFloorStage");
        stageGo.transform.SetParent(studioRoot, false);
        stageGo.transform.localPosition = new Vector3(0f, -1.05f, 0f);
        studioFloorRoot = stageGo.transform;

        // Широкий матовый каменный пол (альбедо 0.56 — идеально держит мягкую тень без белого пересвета!)
        GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        floor.name = "StudioFloor";
        DestroyImmediate(floor.GetComponent<Collider>());
        floor.transform.SetParent(stageGo.transform, false);
        floor.transform.localPosition = new Vector3(0f, -0.05f, 0f);
        floor.transform.localScale = new Vector3(36f, 0.05f, 36f);
        Renderer floorR = floor.GetComponent<Renderer>();
        Material floorMat = new Material(Shader.Find("Standard"));
        floorMat.color = new Color(0.61f, 0.585f, 0.545f, 1f);
        floorMat.SetFloat("_Metallic", 0.02f);
        floorMat.SetFloat("_Glossiness", 0.14f);
        floorR.sharedMaterial = floorMat;
        floorR.shadowCastingMode = ShadowCastingMode.Off;
        floorR.receiveShadows = true;

        // Минималистичный круглый выставочный подиум прямо под экспонатом (светлее пола на тон)
        GameObject plinth = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        plinth.name = "GalleryPlinth";
        DestroyImmediate(plinth.GetComponent<Collider>());
        plinth.transform.SetParent(stageGo.transform, false);
        plinth.transform.localPosition = new Vector3(0f, 0.015f, 0f);
        plinth.transform.localScale = new Vector3(2.55f, 0.018f, 2.55f);
        Renderer plinthR = plinth.GetComponent<Renderer>();
        Material plinthMat = new Material(Shader.Find("Standard"));
        plinthMat.color = new Color(0.71f, 0.685f, 0.642f, 1f);
        plinthMat.SetFloat("_Metallic", 0.04f);
        plinthMat.SetFloat("_Glossiness", 0.25f);
        plinthR.sharedMaterial = plinthMat;
        plinthR.shadowCastingMode = ShadowCastingMode.Off;
        plinthR.receiveShadows = true;

        // Тонкая градусная окружность по краю подиума
        Material lineMat = new Material(Shader.Find("Sprites/Default"));
        AddRingLine(stageGo.transform, "OuterRing", 1.38f, 72, new Color(0.18f, 0.19f, 0.22f, 0.25f), 0.008f, lineMat);
        AddRingLine(stageGo.transform, "AccentRing", 1.31f, 72, new Color(0.78f, 0.50f, 0.20f, 0.35f), 0.005f, lineMat);

        // Тёплое световое пятно от окна справа на фоне
        sunRayTex = BuildSoftSunBeamTexture(128, 128);
        GameObject sunGlow = GameObject.CreatePrimitive(PrimitiveType.Quad);
        sunGlow.name = "RightSunWindowGlow";
        DestroyImmediate(sunGlow.GetComponent<Collider>());
        sunGlow.transform.SetParent(studioRoot, false);
        sunGlow.transform.localPosition = new Vector3(5.8f, 3.4f, 6.2f);
        sunGlow.transform.localScale = new Vector3(11f, 11f, 1f);
        sunGlow.transform.LookAt(studioRoot.position + new Vector3(-2f, -0.5f, -4f));
        Renderer glowR = sunGlow.GetComponent<Renderer>();
        Material glowMat = new Material(Shader.Find("Sprites/Default"));
        glowMat.mainTexture = sunRayTex;
        glowMat.color = new Color(1.00f, 0.90f, 0.72f, 0.30f);
        glowR.sharedMaterial = glowMat;
        glowR.shadowCastingMode = ShadowCastingMode.Off;
        glowR.receiveShadows = false;

        SetLayerRecursive(stageGo.transform, StudioLayer);
        SetLayerRecursive(sunGlow.transform, StudioLayer);
    }

    void BuildSunbeamShafts()
    {
        GameObject shafts = new GameObject("StudioSunShafts");
        shafts.transform.SetParent(studioRoot, false);
        sunShaftsRoot = shafts.transform;

        if (sunRayTex == null) sunRayTex = BuildSoftSunBeamTexture(128, 128);
        Material rayMat = new Material(Shader.Find("Sprites/Default"));
        rayMat.mainTexture = sunRayTex;
        rayMat.color = new Color(1.00f, 0.92f, 0.74f, 0.10f);

        Vector3[] positions =
        {
            new Vector3(1.55f, 1.35f, 1.25f),
            new Vector3(2.25f, 1.65f, 0.40f),
            new Vector3(0.95f, 1.15f, 2.05f),
        };
        Vector3[] scales =
        {
            new Vector3(2.1f, 7.5f, 1f),
            new Vector3(1.5f, 7.2f, 1f),
            new Vector3(1.8f, 6.8f, 1f),
        };

        for (int i = 0; i < positions.Length; i++)
        {
            GameObject q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = "SunBeam_" + i;
            DestroyImmediate(q.GetComponent<Collider>());
            q.transform.SetParent(shafts.transform, false);
            q.transform.localPosition = positions[i];
            q.transform.localRotation = Quaternion.Euler(6f, -18f, 34f); // диагональные лучи сверху-справа вниз-влево
            q.transform.localScale = scales[i];
            Renderer qr = q.GetComponent<Renderer>();
            qr.sharedMaterial = rayMat;
            qr.shadowCastingMode = ShadowCastingMode.Off;
            qr.receiveShadows = false;
        }

        SetLayerRecursive(shafts.transform, StudioLayer);
    }

    static Texture2D BuildSoftSunBeamTexture(int w, int h)
    {
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        Color[] px = new Color[w * h];
        for (int y = 0; y < h; y++)
        {
            float v = (y + 0.5f) / h;
            float fadeY = Mathf.Sin(v * Mathf.PI) * Mathf.Lerp(0.35f, 1.0f, v);
            for (int x = 0; x < w; x++)
            {
                float u = (x + 0.5f) / w;
                float dx = (u - 0.5f) * 2f;
                float fadeX = Mathf.Pow(Mathf.Clamp01(1f - dx * dx), 2.2f);
                float a = fadeX * fadeY;
                px[y * w + x] = new Color(1f, 1f, 1f, a);
            }
        }
        tex.SetPixels(px);
        tex.Apply();
        return tex;
    }

    static void AddRingLine(Transform parent, string name, float radius, int segs, Color col, float width, Material mat)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        LineRenderer lr = go.AddComponent<LineRenderer>();
        lr.useWorldSpace = false;
        lr.loop = true;
        lr.positionCount = segs;
        lr.startWidth = width;
        lr.endWidth = width;
        lr.sharedMaterial = mat;
        lr.startColor = col;
        lr.endColor = col;
        lr.shadowCastingMode = ShadowCastingMode.Off;
        lr.receiveShadows = false;
        for (int i = 0; i < segs; i++)
        {
            float a = ((float)i / segs) * Mathf.PI * 2f;
            lr.SetPosition(i, new Vector3(Mathf.Cos(a) * radius, 0.036f, Mathf.Sin(a) * radius));
        }
    }

    Light MakeStudioLight(string name, Quaternion rot, Color col, float intensity)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(studioRoot, false);
        go.transform.rotation = rot;
        Light l = go.AddComponent<Light>();
        l.type = LightType.Directional;
        l.color = col;
        l.intensity = intensity;
        l.shadows = LightShadows.None;
        l.cullingMask = 1 << StudioLayer;
        return l;
    }

    public static void Open(RoomObject target, string resolvedDescription = "")
    {
        if (target == null) return;
        EnsureInstance().OpenInternal(target);
    }

    public static void Close(bool relockCursor = true)
    {
        if (instance != null && instance.active)
            instance.CloseInternal(relockCursor);
    }

    void OpenInternal(RoomObject target)
    {
        EnsureStudio();
        CleanupModel();

        ObjectData d = target.data;
        exhibitTitle = d != null && !string.IsNullOrEmpty(d.label) ? d.label : (d != null && !string.IsNullOrEmpty(d.id) ? d.id : target.name);
        exhibitAuthor = d != null ? (d.author ?? "") : "";

        clonedModel = Instantiate(target.gameObject);
        clonedModel.name = "InspectedExhibitClone";
        clonedModel.transform.SetParent(pivot, false);
        clonedModel.transform.localPosition = Vector3.zero;
        clonedModel.transform.localRotation = Quaternion.identity;
        clonedModel.transform.localScale = Vector3.one;

        foreach (Collider c in clonedModel.GetComponentsInChildren<Collider>(true)) DestroyImmediate(c);
        foreach (Light l in clonedModel.GetComponentsInChildren<Light>(true)) DestroyImmediate(l);
        foreach (Camera c in clonedModel.GetComponentsInChildren<Camera>(true)) DestroyImmediate(c);
        foreach (AudioSource a in clonedModel.GetComponentsInChildren<AudioSource>(true)) DestroyImmediate(a);
        foreach (RoomObject ro in clonedModel.GetComponentsInChildren<RoomObject>(true)) DestroyImmediate(ro);
        foreach (BilliardTableController bt in clonedModel.GetComponentsInChildren<BilliardTableController>(true)) DestroyImmediate(bt);
        foreach (BilliardCueRack cr in clonedModel.GetComponentsInChildren<BilliardCueRack>(true)) DestroyImmediate(cr);

        SetLayerRecursive(clonedModel.transform, StudioLayer);

        float bottomY = -1.0f;
        Renderer[] rs = clonedModel.GetComponentsInChildren<Renderer>(true);
        if (rs.Length > 0)
        {
            foreach (Renderer r in rs)
            {
                if (r == null) continue;
                r.shadowCastingMode = ShadowCastingMode.On;
                r.receiveShadows = true;
                r.reflectionProbeUsage = ReflectionProbeUsage.BlendProbes;
            }

            Bounds b = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++)
                if (rs[i] != null) b.Encapsulate(rs[i].bounds);

            float radius = Mathf.Max(b.extents.magnitude, 0.05f);
            float scaleFactor = 1.10f / radius;
            clonedModel.transform.localScale = Vector3.one * scaleFactor;

            Bounds b2 = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++)
                if (rs[i] != null) b2.Encapsulate(rs[i].bounds);

            Vector3 offset = pivot.position - b2.center;
            clonedModel.transform.position += offset;
            bottomY = (b2.min.y + offset.y) - pivot.position.y - 0.036f;
        }
        if (studioFloorRoot != null)
            studioFloorRoot.localPosition = new Vector3(0f, Mathf.Clamp(bottomY, -1.25f, -0.25f), 0f);

        if (studioProbe != null)
            studioProbe.RenderProbe();

        EnsureRenderTexture(Screen.width, Screen.height);
        ResetCamera(true);
        active = true;
        dragging = false;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    void CloseInternal(bool relockCursor)
    {
        active = false;
        dragging = false;
        LastClosedAtFrame = Time.frameCount;
        CleanupModel();

        if (relockCursor && !MuseumAppUI.BlocksGameplayInput)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }

    void ResetCamera(bool instant = false)
    {
        targetYaw = -26f;
        targetPitch = 14f;
        targetDistance = 3.20f;
        if (instant)
        {
            yaw = targetYaw;
            pitch = targetPitch;
            distance = targetDistance;
        }
    }

    void EnsureRenderTexture(int w, int h)
    {
        w = Mathf.Clamp(w, 640, 2560);
        h = Mathf.Clamp(h, 360, 1440);
        if (rt != null && rt.width == w && rt.height == h) return;
        if (rt != null)
        {
            studioCam.targetTexture = null;
            rt.Release();
            Destroy(rt);
        }
        rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
        rt.antiAliasing = 4;
        rt.filterMode = FilterMode.Bilinear;
        rt.Create();
    }

    void CleanupModel()
    {
        if (clonedModel != null)
        {
            Destroy(clonedModel);
            clonedModel = null;
        }
    }

    void OnDestroy()
    {
        CleanupModel();
        if (rt != null)
        {
            if (studioCam != null) studioCam.targetTexture = null;
            rt.Release();
            Destroy(rt);
            rt = null;
        }
        if (instance == this) instance = null;
    }

    static void SetLayerRecursive(Transform t, int layer)
    {
        t.gameObject.layer = layer;
        for (int i = 0; i < t.childCount; i++)
            SetLayerRecursive(t.GetChild(i), layer);
    }

    void Update()
    {
        if (!active) return;

        if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.C))
        {
            CloseInternal(true);
            return;
        }
        if (Input.GetKeyDown(KeyCode.R))
            ResetCamera(false);
        if (Input.GetKeyDown(KeyCode.Space))
            autoRotate = !autoRotate;

        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        if (autoRotate && !dragging)
            targetYaw += 16f * dt;

        float k = 1f - Mathf.Exp(-11f * dt);
        yaw = Mathf.Lerp(yaw, targetYaw, k);
        pitch = Mathf.Lerp(pitch, targetPitch, k);
        distance = Mathf.Lerp(distance, targetDistance, k);

        if (studioCam != null && pivot != null && rt != null)
        {
            // Плавный солнечный свет и чистая центровка экспоната
            Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 lookTarget = pivot.position;
            studioCam.transform.position = lookTarget + rot * (Vector3.back * distance);
            studioCam.transform.LookAt(lookTarget);

            // Временно подставляем светлый тёплый студийный ambient и отражения только на время рендера studioCam
            AmbientMode prevMode = RenderSettings.ambientMode;
            Color prevSky = RenderSettings.ambientSkyColor;
            Color prevEq = RenderSettings.ambientEquatorColor;
            Color prevGnd = RenderSettings.ambientGroundColor;
            DefaultReflectionMode prevReflMode = RenderSettings.defaultReflectionMode;
            Texture prevReflTex = RenderSettings.customReflectionTexture;

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.32f, 0.34f, 0.38f);
            RenderSettings.ambientEquatorColor = new Color(0.26f, 0.24f, 0.21f);
            RenderSettings.ambientGroundColor = new Color(0.18f, 0.16f, 0.14f);
            if (studioProbe != null && studioProbe.texture != null)
            {
                RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
                RenderSettings.customReflectionTexture = studioProbe.texture;
            }

            studioCam.targetTexture = rt;
            studioCam.Render();
            studioCam.targetTexture = null;

            RenderSettings.ambientMode = prevMode;
            RenderSettings.ambientSkyColor = prevSky;
            RenderSettings.ambientEquatorColor = prevEq;
            RenderSettings.ambientGroundColor = prevGnd;
            RenderSettings.defaultReflectionMode = prevReflMode;
            RenderSettings.customReflectionTexture = prevReflTex;
        }
    }

    void EnsureStyles()
    {
        MuseumUITheme.EnsureInitialized();
        if (bigTitleStyle != null) return;

        bigTitleStyle = new GUIStyle(GUI.skin.label)
        {
            font = MuseumUITheme.SansBoldFont ?? MuseumUITheme.MonoBoldFont,
            fontSize = 26,
            wordWrap = true
        };
        bigTitleStyle.normal.textColor = MuseumUITheme.InkGraphite;

        tagStyle = new GUIStyle(MuseumUITheme.HeaderBrass) { fontSize = 12 };
        authorStyle = new GUIStyle(MuseumUITheme.TopBarLabel) { fontSize = 14 };
    }

    void OnGUI()
    {
        if (!active || ServerLoadingUI.IsFullCoverActive) return;
        EnsureStyles();
        GUI.depth = -200;

        float w = Screen.width;
        float h = Screen.height;
        EnsureRenderTexture((int)w, (int)h);

        // 1. Полноэкранный 3D-рендер солнечной галерейной студии
        Rect full = new Rect(0f, 0f, w, h);
        if (rt != null)
            GUI.DrawTexture(full, rt, ScaleMode.StretchToFill, false);

        // 2. События вращения/зума по всему экрану (кроме зоны правого нижнего меню управления)
        Event e = Event.current;
        bool overControls = e.mousePosition.x > w - 340f && e.mousePosition.y > h - 220f;

        if (e.type == EventType.MouseDown && e.button == 0 && !overControls)
        {
            dragging = true;
            autoRotate = false;
            lastMouse = e.mousePosition;
            e.Use();
        }
        else if (e.type == EventType.MouseUp && e.button == 0)
        {
            dragging = false;
        }
        else if (e.type == EventType.MouseDrag && dragging)
        {
            Vector2 delta = e.mousePosition - lastMouse;
            lastMouse = e.mousePosition;
            targetYaw += delta.x * 0.52f;
            targetPitch = Mathf.Clamp(targetPitch + delta.y * 0.42f, -68f, 70f);
            e.Use();
        }
        else if (e.type == EventType.ScrollWheel)
        {
            targetDistance = Mathf.Clamp(targetDistance + e.delta.y * 0.16f, 1.35f, 5.6f);
            e.Use();
        }

        // 3. Минималистичный заголовок сверху слева (без лишних коробок и перекрытий!)
        float topY = MuseumAppUI.IsTopBarVisible ? (MuseumAppUI.TopBarHeight + 20f) : 26f;
        MuseumUITheme.DrawCassetteRibbon(new Rect(28f, topY, 68f, 3f), 0.95f);
        GUI.Label(new Rect(28f, topY + 8f, 340f, 18f), "3D-ОСМОТР ЭКСПОНАТА  //  STUDIO LIGHT", tagStyle);
        GUI.Label(new Rect(28f, topY + 28f, Mathf.Min(680f, w - 80f), 36f), exhibitTitle, bigTitleStyle);
        if (!string.IsNullOrWhiteSpace(exhibitAuthor))
            GUI.Label(new Rect(28f, topY + 64f, 420f, 22f), "АВТОР: " + exhibitAuthor, authorStyle);

        // 4. Парящий правый нижний стек управления (без коробок, единый шрифт, векторные контуры клавиш!)
        float zoomMul = 3.20f / Mathf.Max(distance, 0.1f);
        hudHints.Clear();
        hudHints.Add(new MuseumUITheme.ControlHint("ЛКМ", "Вращать 360°", MuseumUITheme.StudioInkSlate));
        hudHints.Add(new MuseumUITheme.ControlHint("КОЛЕСО", $"Масштаб ({zoomMul:0.0}x)", MuseumUITheme.StudioInkCyan));
        hudHints.Add(new MuseumUITheme.ControlHint("SPACE", autoRotate ? "Автовращение: вкл" : "Автовращение: выкл", MuseumUITheme.StudioInkMint));
        hudHints.Add(new MuseumUITheme.ControlHint("R", "Сбросить ракурс", MuseumUITheme.StudioInkAmber));
        hudHints.Add(new MuseumUITheme.ControlHint("C", "Закрыть осмотр", MuseumUITheme.StudioInkCoral));

        int clicked = MuseumUITheme.DrawBottomRightControls(w, h, "УПРАВЛЕНИЕ // 3D", hudHints, true, true);
        if (clicked == 2) autoRotate = !autoRotate;
        else if (clicked == 3) ResetCamera(false);
        else if (clicked == 4) CloseInternal(true);
    }
}
