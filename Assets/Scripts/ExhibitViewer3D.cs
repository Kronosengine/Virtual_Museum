using System;
using UnityEngine;

// Полноэкранный (edge-to-edge 100%) 3D-осмотр любого экспоната по клавише C:
// - Живая 3D-сцена на весь экран (слой 30) с мягкой инерцией вращения и зума + ретро-голографическое кольцо-подиум
// - Никаких тяжёлых модальных коробок: полупрозрачный минималистичный HUD поверх живого 3D
// - Справа: складываемая полупрозрачная карточка с описанием и автором (можно скрыть в 1 клик)
// - ЛКМ в любом месте экрана: вращение 360°, Колёсико: плавный зум, R: сброс, C / Esc: выход
public class ExhibitViewer3D : MonoBehaviour
{
    private const int StudioLayer = 30;

    private static ExhibitViewer3D instance;

    public static bool IsOpen => instance != null && instance.active;
    public static int LastClosedAtFrame { get; private set; } = -1;

    private bool active;
    private Transform studioRoot;
    private Transform pivot;
    private Transform turntableRing;
    private Camera studioCam;
    private RenderTexture rt;
    private GameObject clonedModel;

    private string exhibitTitle = "";
    private string exhibitAuthor = "";
    private string exhibitDesc = "";
    private bool showInfoDrawer = true;
    private Vector2 descScroll;

    private float yaw = -28f, targetYaw = -28f;
    private float pitch = 15f, targetPitch = 15f;
    private float distance = 3.1f, targetDistance = 3.1f;
    private bool autoRotate = true;
    private bool dragging;
    private Vector2 lastMouse;
    private Rect infoDrawerRect;

    private GUIStyle bigTitleStyle, tagStyle, authorStyle, dockHintStyle;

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
        studioCam.backgroundColor = new Color(0.068f, 0.078f, 0.102f, 1f);
        studioCam.cullingMask = 1 << StudioLayer;
        studioCam.fieldOfView = 30f;
        studioCam.nearClipPlane = 0.05f;
        studioCam.farClipPlane = 60f;
        studioCam.allowHDR = true;

        // 3-точечный студийный свет (только на слой 30)
        MakeStudioLight("KeyLight", Quaternion.Euler(34f, -38f, 0f), new Color(1.0f, 0.96f, 0.90f), 1.40f);
        MakeStudioLight("FillLight", Quaternion.Euler(20f, 128f, 0f), new Color(0.78f, 0.88f, 1.0f), 0.72f);
        MakeStudioLight("RimLight", Quaternion.Euler(-16f, 165f, 0f), new Color(1.0f, 0.84f, 0.65f), 0.85f);

        // Тонкое техническое кольцо-подиум (эстетика MSX / Sony wireframe display) под объектом
        BuildTurntableRing();
    }

    void BuildTurntableRing()
    {
        GameObject ringGo = new GameObject("StudioTurntableRing");
        ringGo.transform.SetParent(studioRoot, false);
        ringGo.transform.localPosition = new Vector3(0f, -1.08f, 0f);
        turntableRing = ringGo.transform;

        Material lineMat = new Material(Shader.Find("Sprites/Default"));
        AddRingLine(ringGo.transform, "OuterRing", 1.32f, 72, new Color(0.92f, 0.90f, 0.84f, 0.24f), 0.012f, lineMat);
        AddRingLine(ringGo.transform, "InnerRing", 0.96f, 64, new Color(0.29f, 0.58f, 0.86f, 0.28f), 0.008f, lineMat);

        // 4 короткие градусные засечки по сторонам света
        for (int i = 0; i < 4; i++)
        {
            float ang = i * Mathf.PI * 0.5f;
            GameObject tick = new GameObject("Tick_" + i);
            tick.transform.SetParent(ringGo.transform, false);
            LineRenderer lr = tick.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.positionCount = 2;
            lr.startWidth = 0.012f;
            lr.endWidth = 0.012f;
            lr.sharedMaterial = lineMat;
            Color tc = i == 0 ? MuseumUITheme.TapeGreen : new Color(0.92f, 0.90f, 0.84f, 0.35f);
            lr.startColor = tc;
            lr.endColor = tc;
            lr.SetPosition(0, new Vector3(Mathf.Cos(ang) * 1.24f, 0f, Mathf.Sin(ang) * 1.24f));
            lr.SetPosition(1, new Vector3(Mathf.Cos(ang) * 1.44f, 0f, Mathf.Sin(ang) * 1.44f));
        }

        SetLayerRecursive(ringGo.transform, StudioLayer);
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
        for (int i = 0; i < segs; i++)
        {
            float a = ((float)i / segs) * Mathf.PI * 2f;
            lr.SetPosition(i, new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius));
        }
    }

    void MakeStudioLight(string name, Quaternion rot, Color col, float intensity)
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
    }

    public static void Open(RoomObject target, string resolvedDescription)
    {
        if (target == null) return;
        EnsureInstance().OpenInternal(target, resolvedDescription);
    }

    public static void Close(bool relockCursor = true)
    {
        if (instance != null && instance.active)
            instance.CloseInternal(relockCursor);
    }

    void OpenInternal(RoomObject target, string resolvedDescription)
    {
        EnsureStudio();
        CleanupModel();

        ObjectData d = target.data;
        exhibitTitle = d != null && !string.IsNullOrEmpty(d.label) ? d.label : (d != null && !string.IsNullOrEmpty(d.id) ? d.id : target.name);
        exhibitAuthor = d != null ? (d.author ?? "") : "";
        exhibitDesc = resolvedDescription ?? "";
        showInfoDrawer = !string.IsNullOrWhiteSpace(exhibitDesc) || !string.IsNullOrWhiteSpace(exhibitAuthor);
        descScroll = Vector2.zero;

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
            Bounds b = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++)
                if (rs[i] != null) b.Encapsulate(rs[i].bounds);

            float radius = Mathf.Max(b.extents.magnitude, 0.05f);
            float scaleFactor = 1.12f / radius;
            clonedModel.transform.localScale = Vector3.one * scaleFactor;

            Bounds b2 = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++)
                if (rs[i] != null) b2.Encapsulate(rs[i].bounds);

            Vector3 offset = pivot.position - b2.center;
            clonedModel.transform.position += offset;
            bottomY = (b2.min.y + offset.y) - pivot.position.y - 0.08f;
        }
        if (turntableRing != null)
            turntableRing.localPosition = new Vector3(0f, Mathf.Clamp(bottomY, -1.25f, -0.35f), 0f);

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
        targetYaw = -28f;
        targetPitch = 14f;
        targetDistance = 3.25f;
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

        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        if (autoRotate && !dragging)
            targetYaw += 16f * dt;

        // Плавная инерция вращения и зума
        float k = 1f - Mathf.Exp(-11f * dt);
        yaw = Mathf.Lerp(yaw, targetYaw, k);
        pitch = Mathf.Lerp(pitch, targetPitch, k);
        distance = Mathf.Lerp(distance, targetDistance, k);

        if (studioCam != null && pivot != null && rt != null)
        {
            // Лёгкий сдвиг центра влево, если открыта боковая карточка описания — предмет идеально сбалансирован в кадре!
            float horizShift = (showInfoDrawer && HasInfoContent()) ? 0.34f : 0f;
            Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 lookTarget = pivot.position + (rot * Vector3.right) * horizShift;
            studioCam.transform.position = lookTarget + rot * (Vector3.back * distance);
            studioCam.transform.LookAt(lookTarget);

            studioCam.targetTexture = rt;
            studioCam.Render();
            studioCam.targetTexture = null;
        }
    }

    bool HasInfoContent() => !string.IsNullOrWhiteSpace(exhibitDesc) || !string.IsNullOrWhiteSpace(exhibitAuthor);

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
        bigTitleStyle.normal.textColor = MuseumUITheme.IvoryText;

        tagStyle = new GUIStyle(MuseumUITheme.HeaderBrass) { fontSize = 12 };
        authorStyle = new GUIStyle(MuseumUITheme.TopBarLabel) { fontSize = 14 };
        dockHintStyle = new GUIStyle(MuseumUITheme.TopBarLabel) { fontSize = 12, alignment = TextAnchor.MiddleLeft };
    }

    void OnGUI()
    {
        if (!active || ServerLoadingUI.IsFullCoverActive) return;
        EnsureStyles();
        GUI.depth = -200;

        float w = Screen.width;
        float h = Screen.height;
        EnsureRenderTexture((int)w, (int)h);

        // 1. Полноэкранный живой 3D-рендер edge-to-edge (на 100% экрана!)
        Rect full = new Rect(0f, 0f, w, h);
        if (rt != null)
            GUI.DrawTexture(full, rt, ScaleMode.StretchToFill, false);

        // 2. События вращения/зума по всему экрану (кроме правой карточки описания)
        bool hasInfo = HasInfoContent();
        float drawerW = Mathf.Clamp(w * 0.26f, 300f, 400f);
        infoDrawerRect = (hasInfo && showInfoDrawer)
            ? new Rect(w - drawerW - 24f, 84f, drawerW, h - 168f)
            : Rect.zero;

        Event e = Event.current;
        bool overDrawer = hasInfo && showInfoDrawer && infoDrawerRect.Contains(e.mousePosition);
        bool overBottomDock = e.mousePosition.y > h - 78f;
        bool overTopRight = e.mousePosition.y < 76f && e.mousePosition.x > w - 240f;

        if (e.type == EventType.MouseDown && e.button == 0 && !overDrawer && !overBottomDock && !overTopRight)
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
            targetPitch = Mathf.Clamp(targetPitch + delta.y * 0.42f, -72f, 72f);
            e.Use();
        }
        else if (e.type == EventType.ScrollWheel && !overDrawer)
        {
            targetDistance = Mathf.Clamp(targetDistance + e.delta.y * 0.16f, 1.35f, 5.6f);
            e.Use();
        }

        // 3. Лёгкий плавающий заголовок сверху слева (без тяжёлых коробок!)
        float topY = MuseumAppUI.IsTopBarVisible ? (MuseumAppUI.TopBarHeight + 18f) : 24f;
        MuseumUITheme.DrawCassetteRibbon(new Rect(28f, topY, 64f, 3f), 0.95f);
        GUI.Label(new Rect(28f, topY + 8f, 340f, 18f), "3D-ОСМОТР ЭКСПОНАТА  //  STUDIO VIEW", tagStyle);
        GUI.Label(new Rect(28f, topY + 28f, Mathf.Min(640f, w - 300f), 36f), exhibitTitle, bigTitleStyle);
        if (!string.IsNullOrWhiteSpace(exhibitAuthor))
            GUI.Label(new Rect(28f, topY + 64f, 420f, 22f), "АВТОР: " + exhibitAuthor, authorStyle);

        // 4. Кнопка «Закрыть» сверху справа
        if (GUI.Button(new Rect(w - 178f, topY, 150f, 36f), "✕ ЗАКРЫТЬ (C)", MuseumUITheme.ButtonDanger))
        {
            CloseInternal(true);
            return;
        }

        // 5. Полупрозрачная боковая карточка описания справа (складывается в 1 клик!)
        if (hasInfo && showInfoDrawer)
        {
            MuseumUITheme.DrawWoodPanel(infoDrawerRect, 0.78f, true);
            GUILayout.BeginArea(new Rect(infoDrawerRect.x + 18f, infoDrawerRect.y + 16f, infoDrawerRect.width - 36f, infoDrawerRect.height - 32f));
            GUILayout.Label("ИНФОРМАЦИЯ ОБ ЭКСПОНАТЕ", MuseumUITheme.HeaderBrass);
            if (!string.IsNullOrWhiteSpace(exhibitAuthor))
            {
                GUILayout.Space(4f);
                GUILayout.Label("Автор: " + exhibitAuthor, MuseumUITheme.SmallCream);
            }
            GUILayout.Space(8f);
            descScroll = GUILayout.BeginScrollView(descScroll, GUILayout.ExpandHeight(true));
            GUILayout.Label(string.IsNullOrWhiteSpace(exhibitDesc) ? "Описание отсутствует." : exhibitDesc, MuseumUITheme.BodyCream);
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        // 6. Компактная плавающая нижняя панель управления по центру
        float dockW = hasInfo ? 690f : 560f;
        dockW = Mathf.Min(dockW, w - 32f);
        Rect dock = new Rect((w - dockW) * 0.5f, h - 62f, dockW, 44f);
        MuseumUITheme.DrawWoodPanel(dock, 0.82f, false);

        float x = dock.x + 14f;
        float by = dock.y + 7f;
        float zoomMul = 3.25f / Mathf.Max(distance, 0.1f);
        GUI.Label(new Rect(x, dock.y + 4f, 260f, 36f), $"ЛКМ — вращать  ·  Колесо — зум ({zoomMul:0.0}x)", dockHintStyle);

        float rx = dock.xMax - 12f;
        if (hasInfo)
        {
            rx -= 126f;
            if (GUI.Button(new Rect(rx, by, 126f, 30f), showInfoDrawer ? "СКРЫТЬ ТЕКСТ" : "ПОКАЗАТЬ ТЕКСТ", showInfoDrawer ? MuseumUITheme.ButtonFilterActive : MuseumUITheme.ButtonSmall))
                showInfoDrawer = !showInfoDrawer;
            rx -= 8f;
        }
        rx -= 104f;
        if (GUI.Button(new Rect(rx, by, 104f, 30f), "СБРОС (R)", MuseumUITheme.ButtonSmall))
            ResetCamera(false);
        rx -= 8f;

        rx -= 136f;
        if (GUI.Button(new Rect(rx, by, 136f, 30f), autoRotate ? "■ ВРАЩ.: ВКЛ" : "▸ АВТОВРАЩ.", autoRotate ? MuseumUITheme.ButtonFilterActive : MuseumUITheme.ButtonSmall))
            autoRotate = !autoRotate;
    }
}
