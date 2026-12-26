using UnityEngine;

// Единая визуальная тема «MINIMALIST CASSETTE-FUTURISM / ASTRO-PUNK» (Dieter Rams · Braun · NASA · VHS 1982):
// - Плоский воздушный минимализм без громоздких 3D-кнопок — тонкие 1px графитовые линии, чёткая геометрия
// - Тёплый матовый крем-бумага (#F3EFE4) с нежным персиково-песочным отливом и реальным мелким зерном (1:1 stipple dots)
// - Деликатная тонкая 4-цветная полоса кассеты (3px: Apollo Red · Cassette Orange · Amber · Vintage Teal)
// - Встроенные статические кириллические шрифты Ubuntu + Ubuntu Mono (лёгкие, чёткие, 100% читаемые на любом экране)
public static class MuseumUITheme
{
    public static readonly Color ShellCream = new Color(0.953f, 0.937f, 0.894f, 1f);       // #F3EFE4 — матовая бумага/пластик
    public static readonly Color ShellPutty = new Color(0.910f, 0.892f, 0.842f, 1f);       // #E8E3D7 — плоская кнопка/подложка
    public static readonly Color ShellShadow = new Color(0.750f, 0.722f, 0.655f, 1f);      // #BFB8A7 — мягкий разделитель
    public static readonly Color LabelPaper = new Color(0.980f, 0.968f, 0.936f, 1f);       // #FAF7EF — поле ввода / лист
    public static readonly Color CasingDark = new Color(0.118f, 0.128f, 0.148f, 1f);       // #1E2126 — графитовая плашка
    public static readonly Color InkBlack = new Color(0.105f, 0.115f, 0.135f, 1f);         // #1B1D22 — основной текст
    public static readonly Color InkMuted = new Color(0.380f, 0.390f, 0.385f, 1f);         // #616362 — вторичный текст

    // Фирменные 4 акцента кассетного футуризма / NASA
    public static readonly Color TapeRed = new Color(0.865f, 0.245f, 0.155f, 1f);          // #DD3E27
    public static readonly Color TapeOrange = new Color(0.920f, 0.485f, 0.165f, 1f);       // #EB7C2A
    public static readonly Color TapeAmber = new Color(0.900f, 0.710f, 0.205f, 1f);        // #E6B534
    public static readonly Color TapeTeal = new Color(0.205f, 0.505f, 0.565f, 1f);         // #348190

    // Совместимые псевдонимы
    public static readonly Color SurfacePaper = ShellCream;
    public static readonly Color SurfaceSlate = ShellPutty;
    public static readonly Color NasaRed = TapeRed;
    public static readonly Color NasaRedDark = new Color(0.710f, 0.175f, 0.110f, 1f);
    public static readonly Color WoodDark = ShellCream;
    public static readonly Color WoodMid = ShellPutty;
    public static readonly Color WoodHeader = CasingDark;
    public static readonly Color BrassBright = TapeOrange;
    public static readonly Color BrassMid = CasingDark;
    public static readonly Color BrassDark = ShellShadow;
    public static readonly Color CreamText = InkBlack;
    public static readonly Color MutedCream = InkMuted;
    public static readonly Color GoldText = InkBlack;
    public static readonly Color ParchmentInk = InkBlack;
    public static readonly Color AccentOk = new Color(0.110f, 0.485f, 0.365f, 1f);
    public static readonly Color AccentWarn = new Color(0.805f, 0.200f, 0.140f, 1f);

    private static Texture2D baseTex;
    private static Texture2D microDotTileTex;
    private static Texture2D topBarTex;
    private static Texture2D labelSheetTex;
    private static Texture2D btnFlatNormal, btnFlatHover, btnFlatActive;
    private static Texture2D btnDarkActive, btnCtaFlat, btnCtaHover, btnDangerFlat;
    private static Texture2D fieldFlatTex;
    private static Texture2D tileNormalTex, tileHoverTex;

    private static Font displayFont;
    private static Font monoBoldFont;
    private static Font monoFont;
    private static Font sansFont;
    private static Font sansBoldFont;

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
    public static GUIStyle PrimaryCtaButton { get; private set; }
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

    public static Font DisplayFont => displayFont;
    public static Font MonoBoldFont => monoBoldFont;
    public static Font MonoFont => monoFont;
    public static Font SansFont => sansFont;
    public static Font SansBoldFont => sansBoldFont;

    public static void EnsureInitialized()
    {
        if (GUI.skin != null)
        {
            GUI.skin.settings.cursorColor = InkBlack;
            GUI.skin.settings.selectionColor = new Color(TapeOrange.r, TapeOrange.g, TapeOrange.b, 0.30f);
        }

        if (baseTex != null && TitleGold != null) return;

        // Минималистичная швейцарско-техническая типографика: чистый Ubuntu + Ubuntu Mono (без кричащего тяжёлого шрифта везде)
        sansBoldFont = Resources.Load<Font>("Fonts/Ubuntu-Bold");
        sansFont = Resources.Load<Font>("Fonts/Ubuntu-Regular");
        monoBoldFont = Resources.Load<Font>("Fonts/UbuntuMono-Bold");
        monoFont = Resources.Load<Font>("Fonts/UbuntuMono-Regular");
        displayFont = monoBoldFont ?? sansBoldFont;

        if (sansFont == null) sansFont = monoFont;
        if (sansBoldFont == null) sansBoldFont = sansFont;
        if (monoBoldFont == null) monoBoldFont = sansBoldFont;

        PrewarmFont(sansBoldFont);
        PrewarmFont(sansFont);
        PrewarmFont(monoBoldFont);
        PrewarmFont(monoFont);

        baseTex = BuildVintageBaseTexture(256, 256);
        microDotTileTex = BuildMicroDotTile(128, 128);
        topBarTex = BuildFlatTexture(new Color(0.115f, 0.122f, 0.138f, 0.96f));
        labelSheetTex = BuildSubtleGridSheet(64, 64);

        // Плоские минималистичные кнопки с чёткой рамкой 1px (Dieter Rams / Teenage Engineering / Astro-Punk)
        Color lineCol = new Color(0.16f, 0.18f, 0.21f, 0.85f);
        btnFlatNormal = BuildFlatBordered(32, 32, new Color(0.945f, 0.928f, 0.884f, 0.96f), lineCol, Color.clear, false);
        btnFlatHover = BuildFlatBordered(32, 32, new Color(0.985f, 0.975f, 0.945f, 1f), InkBlack, TapeOrange, false);
        btnFlatActive = BuildFlatBordered(32, 32, new Color(0.865f, 0.842f, 0.785f, 1f), InkBlack, TapeRed, false);

        btnDarkActive = BuildFlatBordered(32, 32, CasingDark, CasingDark, TapeAmber, true);
        btnCtaFlat = BuildFlatBordered(32, 32, TapeRed, CasingDark, Color.clear, false);
        btnCtaHover = BuildFlatBordered(32, 32, TapeOrange, CasingDark, Color.clear, false);
        btnDangerFlat = BuildFlatBordered(32, 32, new Color(0.78f, 0.20f, 0.15f, 1f), CasingDark, Color.clear, false);

        fieldFlatTex = BuildFlatBordered(32, 32, LabelPaper, new Color(0.28f, 0.30f, 0.33f, 0.9f), Color.clear, false);
        tileNormalTex = BuildFlatBordered(32, 32, new Color(0.968f, 0.954f, 0.916f, 0.96f), new Color(0.22f, 0.24f, 0.27f, 0.55f), Color.clear, false);
        tileHoverTex = BuildFlatBordered(32, 32, LabelPaper, InkBlack, TapeOrange, true);

        TitleGold = new GUIStyle(GUI.skin.label)
        {
            font = sansBoldFont,
            fontSize = 17,
            wordWrap = true
        };
        TitleGold.normal.textColor = InkBlack;

        HeaderBrass = new GUIStyle(GUI.skin.label)
        {
            font = monoBoldFont,
            fontSize = 13
        };
        HeaderBrass.normal.textColor = TapeRed;

        BodyCream = new GUIStyle(GUI.skin.label)
        {
            font = sansFont,
            fontSize = 15,
            wordWrap = true
        };
        BodyCream.normal.textColor = InkBlack;

        SmallCream = new GUIStyle(GUI.skin.label)
        {
            font = sansFont,
            fontSize = 13,
            wordWrap = true
        };
        SmallCream.normal.textColor = InkMuted;

        SmallCenter = new GUIStyle(SmallCream) { alignment = TextAnchor.MiddleCenter };

        PromptStyle = new GUIStyle(GUI.skin.label)
        {
            font = monoBoldFont,
            fontSize = 15,
            alignment = TextAnchor.MiddleCenter
        };
        PromptStyle.normal.textColor = InkBlack;

        ToastStyle = new GUIStyle(GUI.skin.label)
        {
            font = monoBoldFont,
            fontSize = 14,
            alignment = TextAnchor.MiddleCenter,
            wordWrap = true
        };
        ToastStyle.normal.textColor = LabelPaper;

        ButtonBronze = MakeFlatBtn(14, sansBoldFont, InkBlack, InkBlack, InkBlack, btnFlatNormal, btnFlatHover, btnFlatActive);
        ButtonSmall = MakeFlatBtn(13, monoBoldFont, InkBlack, InkBlack, InkBlack, btnFlatNormal, btnFlatHover, btnFlatActive);

        Color warmWhite = new Color(0.980f, 0.968f, 0.935f, 1f);
        ButtonTabActive = MakeFlatBtn(14, monoBoldFont, warmWhite, Color.white, TapeAmber, btnDarkActive, btnDarkActive, btnDarkActive);
        ButtonFilterActive = MakeFlatBtn(13, monoBoldFont, warmWhite, Color.white, TapeAmber, btnDarkActive, btnDarkActive, btnDarkActive);
        PrimaryCtaButton = MakeFlatBtn(14, monoBoldFont, warmWhite, Color.white, Color.white, btnCtaFlat, btnCtaHover, btnFlatActive);
        ButtonDanger = MakeFlatBtn(13, monoBoldFont, warmWhite, Color.white, Color.white, btnDangerFlat, btnCtaHover, btnFlatActive);

        TextFieldDark = new GUIStyle(GUI.skin.textField)
        {
            font = monoFont ?? sansFont,
            fontSize = 15,
            alignment = TextAnchor.MiddleLeft,
            padding = new RectOffset(10, 10, 5, 5)
        };
        TextFieldDark.normal.background = fieldFlatTex;
        TextFieldDark.focused.background = fieldFlatTex;
        TextFieldDark.hover.background = fieldFlatTex;
        TextFieldDark.normal.textColor = InkBlack;
        TextFieldDark.focused.textColor = InkBlack;
        TextFieldDark.hover.textColor = InkBlack;
        TextFieldDark.border = new RectOffset(2, 2, 2, 2);

        TextAreaDark = new GUIStyle(GUI.skin.textArea)
        {
            font = sansFont,
            fontSize = 14,
            wordWrap = true,
            padding = new RectOffset(10, 10, 8, 8)
        };
        TextAreaDark.normal.background = fieldFlatTex;
        TextAreaDark.focused.background = fieldFlatTex;
        TextAreaDark.hover.background = fieldFlatTex;
        TextAreaDark.normal.textColor = InkBlack;
        TextAreaDark.focused.textColor = InkBlack;
        TextAreaDark.hover.textColor = InkBlack;
        TextAreaDark.border = new RectOffset(2, 2, 2, 2);

        TileTitle = new GUIStyle(GUI.skin.label)
        {
            font = sansBoldFont,
            fontSize = 12,
            alignment = TextAnchor.MiddleCenter,
            clipping = TextClipping.Clip,
            wordWrap = false
        };
        TileTitle.normal.textColor = InkBlack;

        TileBig = new GUIStyle(GUI.skin.label)
        {
            font = monoBoldFont,
            fontSize = 32,
            alignment = TextAnchor.MiddleCenter
        };
        TileBig.normal.textColor = CasingDark;

        ParchmentTitle = new GUIStyle(GUI.skin.label)
        {
            font = monoBoldFont,
            fontSize = 19,
            alignment = TextAnchor.MiddleLeft,
            wordWrap = true
        };
        ParchmentTitle.normal.textColor = LabelPaper;

        ParchmentBody = new GUIStyle(GUI.skin.label)
        {
            font = sansFont,
            fontSize = 17,
            wordWrap = true
        };
        ParchmentBody.normal.textColor = InkBlack;

        ParchmentHint = new GUIStyle(GUI.skin.label)
        {
            font = monoBoldFont,
            fontSize = 12,
            alignment = TextAnchor.MiddleCenter
        };
        ParchmentHint.normal.textColor = InkMuted;

        BrandTitle = new GUIStyle(GUI.skin.label)
        {
            font = monoBoldFont,
            fontSize = 15,
            alignment = TextAnchor.MiddleLeft,
            wordWrap = false
        };
        BrandTitle.normal.textColor = LabelPaper;

        TopBarLabel = new GUIStyle(GUI.skin.label)
        {
            font = monoFont ?? sansFont,
            fontSize = 13,
            alignment = TextAnchor.MiddleLeft,
            wordWrap = false,
            clipping = TextClipping.Clip
        };
        TopBarLabel.normal.textColor = new Color(0.84f, 0.81f, 0.75f, 1f);

        ErrorLabel = new GUIStyle(GUI.skin.label)
        {
            font = sansBoldFont,
            fontSize = 13,
            wordWrap = true
        };
        ErrorLabel.normal.textColor = AccentWarn;

        BadgeText = new GUIStyle(GUI.skin.label)
        {
            font = monoBoldFont,
            fontSize = 12,
            alignment = TextAnchor.MiddleCenter,
            wordWrap = false
        };
        BadgeText.normal.textColor = LabelPaper;
    }

    static void PrewarmFont(Font f)
    {
        if (f == null) return;
        const string chars =
            "АБВГДЕЁЖЗИЙКЛМНОПРСТУФХЦЧШЩЪЫЬЭЮЯабвгдеёжзийклмнопрстуфхцчшщъыьэюя" +
            "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789" +
            ".,:;!?-—_/\\()[]{}<>+=*#@%&\"'«»·★✓✕×▸●■□⚙| ";
        int[] sizes = { 12, 13, 14, 15, 16, 17, 19, 24, 32 };
        foreach (int s in sizes)
            f.RequestCharactersInTexture(chars, s, FontStyle.Normal);
    }

    static GUIStyle MakeFlatBtn(int fontSize, Font fnt, Color normText, Color hovText, Color actText, Texture2D norm, Texture2D hov, Texture2D act)
    {
        GUIStyle s = new GUIStyle(GUI.skin.button)
        {
            font = fnt,
            fontSize = fontSize,
            alignment = TextAnchor.MiddleCenter,
            clipping = TextClipping.Clip,
            padding = new RectOffset(10, 10, 4, 4)
        };
        s.normal.background = norm;
        s.hover.background = hov;
        s.active.background = act;
        s.focused.background = norm;
        s.normal.textColor = normText;
        s.hover.textColor = hovText;
        s.active.textColor = actText;
        s.focused.textColor = normText;
        s.border = new RectOffset(3, 3, 3, 3);
        return s;
    }

    // ---------- минималистичные кассетно-футуристичные примитивы ----------

    // Деликатная тонкая 4-цветная полоса (3-4px — лаконично, как полоска на Braun / Sakura / Polaroid)
    public static void DrawCassetteRibbon(Rect r, float alpha = 1f)
    {
        Texture2D white = Texture2D.whiteTexture;
        if (r.width >= r.height)
        {
            float seg = r.width * 0.25f;
            GUI.color = new Color(TapeRed.r, TapeRed.g, TapeRed.b, alpha);
            GUI.DrawTexture(new Rect(r.x, r.y, seg, r.height), white);
            GUI.color = new Color(TapeOrange.r, TapeOrange.g, TapeOrange.b, alpha);
            GUI.DrawTexture(new Rect(r.x + seg, r.y, seg, r.height), white);
            GUI.color = new Color(TapeAmber.r, TapeAmber.g, TapeAmber.b, alpha);
            GUI.DrawTexture(new Rect(r.x + seg * 2f, r.y, seg, r.height), white);
            GUI.color = new Color(TapeTeal.r, TapeTeal.g, TapeTeal.b, alpha);
            GUI.DrawTexture(new Rect(r.x + seg * 3f, r.y, r.width - seg * 3f, r.height), white);
        }
        else
        {
            float seg = r.height * 0.25f;
            GUI.color = new Color(TapeRed.r, TapeRed.g, TapeRed.b, alpha);
            GUI.DrawTexture(new Rect(r.x, r.y, r.width, seg), white);
            GUI.color = new Color(TapeOrange.r, TapeOrange.g, TapeOrange.b, alpha);
            GUI.DrawTexture(new Rect(r.x, r.y + seg, r.width, seg), white);
            GUI.color = new Color(TapeAmber.r, TapeAmber.g, TapeAmber.b, alpha);
            GUI.DrawTexture(new Rect(r.x, r.y + seg * 2f, r.width, seg), white);
            GUI.color = new Color(TapeTeal.r, TapeTeal.g, TapeTeal.b, alpha);
            GUI.DrawTexture(new Rect(r.x, r.y + seg * 3f, r.width, r.height - seg * 3f), white);
        }
        GUI.color = Color.white;
    }

    // Минималистичные тонкие прорези деки
    public static void DrawHardwareVents(Rect r, int count = 5, bool onDark = true)
    {
        Texture2D white = Texture2D.whiteTexture;
        float step = r.width / Mathf.Max(1, count);
        for (int i = 0; i < count; i++)
        {
            float bx = r.x + i * step;
            GUI.color = onDark ? new Color(1f, 0.96f, 0.90f, 0.16f) : new Color(0.15f, 0.16f, 0.18f, 0.22f);
            GUI.DrawTexture(new Rect(bx, r.y, 1.5f, r.height), white);
        }
        GUI.color = Color.white;
    }

    public static void DrawTopBarBackground(Rect r)
    {
        EnsureInitialized();
        Texture2D white = Texture2D.whiteTexture;

        GUI.color = new Color(0f, 0f, 0f, 0.18f);
        GUI.DrawTexture(new Rect(r.x, r.yMax, r.width, 4f), white);

        GUI.color = Color.white;
        GUI.DrawTexture(r, topBarTex, ScaleMode.StretchToFill);

        // Тонкая 3px 4-сегментная кассетная нить снизу шапки
        DrawCassetteRibbon(new Rect(r.x, r.yMax - 3f, r.width, 3f), 0.95f);
        GUI.color = Color.white;
    }

    public static void DrawSubCard(Rect r, float alpha = 0.94f)
    {
        EnsureInitialized();
        Texture2D white = Texture2D.whiteTexture;
        GUI.color = new Color(ShellPutty.r, ShellPutty.g, ShellPutty.b, alpha);
        GUI.DrawTexture(r, white);
        DrawOutline(r, 1f, new Color(CasingDark.r, CasingDark.g, CasingDark.b, 0.35f * alpha));
        GUI.color = Color.white;
    }

    public static void DrawPillBadge(Rect r, string text, Color fillColor, Color textColor)
    {
        EnsureInitialized();
        Texture2D white = Texture2D.whiteTexture;
        GUI.color = fillColor;
        GUI.DrawTexture(r, white);
        Color prev = BadgeText.normal.textColor;
        BadgeText.normal.textColor = textColor;
        GUI.color = Color.white;
        GUI.Label(r, text, BadgeText);
        BadgeText.normal.textColor = prev;
    }

    // Плоская минималистичная карточка с 1:1 зерном (stipple dots), чёткой 1.5px рамкой и тонкой кассетной нитью
    public static void DrawWoodPanel(Rect r, float alpha = 0.98f, bool ribbonAccent = true)
    {
        EnsureInitialized();
        Texture2D white = Texture2D.whiteTexture;

        // Мягкая аккуратная тень
        GUI.color = new Color(0.05f, 0.06f, 0.08f, 0.22f * alpha);
        GUI.DrawTexture(new Rect(r.x + 5f, r.y + 6f, r.width, r.height), white);

        // Тёплая матовая бумага + 1:1 мелкое зерно (Astro-Punk)
        GUI.color = new Color(1f, 1f, 1f, alpha);
        GUI.DrawTexture(r, baseTex, ScaleMode.StretchToFill);
        GUI.DrawTextureWithTexCoords(r, microDotTileTex, new Rect(0f, 0f, r.width / 128f, r.height / 128f));

        // Тонкая чёткая графитовая рамка 1.5px
        DrawOutline(r, 1.5f, new Color(CasingDark.r, CasingDark.g, CasingDark.b, alpha));

        if (ribbonAccent && r.width >= 80f && r.height >= 36f)
            DrawCassetteRibbon(new Rect(r.x + 1.5f, r.y + 1.5f, r.width - 3f, 3f), alpha);

        GUI.color = Color.white;
    }

    public static void DrawEditorialBackdrop(Rect r, float alpha)
    {
        EnsureInitialized();
        GUI.color = new Color(1f, 1f, 1f, alpha);
        GUI.DrawTexture(r, baseTex, ScaleMode.StretchToFill);
        GUI.DrawTextureWithTexCoords(r, microDotTileTex, new Rect(0f, 0f, r.width / 128f, r.height / 128f));

        Rect frame = Inset(r, 18f);
        DrawOutline(frame, 1.5f, new Color(CasingDark.r, CasingDark.g, CasingDark.b, alpha));
        DrawCassetteRibbon(new Rect(frame.x + 1.5f, frame.y + 1.5f, frame.width - 3f, 4f), alpha);
        GUI.color = Color.white;
    }

    public static Rect DrawParchmentDialog(Rect panel, string title, out Rect footerRect)
    {
        EnsureInitialized();
        Texture2D white = Texture2D.whiteTexture;

        DrawWoodPanel(panel, 0.99f, false);

        float headerH = 44f;
        Rect headerBar = new Rect(panel.x + 1.5f, panel.y + 1.5f, panel.width - 3f, headerH);
        GUI.color = CasingDark;
        GUI.DrawTexture(headerBar, white);
        GUI.color = Color.white;
        GUI.Label(new Rect(headerBar.x + 18f, headerBar.y, headerBar.width - 80f, headerBar.height), title.ToUpperInvariant(), ParchmentTitle);
        DrawHardwareVents(new Rect(headerBar.xMax - 56f, headerBar.y + 13f, 38f, 18f), 5, true);
        DrawCassetteRibbon(new Rect(headerBar.x, headerBar.yMax, headerBar.width, 3f), 1f);

        float footerH = 36f;
        Rect sheet = new Rect(panel.x + 18f, headerBar.yMax + 14f, panel.width - 36f, panel.height - headerH - footerH - 34f);
        GUI.color = Color.white;
        GUI.DrawTextureWithTexCoords(sheet, labelSheetTex, new Rect(0f, 0f, sheet.width / 64f, sheet.height / 64f));
        DrawOutline(sheet, 1f, new Color(CasingDark.r, CasingDark.g, CasingDark.b, 0.25f));

        footerRect = new Rect(panel.x + 20f, sheet.yMax + 6f, panel.width - 40f, footerH - 6f);
        GUI.color = Color.white;

        return Inset(sheet, 18f);
    }

    public static void DrawPromptPill(Rect r, string text)
    {
        EnsureInitialized();
        DrawWoodPanel(r, 0.96f, false);
        DrawCassetteRibbon(new Rect(r.x + 1.5f, r.y + 1.5f, 4f, r.height - 3f), 1f);
        GUI.Label(new Rect(r.x + 14f, r.y, r.width - 20f, r.height), text, PromptStyle);
    }

    public static void DrawToastPill(float screenW, float centerY, string text)
    {
        if (string.IsNullOrEmpty(text)) return;
        EnsureInitialized();
        Texture2D white = Texture2D.whiteTexture;
        float maxW = Mathf.Min(760f, screenW - 60f);
        GUIContent content = new GUIContent(text);
        Vector2 sz = ToastStyle.CalcSize(content);
        float w = Mathf.Clamp(sz.x + 52f, 220f, maxW);
        float h = Mathf.Max(38f, ToastStyle.CalcHeight(content, w - 36f) + 14f);
        Rect r = new Rect((screenW - w) * 0.5f, centerY - h * 0.5f, w, h);

        GUI.color = new Color(0f, 0f, 0f, 0.24f);
        GUI.DrawTexture(new Rect(r.x + 3f, r.y + 4f, r.width, r.height), white);
        GUI.color = CasingDark;
        GUI.DrawTexture(r, white);
        DrawCassetteRibbon(new Rect(r.x, r.y, 4f, r.height), 1f);
        GUI.color = Color.white;
        GUI.Label(new Rect(r.x + 16f, r.y + 4f, r.width - 26f, r.height - 8f), text, ToastStyle);
    }

    public static void DrawTileBackground(Rect r, bool hover, bool enabled)
    {
        EnsureInitialized();
        GUI.color = enabled ? Color.white : new Color(0.88f, 0.86f, 0.82f, 0.72f);
        GUI.DrawTexture(r, hover ? tileHoverTex : tileNormalTex, ScaleMode.StretchToFill);
        GUI.color = Color.white;
    }

    public static void DrawDivider(Rect r)
    {
        Texture2D white = Texture2D.whiteTexture;
        GUI.color = new Color(CasingDark.r, CasingDark.g, CasingDark.b, 0.20f);
        GUI.DrawTexture(new Rect(r.x, r.y, r.width, 1f), white);
        DrawCassetteRibbon(new Rect(r.x, r.y, Mathf.Min(48f, r.width * 0.16f), 2.5f), 0.95f);
        GUI.color = Color.white;
    }

    public static void DrawScrollbar(Rect track, float scroll, float maxScroll, float viewHeight, float contentHeight)
    {
        Texture2D white = Texture2D.whiteTexture;
        GUI.color = new Color(ShellPutty.r, ShellPutty.g, ShellPutty.b, 0.85f);
        GUI.DrawTexture(track, white);
        DrawOutline(track, 1f, new Color(CasingDark.r, CasingDark.g, CasingDark.b, 0.35f));

        float thumbH = Mathf.Max(30f, track.height * (viewHeight / Mathf.Max(contentHeight, 1f)));
        float thumbY = track.y + (track.height - thumbH) * Mathf.Clamp01(scroll / Mathf.Max(maxScroll, 0.001f));
        Rect thumb = new Rect(track.x + 1f, thumbY, track.width - 2f, thumbH);
        GUI.color = CasingDark;
        GUI.DrawTexture(thumb, white);
        GUI.color = TapeOrange;
        GUI.DrawTexture(new Rect(thumb.x, thumb.y, thumb.width, 3f), white);
        GUI.color = Color.white;
    }

    public static void DrawOutline(Rect r, float thickness, Color c)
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

    static Texture2D BuildFlatTexture(Color c)
    {
        Texture2D tex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
        Color[] px = new Color[16];
        for (int i = 0; i < px.Length; i++) px[i] = c;
        tex.SetPixels(px);
        tex.Apply();
        return tex;
    }

    static Texture2D BuildVintageBaseTexture(int w, int h)
    {
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;

        Color[] px = new Color[w * h];
        Color topLeft = new Color(0.958f, 0.952f, 0.928f, 1f);     // чистый прохладный алебастр
        Color midCol = ShellCream;                                  // тёплый матовый крем
        Color botRight = new Color(0.955f, 0.855f, 0.775f, 1f);    // деликатное абрикосово-песочное свечение (Astro-Punk!)

        for (int y = 0; y < h; y++)
        {
            float v = 1f - (float)y / (h - 1);
            for (int x = 0; x < w; x++)
            {
                float u = (float)x / (w - 1);
                float t = Mathf.Clamp01(u * 0.50f + v * 0.56f - 0.06f);
                px[y * w + x] = t < 0.55f
                    ? Color.Lerp(topLeft, midCol, t / 0.55f)
                    : Color.Lerp(midCol, botRight, (t - 0.55f) / 0.45f);
            }
        }
        tex.SetPixels(px);
        tex.Apply();
        return tex;
    }

    // Деликатное плёночное / ризографическое точечное зерно 1:1 (как на референсе Astro-Punk)
    static Texture2D BuildMicroDotTile(int w, int h)
    {
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Repeat;
        tex.filterMode = FilterMode.Point;

        Color[] px = new Color[w * h];
        Color ink = new Color(0.14f, 0.13f, 0.12f, 1f);
        Color terracotta = new Color(0.76f, 0.36f, 0.18f, 1f);

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                uint h1 = (uint)(x * 374761393 + y * 668265263);
                h1 = (h1 ^ (h1 >> 13)) * 1274126177u;
                float r1 = (h1 & 1023u) / 1023f;

                uint h2 = (uint)((x + 71) * 2246822519u + (y + 23) * 3266489917u);
                h2 = (h2 ^ (h2 >> 15)) * 668265263u;
                float r2 = (h2 & 1023u) / 1023f;

                if (r1 < 0.065f)
                    px[y * w + x] = new Color(ink.r, ink.g, ink.b, 0.08f + r2 * 0.09f);
                else if (r2 < 0.055f)
                    px[y * w + x] = new Color(terracotta.r, terracotta.g, terracotta.b, 0.07f + r1 * 0.08f);
                else
                    px[y * w + x] = Color.clear;
            }
        }
        tex.SetPixels(px);
        tex.Apply();
        return tex;
    }

    static Texture2D BuildSubtleGridSheet(int w, int h)
    {
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Repeat;
        tex.filterMode = FilterMode.Point;
        Color[] px = new Color[w * h];
        Color dot = new Color(0.84f, 0.81f, 0.74f, 1f);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                px[y * w + x] = ((x % 16 == 0) && (y % 16 == 0)) ? dot : LabelPaper;
        tex.SetPixels(px);
        tex.Apply();
        return tex;
    }

    // Плоская минималистичная кнопка с чёткой рамкой 1px и опциональным тонким цветовым акцентом
    static Texture2D BuildFlatBordered(int w, int h, Color fill, Color border, Color accent, bool accentTop)
    {
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Point;
        Color[] px = new Color[w * h];
        bool hasAcc = accent.a > 0.01f;

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                bool isBorder = (x == 0 || x == w - 1 || y == 0 || y == h - 1);
                Color c = fill;
                if (isBorder) c = border;
                else if (hasAcc && accentTop && y >= h - 3) c = accent;
                else if (hasAcc && !accentTop && x <= 3) c = accent;
                px[y * w + x] = c;
            }
        }
        tex.SetPixels(px);
        tex.Apply();
        return tex;
    }
}
