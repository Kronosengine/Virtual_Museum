using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

// Спецобъект-галерея для 3D-картины в раме (Framed_Painting.glb, specialType = "canvas")
// и 3D-мольберта (specialType = "easel"):
// - 3 режима отображения прямо на 3D-полотне:
//   1) Одиночная картина (single)
//   2) Карусель с листанием слайдов Q/← и R/→ + индивидуальные подписи (carousel)
//   3) Коллаж / Мозаика (collage: сетки 2x2, 3x2, 1+2), композитинг на RenderTexture с сохранением пропорций!
// - Стилизация рамы (Золото / Тёмное дерево / Графит / Белый минимал)
// - Аккуратная 3D-табличка названия и автора под полотном (по желанию)
// - Полноэкранный просмотр по [F] и опциональный телепорт по [E] (совместимо со всеми картинами Главного холла!)
public class GalleryPropController : MonoBehaviour
{
    [Serializable]
    public class GallerySlide
    {
        public string imagePath = "";
        public string caption = "";
    }

    [Serializable]
    public class GalleryConfig
    {
        public string mode = "single";        // "single" | "carousel" | "collage"
        public string collageLayout = "2x2";  // "2x2" | "3x2" | "1+2"
        public string frameStyle = "gold";    // "gold" | "wood" | "graphite" | "white"
        public bool showPlaque = false;       // 3D-табличка названия/автора под рамой
        public bool allowFullscreen = true;   // кнопка F — открыть крупно
        public List<GallerySlide> slides = new List<GallerySlide>();
    }

    private ObjectData data;
    private GalleryConfig cfg = new GalleryConfig();
    private bool isEasel;
    private int currentSlideIndex;

    private Renderer canvasRenderer;
    private readonly List<Renderer> frameRenderers = new List<Renderer>();
    private BoxCollider rootCollider;
    private bool savedOrigCollider;
    private Vector3 origColCenter, origColSize;
    private RenderTexture collageRt;
    private GameObject plaqueGo;
    private TextMesh plaqueTitleMesh;
    private TextMesh plaqueSubMesh;
    private int refreshVersion;

    public GalleryConfig Config => cfg;
    public bool IsEasel => isEasel;
    public int SlideCount => cfg.slides != null ? cfg.slides.Count : 0;
    public int CurrentSlideIndex => currentSlideIndex;
    public bool HasCarousel => string.Equals(cfg.mode, "carousel", StringComparison.OrdinalIgnoreCase) && SlideCount > 1;
    public bool HasTeleport => data != null && data.eEnabled && (string.Equals(data.eMode, "back", StringComparison.OrdinalIgnoreCase) || !string.IsNullOrEmpty(data.target));
    public bool CanOpenFullscreen => cfg.allowFullscreen && !string.IsNullOrEmpty(GetActiveImagePath());
    public bool HasAnyInteraction => HasTeleport || HasCarousel || CanOpenFullscreen;

    // Процедурный красивый 3D-мольберт из тёплого дерева с рамой и холстом (если нет отдельного .glb)
    public static GameObject BuildProceduralEasel(string name)
    {
        GameObject root = new GameObject(name);

        Material woodMat = new Material(Shader.Find("Standard"));
        woodMat.color = new Color(0.46f, 0.31f, 0.19f, 1f);
        woodMat.SetFloat("_Metallic", 0.02f);
        woodMat.SetFloat("_Glossiness", 0.32f);

        Material frameMat = new Material(Shader.Find("Standard"));
        frameMat.color = new Color(0.84f, 0.66f, 0.29f, 1f);
        frameMat.SetFloat("_Metallic", 0.65f);
        frameMat.SetFloat("_Glossiness", 0.60f);

        // Две передние наклонные стойки A-рамы (высота ~4.8 м под масштаб музейных залов)
        MakePart(root.transform, "Easel_LegL", PrimitiveType.Cube, new Vector3(-0.78f, 2.35f, 0.18f), new Vector3(-9f, 0f, -9f), new Vector3(0.14f, 4.95f, 0.14f), woodMat);
        MakePart(root.transform, "Easel_LegR", PrimitiveType.Cube, new Vector3(0.78f, 2.35f, 0.18f), new Vector3(-9f, 0f, 9f), new Vector3(0.14f, 4.95f, 0.14f), woodMat);
        // Задняя опорная нога
        MakePart(root.transform, "Easel_RearLeg", PrimitiveType.Cube, new Vector3(0f, 2.25f, -0.95f), new Vector3(24f, 0f, 0f), new Vector3(0.14f, 4.90f, 0.14f), woodMat);
        // Горизонтальная полка-подставка под картину + верхняя перекладина
        MakePart(root.transform, "Easel_Ledge", PrimitiveType.Cube, new Vector3(0f, 1.82f, 0.42f), new Vector3(-9f, 0f, 0f), new Vector3(2.90f, 0.12f, 0.34f), woodMat);
        MakePart(root.transform, "Easel_TopBar", PrimitiveType.Cube, new Vector3(0f, 4.25f, -0.10f), new Vector3(-9f, 0f, 0f), new Vector3(0.95f, 0.14f, 0.16f), woodMat);
        MakePart(root.transform, "Easel_MidBar", PrimitiveType.Cube, new Vector3(0f, 0.85f, 0.36f), new Vector3(-9f, 0f, 0f), new Vector3(2.10f, 0.10f, 0.10f), woodMat);

        // Рама и полотно холста на мольберте (чуть наклонены назад на -9°)
        GameObject board = new GameObject("Easel_Board");
        board.transform.SetParent(root.transform, false);
        board.transform.localPosition = new Vector3(0f, 3.05f, 0.20f);
        board.transform.localRotation = Quaternion.Euler(-9f, 0f, 0f);

        GameObject frame = MakePart(board.transform, "Painting_Frame", PrimitiveType.Cube, Vector3.zero, Vector3.zero, new Vector3(3.16f, 2.24f, 0.10f), frameMat);
        frame.name = "Painting_Frame";

        GameObject canvas = GameObject.CreatePrimitive(PrimitiveType.Quad);
        canvas.name = "Painting_Canvas";
        Destroy(canvas.GetComponent<Collider>());
        canvas.transform.SetParent(board.transform, false);
        canvas.transform.localPosition = new Vector3(0f, 0f, 0.056f);
        canvas.transform.localRotation = Quaternion.Euler(0f, 180f, 0f); // лицевой стороной к +Z
        canvas.transform.localScale = new Vector3(2.96f, 2.04f, 1f);
        Material cMat = new Material(Shader.Find("Standard"));
        cMat.color = Color.white;
        cMat.SetFloat("_Metallic", 0f);
        cMat.SetFloat("_Glossiness", 0.12f);
        canvas.GetComponent<Renderer>().sharedMaterial = cMat;

        BoxCollider col = root.AddComponent<BoxCollider>();
        col.center = new Vector3(0f, 2.45f, -0.15f);
        col.size = new Vector3(3.20f, 4.95f, 1.90f);

        return root;
    }

    static GameObject MakePart(Transform parent, string name, PrimitiveType type, Vector3 pos, Vector3 rot, Vector3 scale, Material mat)
    {
        GameObject g = GameObject.CreatePrimitive(type);
        g.name = name;
        Destroy(g.GetComponent<Collider>());
        g.transform.SetParent(parent, false);
        g.transform.localPosition = pos;
        g.transform.localEulerAngles = rot;
        g.transform.localScale = scale;
        g.GetComponent<Renderer>().sharedMaterial = mat;
        return g;
    }

    public void Initialize(ObjectData objData, bool easel)
    {
        data = objData;
        isEasel = easel;

        canvasRenderer = RoomLoader.FindCanvasRenderer(transform, false);
        rootCollider = GetComponent<BoxCollider>();
        if (rootCollider != null && !savedOrigCollider)
        {
            origColCenter = rootCollider.center;
            origColSize = rootCollider.size;
            savedOrigCollider = true;
        }
        frameRenderers.Clear();
        foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
        {
            if (r == null || r == canvasRenderer) continue;
            if (plaqueGo != null && r.transform.IsChildOf(plaqueGo.transform)) continue;
            if (!isEasel || r.name.ToLowerInvariant().Contains("frame"))
                frameRenderers.Add(r);
        }

        ParseConfig();
        ApplyFrameStyle();
        EnsurePlaqueVisual();
        _ = RefreshVisualsAsync();
    }

    void ParseConfig()
    {
        cfg = new GalleryConfig();
        bool parsed = false;
        if (data != null && !string.IsNullOrWhiteSpace(data.specialJson))
        {
            try
            {
                JsonUtility.FromJsonOverwrite(data.specialJson, cfg);
                parsed = true;
            }
            catch { }
        }

        if (cfg.slides == null) cfg.slides = new List<GallerySlide>();

        // Авто-миграция: если это картина из hall.json (задано data.image, но specialJson ещё пуст),
        // сразу переносим её картинку в первый слайд и сохраняем её E-телепорт!
        if (!parsed && data != null)
        {
            if (!string.IsNullOrEmpty(data.image))
                cfg.slides.Add(new GallerySlide { imagePath = data.image, caption = data.label ?? "" });
            cfg.allowFullscreen = !data.eEnabled; // у чистых картин-порталов в холле по умолчанию только [E], а у новых картин [F] вкл!
            cfg.showPlaque = isEasel;
        }

        if (string.IsNullOrEmpty(cfg.mode)) cfg.mode = "single";
        if (string.IsNullOrEmpty(cfg.collageLayout)) cfg.collageLayout = "2x2";
        if (string.IsNullOrEmpty(cfg.frameStyle)) cfg.frameStyle = "gold";
        currentSlideIndex = Mathf.Clamp(currentSlideIndex, 0, Mathf.Max(0, cfg.slides.Count - 1));
    }

    public void SaveConfigToData()
    {
        if (data == null) return;
        data.specialType = isEasel ? "easel" : "canvas";
        if (cfg.slides != null && cfg.slides.Count > 0 && !string.IsNullOrEmpty(cfg.slides[0].imagePath))
            data.image = cfg.slides[0].imagePath;
        data.specialJson = JsonUtility.ToJson(cfg);

        ApplyFrameStyle();
        EnsurePlaqueVisual();
        _ = RefreshVisualsAsync();
    }

    public void NextSlide()
    {
        if (SlideCount <= 1) return;
        currentSlideIndex = (currentSlideIndex + 1) % SlideCount;
        EnsurePlaqueVisual();
        _ = RefreshVisualsAsync();
    }

    public void PrevSlide()
    {
        if (SlideCount <= 1) return;
        currentSlideIndex = (currentSlideIndex - 1 + SlideCount) % SlideCount;
        EnsurePlaqueVisual();
        _ = RefreshVisualsAsync();
    }

    public string GetActiveImagePath()
    {
        if (cfg.slides != null && cfg.slides.Count > 0)
        {
            int idx = Mathf.Clamp(currentSlideIndex, 0, cfg.slides.Count - 1);
            if (!string.IsNullOrEmpty(cfg.slides[idx].imagePath))
                return cfg.slides[idx].imagePath;
        }
        return data != null ? data.image : "";
    }

    public void OpenFullscreen()
    {
        string path = GetActiveImagePath();
        if (string.IsNullOrEmpty(path)) return;

        string title = data != null && !string.IsNullOrEmpty(data.label) ? data.label : "Картина";
        string author = data != null ? (data.author ?? "") : "";
        string caption = "";
        if (cfg.slides != null && cfg.slides.Count > 0)
        {
            int idx = Mathf.Clamp(currentSlideIndex, 0, cfg.slides.Count - 1);
            caption = cfg.slides[idx].caption ?? "";
            if (HasCarousel) title += $"  [{idx + 1}/{SlideCount}]";
        }
        MediaViewerUI.OpenImage(path, title, author, caption);
    }

    void ApplyFrameStyle()
    {
        if (frameRenderers.Count == 0) return;

        string st = (cfg.frameStyle ?? "gold").ToLowerInvariant();
        bool hideFrame = st == "none";

        foreach (Renderer r in frameRenderers)
            if (r != null) r.enabled = !hideFrame;

        if (!isEasel && rootCollider != null && savedOrigCollider)
        {
            if (hideFrame && canvasRenderer != null)
            {
                MeshFilter cmf = canvasRenderer.GetComponent<MeshFilter>();
                if (cmf != null && cmf.sharedMesh != null)
                {
                    Bounds cb = cmf.sharedMesh.bounds;
                    // Переводим локальные границы полотна в координаты rootCollider
                    Vector3 minL = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
                    Vector3 maxL = new Vector3(float.MinValue, float.MinValue, float.MinValue);
                    Vector3 c = cb.center, e = cb.extents;
                    for (int i = 0; i < 8; i++)
                    {
                        Vector3 ptW = cmf.transform.TransformPoint(new Vector3(
                            c.x + ((i & 1) != 0 ? e.x : -e.x),
                            c.y + ((i & 2) != 0 ? e.y : -e.y),
                            c.z + ((i & 4) != 0 ? e.z : -e.z)));
                        Vector3 ptL = transform.InverseTransformPoint(ptW);
                        minL = Vector3.Min(minL, ptL);
                        maxL = Vector3.Max(maxL, ptL);
                    }
                    Vector3 sz = maxL - minL;
                    sz.z = Mathf.Max(sz.z, 0.06f);
                    rootCollider.center = (minL + maxL) * 0.5f;
                    rootCollider.size = sz;
                }
            }
            else
            {
                rootCollider.center = origColCenter;
                rootCollider.size = origColSize;
            }
        }

        if (hideFrame) return;

        Color col;
        float met;
        float rough;
        switch (st)
        {
            case "wood":
                col = new Color(0.28f, 0.16f, 0.09f, 1f); met = 0.04f; rough = 0.55f; break;
            case "graphite":
                col = new Color(0.13f, 0.14f, 0.17f, 1f); met = 0.45f; rough = 0.40f; break;
            case "white":
                col = new Color(0.94f, 0.93f, 0.90f, 1f); met = 0.05f; rough = 0.35f; break;
            default:
                col = new Color(0.92f, 0.72f, 0.31f, 1f); met = 0.78f; rough = 0.28f; break;
        }

        foreach (Renderer r in frameRenderers)
        {
            Material[] mats = r.materials;
            for (int i = 0; i < mats.Length; i++)
            {
                Material m = mats[i];
                if (m == null) continue;
                if (m.HasProperty("baseColorFactor")) m.SetColor("baseColorFactor", col);
                if (m.HasProperty("_Color")) m.color = col;
                if (m.HasProperty("metallicFactor")) m.SetFloat("metallicFactor", met);
                if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", met);
                if (m.HasProperty("roughnessFactor")) m.SetFloat("roughnessFactor", rough);
                if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 1f - rough);
            }
        }
    }

    void EnsurePlaqueVisual()
    {
        bool needPlaque = cfg.showPlaque && data != null && (!string.IsNullOrWhiteSpace(data.label) || !string.IsNullOrWhiteSpace(data.author));
        if (!needPlaque)
        {
            if (plaqueGo != null) plaqueGo.SetActive(false);
            return;
        }

        if (plaqueGo == null)
        {
            plaqueGo = new GameObject("Gallery_Plaque");
            plaqueGo.transform.SetParent(transform, false);

            GameObject plate = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(plate.GetComponent<Collider>());
            plate.transform.SetParent(plaqueGo.transform, false);
            plate.transform.localScale = new Vector3(1.85f, 0.42f, 0.04f);
            Material pMat = new Material(Shader.Find("Standard"));
            pMat.color = new Color(0.95f, 0.94f, 0.91f, 1f);
            pMat.SetFloat("_Metallic", 0.05f);
            pMat.SetFloat("_Glossiness", 0.30f);
            plate.GetComponent<Renderer>().sharedMaterial = pMat;

            GameObject t1 = new GameObject("PlaqueTitle");
            t1.transform.SetParent(plaqueGo.transform, false);
            t1.transform.localPosition = new Vector3(0f, 0.07f, 0.025f);
            t1.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            t1.transform.localScale = Vector3.one * 0.042f;
            plaqueTitleMesh = t1.AddComponent<TextMesh>();
            plaqueTitleMesh.anchor = TextAnchor.MiddleCenter;
            plaqueTitleMesh.alignment = TextAlignment.Center;
            plaqueTitleMesh.fontSize = 36;
            plaqueTitleMesh.color = MuseumUITheme.InkGraphite;

            GameObject t2 = new GameObject("PlaqueSub");
            t2.transform.SetParent(plaqueGo.transform, false);
            t2.transform.localPosition = new Vector3(0f, -0.09f, 0.025f);
            t2.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            t2.transform.localScale = Vector3.one * 0.032f;
            plaqueSubMesh = t2.AddComponent<TextMesh>();
            plaqueSubMesh.anchor = TextAnchor.MiddleCenter;
            plaqueSubMesh.alignment = TextAlignment.Center;
            plaqueSubMesh.fontSize = 32;
            plaqueSubMesh.color = MuseumUITheme.SlateMuted;
        }

        // Размещаем табличку аккуратно под рамой (у мольберта на полке, у Framed_Painting под нижней рамой лицом в -Z!)
        if (isEasel)
        {
            plaqueGo.transform.localPosition = new Vector3(0f, 1.56f, 0.56f);
            plaqueGo.transform.localRotation = Quaternion.Euler(-9f, 0f, 0f);
        }
        else
        {
            bool hideFrame = string.Equals(cfg.frameStyle, "none", StringComparison.OrdinalIgnoreCase);
            plaqueGo.transform.localPosition = new Vector3(0f, hideFrame ? -2.52f : -3.10f, -0.10f);
            plaqueGo.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        }

        plaqueGo.SetActive(true);
        string title = data.label ?? "";
        if (HasCarousel) title += $"  ({currentSlideIndex + 1}/{SlideCount})";
        string sub = data.author ?? "";
        if (HasCarousel && cfg.slides != null && currentSlideIndex < cfg.slides.Count && !string.IsNullOrWhiteSpace(cfg.slides[currentSlideIndex].caption))
            sub = cfg.slides[currentSlideIndex].caption;

        if (plaqueTitleMesh != null) plaqueTitleMesh.text = title;
        if (plaqueSubMesh != null) plaqueSubMesh.text = sub;
    }

    public async Task RefreshVisualsAsync()
    {
        if (canvasRenderer == null) return;
        int myVer = ++refreshVersion;

        string m = (cfg.mode ?? "single").ToLowerInvariant();
        if (m == "collage" && cfg.slides != null && cfg.slides.Count > 1)
        {
            List<Texture2D> loaded = new List<Texture2D>();
            int maxCells = cfg.collageLayout == "3x2" ? 6 : (cfg.collageLayout == "1+2" ? 3 : 4);
            for (int i = 0; i < Mathf.Min(cfg.slides.Count, maxCells); i++)
            {
                string p = cfg.slides[i].imagePath;
                if (string.IsNullOrEmpty(p)) continue;
                Texture2D t = await MediaStore.LoadImageAsync(p);
                if (this == null || myVer != refreshVersion) return;
                if (t != null) loaded.Add(t);
            }
            if (loaded.Count > 0)
            {
                RenderCollageToCanvas(loaded, cfg.collageLayout);
                return;
            }
        }

        string activePath = GetActiveImagePath();
        if (string.IsNullOrEmpty(activePath)) return;

        Texture2D tex = await MediaStore.LoadImageAsync(activePath);
        if (this == null || myVer != refreshVersion || tex == null) return;
        ApplyCanvasTexture(tex);
    }

    void ApplyCanvasTexture(Texture tex)
    {
        if (canvasRenderer == null) return;
        Material mat = canvasRenderer.material;
        if (mat == null) return;
        if (mat.HasProperty("baseColorTexture"))
        {
            mat.SetTexture("baseColorTexture", tex);
            if (mat.HasProperty("baseColorFactor")) mat.SetColor("baseColorFactor", Color.white);
        }
        if (mat.HasProperty("_MainTex"))
        {
            mat.mainTexture = tex;
            if (mat.HasProperty("_Color")) mat.color = Color.white;
        }
    }

    void RenderCollageToCanvas(List<Texture2D> textures, string layout)
    {
        const int rtW = 1024;
        const int rtH = 768;
        if (collageRt == null)
        {
            collageRt = new RenderTexture(rtW, rtH, 0, RenderTextureFormat.ARGB32);
            collageRt.filterMode = FilterMode.Bilinear;
            collageRt.Create();
        }

        RenderTexture prev = RenderTexture.active;
        RenderTexture.active = collageRt;

        GL.PushMatrix();
        GL.LoadPixelMatrix(0, rtW, rtH, 0);
        GL.Clear(true, true, new Color(0.95f, 0.94f, 0.91f, 1f)); // светлое паспарту между фотографиями

        List<Rect> cells = BuildCollageCells(rtW, rtH, layout);
        for (int i = 0; i < Mathf.Min(textures.Count, cells.Count); i++)
        {
            Texture2D tex = textures[i];
            if (tex == null) continue;
            DrawTextureCropFill(cells[i], tex);
        }

        GL.PopMatrix();
        RenderTexture.active = prev;

        ApplyCanvasTexture(collageRt);
    }

    static List<Rect> BuildCollageCells(float w, float h, string layout)
    {
        List<Rect> list = new List<Rect>(6);
        const float pad = 16f;
        const float gap = 14f;
        float iw = w - pad * 2f;
        float ih = h - pad * 2f;

        if (layout == "1+2")
        {
            float leftW = (iw - gap) * 0.58f;
            float rightW = iw - gap - leftW;
            float halfH = (ih - gap) * 0.5f;
            list.Add(new Rect(pad, pad, leftW, ih));
            list.Add(new Rect(pad + leftW + gap, pad, rightW, halfH));
            list.Add(new Rect(pad + leftW + gap, pad + halfH + gap, rightW, halfH));
        }
        else if (layout == "3x2")
        {
            float cw = (iw - gap * 2f) / 3f;
            float ch = (ih - gap) / 2f;
            for (int r = 0; r < 2; r++)
                for (int c = 0; c < 3; c++)
                    list.Add(new Rect(pad + c * (cw + gap), pad + r * (ch + gap), cw, ch));
        }
        else // "2x2"
        {
            float cw = (iw - gap) * 0.5f;
            float ch = (ih - gap) * 0.5f;
            for (int r = 0; r < 2; r++)
                for (int c = 0; c < 2; c++)
                    list.Add(new Rect(pad + c * (cw + gap), pad + r * (ch + gap), cw, ch));
        }
        return list;
    }

    // Отрисовывает фото в ячейку коллажа с сохранением пропорций (aspect crop-fill, без растяжения!)
    static void DrawTextureCropFill(Rect dst, Texture2D tex)
    {
        float dstAspect = dst.width / Mathf.Max(dst.height, 1f);
        float texAspect = (float)tex.width / Mathf.Max(tex.height, 1f);

        Rect src = new Rect(0f, 0f, 1f, 1f);
        if (texAspect > dstAspect)
        {
            float keep = dstAspect / texAspect;
            src.x = (1f - keep) * 0.5f;
            src.width = keep;
        }
        else if (texAspect < dstAspect)
        {
            float keep = texAspect / dstAspect;
            src.y = (1f - keep) * 0.5f;
            src.height = keep;
        }

        Graphics.DrawTexture(dst, tex, src, 0, 0, 0, 0);
    }

    void OnDestroy()
    {
        if (collageRt != null)
        {
            collageRt.Release();
            Destroy(collageRt);
            collageRt = null;
        }
    }
}
