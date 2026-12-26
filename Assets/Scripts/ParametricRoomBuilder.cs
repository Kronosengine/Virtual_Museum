using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;

// Встроенный параметрический конструктор пустой комнаты (без Blender!):
// - Создаёт просторный зал W × L × H с 6 независимыми поверхностями (4 стены, пол, потолок) + плинтусы и карниз.
// - Каждую из 4 стен, пол и потолок можно отдельно покрасить в любой цвет или покрыть картинкой/текстурой с сервера.
// - На любую стену можно добавить окна в произвольном месте (смещение, высота, ширина, высота проёма)
//   и заменить фоновую картинку за каждым окном отдельно (с мягким дневным свечением из окна!).
public static class ParametricRoomBuilder
{
    [Serializable]
    public class SurfaceStyle
    {
        public string color = "#EAE5DC";
        public string texturePath = "";
        public float tileX = 1f;
        public float tileY = 1f;
    }

    [Serializable]
    public class WindowSpec
    {
        public string id = "win_1";
        public string wall = "N";          // "N" (+Z), "S" (-Z), "E" (+X), "W" (-X)
        public float offset = 0f;          // смещение вдоль стены от центра, м
        public float sillHeight = 3.0f;    // высота нижнего края от пола, м
        public float width = 6.0f;         // ширина окна, м
        public float height = 6.0f;        // высота окна, м
        public string backdropImage = "";  // картинка за окном ("/media/images/...")
    }

    [Serializable]
    public class ParametricRoomConfig
    {
        public float width = 28f;
        public float length = 28f;
        public float height = 14f;

        public SurfaceStyle floor = new SurfaceStyle { color = "#8C6F52", tileX = 4f, tileY = 4f };
        public SurfaceStyle ceiling = new SurfaceStyle { color = "#F6F3EC", tileX = 2f, tileY = 2f };
        public SurfaceStyle wallN = new SurfaceStyle { color = "#EAE5DC", tileX = 2f, tileY = 1f };
        public SurfaceStyle wallS = new SurfaceStyle { color = "#EAE5DC", tileX = 2f, tileY = 1f };
        public SurfaceStyle wallE = new SurfaceStyle { color = "#E5E0D6", tileX = 2f, tileY = 1f };
        public SurfaceStyle wallW = new SurfaceStyle { color = "#E5E0D6", tileX = 2f, tileY = 1f };

        public List<WindowSpec> windows = new List<WindowSpec>();
    }

    public static ParametricRoomConfig ParseOrDefault(RoomData d)
    {
        ParametricRoomConfig cfg = new ParametricRoomConfig();
        if (d != null && !string.IsNullOrWhiteSpace(d.parametricJson))
        {
            try { JsonUtility.FromJsonOverwrite(d.parametricJson, cfg); }
            catch { }
        }
        else if (d != null)
        {
            if (d.size != null && d.size.Length >= 2)
            {
                cfg.width = Mathf.Clamp(d.size[0], 10f, 120f);
                cfg.length = Mathf.Clamp(d.size[1], 10f, 120f);
            }
            if (d.wallHeight > 4f) cfg.height = Mathf.Clamp(d.wallHeight, 6f, 40f);
        }

        cfg.width = Mathf.Clamp(cfg.width, 10f, 120f);
        cfg.length = Mathf.Clamp(cfg.length, 10f, 120f);
        cfg.height = Mathf.Clamp(cfg.height, 6f, 40f);

        if (cfg.floor == null) cfg.floor = new SurfaceStyle { color = "#8C6F52" };
        if (cfg.ceiling == null) cfg.ceiling = new SurfaceStyle { color = "#F6F3EC" };
        if (cfg.wallN == null) cfg.wallN = new SurfaceStyle { color = "#EAE5DC" };
        if (cfg.wallS == null) cfg.wallS = new SurfaceStyle { color = "#EAE5DC" };
        if (cfg.wallE == null) cfg.wallE = new SurfaceStyle { color = "#E5E0D6" };
        if (cfg.wallW == null) cfg.wallW = new SurfaceStyle { color = "#E5E0D6" };
        if (cfg.windows == null) cfg.windows = new List<WindowSpec>();
        return cfg;
    }

    public static void SaveToRoomData(RoomData d, ParametricRoomConfig cfg)
    {
        if (d == null || cfg == null) return;
        d.isParametric = true;
        d.roomModel = "";
        d.size = new float[] { cfg.width, cfg.length };
        d.wallHeight = cfg.height;
        d.parametricJson = JsonUtility.ToJson(cfg);
    }

    public static SurfaceStyle GetSurface(ParametricRoomConfig cfg, string key)
    {
        switch ((key ?? "").ToUpperInvariant())
        {
            case "FLOOR": return cfg.floor;
            case "CEILING": return cfg.ceiling;
            case "N": return cfg.wallN;
            case "S": return cfg.wallS;
            case "E": return cfg.wallE;
            case "W": return cfg.wallW;
            default: return cfg.wallN;
        }
    }

    public static async Task<Transform> BuildAsync(RoomData d, Transform roomRoot)
    {
        ParametricRoomConfig cfg = ParseOrDefault(d);
        GameObject root = new GameObject("ParametricRoom");
        root.transform.SetParent(roomRoot, false);

        float w = cfg.width;
        float l = cfg.length;
        float h = cfg.height;
        float thick = 0.45f;

        // 1. Шесть независимых поверхностей с точными коллайдерами и чистыми внутренними UV-плоскостями
        List<Task> texTasks = new List<Task>();

        // Пол (верхняя грань на y = 0)
        GameObject floorBox = MakeColliderSlab(root.transform, "Floor", new Vector3(0f, -thick * 0.5f, 0f), new Vector3(w + thick * 2f, thick, l + thick * 2f));
        Renderer floorFace = MakeInnerQuad(root.transform, "Floor_Surface", new Vector3(0f, 0.005f, 0f), Quaternion.Euler(90f, 0f, 0f), new Vector2(w, l));
        texTasks.Add(ApplySurfaceAsync(floorFace, floorBox.GetComponent<Renderer>(), cfg.floor, 0.04f, 0.30f));

        // Потолок (нижняя грань на y = h)
        GameObject ceilBox = MakeColliderSlab(root.transform, "Ceiling", new Vector3(0f, h + thick * 0.5f, 0f), new Vector3(w + thick * 2f, thick, l + thick * 2f));
        Renderer ceilFace = MakeInnerQuad(root.transform, "Ceiling_Surface", new Vector3(0f, h - 0.005f, 0f), Quaternion.Euler(-90f, 0f, 0f), new Vector2(w, l));
        texTasks.Add(ApplySurfaceAsync(ceilFace, ceilBox.GetComponent<Renderer>(), cfg.ceiling, 0.0f, 0.12f));

        // Север (+Z, смотрит на -Z внутрь зала)
        GameObject wnBox = MakeColliderSlab(root.transform, "Wall_N", new Vector3(0f, h * 0.5f, l * 0.5f + thick * 0.5f), new Vector3(w + thick * 2f, h, thick));
        Renderer wnFace = MakeInnerQuad(root.transform, "Wall_N_Surface", new Vector3(0f, h * 0.5f, l * 0.5f - 0.005f), Quaternion.Euler(0f, 0f, 0f), new Vector2(w, h));
        texTasks.Add(ApplySurfaceAsync(wnFace, wnBox.GetComponent<Renderer>(), cfg.wallN, 0.02f, 0.16f));

        // Юг (-Z, смотрит на +Z внутрь зала)
        GameObject wsBox = MakeColliderSlab(root.transform, "Wall_S", new Vector3(0f, h * 0.5f, -l * 0.5f - thick * 0.5f), new Vector3(w + thick * 2f, h, thick));
        Renderer wsFace = MakeInnerQuad(root.transform, "Wall_S_Surface", new Vector3(0f, h * 0.5f, -l * 0.5f + 0.005f), Quaternion.Euler(0f, 180f, 0f), new Vector2(w, h));
        texTasks.Add(ApplySurfaceAsync(wsFace, wsBox.GetComponent<Renderer>(), cfg.wallS, 0.02f, 0.16f));

        // Восток (+X, смотрит на -X внутрь зала)
        GameObject weBox = MakeColliderSlab(root.transform, "Wall_E", new Vector3(w * 0.5f + thick * 0.5f, h * 0.5f, 0f), new Vector3(thick, h, l + thick * 2f));
        Renderer weFace = MakeInnerQuad(root.transform, "Wall_E_Surface", new Vector3(w * 0.5f - 0.005f, h * 0.5f, 0f), Quaternion.Euler(0f, 90f, 0f), new Vector2(l, h));
        texTasks.Add(ApplySurfaceAsync(weFace, weBox.GetComponent<Renderer>(), cfg.wallE, 0.02f, 0.16f));

        // Запад (-X, смотрит на +X внутрь зала)
        GameObject wwBox = MakeColliderSlab(root.transform, "Wall_W", new Vector3(-w * 0.5f - thick * 0.5f, h * 0.5f, 0f), new Vector3(thick, h, l + thick * 2f));
        Renderer wwFace = MakeInnerQuad(root.transform, "Wall_W_Surface", new Vector3(-w * 0.5f + 0.005f, h * 0.5f, 0f), Quaternion.Euler(0f, -90f, 0f), new Vector2(l, h));
        texTasks.Add(ApplySurfaceAsync(wwFace, wwBox.GetComponent<Renderer>(), cfg.wallW, 0.02f, 0.16f));

        // 2. Аккуратный архитектурный плинтус и верхний потолочный карниз
        BuildTrimMoldings(root.transform, w, l, h);

        // 3. Потолочные выставочные светильники (равномерная мягкая галерейная подсветка)
        BuildGalleryCeilingLights(root.transform, w, l, h);

        // 4. Окна на выбранных стенах с индивидуальным фоновым изображением и мягким дневным светом!
        foreach (WindowSpec win in cfg.windows)
        {
            if (win == null) continue;
            texTasks.Add(BuildWindowAsync(root.transform, win, w, l, h));
        }

        await Task.WhenAll(texTasks);
        return root != null ? root.transform : null;
    }

    static GameObject MakeColliderSlab(Transform parent, string name, Vector3 pos, Vector3 scale)
    {
        GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        g.name = name;
        g.transform.SetParent(parent, false);
        g.transform.localPosition = pos;
        g.transform.localScale = scale;
        Renderer r = g.GetComponent<Renderer>();
        r.shadowCastingMode = ShadowCastingMode.TwoSided;
        r.receiveShadows = true;
        return g;
    }

    static Renderer MakeInnerQuad(Transform parent, string name, Vector3 pos, Quaternion rot, Vector2 size)
    {
        GameObject q = GameObject.CreatePrimitive(PrimitiveType.Quad);
        q.name = name;
        UnityEngine.Object.Destroy(q.GetComponent<Collider>());
        q.transform.SetParent(parent, false);
        q.transform.localPosition = pos;
        q.transform.localRotation = rot;
        q.transform.localScale = new Vector3(size.x, size.y, 1f);
        Renderer r = q.GetComponent<Renderer>();
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = true;
        return r;
    }

    static async Task ApplySurfaceAsync(Renderer faceR, Renderer slabR, SurfaceStyle style, float metallic, float gloss)
    {
        Color col = ParseColor(style != null ? style.color : "#EAE5DC", new Color(0.92f, 0.90f, 0.86f));
        Material m = new Material(Shader.Find("Standard"));
        m.color = col;
        m.SetFloat("_Metallic", metallic);
        m.SetFloat("_Glossiness", gloss);

        if (slabR != null) slabR.sharedMaterial = m;
        if (faceR != null) faceR.sharedMaterial = m;

        if (style != null && !string.IsNullOrEmpty(style.texturePath))
        {
            Texture2D tex = await MediaStore.LoadImageAsync(style.texturePath);
            if (faceR == null || tex == null) return;
            tex.wrapMode = TextureWrapMode.Repeat;
            Material texMat = new Material(Shader.Find("Standard"));
            texMat.mainTexture = tex;
            texMat.mainTextureScale = new Vector2(Mathf.Max(0.25f, style.tileX), Mathf.Max(0.25f, style.tileY));
            texMat.color = Color.white;
            texMat.SetFloat("_Metallic", metallic);
            texMat.SetFloat("_Glossiness", gloss);
            faceR.sharedMaterial = texMat;
        }
    }

    static void BuildTrimMoldings(Transform parent, float w, float l, float h)
    {
        Material trimMat = new Material(Shader.Find("Standard"));
        trimMat.color = new Color(0.95f, 0.94f, 0.91f, 1f);
        trimMat.SetFloat("_Metallic", 0.04f);
        trimMat.SetFloat("_Glossiness", 0.28f);

        float bh = 0.28f, bd = 0.10f;
        MakeTrim(parent, "Base_N", new Vector3(0f, bh * 0.5f, l * 0.5f - bd * 0.5f), new Vector3(w, bh, bd), trimMat);
        MakeTrim(parent, "Base_S", new Vector3(0f, bh * 0.5f, -l * 0.5f + bd * 0.5f), new Vector3(w, bh, bd), trimMat);
        MakeTrim(parent, "Base_E", new Vector3(w * 0.5f - bd * 0.5f, bh * 0.5f, 0f), new Vector3(bd, bh, l), trimMat);
        MakeTrim(parent, "Base_W", new Vector3(-w * 0.5f + bd * 0.5f, bh * 0.5f, 0f), new Vector3(bd, bh, l), trimMat);

        float ch = 0.34f, cd = 0.14f;
        MakeTrim(parent, "Crown_N", new Vector3(0f, h - ch * 0.5f, l * 0.5f - cd * 0.5f), new Vector3(w, ch, cd), trimMat);
        MakeTrim(parent, "Crown_S", new Vector3(0f, h - ch * 0.5f, -l * 0.5f + cd * 0.5f), new Vector3(w, ch, cd), trimMat);
        MakeTrim(parent, "Crown_E", new Vector3(w * 0.5f - cd * 0.5f, h - ch * 0.5f, 0f), new Vector3(cd, ch, l), trimMat);
        MakeTrim(parent, "Crown_W", new Vector3(-w * 0.5f + cd * 0.5f, h - ch * 0.5f, 0f), new Vector3(cd, ch, l), trimMat);
    }

    static void MakeTrim(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat)
    {
        GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        g.name = name;
        UnityEngine.Object.Destroy(g.GetComponent<Collider>());
        g.transform.SetParent(parent, false);
        g.transform.localPosition = pos;
        g.transform.localScale = scale;
        Renderer r = g.GetComponent<Renderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = true;
    }

    static void BuildGalleryCeilingLights(Transform parent, float w, float l, float h)
    {
        Shader fixShader = Shader.Find("Unlit/Color") ?? Shader.Find("Sprites/Default") ?? Shader.Find("Standard");
        Material fixtureMat = new Material(fixShader);
        fixtureMat.color = new Color(1.0f, 0.98f, 0.94f, 1f);

        int cols = w >= 24f ? 2 : 1;
        int rows = l >= 24f ? 2 : 1;
        for (int ix = 0; ix < cols; ix++)
        {
            for (int iz = 0; iz < rows; iz++)
            {
                float px = cols == 1 ? 0f : Mathf.Lerp(-w * 0.26f, w * 0.26f, ix);
                float pz = rows == 1 ? 0f : Mathf.Lerp(-l * 0.26f, l * 0.26f, iz);

                GameObject panel = GameObject.CreatePrimitive(PrimitiveType.Cube);
                panel.name = $"Ceiling_Lamp_{ix}_{iz}";
                UnityEngine.Object.Destroy(panel.GetComponent<Collider>());
                panel.transform.SetParent(parent, false);
                panel.transform.localPosition = new Vector3(px, h - 0.08f, pz);
                panel.transform.localScale = new Vector3(Mathf.Min(4.0f, w * 0.16f), 0.10f, Mathf.Min(4.0f, l * 0.16f));
                Renderer pr = panel.GetComponent<Renderer>();
                pr.sharedMaterial = fixtureMat;
                pr.shadowCastingMode = ShadowCastingMode.Off;
                pr.receiveShadows = false;
            }
        }
    }

    static async Task BuildWindowAsync(Transform parent, WindowSpec win, float roomW, float roomL, float roomH)
    {
        string wallKey = (win.wall ?? "N").ToUpperInvariant();
        float span = (wallKey == "N" || wallKey == "S") ? roomW : roomL;
        float ww = Mathf.Clamp(win.width, 1.5f, Mathf.Max(2f, span - 1.6f));
        float wh = Mathf.Clamp(win.height, 1.5f, Mathf.Max(2f, roomH - 1.4f));
        float maxOff = Mathf.Max(0f, (span - ww) * 0.5f - 0.6f);
        float off = Mathf.Clamp(win.offset, -maxOff, maxOff);
        float sill = Mathf.Clamp(win.sillHeight, 0.4f, Mathf.Max(0.5f, roomH - wh - 0.5f));
        float cy = sill + wh * 0.5f;

        GameObject wRoot = new GameObject("Window_" + (string.IsNullOrEmpty(win.id) ? wallKey : win.id));
        wRoot.transform.SetParent(parent, false);

        Vector3 inward;
        switch (wallKey)
        {
            case "S":
                wRoot.transform.localPosition = new Vector3(off, cy, -roomL * 0.5f + 0.04f);
                wRoot.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                inward = Vector3.forward;
                break;
            case "E":
                wRoot.transform.localPosition = new Vector3(roomW * 0.5f - 0.04f, cy, off);
                wRoot.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
                inward = Vector3.left;
                break;
            case "W":
                wRoot.transform.localPosition = new Vector3(-roomW * 0.5f + 0.04f, cy, off);
                wRoot.transform.localRotation = Quaternion.Euler(0f, -90f, 0f);
                inward = Vector3.right;
                break;
            default: // "N"
                wRoot.transform.localPosition = new Vector3(off, cy, roomL * 0.5f - 0.04f);
                wRoot.transform.localRotation = Quaternion.Euler(0f, 0f, 0f);
                inward = Vector3.back;
                break;
        }

        // Светлая архитектурная рама окна + подоконник + тонкая расстекловка
        Material frameMat = new Material(Shader.Find("Standard"));
        frameMat.color = new Color(0.95f, 0.94f, 0.91f, 1f);
        frameMat.SetFloat("_Metallic", 0.08f);
        frameMat.SetFloat("_Glossiness", 0.40f);

        float ft = 0.22f;
        float fd = 0.24f;
        MakeTrim(wRoot.transform, "Win_Top", new Vector3(0f, wh * 0.5f + ft * 0.5f, -fd * 0.35f), new Vector3(ww + ft * 2f, ft, fd), frameMat);
        MakeTrim(wRoot.transform, "Win_Sill", new Vector3(0f, -wh * 0.5f - ft * 0.5f, -fd * 0.55f), new Vector3(ww + ft * 2.4f, ft * 1.1f, fd * 1.6f), frameMat);
        MakeTrim(wRoot.transform, "Win_Left", new Vector3(-ww * 0.5f - ft * 0.5f, 0f, -fd * 0.35f), new Vector3(ft, wh, fd), frameMat);
        MakeTrim(wRoot.transform, "Win_Right", new Vector3(ww * 0.5f + ft * 0.5f, 0f, -fd * 0.35f), new Vector3(ft, wh, fd), frameMat);
        // Тонкий переплёт рамы
        MakeTrim(wRoot.transform, "Win_MullionV", new Vector3(0f, 0f, -0.09f), new Vector3(0.09f, wh, 0.08f), frameMat);
        MakeTrim(wRoot.transform, "Win_MullionH", new Vector3(0f, wh * 0.14f, -0.09f), new Vector3(ww, 0.08f, 0.08f), frameMat);

        // Светящееся полотно пейзажа за окном (лицом внутрь зала — локальный -Z, т.к. Quad смотрит в -Z!)
        GameObject pane = GameObject.CreatePrimitive(PrimitiveType.Quad);
        pane.name = "Window_Backdrop";
        UnityEngine.Object.Destroy(pane.GetComponent<Collider>());
        pane.transform.SetParent(wRoot.transform, false);
        pane.transform.localPosition = new Vector3(0f, 0f, -0.03f);
        pane.transform.localRotation = Quaternion.identity;
        pane.transform.localScale = new Vector3(ww, wh, 1f);
        Renderer pr = pane.GetComponent<Renderer>();
        pr.shadowCastingMode = ShadowCastingMode.Off;
        pr.receiveShadows = false;

        Shader unlit = Shader.Find("Unlit/Texture") ?? Shader.Find("Sprites/Default") ?? Shader.Find("Standard");
        Material paneMat = new Material(unlit);
        paneMat.color = Color.white;
        paneMat.mainTexture = BuildDefaultSkyWindowTexture(256, 256);
        pr.sharedMaterial = paneMat;

        // Мягкий дневной свет, льющийся из окна в зал
        GameObject glow = new GameObject("Window_Daylight");
        glow.transform.SetParent(wRoot.transform, false);
        glow.transform.localPosition = new Vector3(0f, 0f, -1.6f);
        Light wl = glow.AddComponent<Light>();
        wl.type = LightType.Point;
        wl.color = new Color(1.0f, 0.97f, 0.90f);
        wl.intensity = 0.72f;
        wl.range = Mathf.Max(roomW, roomL) * 0.65f;
        wl.shadows = LightShadows.None;
        _ = inward;

        if (!string.IsNullOrEmpty(win.backdropImage))
        {
            Texture2D tex = await MediaStore.LoadImageAsync(win.backdropImage);
            if (pr != null && tex != null)
            {
                paneMat.mainTexture = tex;
            }
        }
    }

    static Texture2D BuildDefaultSkyWindowTexture(int w, int h)
    {
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        Color[] px = new Color[w * h];
        Color bot = new Color(0.99f, 0.95f, 0.87f, 1f);
        Color mid = new Color(0.84f, 0.91f, 0.98f, 1f);
        Color top = new Color(0.56f, 0.75f, 0.94f, 1f);
        for (int y = 0; y < h; y++)
        {
            float v = (float)y / (h - 1);
            Color row = v < 0.35f ? Color.Lerp(bot, mid, v / 0.35f) : Color.Lerp(mid, top, (v - 0.35f) / 0.65f);
            for (int x = 0; x < w; x++) px[y * w + x] = row;
        }
        tex.SetPixels(px);
        tex.Apply();
        return tex;
    }

    static Color ParseColor(string hex, Color fallback)
    {
        if (!string.IsNullOrEmpty(hex) && ColorUtility.TryParseHtmlString(hex, out Color c)) return c;
        return fallback;
    }
}
