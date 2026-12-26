using UnityEngine;

// Единая визуальная тема «тёмный орех + античная латунь + пергамент» для всех IMGUI-окон:
// - панель чтения описаний (Interactor)
// - HUD редактирования и подсказки (RoomEditor)
// - каталог «Инструменты» (RoomEditorMenu)
// - подсказки взаимодействия и тосты
// Все текстуры генерируются процедурно один раз (без растягивания на любых разрешениях).
public static class MuseumUITheme
{
    public static readonly Color WoodDark = new Color(0.16f, 0.095f, 0.055f, 0.96f);
    public static readonly Color WoodMid = new Color(0.24f, 0.145f, 0.082f, 0.98f);
    public static readonly Color WoodHeader = new Color(0.29f, 0.175f, 0.095f, 1f);
    public static readonly Color BrassBright = new Color(0.89f, 0.72f, 0.36f, 1f);
    public static readonly Color BrassMid = new Color(0.68f, 0.50f, 0.22f, 1f);
    public static readonly Color BrassDark = new Color(0.36f, 0.24f, 0.10f, 1f);
    public static readonly Color CreamText = new Color(0.96f, 0.91f, 0.80f, 1f);
    public static readonly Color MutedCream = new Color(0.82f, 0.75f, 0.62f, 1f);
    public static readonly Color GoldText = new Color(0.96f, 0.80f, 0.42f, 1f);
    public static readonly Color ParchmentInk = new Color(0.18f, 0.11f, 0.06f, 1f);
    public static readonly Color ParchmentBorder = new Color(0.67f, 0.53f, 0.32f, 0.85f);
    public static readonly Color AccentOk = new Color(0.64f, 0.92f, 0.62f, 1f);
    public static readonly Color AccentWarn = new Color(0.98f, 0.64f, 0.46f, 1f);

    private static Texture2D woodTex;
    private static Texture2D parchmentTex;
    private static Texture2D btnNormalTex, btnHoverTex, btnActiveTex, btnSelectedTex, btnDangerTex;
    private static Texture2D fieldTex;
    private static Texture2D tileNormalTex, tileHoverTex;

    public static GUIStyle TitleGold { get; private set; }
    public static GUIStyle HeaderBrass { get; private set; }
    public static GUIStyle BodyCream { get; private set; }
    public static GUIStyle SmallCream { get; private set; }
    public static GUIStyle SmallCenter { get; private set; }
    public static GUIStyle PromptStyle { get; private set; }
    public static GUIStyle ToastStyle { get; private set; }
    public static GUIStyle ButtonBronze { get; private set; }
    public static GUIStyle ButtonSmall { get; private set; }
    public static GUIStyle ButtonTabActive { get; private set; }
    public static GUIStyle ButtonFilterActive { get; private set; }
    public static GUIStyle ButtonDanger { get; private set; }
    public static GUIStyle TextFieldDark { get; private set; }
    public static GUIStyle TextAreaDark { get; private set; }
    public static GUIStyle TileTitle { get; private set; }
    public static GUIStyle TileBig { get; private set; }
    public static GUIStyle ParchmentTitle { get; private set; }
    public static GUIStyle ParchmentBody { get; private set; }
    public static GUIStyle ParchmentHint { get; private set; }
    public static GUIStyle BrandTitle { get; private set; }
    public static GUIStyle TopBarLabel { get; private set; }
    public static GUIStyle ErrorLabel { get; private set; }
    public static GUIStyle BadgeText { get; private set; }

    public static void EnsureInitialized()
    {
        if (woodTex != null && TitleGold != null) return;

        woodTex = BuildWoodTexture(64, 64);
        parchmentTex = BuildParchmentTexture(128, 128);

        btnNormalTex = BuildBevelButtonTexture(32, 32, new Color(0.36f, 0.23f, 0.11f, 1f), new Color(0.26f, 0.16f, 0.08f, 1f), BrassMid, BrassDark);
        btnHoverTex = BuildBevelButtonTexture(32, 32, new Color(0.49f, 0.32f, 0.15f, 1f), new Color(0.36f, 0.22f, 0.10f, 1f), BrassBright, BrassMid);
        btnActiveTex = BuildBevelButtonTexture(32, 32, new Color(0.24f, 0.15f, 0.07f, 1f), new Color(0.30f, 0.19f, 0.09f, 1f), BrassBright, BrassDark);
        btnSelectedTex = BuildBevelButtonTexture(32, 32, new Color(0.62f, 0.43f, 0.16f, 1f), new Color(0.44f, 0.29f, 0.10f, 1f), new Color(1f, 0.87f, 0.52f, 1f), BrassMid);
        btnDangerTex = BuildBevelButtonTexture(32, 32, new Color(0.55f, 0.19f, 0.14f, 1f), new Color(0.38f, 0.12f, 0.09f, 1f), new Color(0.95f, 0.55f, 0.42f, 1f), BrassDark);

        fieldTex = BuildBevelButtonTexture(32, 32, new Color(0.11f, 0.065f, 0.038f, 1f), new Color(0.14f, 0.085f, 0.05f, 1f), BrassMid, BrassDark);
        tileNormalTex = BuildBevelButtonTexture(32, 32, new Color(0.22f, 0.14f, 0.085f, 0.98f), new Color(0.16f, 0.10f, 0.06f, 0.98f), BrassDark, new Color(0.10f, 0.06f, 0.03f, 1f));
        tileHoverTex = BuildBevelButtonTexture(32, 32, new Color(0.32f, 0.21f, 0.12f, 1f), new Color(0.24f, 0.15f, 0.085f, 1f), BrassBright, BrassMid);

        TitleGold = new GUIStyle(GUI.skin.label) { fontSize = 20, fontStyle = FontStyle.Bold, wordWrap = true };
        TitleGold.normal.textColor = GoldText;

        HeaderBrass = new GUIStyle(GUI.skin.label) { fontSize = 14, fontStyle = FontStyle.Bold };
        HeaderBrass.normal.textColor = BrassBright;

        BodyCream = new GUIStyle(GUI.skin.label) { fontSize = 17, wordWrap = true };
        BodyCream.normal.textColor = CreamText;

        SmallCream = new GUIStyle(GUI.skin.label) { fontSize = 15, wordWrap = true };
        SmallCream.normal.textColor = MutedCream;

        SmallCenter = new GUIStyle(SmallCream) { alignment = TextAnchor.MiddleCenter };

        PromptStyle = new GUIStyle(GUI.skin.label) { fontSize = 20, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        PromptStyle.normal.textColor = CreamText;

        ToastStyle = new GUIStyle(GUI.skin.label) { fontSize = 18, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = true };
        ToastStyle.normal.textColor = GoldText;

        ButtonBronze = MakeButtonStyle(17, FontStyle.Bold, CreamText, btnNormalTex, btnHoverTex, btnActiveTex);
        ButtonSmall = MakeButtonStyle(14, FontStyle.Bold, CreamText, btnNormalTex, btnHoverTex, btnActiveTex);
        ButtonTabActive = MakeButtonStyle(17, FontStyle.Bold, new Color(1f, 0.96f, 0.84f, 1f), btnSelectedTex, btnSelectedTex, btnActiveTex);
        ButtonFilterActive = MakeButtonStyle(14, FontStyle.Bold, new Color(1f, 0.96f, 0.84f, 1f), btnSelectedTex, btnSelectedTex, btnActiveTex);
        ButtonDanger = MakeButtonStyle(16, FontStyle.Bold, new Color(1f, 0.92f, 0.88f, 1f), btnDangerTex, btnDangerTex, btnActiveTex);

        TextFieldDark = new GUIStyle(GUI.skin.textField)
        {
            fontSize = 19,
            alignment = TextAnchor.MiddleLeft,
            padding = new RectOffset(10, 10, 4, 4)
        };
        TextFieldDark.normal.background = fieldTex;
        TextFieldDark.focused.background = fieldTex;
        TextFieldDark.hover.background = fieldTex;
        TextFieldDark.normal.textColor = CreamText;
        TextFieldDark.focused.textColor = Color.white;
        TextFieldDark.hover.textColor = CreamText;
        TextFieldDark.border = new RectOffset(4, 4, 4, 4);

        TextAreaDark = new GUIStyle(GUI.skin.textArea)
        {
            fontSize = 15,
            wordWrap = true,
            padding = new RectOffset(10, 10, 8, 8)
        };
        TextAreaDark.normal.background = fieldTex;
        TextAreaDark.focused.background = fieldTex;
        TextAreaDark.hover.background = fieldTex;
        TextAreaDark.normal.textColor = CreamText;
        TextAreaDark.focused.textColor = Color.white;
        TextAreaDark.hover.textColor = CreamText;
        TextAreaDark.border = new RectOffset(4, 4, 4, 4);

        BrandTitle = new GUIStyle(GUI.skin.label) { fontSize = 20, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft, wordWrap = false };
        BrandTitle.normal.textColor = GoldText;

        TopBarLabel = new GUIStyle(GUI.skin.label) { fontSize = 14, fontStyle = FontStyle.Normal, alignment = TextAnchor.MiddleLeft, wordWrap = false, clipping = TextClipping.Clip };
        TopBarLabel.normal.textColor = MutedCream;

        ErrorLabel = new GUIStyle(GUI.skin.label) { fontSize = 13, fontStyle = FontStyle.Bold, wordWrap = true };
        ErrorLabel.normal.textColor = AccentWarn;

        BadgeText = new GUIStyle(GUI.skin.label) { fontSize = 12, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = false };
        BadgeText.normal.textColor = CreamText;

        TileTitle = new GUIStyle(GUI.skin.label) { fontSize = 13, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, clipping = TextClipping.Clip, wordWrap = false };
        TileTitle.normal.textColor = CreamText;

        TileBig = new GUIStyle(GUI.skin.label) { fontSize = 40, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        TileBig.normal.textColor = new Color(1f, 0.93f, 0.78f, 0.9f);

        ParchmentTitle = new GUIStyle(GUI.skin.label) { fontSize = 26, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = true };
        ParchmentTitle.normal.textColor = GoldText;

        ParchmentBody = new GUIStyle(GUI.skin.label) { fontSize = 21, wordWrap = true };
        ParchmentBody.normal.textColor = ParchmentInk;

        ParchmentHint = new GUIStyle(GUI.skin.label) { fontSize = 16, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        ParchmentHint.normal.textColor = MutedCream;
    }

    static GUIStyle MakeButtonStyle(int fontSize, FontStyle style, Color textColor, Texture2D norm, Texture2D hov, Texture2D act)
    {
        GUIStyle s = new GUIStyle(GUI.skin.button)
        {
            fontSize = fontSize,
            fontStyle = style,
            alignment = TextAnchor.MiddleCenter,
            padding = new RectOffset(8, 8, 4, 4)
        };
        s.normal.background = norm;
        s.hover.background = hov;
        s.active.background = act;
        s.focused.background = norm;
        s.normal.textColor = textColor;
        s.hover.textColor = new Color(1f, 0.97f, 0.86f, 1f);
        s.active.textColor = GoldText;
        s.focused.textColor = textColor;
        s.border = new RectOffset(4, 4, 4, 4);
        return s;
    }

    // ---------- рисование рамок в стиле дерева и латуни ----------

    public static void DrawTopBarBackground(Rect r)
    {
        EnsureInitialized();
        Texture2D white = Texture2D.whiteTexture;

        // Мягкая тень под шапкой
        GUI.color = new Color(0f, 0f, 0f, 0.36f);
        GUI.DrawTexture(new Rect(r.x, r.yMax, r.width, 5f), white);

        // Текстура тёмного ореха (тайлинг — никогда не растягивается даже на 21:9 и 4K!)
        GUI.color = new Color(1f, 1f, 1f, 0.96f);
        GUI.DrawTextureWithTexCoords(r, woodTex, new Rect(0f, 0f, r.width / 128f, r.height / 128f));

        // Тонкий верхний блик и двойной латунный кант снизу
        GUI.color = new Color(BrassBright.r, BrassBright.g, BrassBright.b, 0.25f);
        GUI.DrawTexture(new Rect(r.x, r.y, r.width, 1f), white);
        GUI.color = BrassMid;
        GUI.DrawTexture(new Rect(r.x, r.yMax - 2f, r.width, 2f), white);
        GUI.color = new Color(0.06f, 0.03f, 0.015f, 1f);
        GUI.DrawTexture(new Rect(r.x, r.yMax - 1f, r.width, 1f), white);
        GUI.color = Color.white;
    }

    public static void DrawSubCard(Rect r, float alpha = 0.92f)
    {
        EnsureInitialized();
        Texture2D white = Texture2D.whiteTexture;
        GUI.color = new Color(0.115f, 0.068f, 0.038f, alpha);
        GUI.DrawTexture(r, white);
        DrawOutline(r, 1f, new Color(BrassMid.r, BrassMid.g, BrassMid.b, 0.65f * alpha));
        GUI.color = Color.white;
    }

    public static void DrawPillBadge(Rect r, string text, Color fillColor, Color textColor)
    {
        EnsureInitialized();
        Texture2D white = Texture2D.whiteTexture;
        GUI.color = fillColor;
        GUI.DrawTexture(r, white);
        DrawOutline(r, 1f, new Color(BrassBright.r, BrassBright.g, BrassBright.b, 0.55f));
        Color prev = BadgeText.normal.textColor;
        BadgeText.normal.textColor = textColor;
        GUI.color = Color.white;
        GUI.Label(r, text, BadgeText);
        BadgeText.normal.textColor = prev;
    }

    public static void DrawWoodPanel(Rect r, float alpha = 0.96f, bool cornerBrackets = true)
    {
        EnsureInitialized();
        Texture2D white = Texture2D.whiteTexture;

        // Мягкая тень под панелью
        GUI.color = new Color(0f, 0f, 0f, 0.42f * alpha);
        GUI.DrawTexture(new Rect(r.x + 5f, r.y + 6f, r.width, r.height), white);

        // Текстура тёмного ореха
        GUI.color = new Color(1f, 1f, 1f, alpha);
        GUI.DrawTextureWithTexCoords(r, woodTex, new Rect(0f, 0f, r.width / 128f, r.height / 128f));

        // Тёмный внешний кант
        DrawOutline(r, 2f, new Color(0.08f, 0.045f, 0.02f, alpha));
        // Латунная рамка
        DrawOutline(Inset(r, 2f), 2f, new Color(BrassMid.r, BrassMid.g, BrassMid.b, alpha));
        // Тонкая внутренняя золотая линия
        DrawOutline(Inset(r, 6f), 1f, new Color(BrassBright.r, BrassBright.g, BrassBright.b, 0.55f * alpha));

        if (cornerBrackets && r.width >= 90f && r.height >= 44f)
            DrawCornerBrackets(r, alpha);

        GUI.color = Color.white;
    }

    // Окно описания в стиле деревянной рамы + плашки заголовка + пергамента (как инфа.png / уведы.png)
    public static Rect DrawParchmentDialog(Rect panel, string title, out Rect footerRect)
    {
        EnsureInitialized();
        Texture2D white = Texture2D.whiteTexture;

        DrawWoodPanel(panel, 0.98f, true);

        // Плашка заголовка сверху
        float headerH = 54f;
        Rect headerPlaque = new Rect(panel.x + 28f, panel.y + 14f, panel.width - 56f, headerH);
        GUI.color = WoodHeader;
        GUI.DrawTexture(headerPlaque, white);
        DrawOutline(headerPlaque, 2f, BrassMid);
        DrawOutline(Inset(headerPlaque, 3f), 1f, new Color(BrassBright.r, BrassBright.g, BrassBright.b, 0.65f));
        GUI.color = Color.white;
        GUI.Label(headerPlaque, title, ParchmentTitle);

        // Пергаментный лист для текста
        float footerH = 40f;
        Rect sheet = new Rect(panel.x + 22f, headerPlaque.yMax + 14f, panel.width - 44f, panel.height - headerH - footerH - 46f);

        // Тень от деревянной рамки внутрь листа
        GUI.color = new Color(0.10f, 0.055f, 0.025f, 0.9f);
        GUI.DrawTexture(new Rect(sheet.x - 2f, sheet.y - 2f, sheet.width + 4f, sheet.height + 4f), white);

        GUI.color = Color.white;
        GUI.DrawTexture(sheet, parchmentTex, ScaleMode.StretchToFill);

        // Двойная старинная рамка на пергаменте
        DrawOutline(Inset(sheet, 5f), 2f, ParchmentBorder);
        DrawOutline(Inset(sheet, 9f), 1f, new Color(ParchmentBorder.r, ParchmentBorder.g, ParchmentBorder.b, 0.55f));

        // Маленькие декоративные уголки на пергаменте
        DrawSmallCornerDots(Inset(sheet, 9f), ParchmentBorder);

        // Нижняя строка подсказки (E — закрыть)
        footerRect = new Rect(panel.x + 24f, sheet.yMax + 8f, panel.width - 48f, footerH - 6f);
        DrawDivider(new Rect(panel.x + 48f, sheet.yMax + 4f, panel.width - 96f, 2f));
        GUI.color = Color.white;

        return Inset(sheet, 20f);
    }

    public static void DrawPromptPill(Rect r, string text)
    {
        EnsureInitialized();
        DrawWoodPanel(r, 0.94f, true);
        GUI.Label(r, text, PromptStyle);
    }

    public static void DrawToastPill(float screenW, float centerY, string text)
    {
        if (string.IsNullOrEmpty(text)) return;
        EnsureInitialized();
        float maxW = Mathf.Min(760f, screenW - 60f);
        GUIContent content = new GUIContent(text);
        Vector2 sz = ToastStyle.CalcSize(content);
        float w = Mathf.Clamp(sz.x + 48f, 220f, maxW);
        float h = Mathf.Max(40f, ToastStyle.CalcHeight(content, w - 32f) + 18f);
        Rect r = new Rect((screenW - w) * 0.5f, centerY - h * 0.5f, w, h);
        DrawWoodPanel(r, 0.95f, false);
        GUI.Label(new Rect(r.x + 16f, r.y + 4f, r.width - 32f, r.height - 8f), text, ToastStyle);
    }

    public static void DrawTileBackground(Rect r, bool hover, bool enabled)
    {
        EnsureInitialized();
        GUI.color = enabled ? Color.white : new Color(0.65f, 0.65f, 0.65f, 0.72f);
        GUI.DrawTexture(r, hover ? tileHoverTex : tileNormalTex, ScaleMode.StretchToFill);
        if (hover) DrawOutline(r, 2f, BrassBright);
        GUI.color = Color.white;
    }

    public static void DrawDivider(Rect r)
    {
        Texture2D white = Texture2D.whiteTexture;
        GUI.color = new Color(BrassMid.r, BrassMid.g, BrassMid.b, 0.75f);
        GUI.DrawTexture(new Rect(r.x, r.y, r.width, 1f), white);
        GUI.color = new Color(BrassBright.r, BrassBright.g, BrassBright.b, 0.9f);
        float cx = r.x + r.width * 0.5f;
        GUI.DrawTexture(new Rect(cx - 4f, r.y - 2f, 8f, 5f), white);
        GUI.color = Color.white;
    }

    public static void DrawScrollbar(Rect track, float scroll, float maxScroll, float viewHeight, float contentHeight)
    {
        Texture2D white = Texture2D.whiteTexture;
        GUI.color = new Color(0.32f, 0.21f, 0.11f, 0.45f);
        GUI.DrawTexture(track, white);
        DrawOutline(track, 1f, new Color(BrassMid.r, BrassMid.g, BrassMid.b, 0.6f));

        float thumbH = Mathf.Max(30f, track.height * (viewHeight / Mathf.Max(contentHeight, 1f)));
        float thumbY = track.y + (track.height - thumbH) * Mathf.Clamp01(scroll / Mathf.Max(maxScroll, 0.001f));
        Rect thumb = new Rect(track.x + 1f, thumbY, track.width - 2f, thumbH);
        GUI.color = BrassMid;
        GUI.DrawTexture(thumb, white);
        GUI.color = BrassBright;
        GUI.DrawTexture(new Rect(thumb.x, thumb.y, thumb.width, 2f), white);
        GUI.color = Color.white;
    }

    static void DrawCornerBrackets(Rect r, float alpha)
    {
        Texture2D white = Texture2D.whiteTexture;
        float len = Mathf.Min(16f, r.width * 0.15f, r.height * 0.28f);
        float t = 3f;
        Color col = new Color(BrassBright.r, BrassBright.g, BrassBright.b, alpha);
        Color dot = new Color(BrassDark.r, BrassDark.g, BrassDark.b, alpha);

        // Top-Left
        GUI.color = col;
        GUI.DrawTexture(new Rect(r.x + 1f, r.y + 1f, len, t), white);
        GUI.DrawTexture(new Rect(r.x + 1f, r.y + 1f, t, len), white);
        // Top-Right
        GUI.DrawTexture(new Rect(r.xMax - len - 1f, r.y + 1f, len, t), white);
        GUI.DrawTexture(new Rect(r.xMax - t - 1f, r.y + 1f, t, len), white);
        // Bottom-Left
        GUI.DrawTexture(new Rect(r.x + 1f, r.yMax - t - 1f, len, t), white);
        GUI.DrawTexture(new Rect(r.x + 1f, r.yMax - len - 1f, t, len), white);
        // Bottom-Right
        GUI.DrawTexture(new Rect(r.xMax - len - 1f, r.yMax - t - 1f, len, t), white);
        GUI.DrawTexture(new Rect(r.xMax - t - 1f, r.yMax - len - 1f, t, len), white);

        // Маленькие латунные заклёпки в углах
        float d = 4f;
        GUI.color = col;
        GUI.DrawTexture(new Rect(r.x + 6f, r.y + 6f, d, d), white);
        GUI.DrawTexture(new Rect(r.xMax - 10f, r.y + 6f, d, d), white);
        GUI.DrawTexture(new Rect(r.x + 6f, r.yMax - 10f, d, d), white);
        GUI.DrawTexture(new Rect(r.xMax - 10f, r.yMax - 10f, d, d), white);
        GUI.color = dot;
        GUI.DrawTexture(new Rect(r.x + 7f, r.y + 7f, 1.5f, 1.5f), white);
        GUI.DrawTexture(new Rect(r.xMax - 9f, r.y + 7f, 1.5f, 1.5f), white);
        GUI.DrawTexture(new Rect(r.x + 7f, r.yMax - 9f, 1.5f, 1.5f), white);
        GUI.DrawTexture(new Rect(r.xMax - 9f, r.yMax - 9f, 1.5f, 1.5f), white);
    }

    static void DrawSmallCornerDots(Rect r, Color c)
    {
        Texture2D white = Texture2D.whiteTexture;
        GUI.color = c;
        float s = 4f;
        GUI.DrawTexture(new Rect(r.x + 3f, r.y + 3f, s, s), white);
        GUI.DrawTexture(new Rect(r.xMax - 7f, r.y + 3f, s, s), white);
        GUI.DrawTexture(new Rect(r.x + 3f, r.yMax - 7f, s, s), white);
        GUI.DrawTexture(new Rect(r.xMax - 7f, r.yMax - 7f, s, s), white);
    }

    static void DrawOutline(Rect r, float thickness, Color c)
    {
        Texture2D white = Texture2D.whiteTexture;
        GUI.color = c;
        GUI.DrawTexture(new Rect(r.x, r.y, r.width, thickness), white);
        GUI.DrawTexture(new Rect(r.x, r.yMax - thickness, r.width, thickness), white);
        GUI.DrawTexture(new Rect(r.x, r.y, thickness, r.height), white);
        GUI.DrawTexture(new Rect(r.xMax - thickness, r.y, thickness, r.height), white);
    }

    static Rect Inset(Rect r, float pad)
    {
        return new Rect(r.x + pad, r.y + pad, Mathf.Max(0f, r.width - 2f * pad), Mathf.Max(0f, r.height - 2f * pad));
    }

    // ---------- процедурные текстуры ----------

    static Texture2D BuildWoodTexture(int w, int h)
    {
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Repeat;
        tex.filterMode = FilterMode.Bilinear;
        Color[] px = new Color[w * h];
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                float u = (float)x / w;
                float v = (float)y / h;
                float grain = Mathf.Sin((v * 18f + Mathf.Sin(u * Mathf.PI * 2f) * 0.6f) * Mathf.PI) * 0.5f + 0.5f;
                float fine = Mathf.Sin((v * 52f + u * 6f) * Mathf.PI) * 0.5f + 0.5f;
                float t = grain * 0.65f + fine * 0.35f;
                px[y * w + x] = Color.Lerp(new Color(0.145f, 0.082f, 0.045f, 1f), new Color(0.245f, 0.145f, 0.080f, 1f), t);
            }
        }
        tex.SetPixels(px);
        tex.Apply();
        return tex;
    }

    static Texture2D BuildParchmentTexture(int w, int h)
    {
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        Color[] px = new Color[w * h];
        Color centerCol = new Color(0.95f, 0.895f, 0.77f, 1f);
        Color edgeCol = new Color(0.845f, 0.755f, 0.585f, 1f);
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                float dx = ((float)x / (w - 1) - 0.5f) * 2f;
                float dy = ((float)y / (h - 1) - 0.5f) * 2f;
                float edge = Mathf.Clamp01(Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy)));
                float vig = Mathf.Pow(edge, 2.6f);
                float paper = (Mathf.Sin(x * 0.43f + y * 0.29f) * Mathf.Cos(y * 0.37f - x * 0.19f)) * 0.018f;
                Color c = Color.Lerp(centerCol, edgeCol, vig);
                c.r = Mathf.Clamp01(c.r + paper);
                c.g = Mathf.Clamp01(c.g + paper * 0.9f);
                c.b = Mathf.Clamp01(c.b + paper * 0.7f);
                px[y * w + x] = c;
            }
        }
        tex.SetPixels(px);
        tex.Apply();
        return tex;
    }

    static Texture2D BuildBevelButtonTexture(int w, int h, Color topCol, Color botCol, Color borderTop, Color borderBot)
    {
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        Color[] px = new Color[w * h];
        for (int y = 0; y < h; y++)
        {
            float v = (float)y / (h - 1);
            Color fill = Color.Lerp(botCol, topCol, v);
            for (int x = 0; x < w; x++)
            {
                bool isOuter = (x == 0 || x == w - 1 || y == 0 || y == h - 1);
                bool isInnerTop = (y == h - 2 || x == 1) && !isOuter;
                bool isInnerBot = (y == 1 || x == w - 2) && !isOuter;
                Color c = fill;
                if (isOuter) c = new Color(0.08f, 0.045f, 0.02f, 1f);
                else if (isInnerTop) c = borderTop;
                else if (isInnerBot) c = borderBot;
                px[y * w + x] = c;
            }
        }
        tex.SetPixels(px);
        tex.Apply();
        return tex;
    }
}
