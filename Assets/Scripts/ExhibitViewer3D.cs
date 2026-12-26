using System;
using UnityEngine;
using UnityEngine.Rendering;

// Полноэкранный 3D-осмотр любого экспоната по клавише C:
// Изолированная студийная камера (слой 30) рендерит живую 3D-модель в RenderTexture:
// - ЛКМ + перетаскивание: вращение на 360° по горизонтали и вертикали
// - Колёсико мыши: плавный зум
// - R / кнопка: сброс ракурса, плюс опция мягкого автовращения
// - Справа: название, автор и полное описание экспоната
public class ExhibitViewer3D : MonoBehaviour
{
    private const int StudioLayer = 30; // отдельный слой (31 занят PreviewRenderer)

    private static ExhibitViewer3D instance;

    public static bool IsOpen => instance != null && instance.active;
    public static int LastClosedAtFrame { get; private set; } = -1;

    private bool active;
    private Transform studioRoot;
    private Transform pivot;
    private Camera studioCam;
    private RenderTexture rt;
    private GameObject clonedModel;

    private string exhibitTitle = "";
    private string exhibitAuthor = "";
    private string exhibitDesc = "";
    private Vector2 descScroll;

    private float yaw = -28f;
    private float pitch = 16f;
    private float distance = 2.65f;
    private bool autoRotate = false;
    private bool dragging;
    private Vector2 lastMouse;
    private Rect viewportRect;

    private GUIStyle titleStyle, authorStyle, hintStyle;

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
        studioCam.backgroundColor = new Color(0.145f, 0.155f, 0.175f, 1f);
        studioCam.cullingMask = 1 << StudioLayer;
        studioCam.fieldOfView = 32f;
        studioCam.nearClipPlane = 0.05f;
        studioCam.farClipPlane = 50f;
        studioCam.allowHDR = true;

        // 3-точечный студийный свет только на слой 30
        MakeStudioLight("KeyLight", Quaternion.Euler(36f, -38f, 0f), new Color(1.0f, 0.96f, 0.90f), 1.35f);
        MakeStudioLight("FillLight", Quaternion.Euler(22f, 130f, 0f), new Color(0.84f, 0.90f, 1.0f), 0.65f);
        MakeStudioLight("RimLight", Quaternion.Euler(-18f, 170f, 0f), new Color(1.0f, 0.85f, 0.68f), 0.75f);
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
        ExhibitViewer3D v = EnsureInstance();
        v.OpenInternal(target, resolvedDescription);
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
        descScroll = Vector2.zero;

        // Клонируем визуальную иерархию экспоната
        clonedModel = Instantiate(target.gameObject);
        clonedModel.name = "InspectedExhibitClone";
        clonedModel.transform.SetParent(pivot, false);
        clonedModel.transform.localPosition = Vector3.zero;
        clonedModel.transform.localRotation = Quaternion.identity;
        clonedModel.transform.localScale = Vector3.one;

        // Удаляем интерактивные/физические компоненты у клона (оставляем чистую геометрию)
        foreach (Collider c in clonedModel.GetComponentsInChildren<Collider>(true)) DestroyImmediate(c);
        foreach (Light l in clonedModel.GetComponentsInChildren<Light>(true)) DestroyImmediate(l);
        foreach (Camera c in clonedModel.GetComponentsInChildren<Camera>(true)) DestroyImmediate(c);
        foreach (AudioSource a in clonedModel.GetComponentsInChildren<AudioSource>(true)) DestroyImmediate(a);
        foreach (RoomObject ro in clonedModel.GetComponentsInChildren<RoomObject>(true)) DestroyImmediate(ro);
        foreach (BilliardTableController bt in clonedModel.GetComponentsInChildren<BilliardTableController>(true)) DestroyImmediate(bt);
        foreach (BilliardCueRack cr in clonedModel.GetComponentsInChildren<BilliardCueRack>(true)) DestroyImmediate(cr);

        SetLayerRecursive(clonedModel.transform, StudioLayer);

        // Нормализуем масштаб и центрируем по реальным границам рендереров
        Renderer[] rs = clonedModel.GetComponentsInChildren<Renderer>(true);
        if (rs.Length > 0)
        {
            Bounds b = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++)
            {
                if (rs[i] != null) b.Encapsulate(rs[i].bounds);
            }
            float radius = Mathf.Max(b.extents.magnitude, 0.05f);
            float scaleFactor = 1.05f / radius;
            clonedModel.transform.localScale = Vector3.one * scaleFactor;

            // Пересчитываем центр после масштабирования и совмещаем с pivot
            Bounds b2 = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++)
                if (rs[i] != null) b2.Encapsulate(rs[i].bounds);
            Vector3 offset = pivot.position - b2.center;
            clonedModel.transform.position += offset;
        }

        EnsureRenderTexture(960, 760);
        ResetCamera();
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

    void ResetCamera()
    {
        yaw = -28f;
        pitch = 16f;
        distance = 3.2f;
    }

    void EnsureRenderTexture(int w, int h)
    {
        w = Mathf.Clamp(w, 320, 1440);
        h = Mathf.Clamp(h, 240, 1080);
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
            ResetCamera();

        if (autoRotate && !dragging)
            yaw += 24f * Time.unscaledDeltaTime;

        // Обновляем позицию камеры по орбите и рендерим кадр
        if (studioCam != null && pivot != null && rt != null)
        {
            Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 offset = rot * (Vector3.back * distance);
            studioCam.transform.position = pivot.position + offset;
            studioCam.transform.LookAt(pivot.position);

            studioCam.targetTexture = rt;
            studioCam.Render();
            studioCam.targetTexture = null;
        }
    }

    void EnsureStyles()
    {
        MuseumUITheme.EnsureInitialized();
        if (titleStyle != null) return;

        titleStyle = new GUIStyle(MuseumUITheme.ParchmentTitle) { fontSize = 18 };
        authorStyle = new GUIStyle(MuseumUITheme.HeaderBrass) { fontSize = 13 };
        hintStyle = new GUIStyle(MuseumUITheme.SmallCream) { fontSize = 12, alignment = TextAnchor.MiddleLeft };
    }

    void OnGUI()
    {
        if (!active || ServerLoadingUI.IsFullCoverActive) return;
        EnsureStyles();
        GUI.depth = -200;

        float w = Screen.width;
        float h = Screen.height;
        float topOffset = MuseumAppUI.IsTopBarVisible ? MuseumAppUI.TopBarHeight : 0f;

        // Затемнение позади студийного окна
        GUI.color = new Color(0.05f, 0.06f, 0.08f, 0.62f);
        GUI.DrawTexture(new Rect(0f, topOffset, w, h - topOffset), Texture2D.whiteTexture);
        GUI.color = Color.white;

        float pw = Mathf.Clamp(w * 0.84f, 700f, 1240f);
        float ph = Mathf.Clamp((h - topOffset) * 0.84f, 460f, 780f);
        Rect panel = new Rect((w - pw) * 0.5f, topOffset + (h - topOffset - ph) * 0.5f, pw, ph);

        MuseumUITheme.DrawWoodPanel(panel, 0.99f, false);

        // Тёмная шапка + кассетная нить
        float hdrH = 44f;
        Rect hdr = new Rect(panel.x + 1.5f, panel.y + 1.5f, panel.width - 3f, hdrH);
        GUI.color = MuseumUITheme.CasingDark;
        GUI.DrawTexture(hdr, Texture2D.whiteTexture);
        GUI.color = Color.white;
        GUI.Label(new Rect(hdr.x + 18f, hdr.y, hdr.width - 100f, hdr.height), "3D-ОСМОТР ЭКСПОНАТА // " + exhibitTitle.ToUpperInvariant(), titleStyle);

        if (GUI.Button(new Rect(panel.xMax - 40f, panel.y + 8f, 30f, 30f), "✕", MuseumUITheme.ButtonDanger))
        {
            CloseInternal(true);
            return;
        }
        MuseumUITheme.DrawCassetteRibbon(new Rect(hdr.x, hdr.yMax, hdr.width, 3f), 1f);

        // Левая 64% область — живой 3D-просмотр
        float pad = 16f;
        float bodyY = hdr.yMax + 14f;
        float bodyH = panel.yMax - bodyY - 52f;
        bool hasRightPanel = !string.IsNullOrWhiteSpace(exhibitDesc) || !string.IsNullOrWhiteSpace(exhibitAuthor);
        float vpW = hasRightPanel ? (panel.width - pad * 3f) * 0.65f : (panel.width - pad * 2f);
        viewportRect = new Rect(panel.x + pad, bodyY, vpW, bodyH);

        // Подгоняем размер RenderTexture под пропорции вьюпорта
        int rtW = Mathf.RoundToInt(Mathf.Clamp(viewportRect.width, 400f, 1200f));
        int rtH = Mathf.RoundToInt(Mathf.Clamp(viewportRect.height, 300f, 900f));
        EnsureRenderTexture(rtW, rtH);

        // Обработка вращения мышью и зума колёсиком строго внутри 3D-области
        Event e = Event.current;
        if (e.type == EventType.MouseDown && e.button == 0 && viewportRect.Contains(e.mousePosition))
        {
            dragging = true;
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
            yaw += delta.x * 0.55f;
            pitch = Mathf.Clamp(pitch + delta.y * 0.45f, -75f, 75f);
            e.Use();
        }
        else if (e.type == EventType.ScrollWheel && viewportRect.Contains(e.mousePosition))
        {
            distance = Mathf.Clamp(distance + e.delta.y * 0.14f, 1.35f, 5.2f);
            e.Use();
        }

        if (rt != null)
            GUI.DrawTexture(viewportRect, rt, ScaleMode.StretchToFill, false);
        MuseumUITheme.DrawOutline(viewportRect, 1.5f, MuseumUITheme.CasingDark);

        // Тонкий технический оверлей ракурса в углу вьюпорта
        GUI.color = new Color(MuseumUITheme.CasingDark.r, MuseumUITheme.CasingDark.g, MuseumUITheme.CasingDark.b, 0.78f);
        Rect tagR = new Rect(viewportRect.x + 10f, viewportRect.yMax - 28f, 210f, 20f);
        GUI.DrawTexture(tagR, Texture2D.whiteTexture);
        GUI.color = Color.white;
        GUIStyle miniTag = new GUIStyle(MuseumUITheme.TopBarLabel) { fontSize = 11, alignment = TextAnchor.MiddleCenter };
        GUI.Label(tagR, $"YAW {Mathf.RoundToInt(yaw)}° · ZOOM {(3.2f / distance):0.0}x", miniTag);

        // Правая 35% область — карточка описания
        if (hasRightPanel)
        {
            Rect infoR = new Rect(viewportRect.xMax + pad, bodyY, panel.xMax - viewportRect.xMax - pad * 2f, bodyH);
            MuseumUITheme.DrawSubCard(infoR, 0.92f);

            GUILayout.BeginArea(new Rect(infoR.x + 14f, infoR.y + 12f, infoR.width - 28f, infoR.height - 24f));
            GUILayout.Label(exhibitTitle, MuseumUITheme.TitleGold);
            if (!string.IsNullOrWhiteSpace(exhibitAuthor))
            {
                GUILayout.Space(4f);
                GUILayout.Label("АВТОР: " + exhibitAuthor, authorStyle);
            }
            GUILayout.Space(8f);
            descScroll = GUILayout.BeginScrollView(descScroll, GUILayout.ExpandHeight(true));
            GUILayout.Label(string.IsNullOrWhiteSpace(exhibitDesc) ? "Описание экспоната не задано." : exhibitDesc, MuseumUITheme.BodyCream);
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        // Нижняя строка управления
        float footY = panel.yMax - 42f;
        GUI.Label(new Rect(panel.x + pad, footY, panel.width - 340f, 32f),
            "ЛКМ — вращать 360°  ·  Колесо — зум  ·  R — сброс  ·  C / Esc — закрыть", hintStyle);

        Rect rAuto = new Rect(panel.xMax - 310f, footY, 146f, 30f);
        if (GUI.Button(rAuto, autoRotate ? "■ АВТОВРАЩ.: ВКЛ" : "▸ АВТОВРАЩ.", autoRotate ? MuseumUITheme.ButtonFilterActive : MuseumUITheme.ButtonSmall))
            autoRotate = !autoRotate;

        Rect rReset = new Rect(panel.xMax - 156f, footY, 140f, 30f);
        if (GUI.Button(rReset, "СБРОС РАКУРСА", MuseumUITheme.ButtonSmall))
            ResetCamera();
    }
}
