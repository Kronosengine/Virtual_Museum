using UnityEngine;

// Единая визуальная тема «TRANSLUCENT CASSETTE-FUTURISM GLASS» (Sony TC-1100 · Panasonic CRT · MSX · Astro-Punk):
// - Полупрозрачное дымчатое стекло CRT (#0F1218 @ 85%) — живой 3D-музей мягко просвечивает сквозь интерфейс
// - Тончайшая 1px серебристо-кремовая обводка, деликатное 1:1 зерно и мягкие горизонтальные CRT-линии
// - Плоские минималистичные кнопки без объёмных рамок: дымчатый графит + матовое серебро Sony для активных вкладок
// - Фирменная тонкая 4-цветная полоса видеокассет (Красный Apollo · Янтарный · Зелёный Sony · Синий Panasonic)
public static class MuseumUITheme
{
    public static readonly Color GlassBg = new Color(0.062f, 0.072f, 0.094f, 0.86f);         // дымчатое стекло CRT
    public static readonly Color GlassCard = new Color(0.105f, 0.120f, 0.152f, 0.84f);       // подложка карточек
    public static readonly Color GlassInput = new Color(0.035f, 0.042f, 0.056f, 0.90f);      // утопленный слот ввода
    public static readonly Color Hairline = new Color(0.920f, 0.900f, 0.855f, 0.28f);        // тонкая серебристая линия
    public static readonly Color HairlineStrong = new Color(0.920f, 0.900f, 0.855f, 0.55f);

    public static readonly Color IvoryText = new Color(0.945f, 0.930f, 0.895f, 1f);          // тёплый молочно-белый текст
    public static readonly Color SilverMuted = new Color(0.660f, 0.695f, 0.745f, 1f);        // прохладный серебристый
    public static readonly Color SonySilver = new Color(0.915f, 0.895f, 0.845f, 1f);         // матовое серебро Sony TC-1100
    public static readonly Color DeepInk = new Color(0.075f, 0.085f, 0.105f, 1f);            // текст на светлых серебристых кнопках

    // Фирменные сигнальные акценты Sony / Panasonic / VHS
    public static readonly Color TapeRed = new Color(0.890f, 0.275f, 0.180f, 1f);            // Apollo Vermilion
    public static readonly Color TapeOrange = new Color(0.940f, 0.575f, 0.185f, 1f);         // Cassette Amber-Orange
    public static readonly Color TapeAmber = new Color(0.945f, 0.720f, 0.220f, 1f);          // CRT Amber LED
    public static readonly Color TapeGreen = new Color(0.175f, 0.745f, 0.415f, 1f);          // Sony TC-1100 / Panasonic Play Green
    public static readonly Color TapeBlue = new Color(0.285f, 0.580f, 0.865f, 1f);           // Panasonic Blue
    public static readonly Color TapeTeal = TapeBlue;

    // Совместимые псевдонимы для всех скриптов проекта
    public static readonly Color ShellCream = SonySilver;
    public static readonly Color ShellPutty = GlassCard;
    public static readonly Color ShellShadow = Hairline;
    public static readonly Color LabelPaper = IvoryText;
    public static readonly Color CasingDark = new Color(0.055f, 0.065f, 0.085f, 0.94f);
    public static readonly Color InkBlack = IvoryText;
    public static readonly Color InkMuted = SilverMuted;
    public static readonly Color SurfacePaper = GlassBg;
    public static readonly Color SurfaceSlate = GlassCard;
    public static readonly Color NasaRed = TapeRed;
    public static readonly Color NasaRedDark = new Color(0.700f, 0.185f, 0.120f, 1f);
    public static readonly Color WoodDark = GlassBg;
    public static readonly Color WoodMid = GlassCard;
    public static readonly Color WoodHeader = CasingDark;
    public static readonly Color BrassBright = TapeAmber;
    public static readonly Color BrassMid = HairlineStrong;
    public static readonly Color BrassDark = Hairline;
    public static readonly Color CreamText = IvoryText;
    public static readonly Color MutedCream = SilverMuted;
    public static readonly Color GoldText = IvoryText;
    public static readonly Color ParchmentInk = IvoryText;
    public static readonly Color AccentOk = new Color(0.320f, 0.855f, 0.540f, 1f);
    public static readonly Color AccentWarn = new Color(1.000f, 0.440f, 0.360f, 1f);

    private static Texture2D crtGrainTileTex;
    private static Texture2D topBarTex;
    private static Texture2D btnGlassNormal, btnGlassHover, btnGlassActive;
    private static Texture2D btnSilverActive, btnCtaGreen, btnCtaGreenHover, btnDangerFlat;
    private static Texture2D fieldGlassTex;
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
            GUI.skin.settings.cursorColor = TapeAmber;
            GUI.skin.settings.selectionColor = new Color(TapeBlue.r, TapeBlue.g, TapeBlue.b, 0.36f);
        }

        if (crtGrainTileTex != null && TitleGold != null) return;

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

        crtGrainTileTex = BuildCrtGlassGrainTile(128, 128);
        topBarTex = BuildFlatTexture(new Color(0.055f, 0.065f, 0.085f, 0.88f));

        // Плоские минималистичные полупрозрачные кнопки в стиле Sony / Panasonic Hi-Fi
        btnGlassNormal = BuildFlatBordered(32, 32, new Color(0.140f, 0.160f, 0.200f, 0.82f), new Color(0.92f, 0.90f, 0.86f, 0.24f), Color.clear, false);
        btnGlassHover = BuildFlatBordered(32, 32, new Color(0.210f, 0.240f, 0.295f, 0.92f), new Color(0.95f, 0.93f, 0.89f, 0.55f), TapeBlue, false);
        btnGlassActive = BuildFlatBordered(32, 32, new Color(0.095f, 0.110f, 0.140f, 0.96f), new Color(0.95f, 0.93f, 0.89f, 0.70f), TapeGreen, false);

        // Активная вкладка: матовое серебро Sony TC-1100 с чётким тёмным текстом
        btnSilverActive = BuildFlatBordered(32, 32, SonySilver, Color.white, TapeGreen, true);

        // Главная кнопка: чистый зелёный Sony / Panasonic Play
        btnCtaGreen = BuildFlatBordered(32, 32, new Color(0.135f, 0.625f, 0.345f, 0.96f), new Color(0.60f, 0.95f, 0.74f, 0.55f), Color.clear, false);
        btnCtaGreenHover = BuildFlatBordered(32, 32, new Color(0.185f, 0.745f, 0.425f, 1f), Color.white, Color.clear, false);
        btnDangerFlat = BuildFlatBordered(32, 32, new Color(0.760f, 0.210f, 0.165f, 0.95f), new Color(1f, 0.70f, 0.65f, 0.55f), Color.clear, false);

        fieldGlassTex = BuildFlatBordered(32, 32, GlassInput, new Color(0.92f, 0.90f, 0.86f, 0.32f), Color.clear, false);
        tileNormalTex = BuildFlatBordered(32, 32, new Color(0.115f, 0.132f, 0.165f, 0.80f), new Color(0.92f, 0.90f, 0.86f, 0.20f), Color.clear, false);
        tileHoverTex = BuildFlatBordered(32, 32, new Color(0.185f, 0.215f, 0.265f, 0.92f), new Color(0.96f, 0.94f, 0.90f, 0.65f), TapeAmber, true);

        TitleGold = new GUIStyle(GUI.skin.label) { font = sansBoldFont, fontSize = 17, wordWrap = true };
        TitleGold.normal.textColor = IvoryText;

        HeaderBrass = new GUIStyle(GUI.skin.label) { font = monoBoldFont, fontSize = 13 };
        HeaderBrass.normal.textColor = TapeAmber;

        BodyCream = new GUIStyle(GUI.skin.label) { font = sansFont, fontSize = 15, wordWrap = true };
        BodyCream.normal.textColor = IvoryText;

        SmallCream = new GUIStyle(GUI.skin.label) { font = sansFont, fontSize = 13, wordWrap = true };
        SmallCream.normal.textColor = SilverMuted;

        SmallCenter = new GUIStyle(SmallCream) { alignment = TextAnchor.MiddleCenter };

        PromptStyle = new GUIStyle(GUI.skin.label) { font = monoBoldFont, fontSize = 15, alignment = TextAnchor.MiddleCenter };
        PromptStyle.normal.textColor = IvoryText;

        ToastStyle = new GUIStyle(GUI.skin.label) { font = monoBoldFont, fontSize = 14, alignment = TextAnchor.MiddleCenter, wordWrap = true };
        ToastStyle.normal.textColor = IvoryText;

        ButtonBronze = MakeFlatBtn(14, sansBoldFont, IvoryText, Color.white, TapeAmber, btnGlassNormal, btnGlassHover, btnGlassActive);
        ButtonSmall = MakeFlatBtn(13, monoBoldFont, IvoryText, Color.white, TapeAmber, btnGlassNormal, btnGlassHover, btnGlassActive);
        ButtonTabActive = MakeFlatBtn(14, monoBoldFont, DeepInk, DeepInk, DeepInk, btnSilverActive, btnSilverActive, btnSilverActive);
        ButtonFilterActive = MakeFlatBtn(13, monoBoldFont, DeepInk, DeepInk, DeepInk, btnSilverActive, btnSilverActive, btnSilverActive);
        PrimaryCtaButton = MakeFlatBtn(14, monoBoldFont, Color.white, Color.white, Color.white, btnCtaGreen, btnCtaGreenHover, btnGlassActive);
        ButtonDanger = MakeFlatBtn(13, monoBoldFont, Color.white, Color.white, Color.white, btnDangerFlat, btnDangerFlat, btnGlassActive);

        TextFieldDark = new GUIStyle(GUI.skin.textField)
        {
            font = monoFont ?? sansFont,
            fontSize = 15,
            alignment = TextAnchor.MiddleLeft,
            padding = new RectOffset(10, 10, 5, 5)
        };
        TextFieldDark.normal.background = fieldGlassTex;
        TextFieldDark.focused.background = fieldGlassTex;
        TextFieldDark.hover.background = fieldGlassTex;
        TextFieldDark.normal.textColor = IvoryText;
        TextFieldDark.focused.textColor = Color.white;
        TextFieldDark.hover.textColor = IvoryText;
        TextFieldDark.border = new RectOffset(2, 2, 2, 2);

        TextAreaDark = new GUIStyle(GUI.skin.textArea)
        {
            font = sansFont,
            fontSize = 14,
            wordWrap = true,
            padding = new RectOffset(10, 10, 8, 8)
        };
        TextAreaDark.normal.background = fieldGlassTex;
        TextAreaDark.focused.background = fieldGlassTex;
        TextAreaDark.hover.background = fieldGlassTex;
        TextAreaDark.normal.textColor = IvoryText;
        TextAreaDark.focused.textColor = Color.white;
        TextAreaDark.hover.textColor = IvoryText;
        TextAreaDark.border = new RectOffset(2, 2, 2, 2);

        TileTitle = new GUIStyle(GUI.skin.label)
        {
            font = sansBoldFont,
            fontSize = 12,
            alignment = TextAnchor.MiddleCenter,
            clipping = TextClipping.Clip,
            wordWrap = false
        };
        TileTitle.normal.textColor = IvoryText;

        TileBig = new GUIStyle(GUI.skin.label) { font = monoBoldFont, fontSize = 32, alignment = TextAnchor.MiddleCenter };
        TileBig.normal.textColor = IvoryText;

        ParchmentTitle = new GUIStyle(GUI.skin.label) { font = monoBoldFont, fontSize = 19, alignment = TextAnchor.MiddleLeft, wordWrap = true };
        ParchmentTitle.normal.textColor = IvoryText;

        ParchmentBody = new GUIStyle(GUI.skin.label) { font = sansFont, fontSize = 18, wordWrap = true };
        ParchmentBody.normal.textColor = IvoryText;

        ParchmentHint = new GUIStyle(GUI.skin.label) { font = monoBoldFont, fontSize = 12, alignment = TextAnchor.MiddleCenter };
        ParchmentHint.normal.textColor = SilverMuted;

        BrandTitle = new GUIStyle(GUI.skin.label) { font = monoBoldFont, fontSize = 15, alignment = TextAnchor.MiddleLeft, wordWrap = false };
        BrandTitle.normal.textColor = IvoryText;

        TopBarLabel = new GUIStyle(GUI.skin.label) { font = monoFont ?? sansFont, fontSize = 13, alignment = TextAnchor.MiddleLeft, wordWrap = false, clipping = TextClipping.Clip };
        TopBarLabel.normal.textColor = SilverMuted;

        ErrorLabel = new GUIStyle(GUI.skin.label) { font = sansBoldFont, fontSize = 13, wordWrap = true };
        ErrorLabel.normal.textColor = AccentWarn;

        BadgeText = new GUIStyle(GUI.skin.label) { font = monoBoldFont, fontSize = 12, alignment = TextAnchor.MiddleCenter, wordWrap = false };
        BadgeText.normal.textColor = Color.white;
    }

    static void PrewarmFont(Font f)
    {
        if (f == null) return;
        const string chars =
            "АБВГДЕЁЖЗИЙКЛМНОПРСТУФХЦЧШЩЪЫЬЭЮЯабвгдеёжзийклмнопрстуфхцчшщъыьэюя" +
            "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789" +
            ".,:;!?-—_/\\()[]{}<>+=*#@%&\"'«»·★✓✕×▸●■□⚙| ";
        int[] sizes = { 12, 13, 14, 15, 16, 17, 18, 19, 24, 26, 32 };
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

    // ---------- дымчатое полупрозрачное стекло Sony / Panasonic Cassette-Futurism ----------

    // 4-цветная сигнальная нить (Apollo Red · Cassette Amber · Sony Green · Panasonic Blue)
    public static void DrawCassetteRibbon(Rect r, float alpha = 1f)
    {
        Texture2D white = Texture2D.whiteTexture;
        if (r.width >= r.height)
        {
            float seg = r.width * 0.25f;
            GUI.color = new Color(TapeRed.r, TapeRed.g, TapeRed.b, alpha);
            GUI.DrawTexture(new Rect(r.x, r.y, seg, r.height), white);
            GUI.color = new Color(TapeAmber.r, TapeAmber.g, TapeAmber.b, alpha);
            GUI.DrawTexture(new Rect(r.x + seg, r.y, seg, r.height), white);
            GUI.color = new Color(TapeGreen.r, TapeGreen.g, TapeGreen.b, alpha);
            GUI.DrawTexture(new Rect(r.x + seg * 2f, r.y, seg, r.height), white);
            GUI.color = new Color(TapeBlue.r, TapeBlue.g, TapeBlue.b, alpha);
            GUI.DrawTexture(new Rect(r.x + seg * 3f, r.y, r.width - seg * 3f, r.height), white);
        }
        else
        {
            float seg = r.height * 0.25f;
            GUI.color = new Color(TapeRed.r, TapeRed.g, TapeRed.b, alpha);
            GUI.DrawTexture(new Rect(r.x, r.y, r.width, seg), white);
            GUI.color = new Color(TapeAmber.r, TapeAmber.g, TapeAmber.b, alpha);
            GUI.DrawTexture(new Rect(r.x, r.y + seg, r.width, seg), white);
            GUI.color = new Color(TapeGreen.r, TapeGreen.g, TapeGreen.b, alpha);
            GUI.DrawTexture(new Rect(r.x, r.y + seg * 2f, r.width, seg), white);
            GUI.color = new Color(TapeBlue.r, TapeBlue.g, TapeBlue.b, alpha);
            GUI.DrawTexture(new Rect(r.x, r.y + seg * 3f, r.width, r.height - seg * 3f), white);
        }
        GUI.color = Color.white;
    }

    public static void DrawHardwareVents(Rect r, int count = 5, bool onDark = true)
    {
        Texture2D white = Texture2D.whiteTexture;
        float step = r.width / Mathf.Max(1, count);
        for (int i = 0; i < count; i++)
        {
            float bx = r.x + i * step;
            GUI.color = new Color(0.95f, 0.93f, 0.89f, 0.22f);
            GUI.DrawTexture(new Rect(bx, r.y, 1.5f, r.height), white);
        }
        GUI.color = Color.white;
    }

    public static void DrawTopBarBackground(Rect r)
    {
        EnsureInitialized();
        Texture2D white = Texture2D.whiteTexture;

        GUI.color = Color.white;
        GUI.DrawTexture(r, topBarTex, ScaleMode.StretchToFill);
        GUI.DrawTextureWithTexCoords(r, crtGrainTileTex, new Rect(0f, 0f, r.width / 128f, r.height / 128f));

        DrawCassetteRibbon(new Rect(r.x, r.yMax - 2.5f, r.width, 2.5f), 0.95f);
        GUI.color = Color.white;
    }

    public static void DrawSubCard(Rect r, float alpha = 0.78f)
    {
        EnsureInitialized();
        Texture2D white = Texture2D.whiteTexture;
        GUI.color = new Color(GlassCard.r, GlassCard.g, GlassCard.b, alpha);
        GUI.DrawTexture(r, white);
        GUI.color = new Color(1f, 1f, 1f, alpha);
        GUI.DrawTextureWithTexCoords(r, crtGrainTileTex, new Rect(0f, 0f, r.width / 128f, r.height / 128f));
        DrawOutline(r, 1f, new Color(Hairline.r, Hairline.g, Hairline.b, Hairline.a * alpha));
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

    // Полупрозрачная дымчатая CRT-стеклянная панель (3D-сцена мягко просвечивает сквозь зерно и тонкую рамку!)
    public static void DrawWoodPanel(Rect r, float alpha = 0.86f, bool ribbonAccent = true)
    {
        EnsureInitialized();
        Texture2D white = Texture2D.whiteTexture;

        // Мягкое внешнее свечение-тень для отделения от светлых залов
        GUI.color = new Color(0f, 0f, 0f, 0.28f * alpha);
        GUI.DrawTexture(new Rect(r.x + 4f, r.y + 5f, r.width, r.height), white);

        // Дымчатое стекло
        GUI.color = new Color(GlassBg.r, GlassBg.g, GlassBg.b, GlassBg.a * alpha);
        GUI.DrawTexture(r, white);

        // Деликатное 1:1 микро-зерно и мягкие CRT-линии
        GUI.color = new Color(1f, 1f, 1f, alpha);
        GUI.DrawTextureWithTexCoords(r, crtGrainTileTex, new Rect(0f, 0f, r.width / 128f, r.height / 128f));

        // Тонкая серебристая рамка 1px + внешний графитовый контур
        DrawOutline(r, 1f, new Color(HairlineStrong.r, HairlineStrong.g, HairlineStrong.b, 0.42f * alpha));

        if (ribbonAccent && r.width >= 80f && r.height >= 36f)
            DrawCassetteRibbon(new Rect(r.x + 1f, r.y + 1f, r.width - 2f, 2.5f), alpha);

        GUI.color = Color.white;
    }

    public static void DrawEditorialBackdrop(Rect r, float alpha)
    {
        EnsureInitialized();
        Texture2D white = Texture2D.whiteTexture;
        GUI.color = new Color(0.055f, 0.065f, 0.085f, alpha);
        GUI.DrawTexture(r, white);

        GUI.color = new Color(1f, 1f, 1f, alpha);
        GUI.DrawTextureWithTexCoords(r, crtGrainTileTex, new Rect(0f, 0f, r.width / 128f, r.height / 128f));

        Rect frame = Inset(r, 18f);
        DrawOutline(frame, 1f, new Color(HairlineStrong.r, HairlineStrong.g, HairlineStrong.b, 0.40f * alpha));
        DrawCassetteRibbon(new Rect(frame.x + 1f, frame.y + 1f, frame.width - 2f, 3f), alpha);
        GUI.color = Color.white;
    }

    public static Rect DrawParchmentDialog(Rect panel, string title, out Rect footerRect)
    {
        EnsureInitialized();
        Texture2D white = Texture2D.whiteTexture;

        DrawWoodPanel(panel, 0.94f, false);

        float headerH = 48f;
        Rect headerBar = new Rect(panel.x + 1f, panel.y + 1f, panel.width - 2f, headerH);
        GUI.color = new Color(0.04f, 0.048f, 0.065f, 0.85f);
        GUI.DrawTexture(headerBar, white);
        GUI.color = Color.white;
        GUI.Label(new Rect(headerBar.x + 22f, headerBar.y, headerBar.width - 90f, headerBar.height), "//  " + title.ToUpperInvariant(), ParchmentTitle);
        DrawHardwareVents(new Rect(headerBar.xMax - 58f, headerBar.y + 15f, 38f, 18f), 5, true);
        DrawCassetteRibbon(new Rect(headerBar.x, headerBar.yMax, headerBar.width, 2.5f), 0.95f);

        float footerH = 38f;
        Rect sheet = new Rect(panel.x + 20f, headerBar.yMax + 14f, panel.width - 40f, panel.height - headerH - footerH - 34f);
        GUI.color = new Color(0.095f, 0.110f, 0.140f, 0.55f);
        GUI.DrawTexture(sheet, white);
        DrawOutline(sheet, 1f, new Color(Hairline.r, Hairline.g, Hairline.b, 0.22f));

        footerRect = new Rect(panel.x + 20f, sheet.yMax + 6f, panel.width - 40f, footerH - 6f);
        GUI.color = Color.white;

        return Inset(sheet, 20f);
    }

    public static void DrawPromptPill(Rect r, string text)
    {
        EnsureInitialized();
        DrawWoodPanel(r, 0.88f, false);
        DrawCassetteRibbon(new Rect(r.x + 1f, r.y + 1f, 3.5f, r.height - 2f), 1f);
        GUI.Label(new Rect(r.x + 14f, r.y, r.width - 20f, r.height), text, PromptStyle);
    }

    public static void DrawToastPill(float screenW, float centerY, string text)
    {
        if (string.IsNullOrEmpty(text)) return;
        EnsureInitialized();
        float maxW = Mathf.Min(760f, screenW - 60f);
        GUIContent content = new GUIContent(text);
        Vector2 sz = ToastStyle.CalcSize(content);
        float w = Mathf.Clamp(sz.x + 52f, 220f, maxW);
        float h = Mathf.Max(38f, ToastStyle.CalcHeight(content, w - 36f) + 14f);
        Rect r = new Rect((screenW - w) * 0.5f, centerY - h * 0.5f, w, h);

        DrawWoodPanel(r, 0.95f, false);
        DrawCassetteRibbon(new Rect(r.x + 1f, r.y + 1f, 4f, r.height - 2f), 1f);
        GUI.Label(new Rect(r.x + 16f, r.y + 4f, r.width - 26f, r.height - 8f), text, ToastStyle);
    }

    public static void DrawTileBackground(Rect r, bool hover, bool enabled)
    {
        EnsureInitialized();
        GUI.color = enabled ? Color.white : new Color(0.65f, 0.65f, 0.65f, 0.55f);
        GUI.DrawTexture(r, hover ? tileHoverTex : tileNormalTex, ScaleMode.StretchToFill);
        GUI.color = Color.white;
    }

    public static void DrawDivider(Rect r)
    {
        Texture2D white = Texture2D.whiteTexture;
        GUI.color = new Color(Hairline.r, Hairline.g, Hairline.b, 0.25f);
        GUI.DrawTexture(new Rect(r.x, r.y, r.width, 1f), white);
        DrawCassetteRibbon(new Rect(r.x, r.y, Mathf.Min(56f, r.width * 0.16f), 2f), 0.9f);
        GUI.color = Color.white;
    }

    public static void DrawScrollbar(Rect track, float scroll, float maxScroll, float viewHeight, float contentHeight)
    {
        Texture2D white = Texture2D.whiteTexture;
        GUI.color = new Color(0.05f, 0.06f, 0.08f, 0.72f);
        GUI.DrawTexture(track, white);
        DrawOutline(track, 1f, Hairline);

        float thumbH = Mathf.Max(30f, track.height * (viewHeight / Mathf.Max(contentHeight, 1f)));
        float thumbY = track.y + (track.height - thumbH) * Mathf.Clamp01(scroll / Mathf.Max(maxScroll, 0.001f));
        Rect thumb = new Rect(track.x + 1f, thumbY, track.width - 2f, thumbH);
        GUI.color = SonySilver;
        GUI.DrawTexture(thumb, white);
        GUI.color = TapeGreen;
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

    // ---------- процедурные текстуры CRT-стекла и микро-зерна ----------

    static Texture2D BuildFlatTexture(Color c)
    {
        Texture2D tex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
        Color[] px = new Color[16];
        for (int i = 0; i < px.Length; i++) px[i] = c;
        tex.SetPixels(px);
        tex.Apply();
        return tex;
    }

    // Деликатное 1:1 плёночное зерно + еле заметные CRT-строки развёртки (3px шаг)
    static Texture2D BuildCrtGlassGrainTile(int w, int h)
    {
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Repeat;
        tex.filterMode = FilterMode.Point;

        Color[] px = new Color[w * h];
        for (int y = 0; y < h; y++)
        {
            bool scanline = (y % 3) == 0;
            for (int x = 0; x < w; x++)
            {
                uint h1 = (uint)(x * 374761393 + y * 668265263);
                h1 = (h1 ^ (h1 >> 13)) * 1274126177u;
                float r1 = (h1 & 1023u) / 1023f;

                if (r1 < 0.055f)
                    px[y * w + x] = new Color(0.95f, 0.92f, 0.86f, 0.055f);
                else if (scanline)
                    px[y * w + x] = new Color(0f, 0f, 0f, 0.09f);
                else
                    px[y * w + x] = Color.clear;
            }
        }
        tex.SetPixels(px);
        tex.Apply();
        return tex;
    }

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
