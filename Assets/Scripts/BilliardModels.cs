using System.Collections.Generic;
using UnityEngine;

// Строит детализированные PBR 3D-модели и процедурные текстуры для бильярда:
// - Бильярдный стол (shape = "billiard_table") в масштабе музейного игрока (~5 м)
// - Стойку с киями (shape = "cue_rack")
// - 16 глянцевых пронумерованных шаров (биток + 1..15, сплошные и полосатые)
// - Бильярдный кий от первого лица (только сам кий без руки, опорная точка z=0 на наклейке!)
public static class BilliardModels
{
    // Размеры игрового поля стола в локальных координатах (масштаб 1 = под игрока ростом 5 м, присед ~2.85 м)
    public const float ClothY = 2.18f;
    public const float HalfW = 1.55f;       // ширина сукна 3.10 м (по X)
    public const float HalfL = 3.10f;       // длина сукна 6.20 м (по Z)
    public const float BallRadius = 0.115f; // диаметр шара 23 см — отлично читается от 1-го лица
    public const float PocketRadius = 0.27f;
    public const float RailHeight = 0.16f;
    public const float FrameMargin = 0.34f; // деревянный борт вокруг сукна

    private static Texture2D woodTex;
    private static Texture2D mapleTex;
    private static Texture2D feltTex;
    private static readonly Texture2D[] ballTextures = new Texture2D[16];

    private static Material matWalnut;
    private static Material matWalnutDark;
    private static Material matMaple;
    private static Material matWrap;
    private static Material matBrass;
    private static Material matFelt;
    private static Material matCushion;
    private static Material matPocket;
    private static Material matChalk;
    private static Material matFerrule;
    private static Material matRubber;

    // Классические цвета шаров пула (0 = белый биток, 1..7 сплошные, 8 чёрный, 9..15 полосатые)
    private static readonly Color[] BallColors =
    {
        new Color(0.96f, 0.94f, 0.88f), // 0 биток (слоновая кость)
        new Color(0.95f, 0.78f, 0.10f), // 1 жёлтый
        new Color(0.11f, 0.30f, 0.78f), // 2 синий
        new Color(0.84f, 0.14f, 0.12f), // 3 красный
        new Color(0.38f, 0.14f, 0.56f), // 4 фиолетовый
        new Color(0.94f, 0.42f, 0.08f), // 5 оранжевый
        new Color(0.08f, 0.46f, 0.22f), // 6 зелёный
        new Color(0.50f, 0.11f, 0.14f), // 7 бордовый
        new Color(0.08f, 0.08f, 0.09f), // 8 чёрный
        new Color(0.95f, 0.78f, 0.10f), // 9 жёлтый полосатый
        new Color(0.11f, 0.30f, 0.78f), // 10 синий полосатый
        new Color(0.84f, 0.14f, 0.12f), // 11 красный полосатый
        new Color(0.38f, 0.14f, 0.56f), // 12 фиолетовый полосатый
        new Color(0.94f, 0.42f, 0.08f), // 13 оранжевый полосатый
        new Color(0.08f, 0.46f, 0.22f), // 14 зелёный полосатый
        new Color(0.50f, 0.11f, 0.14f)  // 15 бордовый полосатый
    };

    // ---------- материалы и процедурные текстуры ----------

    static Shader GetStandardShader()
    {
        Shader s = Shader.Find("Standard");
        return s != null ? s : Shader.Find("Diffuse");
    }

    static void EnsureMaterials()
    {
        if (matWalnut != null) return;

        woodTex = CreateWoodTexture(256, 256, new Color(0.24f, 0.12f, 0.06f), new Color(0.38f, 0.20f, 0.10f));
        mapleTex = CreateWoodTexture(128, 256, new Color(0.83f, 0.71f, 0.50f), new Color(0.92f, 0.82f, 0.63f));
        feltTex = CreateFeltTexture(256, 512);

        Shader std = GetStandardShader();

        matWalnut = new Material(std) { name = "Billiard_Walnut", mainTexture = woodTex, color = Color.white };
        matWalnut.SetFloat("_Metallic", 0.04f);
        matWalnut.SetFloat("_Glossiness", 0.62f);

        matWalnutDark = new Material(std) { name = "Billiard_WalnutDark", mainTexture = woodTex, color = new Color(0.56f, 0.48f, 0.42f) };
        matWalnutDark.SetFloat("_Metallic", 0.05f);
        matWalnutDark.SetFloat("_Glossiness", 0.55f);

        matMaple = new Material(std) { name = "Billiard_Maple", mainTexture = mapleTex, color = Color.white };
        matMaple.SetFloat("_Metallic", 0.02f);
        matMaple.SetFloat("_Glossiness", 0.68f);

        matWrap = new Material(std) { name = "Billiard_Wrap", color = new Color(0.11f, 0.10f, 0.10f) };
        matWrap.SetFloat("_Metallic", 0.0f);
        matWrap.SetFloat("_Glossiness", 0.22f);

        matBrass = new Material(std) { name = "Billiard_Brass", color = new Color(0.86f, 0.69f, 0.34f) };
        matBrass.SetFloat("_Metallic", 0.88f);
        matBrass.SetFloat("_Glossiness", 0.78f);

        matFelt = new Material(std) { name = "Billiard_Felt", mainTexture = feltTex, color = Color.white };
        matFelt.SetFloat("_Metallic", 0.0f);
        matFelt.SetFloat("_Glossiness", 0.14f);

        matCushion = new Material(std) { name = "Billiard_Cushion", color = new Color(0.06f, 0.34f, 0.21f) };
        matCushion.SetFloat("_Metallic", 0.0f);
        matCushion.SetFloat("_Glossiness", 0.18f);

        matPocket = new Material(std) { name = "Billiard_Pocket", color = new Color(0.04f, 0.035f, 0.03f) };
        matPocket.SetFloat("_Metallic", 0.05f);
        matPocket.SetFloat("_Glossiness", 0.15f);

        matChalk = new Material(std) { name = "Billiard_Chalk", color = new Color(0.18f, 0.48f, 0.80f) };
        matChalk.SetFloat("_Metallic", 0.0f);
        matChalk.SetFloat("_Glossiness", 0.12f);

        matFerrule = new Material(std) { name = "Billiard_Ferrule", color = new Color(0.95f, 0.93f, 0.87f) };
        matFerrule.SetFloat("_Metallic", 0.0f);
        matFerrule.SetFloat("_Glossiness", 0.72f);

        matRubber = new Material(std) { name = "Billiard_Rubber", color = new Color(0.09f, 0.09f, 0.10f) };
        matRubber.SetFloat("_Metallic", 0.0f);
        matRubber.SetFloat("_Glossiness", 0.25f);
    }

    public static Material GetBallMaterial(int number)
    {
        EnsureMaterials();
        int idx = Mathf.Clamp(number, 0, 15);
        if (ballTextures[idx] == null)
            ballTextures[idx] = CreateBallTexture(idx);

        Material m = new Material(GetStandardShader())
        {
            name = "Billiard_Ball_" + idx,
            mainTexture = ballTextures[idx],
            color = Color.white
        };
        m.SetFloat("_Metallic", 0.04f);
        m.SetFloat("_Glossiness", 0.90f);
        return m;
    }

    public static Color GetBallColor(int number)
    {
        return BallColors[Mathf.Clamp(number, 0, 15)];
    }

    static Texture2D CreateWoodTexture(int w, int h, Color darkCol, Color lightCol)
    {
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, true);
        tex.wrapMode = TextureWrapMode.Repeat;
        Color[] px = new Color[w * h];
        for (int y = 0; y < h; y++)
        {
            float v = (float)y / h;
            for (int x = 0; x < w; x++)
            {
                float u = (float)x / w;
                float grain = Mathf.Sin((u * 14f + Mathf.Sin(v * 6.283f) * 0.45f) * 3.14159f) * 0.5f + 0.5f;
                float fine = Mathf.Sin((u * 46f + v * 4f) * 3.14159f) * 0.15f;
                float wave = Mathf.Sin((u * 5f + v * 2f) * 6.283f) * 0.12f;
                float t = Mathf.Clamp01(grain * 0.65f + fine + wave + 0.18f);
                px[y * w + x] = Color.Lerp(darkCol, lightCol, t);
            }
        }
        tex.SetPixels(px);
        tex.Apply(true);
        return tex;
    }

    static Texture2D CreateFeltTexture(int w, int h)
    {
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, true);
        tex.wrapMode = TextureWrapMode.Clamp;
        Color baseDark = new Color(0.055f, 0.34f, 0.21f);
        Color baseLight = new Color(0.085f, 0.45f, 0.28f);
        Color lineCol = new Color(0.74f, 0.88f, 0.78f);

        Color[] px = new Color[w * h];
        for (int y = 0; y < h; y++)
        {
            float v = (float)y / h;
            for (int x = 0; x < w; x++)
            {
                float u = (float)x / w;
                // Лёгкая фактура турнирного сукна + едва заметная виньетка к бортам
                float hash = Mathf.Sin(x * 12.9898f + y * 78.233f) * 43758.5453f;
                float weave = (hash - Mathf.Floor(hash)) * 0.08f;
                float dx = (u - 0.5f) * 2f;
                float dy = (v - 0.5f) * 2f;
                float vig = Mathf.Clamp01(1f - (dx * dx * 0.22f + dy * dy * 0.18f));
                Color c = Color.Lerp(baseDark, baseLight, Mathf.Clamp01(vig * 0.82f + weave));

                // Линия дома (head string) на четверти длины со стороны битка (v = 0.25)
                if (Mathf.Abs(v - 0.25f) < 0.0024f && u > 0.06f && u < 0.94f)
                    c = Color.Lerp(c, lineCol, 0.45f);

                // Точка дома (0.5, 0.25) и задняя точка пирамиды (0.5, 0.75)
                float dHead = Vector2.Distance(new Vector2(u, v * 2f), new Vector2(0.5f, 0.50f));
                float dFoot = Vector2.Distance(new Vector2(u, v * 2f), new Vector2(0.5f, 1.50f));
                if (dHead < 0.015f || dFoot < 0.015f)
                    c = Color.Lerp(c, new Color(0.92f, 0.86f, 0.64f), 0.78f);

                px[y * w + x] = c;
            }
        }
        tex.SetPixels(px);
        tex.Apply(true);
        return tex;
    }

    // Создаёт чёткую текстуру бильярдного шара с полосой (для 9..15), белым медальоном и номером
    static Texture2D CreateBallTexture(int number)
    {
        int w = 256, h = 128;
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, true);
        Color ivory = new Color(0.96f, 0.94f, 0.89f);
        Color mainCol = BallColors[number];
        bool striped = number >= 9;

        Color[] px = new Color[w * h];
        for (int y = 0; y < h; y++)
        {
            float v = (float)y / h;       // 0..1 (юг -> север)
            float lat = Mathf.Abs(v - 0.5f);
            for (int x = 0; x < w; x++)
            {
                float u = (float)x / w;
                Color c;
                if (number == 0)
                {
                    // Белый биток с 2 еле заметными красными точками-маркерами вращения (как турнирный Aramith Pro-Cup)
                    float dDot1 = Vector2.Distance(new Vector2(u * 2f, v), new Vector2(0.5f, 0.5f));
                    float dDot2 = Vector2.Distance(new Vector2(u * 2f, v), new Vector2(1.5f, 0.5f));
                    c = (dDot1 < 0.045f || dDot2 < 0.045f) ? new Color(0.80f, 0.14f, 0.14f) : ivory;
                }
                else
                {
                    c = striped ? (lat < 0.22f ? mainCol : ivory) : mainCol;

                    // Два белых кружка-медальона с противоположных сторон экватора
                    float d1 = Vector2.Distance(new Vector2((u - 0.25f) * 2f, v - 0.5f), Vector2.zero);
                    float d2 = Vector2.Distance(new Vector2((u - 0.75f) * 2f, v - 0.5f), Vector2.zero);
                    float d = Mathf.Min(d1, d2);
                    if (d < 0.155f)
                        c = ivory;
                    else if (d < 0.172f)
                        c = Color.Lerp(mainCol, Color.black, 0.35f);
                }
                px[y * w + x] = c;
            }
        }

        // Рисуем контрастный номер (1..15) в обоих белых кружках
        if (number >= 1)
        {
            DrawNumberOnTexture(px, w, h, w / 4, h / 2, number, Color.black);
            DrawNumberOnTexture(px, w, h, (w * 3) / 4, h / 2, number, Color.black);
        }

        tex.SetPixels(px);
        tex.Apply(true);
        return tex;
    }

    // Простой пиксельный 3x5 шрифт цифр для шаров (читается идеально с 1-го лица!)
    static readonly string[] DigitGlyphs =
    {
        "111101101101111", // 0
        "010110010010111", // 1
        "111001111100111", // 2
        "111001111001111", // 3
        "101101111001001", // 4
        "111100111001111", // 5
        "111100111101111", // 6
        "111001001001001", // 7
        "111101111101111", // 8
        "111101111001111"  // 9
    };

    static void DrawNumberOnTexture(Color[] px, int w, int h, int cx, int cy, int number, Color col)
    {
        string s = number.ToString();
        int scale = s.Length > 1 ? 3 : 4;
        int glyphW = 3 * scale;
        int glyphH = 5 * scale;
        int gap = scale;
        int totalW = s.Length * glyphW + (s.Length - 1) * gap;
        int startX = cx - totalW / 2;
        int startY = cy - glyphH / 2;

        for (int idx = 0; idx < s.Length; idx++)
        {
            int digit = s[idx] - '0';
            if (digit < 0 || digit > 9) continue;
            string g = DigitGlyphs[digit];
            int gx0 = startX + idx * (glyphW + gap);

            for (int row = 0; row < 5; row++)
            {
                for (int colIdx = 0; colIdx < 3; colIdx++)
                {
                    if (g[row * 3 + colIdx] != '1') continue;
                    int py0 = startY + (4 - row) * scale;
                    int px0 = gx0 + colIdx * scale;
                    for (int dy = 0; dy < scale; dy++)
                    {
                        for (int dx = 0; dx < scale; dx++)
                        {
                            int tx = px0 + dx;
                            int ty = py0 + dy;
                            if (tx >= 0 && tx < w && ty >= 0 && ty < h)
                                px[ty * w + tx] = col;
                        }
                    }
                }
            }
        }
    }

    // ---------- вспомогательные строители примитивов без коллайдеров ----------

    static GameObject AddBox(Transform parent, string name, Vector3 pos, Vector3 size, Material mat, Vector3 euler = default)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        Collider col = go.GetComponent<Collider>();
        if (col != null) Object.DestroyImmediate(col);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localEulerAngles = euler;
        go.transform.localScale = size;
        Renderer r = go.GetComponent<Renderer>();
        r.sharedMaterial = mat;
        return go;
    }

    static GameObject AddCyl(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat, Vector3 euler = default)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = name;
        Collider col = go.GetComponent<Collider>();
        if (col != null) Object.DestroyImmediate(col);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localEulerAngles = euler;
        go.transform.localScale = scale;
        Renderer r = go.GetComponent<Renderer>();
        r.sharedMaterial = mat;
        return go;
    }

    static GameObject AddSphere(Transform parent, string name, Vector3 pos, float diameter, Material mat)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = name;
        Collider col = go.GetComponent<Collider>();
        if (col != null) Object.DestroyImmediate(col);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = Vector3.one * diameter;
        Renderer r = go.GetComponent<Renderer>();
        r.sharedMaterial = mat;
        return go;
    }

    // ---------- 1. БИЛЬЯРДНЫЙ СТОЛ ----------

    public static GameObject BuildTable(bool attachGameplay = true)
    {
        EnsureMaterials();

        GameObject root = new GameObject("BilliardTable");
        Transform t = root.transform;

        float outerW = (HalfW + FrameMargin) * 2f;
        float outerL = (HalfL + FrameMargin) * 2f;
        float bedThickness = 0.24f;
        float bedCenterY = ClothY - bedThickness * 0.5f;

        // 1. Игровая плита с турнирным сукном
        AddBox(t, "SlateBed", new Vector3(0f, bedCenterY - 0.02f, 0f), new Vector3(HalfW * 2f + 0.16f, bedThickness, HalfL * 2f + 0.16f), matWalnutDark);
        AddBox(t, "BaizeCloth", new Vector3(0f, ClothY - 0.015f, 0f), new Vector3(HalfW * 2f + 0.08f, 0.03f, HalfL * 2f + 0.08f), matFelt);

        // 2. Нижняя царга (рама корпуса из тёмного ореха + латунный молдинг)
        float apronH = 0.44f;
        float apronY = ClothY - 0.30f;
        AddBox(t, "Apron_L", new Vector3(-HalfW - 0.14f, apronY, 0f), new Vector3(0.18f, apronH, outerL - 0.52f), matWalnutDark);
        AddBox(t, "Apron_R", new Vector3( HalfW + 0.14f, apronY, 0f), new Vector3(0.18f, apronH, outerL - 0.52f), matWalnutDark);
        AddBox(t, "Apron_F", new Vector3(0f, apronY,  HalfL + 0.14f), new Vector3(outerW - 0.52f, apronH, 0.18f), matWalnutDark);
        AddBox(t, "Apron_B", new Vector3(0f, apronY, -HalfL - 0.14f), new Vector3(outerW - 0.52f, apronH, 0.18f), matWalnutDark);
        AddBox(t, "UnderChassis", new Vector3(0f, apronY - 0.06f, 0f), new Vector3(HalfW * 1.85f, 0.22f, HalfL * 1.85f), matWalnutDark);

        // Латунная полоса-окантовка по периметру царги
        float trimY = apronY - apronH * 0.42f;
        AddBox(t, "BrassTrim_L", new Vector3(-HalfW - 0.24f, trimY, 0f), new Vector3(0.03f, 0.045f, outerL - 0.54f), matBrass);
        AddBox(t, "BrassTrim_R", new Vector3( HalfW + 0.24f, trimY, 0f), new Vector3(0.03f, 0.045f, outerL - 0.54f), matBrass);
        AddBox(t, "BrassTrim_F", new Vector3(0f, trimY,  HalfL + 0.24f), new Vector3(outerW - 0.54f, 0.045f, 0.03f), matBrass);
        AddBox(t, "BrassTrim_B", new Vector3(0f, trimY, -HalfL - 0.24f), new Vector3(outerW - 0.54f, 0.045f, 0.03f), matBrass);

        // 3. 6 массивных точёных ножек из ореха с латунными башмаками и кольцами
        float legTopY = apronY - apronH * 0.35f;
        float[] legXs = { -HalfW + 0.05f, HalfW - 0.05f };
        float[] legZs = { -HalfL + 0.46f, 0f, HalfL - 0.46f };
        int legIdx = 0;
        foreach (float lx in legXs)
        {
            foreach (float lz in legZs)
            {
                legIdx++;
                AddBox(t, "LegTop_" + legIdx, new Vector3(lx, legTopY - 0.16f, lz), new Vector3(0.32f, 0.36f, 0.32f), matWalnut);
                AddCyl(t, "LegShaft_" + legIdx, new Vector3(lx, legTopY * 0.48f, lz), new Vector3(0.24f, legTopY * 0.46f, 0.24f), matWalnut);
                AddCyl(t, "LegCollarTop_" + legIdx, new Vector3(lx, legTopY - 0.34f, lz), new Vector3(0.29f, 0.045f, 0.29f), matBrass);
                AddCyl(t, "LegFoot_" + legIdx, new Vector3(lx, 0.09f, lz), new Vector3(0.27f, 0.09f, 0.27f), matBrass);
                AddCyl(t, "LegPad_" + legIdx, new Vector3(lx, 0.02f, lz), new Vector3(0.29f, 0.02f, 0.29f), matRubber);
            }
        }

        // 4. Резиновые борта (6 сегментов с проёмами под все 6 луз) + верхние деревянные поручни
        float cushionY = ClothY + RailHeight * 0.48f;
        float woodRailY = ClothY + RailHeight * 0.54f;
        float cornerGap = PocketRadius * 1.18f;
        float sideGap = PocketRadius * 1.12f;

        // Короткие борта (+Z и -Z)
        float shortCushionLen = (HalfW - cornerGap) * 2f;
        float shortWoodLen = (HalfW - cornerGap * 0.72f) * 2f;
        foreach (float sz in new float[] { -1f, 1f })
        {
            AddBox(t, "Cushion_Short_" + sz, new Vector3(0f, cushionY, sz * (HalfL + 0.055f)), new Vector3(shortCushionLen, RailHeight * 0.90f, 0.11f), matCushion);
            AddBox(t, "WoodRail_Short_" + sz, new Vector3(0f, woodRailY, sz * (HalfL + 0.22f)), new Vector3(shortWoodLen, RailHeight * 1.08f, 0.24f), matWalnut);

            // 3 латунных бриллианта-прицела на каждом коротком борту
            for (int k = -1; k <= 1; k++)
                AddBox(t, "Diamond_S_" + sz + "_" + k, new Vector3(k * (HalfW * 0.5f), woodRailY + RailHeight * 0.55f, sz * (HalfL + 0.22f)),
                    new Vector3(0.055f, 0.012f, 0.055f), matBrass, new Vector3(0f, 45f, 0f));
        }

        // Длинные борта (-X и +X), каждый разбит на 2 половины центральной лузой
        float halfSegCushionLen = HalfL - cornerGap - sideGap;
        float halfSegCenterZ = sideGap + halfSegCushionLen * 0.5f;
        float halfSegWoodLen = HalfL - cornerGap * 0.72f - sideGap * 0.72f;
        float halfSegWoodZ = sideGap * 0.72f + halfSegWoodLen * 0.5f;

        foreach (float sx in new float[] { -1f, 1f })
        {
            foreach (float sz in new float[] { -1f, 1f })
            {
                AddBox(t, "Cushion_Long_" + sx + "_" + sz, new Vector3(sx * (HalfW + 0.055f), cushionY, sz * halfSegCenterZ),
                    new Vector3(0.11f, RailHeight * 0.90f, halfSegCushionLen), matCushion);
                AddBox(t, "WoodRail_Long_" + sx + "_" + sz, new Vector3(sx * (HalfW + 0.22f), woodRailY, sz * halfSegWoodZ),
                    new Vector3(0.24f, RailHeight * 1.08f, halfSegWoodLen), matWalnut);

                // 3 латунных бриллианта на каждой половине длинного борта
                for (int k = 1; k <= 3; k++)
                {
                    float dz = sz * (HalfL * (k / 4f));
                    AddBox(t, "Diamond_L_" + sx + "_" + sz + "_" + k, new Vector3(sx * (HalfW + 0.22f), woodRailY + RailHeight * 0.55f, dz),
                        new Vector3(0.055f, 0.012f, 0.055f), matBrass, new Vector3(0f, 45f, 0f));
                }
            }
        }

        // 5. 6 луз (тёмные кожаные стаканы + латунные скобы-углы)
        Vector2[] pockets = GetPocketCentersLocal();
        for (int i = 0; i < pockets.Length; i++)
        {
            Vector2 p = pockets[i];
            bool isCorner = Mathf.Abs(p.y) > 0.5f;
            float cupR = PocketRadius * 1.95f;

            // Чёрное отверстие лузы чуть выше сукна (тёмная лунка)
            AddCyl(t, "PocketHole_" + i, new Vector3(p.x, ClothY - 0.005f, p.y), new Vector3(cupR, 0.025f, cupR), matPocket);
            // Глубокий стакан-сетка под столом
            AddCyl(t, "PocketBasket_" + i, new Vector3(p.x, ClothY - 0.28f, p.y), new Vector3(cupR * 0.96f, 0.26f, cupR * 0.96f), matPocket);

            // Латунная накладка-скоба снаружи угла / боковины
            if (isCorner)
            {
                float sx = Mathf.Sign(p.x);
                float sz = Mathf.Sign(p.y);
                AddBox(t, "CornerPlate_" + i,
                    new Vector3(sx * (HalfW + FrameMargin - 0.08f), woodRailY + 0.01f, sz * (HalfL + FrameMargin - 0.08f)),
                    new Vector3(0.32f, RailHeight * 1.15f, 0.32f), matBrass);
            }
            else
            {
                float sx = Mathf.Sign(p.x);
                AddBox(t, "SidePlate_" + i,
                    new Vector3(sx * (HalfW + FrameMargin - 0.06f), woodRailY + 0.01f, 0f),
                    new Vector3(0.20f, RailHeight * 1.14f, sideGap * 1.48f), matBrass);
            }
        }

        // Единый коллайдер корпуса стола — игрок не проходит сквозь стол, а редактор легко его выбирает/передвигает
        BoxCollider col = root.AddComponent<BoxCollider>();
        col.center = new Vector3(0f, (ClothY + RailHeight) * 0.5f, 0f);
        col.size = new Vector3(outerW, ClothY + RailHeight, outerL);

        if (attachGameplay)
        {
            // Awake() внутри AddComponent сразу строит и расставляет все 16 шаров
            root.AddComponent<BilliardTableController>();
        }
        else
        {
            // Для превью в каталоге сразу ставим красивые 16 шаров в пирамиде
            BuildStaticPreviewBalls(t);
        }

        return root;
    }

    public static Vector2[] GetPocketCentersLocal()
    {
        float cx = HalfW + 0.04f;
        float cz = HalfL + 0.04f;
        float mx = HalfW + 0.09f;
        return new Vector2[]
        {
            new Vector2(-cx, -cz),
            new Vector2( cx, -cz),
            new Vector2(-cx,  cz),
            new Vector2( cx,  cz),
            new Vector2(-mx,  0f),
            new Vector2( mx,  0f)
        };
    }

    // Расстановка 16 шаров (биток + треугольник из 15 шаров с чёрной «восьмёркой» в центре)
    public static Vector2[] GetInitialRackPositions()
    {
        Vector2[] pos = new Vector2[16];
        // 0 = белый биток в зоне дома (-Z)
        pos[0] = new Vector2(0f, -HalfL * 0.52f);

        // Порядок номеров в 5 рядах классической пирамиды 8-ball
        int[] order = { 1, 9, 2, 10, 8, 3, 11, 4, 12, 5, 13, 6, 14, 7, 15 };
        float footZ = HalfL * 0.48f;
        float diam = BallRadius * 2.02f;
        float rowStep = diam * 0.8660254f; // sqrt(3)/2

        int idx = 0;
        for (int row = 0; row < 5; row++)
        {
            for (int col = 0; col <= row; col++)
            {
                int ballNum = order[idx++];
                float x = (col - row * 0.5f) * diam;
                float z = footZ + row * rowStep;
                pos[ballNum] = new Vector2(x, z);
            }
        }
        return pos;
    }

    static void BuildStaticPreviewBalls(Transform tableRoot)
    {
        Vector2[] positions = GetInitialRackPositions();
        for (int i = 0; i < 16; i++)
        {
            AddSphere(tableRoot, "PreviewBall_" + i,
                new Vector3(positions[i].x, ClothY + BallRadius, positions[i].y),
                BallRadius * 2f, GetBallMaterial(i));
        }
    }

    // ---------- 2. СТОЙКА С КИЯМИ (отдельный предмет) ----------

    public static GameObject BuildCueRack(bool attachGameplay = true)
    {
        EnsureMaterials();

        GameObject root = new GameObject("CueRack");
        Transform t = root.transform;

        float rackW = 1.88f;
        float rackH = 3.55f;
        float rackD = 0.62f;

        // Нижний массивный цоколь из ореха + фетровое ложе
        AddBox(t, "RackBase", new Vector3(0f, 0.14f, 0f), new Vector3(rackW, 0.28f, rackD), matWalnut);
        AddBox(t, "RackBaseTrim", new Vector3(0f, 0.03f, 0f), new Vector3(rackW + 0.08f, 0.06f, rackD + 0.08f), matWalnutDark);
        AddBox(t, "RackFeltPad", new Vector3(0f, 0.29f, 0.04f), new Vector3(rackW - 0.24f, 0.03f, rackD - 0.22f), matFelt);

        // Задняя резная спинка и 2 вертикальные колонны с латунными кольцами
        AddBox(t, "RackBackPanel", new Vector3(0f, rackH * 0.50f, -rackD * 0.38f), new Vector3(rackW - 0.16f, rackH - 0.34f, 0.08f), matWalnutDark);
        foreach (float sx in new float[] { -rackW * 0.45f, rackW * 0.45f })
        {
            AddCyl(t, "RackPost_" + sx, new Vector3(sx, rackH * 0.50f, -0.02f), new Vector3(0.11f, rackH * 0.48f, 0.11f), matWalnut);
            AddCyl(t, "RackPostRingB_" + sx, new Vector3(sx, 0.34f, -0.02f), new Vector3(0.14f, 0.04f, 0.14f), matBrass);
            AddCyl(t, "RackPostRingT_" + sx, new Vector3(sx, rackH - 0.24f, -0.02f), new Vector3(0.14f, 0.04f, 0.14f), matBrass);
        }

        // Средняя полочка с 2 кубиками синего мела и 3 декоративными шарами
        AddBox(t, "RackMidShelf", new Vector3(0f, 1.15f, -0.08f), new Vector3(rackW - 0.18f, 0.08f, 0.34f), matWalnut);
        AddBox(t, "Chalk_1", new Vector3(-0.62f, 1.24f, 0.02f), new Vector3(0.09f, 0.09f, 0.09f), matChalk, new Vector3(0f, 18f, 0f));
        AddBox(t, "Chalk_2", new Vector3( 0.62f, 1.24f, 0.02f), new Vector3(0.09f, 0.09f, 0.09f), matChalk, new Vector3(0f, -24f, 0f));
        AddSphere(t, "DecorBall_1", new Vector3(-0.30f, 1.30f, -0.06f), BallRadius * 1.9f, GetBallMaterial(8));
        AddSphere(t, "DecorBall_2", new Vector3( 0.00f, 1.30f, -0.06f), BallRadius * 1.9f, GetBallMaterial(3));
        AddSphere(t, "DecorBall_3", new Vector3( 0.30f, 1.30f, -0.06f), BallRadius * 1.9f, GetBallMaterial(1));

        // Верхний карниз с латунными зажимами для киёв
        AddBox(t, "RackTopCrown", new Vector3(0f, rackH - 0.10f, -0.04f), new Vector3(rackW + 0.12f, 0.20f, rackD * 0.88f), matWalnut);
        AddBox(t, "RackTopBrass", new Vector3(0f, rackH - 0.22f, 0.12f), new Vector3(rackW - 0.22f, 0.05f, 0.14f), matBrass);

        // 4 вертикальных кия в стойке (когда игрок берёт кий, один кий наглядно пропадает со стойки!)
        float[] cueXs = { -0.54f, -0.18f, 0.18f, 0.54f };
        List<GameObject> standingCues = new List<GameObject>();
        for (int i = 0; i < cueXs.Length; i++)
        {
            float cx = cueXs[i];
            AddCyl(t, "SlotRing_" + i, new Vector3(cx, 0.31f, 0.12f), new Vector3(0.12f, 0.02f, 0.12f), matBrass);
            AddCyl(t, "TopClip_" + i, new Vector3(cx, rackH - 0.22f, 0.14f), new Vector3(0.09f, 0.04f, 0.09f), matBrass);

            GameObject cue = BuildCueVisual("RackCue_" + i, 3.15f);
            cue.transform.SetParent(t, false);
            // В BuildCueVisual наклейка на z=0, турняк на z=-length; разворачиваем вертикально наклейкой вверх
            cue.transform.localPosition = new Vector3(cx, 0.30f + 3.15f, 0.12f);
            cue.transform.localEulerAngles = new Vector3(-90f, 0f, 0f);
            standingCues.Add(cue);
        }

        BoxCollider col = root.AddComponent<BoxCollider>();
        col.center = new Vector3(0f, rackH * 0.5f, 0f);
        col.size = new Vector3(rackW + 0.14f, rackH, rackD + 0.16f);

        if (attachGameplay)
        {
            BilliardCueRack rack = root.AddComponent<BilliardCueRack>();
            rack.rackCues = standingCues.ToArray();
        }

        return root;
    }

    // ---------- 3. БИЛЬЯРДНЫЙ КИЙ (только сам кий, без руки!) ----------
    // Ось +Z: z = 0 — синяя наклейка (кончик), z = -length — резиновый бампер турняка.
    public static GameObject BuildCueVisual(string name = "FirstPersonCue", float totalLength = 3.45f)
    {
        EnsureMaterials();

        GameObject cue = new GameObject(name);
        Transform t = cue.transform;

        // 1. Синяя кожаная наклейка (tip) в z = 0 .. -0.024
        AddTaperedSegment(t, "Cue_Tip", -0.024f, 0.0f, 0.017f, 0.014f, matChalk);
        // 2. Белый стаканчик (ferrule)
        AddTaperedSegment(t, "Cue_Ferrule", -0.095f, -0.024f, 0.019f, 0.017f, matFerrule);
        // 3. Светлый кленовый шафт (shaft) — плавно утолщается к скрутке
        float jointZ = -totalLength * 0.50f;
        AddTaperedSegment(t, "Cue_Shaft", jointZ, -0.095f, 0.031f, 0.019f, matMaple);
        // 4. Латунное кольцо скрутки (joint collar)
        AddTaperedSegment(t, "Cue_JointBrass", jointZ - 0.06f, jointZ, 0.033f, 0.031f, matBrass);
        // 5. Верхняя часть турняка (тёмный орех)
        float wrapStartZ = -totalLength * 0.62f;
        AddTaperedSegment(t, "Cue_Forearm", wrapStartZ, jointZ - 0.06f, 0.037f, 0.033f, matWalnut);
        // 6. Обмотка (Irish linen wrap)
        float wrapEndZ = -totalLength * 0.87f;
        AddTaperedSegment(t, "Cue_Wrap", wrapEndZ, wrapStartZ, 0.043f, 0.037f, matWrap);
        // 7. Декоративное латунное кольцо перед пяткой
        AddTaperedSegment(t, "Cue_ButtRing", wrapEndZ - 0.035f, wrapEndZ, 0.044f, 0.043f, matBrass);
        // 8. Пятка из тёмного ореха + резиновый бампер
        AddTaperedSegment(t, "Cue_ButtSleeve", -totalLength + 0.055f, wrapEndZ - 0.035f, 0.046f, 0.044f, matWalnutDark);
        AddTaperedSegment(t, "Cue_Bumper", -totalLength, -totalLength + 0.055f, 0.042f, 0.046f, matRubber);

        return cue;
    }

    // Создаёт гладкий конический сегмент вдоль оси Z (от z0 с радиусом r0 до z1 с радиусом r1)
    static void AddTaperedSegment(Transform parent, string name, float z0, float z1, float r0, float r1, Material mat)
    {
        const int segs = 16;
        Mesh mesh = new Mesh { name = name + "_Mesh" };

        Vector3[] verts = new Vector3[(segs + 1) * 2 + 2];
        Vector3[] norms = new Vector3[verts.Length];
        Vector2[] uvs = new Vector2[verts.Length];
        int[] tris = new int[segs * 6 + segs * 6];

        float len = Mathf.Max(0.001f, z1 - z0);
        float dr = r0 - r1;

        for (int i = 0; i <= segs; i++)
        {
            float u = (float)i / segs;
            float a = u * Mathf.PI * 2f;
            float ca = Mathf.Cos(a);
            float sa = Mathf.Sin(a);
            Vector3 n = new Vector3(ca * len, sa * len, dr).normalized;

            int v0 = i * 2;
            int v1 = v0 + 1;
            verts[v0] = new Vector3(ca * r0, sa * r0, z0);
            verts[v1] = new Vector3(ca * r1, sa * r1, z1);
            norms[v0] = n;
            norms[v1] = n;
            uvs[v0] = new Vector2(u, 0f);
            uvs[v1] = new Vector2(u, 1f);
        }

        int cap0 = (segs + 1) * 2;
        int cap1 = cap0 + 1;
        verts[cap0] = new Vector3(0f, 0f, z0);
        norms[cap0] = Vector3.back;
        uvs[cap0] = new Vector2(0.5f, 0.5f);

        verts[cap1] = new Vector3(0f, 0f, z1);
        norms[cap1] = Vector3.forward;
        uvs[cap1] = new Vector2(0.5f, 0.5f);

        int ti = 0;
        for (int i = 0; i < segs; i++)
        {
            int a = i * 2;
            int b = a + 1;
            int c = a + 2;
            int d = a + 3;

            tris[ti++] = a; tris[ti++] = b; tris[ti++] = c;
            tris[ti++] = c; tris[ti++] = b; tris[ti++] = d;

            // Заглушки торцов
            tris[ti++] = cap0; tris[ti++] = a; tris[ti++] = c;
            tris[ti++] = cap1; tris[ti++] = d; tris[ti++] = b;
        }

        mesh.vertices = verts;
        mesh.normals = norms;
        mesh.uv = uvs;
        mesh.triangles = tris;
        mesh.RecalculateBounds();

        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        MeshFilter mf = go.AddComponent<MeshFilter>();
        mf.sharedMesh = mesh;
        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
    }
}
