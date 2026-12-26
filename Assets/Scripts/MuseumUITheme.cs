using UnityEngine;

// Единая визуальная тема «CASSETTE FUTURISM» (кассетный футуризм 1978–1985 + точечная печать Astro-Punk):
// - Тёплый матовый винтажный пластик / картон аудиокассет (#EFE8D6) с реальной точечной фактурой (micro-dot stipple)
// - Объёмные тактильные 3D-клавиши (механические кейкапы с фаской и жёсткой тенью), утопленные слоты-этикетки для ввода
// - Культовая 4-цветная полоса видеокассет (Красный Apollo · Оранжевый T-90 · Горчичный Agfa · Бирюзовый Teal)
// - Вентиляционные прорези корпуса, янтарные LED-индикаторы, встроенные кириллические шрифты Russo One + Ubuntu Mono + Ubuntu
public static class MuseumUITheme
{
    // Фирменная палитра кассетного футуризма
    public static readonly Color ShellCream = new Color(0.937f, 0.910f, 0.839f, 1f);       // #EFE8D6 — корпус / картон кассеты
    public static readonly Color ShellPutty = new Color(0.878f, 0.847f, 0.768f, 1f);       // #E0D8C4 — клавиши / утопленный пластик
    public static readonly Color ShellShadow = new Color(0.640f, 0.600f, 0.515f, 1f);      // #A39983 — фаска-тень кейкапа
    public static readonly Color LabelPaper = new Color(0.968f, 0.948f, 0.892f, 1f);       // #F7F2E3 — наклейка для ввода текста
    public static readonly Color CasingDark = new Color(0.118f, 0.128f, 0.148f, 1f);       // #1E2126 — тёмный анодированный корпус
    public static readonly Color InkBlack = new Color(0.105f, 0.112f, 0.128f, 1f);         // #1B1D21 — чернила печати
    public static readonly Color InkMuted = new Color(0.345f, 0.340f, 0.315f, 1f);         // #585750 — приглушённый технический текст

    // 4-цветная кассетная лента (Sakura / T-90 / Crosley / Polaroid / Apollo)
    public static readonly Color TapeRed = new Color(0.875f, 0.231f, 0.141f, 1f);          // #DF3B24
    public static readonly Color TapeOrange = new Color(0.933f, 0.455f, 0.133f, 1f);       // #EE7422
    public static readonly Color TapeAmber = new Color(0.910f, 0.694f, 0.165f, 1f);        // #E8B12A
    public static readonly Color TapeTeal = new Color(0.173f, 0.478f, 0.549f, 1f);         // #2C7A8C

    // Псевдонимы для обратной совместимости со всеми скриптами проекта
    public static readonly Color SurfacePaper = ShellCream;
    public static readonly Color SurfaceSlate = ShellPutty;
    public static readonly Color NasaRed = TapeRed;
    public static readonly Color NasaRedDark = new Color(0.680f, 0.160f, 0.095f, 1f);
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
    public static readonly Color AccentOk = new Color(0.105f, 0.460f, 0.340f, 1f);
    public static readonly Color AccentWarn = new Color(0.790f, 0.185f, 0.125f, 1f);

    private static Texture2D stippleTex;
    private static Texture2D microDotTileTex;
    private static Texture2D topBarTex;
    private static Texture2D labelSheetTex;
    private static Texture2D keyNormalTex, keyHoverTex, keyPressTex;
    private static Texture2D keyActiveTex, keyCtaTex, keyCtaHoverTex, keyDangerTex;
    private static Texture2D fieldSlotTex;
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

    public static void EnsureInitialized()
    {
        if (GUI.skin != null)
        {
            GUI.skin.settings.cursorColor = InkBlack;
            GUI.skin.settings.selectionColor = new Color(TapeOrange.r, TapeOrange.g, TapeOrange.b, 0.34f);
        }

        if (stippleTex != null && TitleGold != null) return;

        // Встроенные статические кириллические TTF-шрифты (100% одинаковые на любом ПК, без глюков OS-атласов)
        displayFont = Resources.Load<Font>("Fonts/RussoOne-Regular");
        monoBoldFont = Resources.Load<Font>("Fonts/UbuntuMono-Bold");
        monoFont = Resources.Load<Font>("Fonts/UbuntuMono-Regular");
        sansFont = Resources.Load<Font>("Fonts/Ubuntu-Regular");
        sansBoldFont = Resources.Load<Font>("Fonts/Ubuntu-Bold");

        if (displayFont == null) displayFont = sansBoldFont;
        if (monoBoldFont == null) monoBoldFont = monoFont ?? sansBoldFont;
        if (sansFont == null) sansFont = monoFont;

        PrewarmFont(displayFont);
        PrewarmFont(monoBoldFont);
        PrewarmFont(monoFont);
        PrewarmFont(sansFont);
        PrewarmFont(sansBoldFont);

        // Тёплая основа + бесшовная 1:1 точечная фактура (никогда не мылится и не растягивается на 21:9/4K!)
        stippleTex = BuildVintageBaseTexture(256, 256);
        microDotTileTex = BuildMicroDotTile(128, 128);
        topBarTex = BuildFlatTexture(CasingDark);
        labelSheetTex = BuildCassetteLabelSheet(128, 128);

        // Объёмные 3D-кейкапы кассетного футуризма (фаска сверху, жёсткая тень-бортик снизу)
        keyNormalTex = BuildKeycapTexture(32, 32,
            face: ShellPutty,
            topLight: new Color(0.975f, 0.958f, 0.905f, 1f),
            botShade: ShellShadow,
            outline: CasingDark,
            ledStripe: Color.clear,
            ledOnTop: false);

        keyHoverTex = BuildKeycapTexture(32, 32,
            face: new Color(0.960f, 0.935f, 0.870f, 1f),
            topLight: Color.white,
            botShade: new Color(0.710f, 0.655f, 0.550f, 1f),
            outline: CasingDark,
            ledStripe: TapeOrange,
            ledOnTop: false);

        keyPressTex = BuildKeycapTexture(32, 32,
            face: new Color(0.800f, 0.765f, 0.685f, 1f),
            topLight: ShellShadow,
            botShade: ShellPutty,
            outline: CasingDark,
            ledStripe: TapeRed,
            ledOnTop: false);

        // Активная вкладка: тёмный клавишный переключатель с янтарной LED-полосой сверху
        keyActiveTex = BuildKeycapTexture(32, 32,
            face: CasingDark,
            topLight: new Color(0.28f, 0.30f, 0.34f, 1f),
            botShade: new Color(0.05f, 0.055f, 0.065f, 1f),
            outline: new Color(0.04f, 0.04f, 0.05f, 1f),
            ledStripe: TapeAmber,
            ledOnTop: true);

        // Главная кнопка действия: формованная красно-оранжевая клавиша T-90
        keyCtaTex = BuildKeycapTexture(32, 32,
            face: TapeRed,
            topLight: new Color(0.98f, 0.56f, 0.42f, 1f),
            botShade: new Color(0.55f, 0.12f, 0.06f, 1f),
            outline: CasingDark,
            ledStripe: Color.clear,
            ledOnTop: false);

        keyCtaHoverTex = BuildKeycapTexture(32, 32,
            face: TapeOrange,
            topLight: new Color(1.0f, 0.72f, 0.48f, 1f),
            botShade: new Color(0.64f, 0.24f, 0.06f, 1f),
            outline: CasingDark,
            ledStripe: Color.clear,
            ledOnTop: false);

        keyDangerTex = BuildKeycapTexture(32, 32,
            face: new Color(0.74f, 0.17f, 0.13f, 1f),
            topLight: new Color(0.94f, 0.44f, 0.36f, 1f),
            botShade: new Color(0.42f, 0.08f, 0.06f, 1f),
            outline: CasingDark,
            ledStripe: Color.clear,
            ledOnTop: false);

        // Утопленный слот-этикетка для полей ввода (кремовый, с тенью внутрь сверху и тонкой линией подчёркивания)
        fieldSlotTex = BuildRecessedSlotTexture(32, 32, LabelPaper, new Color(0.72f, 0.68f, 0.59f, 1f), CasingDark);

        tileNormalTex = BuildKeycapTexture(32, 32,
            face: LabelPaper,
            topLight: Color.white,
            botShade: new Color(0.77f, 0.73f, 0.64f, 1f),
            outline: CasingDark,
            ledStripe: Color.clear,
            ledOnTop: false);

        tileHoverTex = BuildKeycapTexture(32, 32,
            face: new Color(0.99f, 0.96f, 0.88f, 1f),
            topLight: Color.white,
            botShade: TapeAmber,
            outline: CasingDark,
            ledStripe: TapeOrange,
            ledOnTop: true);

        // ---------- типографика (Russo One + Ubuntu Mono + Ubuntu) ----------

        TitleGold = new GUIStyle(GUI.skin.label)
        {
            font = displayFont,
            fontSize = 18,
            wordWrap = true
        };
        TitleGold.normal.textColor = InkBlack;

        HeaderBrass = new GUIStyle(GUI.skin.label)
        {
            font = monoBoldFont,
            fontSize = 14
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
            fontSize = 16,
            alignment = TextAnchor.MiddleCenter
        };
        PromptStyle.normal.textColor = InkBlack;

        ToastStyle = new GUIStyle(GUI.skin.label)
        {
            font = monoBoldFont,
            fontSize = 15,
            alignment = TextAnchor.MiddleCenter,
            wordWrap = true
        };
        ToastStyle.normal.textColor = LabelPaper;

        ButtonBronze = MakeKeyStyle(14, sansBoldFont ?? monoBoldFont, InkBlack, InkBlack, InkBlack, keyNormalTex, keyHoverTex, keyPressTex);
        ButtonSmall = MakeKeyStyle(13, monoBoldFont, InkBlack, InkBlack, InkBlack, keyNormalTex, keyHoverTex, keyPressTex);

        Color warmWhite = new Color(0.975f, 0.955f, 0.905f, 1f);
        ButtonTabActive = MakeKeyStyle(14, displayFont ?? monoBoldFont, warmWhite, Color.white, TapeAmber, keyActiveTex, keyActiveTex, keyActiveTex);
        ButtonFilterActive = MakeKeyStyle(13, monoBoldFont, warmWhite, Color.white, TapeAmber, keyActiveTex, keyActiveTex, keyActiveTex);
        PrimaryCtaButton = MakeKeyStyle(15, displayFont ?? monoBoldFont, warmWhite, Color.white, Color.white, keyCtaTex, keyCtaHoverTex, keyPressTex);
        ButtonDanger = MakeKeyStyle(13, monoBoldFont, warmWhite, Color.white, Color.white, keyDangerTex, keyCtaHoverTex, keyPressTex);

        TextFieldDark = new GUIStyle(GUI.skin.textField)
        {
            font = monoBoldFont ?? monoFont,
            fontSize = 16,
            alignment = TextAnchor.MiddleLeft,
            padding = new RectOffset(10, 10, 5, 5)
        };
        TextFieldDark.normal.background = fieldSlotTex;
        TextFieldDark.focused.background = fieldSlotTex;
        TextFieldDark.hover.background = fieldSlotTex;
        TextFieldDark.normal.textColor = InkBlack;
        TextFieldDark.focused.textColor = InkBlack;
        TextFieldDark.hover.textColor = InkBlack;
        TextFieldDark.border = new RectOffset(4, 4, 4, 4);

        TextAreaDark = new GUIStyle(GUI.skin.textArea)
        {
            font = sansFont,
            fontSize = 15,
            wordWrap = true,
            padding = new RectOffset(10, 10, 8, 8)
        };
        TextAreaDark.normal.background = fieldSlotTex;
        TextAreaDark.focused.background = fieldSlotTex;
        TextAreaDark.hover.background = fieldSlotTex;
        TextAreaDark.normal.textColor = InkBlack;
        TextAreaDark.focused.textColor = InkBlack;
        TextAreaDark.hover.textColor = InkBlack;
        TextAreaDark.border = new RectOffset(4, 4, 4, 4);

        TileTitle = new GUIStyle(GUI.skin.label)
        {
            font = sansBoldFont ?? sansFont,
            fontSize = 12,
            alignment = TextAnchor.MiddleCenter,
            clipping = TextClipping.Clip,
            wordWrap = false
        };
        TileTitle.normal.textColor = InkBlack;

        TileBig = new GUIStyle(GUI.skin.label)
        {
            font = displayFont,
            fontSize = 34,
            alignment = TextAnchor.MiddleCenter
        };
        TileBig.normal.textColor = CasingDark;

        ParchmentTitle = new GUIStyle(GUI.skin.label)
        {
            font = displayFont,
            fontSize = 20,
            alignment = TextAnchor.MiddleLeft,
            wordWrap = true
        };
        ParchmentTitle.normal.textColor = LabelPaper;

        ParchmentBody = new GUIStyle(GUI.skin.label)
        {
            font = sansFont,
            fontSize = 18,
            wordWrap = true
        };
        ParchmentBody.normal.textColor = InkBlack;

        ParchmentHint = new GUIStyle(GUI.skin.label)
        {
            font = monoBoldFont,
            fontSize = 13,
            alignment = TextAnchor.MiddleCenter
        };
        ParchmentHint.normal.textColor = InkMuted;

        BrandTitle = new GUIStyle(GUI.skin.label)
        {
            font = displayFont,
            fontSize = 16,
            alignment = TextAnchor.MiddleLeft,
            wordWrap = false
        };
        BrandTitle.normal.textColor = LabelPaper;

        TopBarLabel = new GUIStyle(GUI.skin.label)
        {
            font = monoBoldFont,
            fontSize = 13,
            alignment = TextAnchor.MiddleLeft,
            wordWrap = false,
            clipping = TextClipping.Clip
        };
        TopBarLabel.normal.textColor = new Color(0.84f, 0.81f, 0.74f, 1f);

        ErrorLabel = new GUIStyle(GUI.skin.label)
        {
            font = monoBoldFont,
            fontSize = 13,
            wordWrap = true
        };
        ErrorLabel.normal.textColor = AccentWarn;

        BadgeText = new GUIStyle(GUI.skin.label)
        {
            font = displayFont ?? monoBoldFont,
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
        int[] sizes = { 12, 13, 14, 15, 16, 18, 20, 24, 34 };
        foreach (int s in sizes)
            f.RequestCharactersInTexture(chars, s, FontStyle.Normal);
    }

    static GUIStyle MakeKeyStyle(int fontSize, Font fnt, Color normText, Color hovText, Color actText, Texture2D norm, Texture2D hov, Texture2D act)
    {
        GUIStyle s = new GUIStyle(GUI.skin.button)
        {
            font = fnt,
            fontSize = fontSize,
            alignment = TextAnchor.MiddleCenter,
            clipping = TextClipping.Clip,
            padding = new RectOffset(8, 8, 3, 5) // чуть больше отступ снизу под 3D-бортик кейкапа
        };
        s.normal.background = norm;
        s.hover.background = hov;
        s.active.background = act;
        s.focused.background = norm;
        s.normal.textColor = normText;
        s.hover.textColor = hovText;
        s.active.textColor = actText;
        s.focused.textColor = normText;
        s.border = new RectOffset(5, 5, 5, 6);
        return s;
    }

    // ---------- фирменные графические элементы кассетного футуризма ----------

    // 4-цветная полоса видеокассеты (Красный · Оранжевый · Горчичный · Бирюзовый)
    public static void DrawCassetteRibbon(Rect r, float alpha = 1f)
    {
        Texture2D white = Texture2D.whiteTexture;
        if (r.width >= r.height)
        {
            float sh = r.height * 0.25f;
            GUI.color = new Color(TapeRed.r, TapeRed.g, TapeRed.b, alpha);
            GUI.DrawTexture(new Rect(r.x, r.y, r.width, sh), white);
            GUI.color = new Color(TapeOrange.r, TapeOrange.g, TapeOrange.b, alpha);
            GUI.DrawTexture(new Rect(r.x, r.y + sh, r.width, sh), white);
            GUI.color = new Color(TapeAmber.r, TapeAmber.g, TapeAmber.b, alpha);
            GUI.DrawTexture(new Rect(r.x, r.y + sh * 2f, r.width, sh), white);
            GUI.color = new Color(TapeTeal.r, TapeTeal.g, TapeTeal.b, alpha);
            GUI.DrawTexture(new Rect(r.x, r.y + sh * 3f, r.width, r.height - sh * 3f), white);
        }
        else
        {
            float sw = r.width * 0.25f;
            GUI.color = new Color(TapeRed.r, TapeRed.g, TapeRed.b, alpha);
            GUI.DrawTexture(new Rect(r.x, r.y, sw, r.height), white);
            GUI.color = new Color(TapeOrange.r, TapeOrange.g, TapeOrange.b, alpha);
            GUI.DrawTexture(new Rect(r.x + sw, r.y, sw, r.height), white);
            GUI.color = new Color(TapeAmber.r, TapeAmber.g, TapeAmber.b, alpha);
            GUI.DrawTexture(new Rect(r.x + sw * 2f, r.y, sw, r.height), white);
            GUI.color = new Color(TapeTeal.r, TapeTeal.g, TapeTeal.b, alpha);
            GUI.DrawTexture(new Rect(r.x + sw * 3f, r.y, r.width - sw * 3f, r.height), white);
        }
        GUI.color = Color.white;
    }

    // Вентиляционные прорези ретро-корпуса (как на CRT-мониторах и кассетных деках)
    public static void DrawHardwareVents(Rect r, int count = 6, bool onDark = true)
    {
        Texture2D white = Texture2D.whiteTexture;
        float step = r.width / Mathf.Max(1, count);
        float barW = Mathf.Max(2f, step * 0.42f);
        for (int i = 0; i < count; i++)
        {
            float bx = r.x + i * step;
            GUI.color = onDark ? new Color(0.05f, 0.055f, 0.065f, 0.95f) : new Color(0.50f, 0.46f, 0.39f, 0.75f);
            GUI.DrawTexture(new Rect(bx, r.y, barW, r.height), white);
            GUI.color = onDark ? new Color(0.28f, 0.30f, 0.34f, 0.55f) : new Color(1f, 0.98f, 0.93f, 0.6f);
            GUI.DrawTexture(new Rect(bx + barW, r.y, 1f, r.height), white);
        }
        GUI.color = Color.white;
    }

    // Верхняя панель персонала (тёмный анодированный блок деки + 4-цветная лента снизу)
    public static void DrawTopBarBackground(Rect r)
    {
        EnsureInitialized();
        Texture2D white = Texture2D.whiteTexture;

        GUI.color = new Color(0f, 0f, 0f, 0.25f);
        GUI.DrawTexture(new Rect(r.x, r.yMax, r.width, 5f), white);

        GUI.color = Color.white;
        GUI.DrawTexture(r, topBarTex, ScaleMode.StretchToFill);

        // Тонкий верхний светлый кант пластика
        GUI.color = new Color(0.32f, 0.34f, 0.38f, 0.6f);
        GUI.DrawTexture(new Rect(r.x, r.y, r.width, 1f), white);

        // Фирменная 4-цветная полоса кассеты по нижнему краю панели!
        DrawCassetteRibbon(new Rect(r.x, r.yMax - 6f, r.width, 5f), 1f);
        GUI.color = new Color(0.04f, 0.045f, 0.055f, 1f);
        GUI.DrawTexture(new Rect(r.x, r.yMax - 1f, r.width, 1f), white);
        GUI.color = Color.white;
    }

    public static void DrawSubCard(Rect r, float alpha = 0.95f)
    {
        EnsureInitialized();
        Texture2D white = Texture2D.whiteTexture;
        GUI.color = new Color(ShellPutty.r, ShellPutty.g, ShellPutty.b, alpha);
        GUI.DrawTexture(r, white);
        DrawOutline(r, 1.5f, new Color(CasingDark.r, CasingDark.g, CasingDark.b, 0.7f * alpha));
        GUI.color = Color.white;
    }

    public static void DrawPillBadge(Rect r, string text, Color fillColor, Color textColor)
    {
        EnsureInitialized();
        Texture2D white = Texture2D.whiteTexture;
        GUI.color = fillColor;
        GUI.DrawTexture(r, white);
        DrawOutline(r, 1.5f, CasingDark);
        Color prev = BadgeText.normal.textColor;
        BadgeText.normal.textColor = textColor;
        GUI.color = Color.white;
        GUI.Label(r, text, BadgeText);
        BadgeText.normal.textColor = prev;
    }

    // Основная панель: ретро-корпус с точечной фактурой (1:1 stipple dots), объёмной фаской и кассетной лентой
    public static void DrawWoodPanel(Rect r, float alpha = 0.98f, bool ribbonAccent = true)
    {
        EnsureInitialized();
        Texture2D white = Texture2D.whiteTexture;

        // Жёсткая графическая тень корпуса (стиль 80-х)
        GUI.color = new Color(0.05f, 0.055f, 0.07f, 0.36f * alpha);
        GUI.DrawTexture(new Rect(r.x + 6f, r.y + 6f, r.width, r.height), white);

        // Тёплая винтажная основа + 1:1 пиксельная точечная фактура (micro-dots, как в референсе Astro-Punk!)
        GUI.color = new Color(1f, 1f, 1f, alpha);
        GUI.DrawTexture(r, stippleTex, ScaleMode.StretchToFill);
        GUI.DrawTextureWithTexCoords(r, microDotTileTex, new Rect(0f, 0f, r.width / 128f, r.height / 128f));

        // Внутренняя светлая фаска пластикового корпуса (верх + лево) и тень (низ + право)
        GUI.color = new Color(1f, 0.985f, 0.945f, 0.85f * alpha);
        GUI.DrawTexture(new Rect(r.x + 2f, r.y + 2f, r.width - 4f, 2f), white);
        GUI.DrawTexture(new Rect(r.x + 2f, r.y + 2f, 2f, r.height - 4f), white);
        GUI.color = new Color(ShellShadow.r, ShellShadow.g, ShellShadow.b, 0.70f * alpha);
        GUI.DrawTexture(new Rect(r.x + 2f, r.yMax - 4f, r.width - 4f, 2f), white);
        GUI.DrawTexture(new Rect(r.xMax - 4f, r.y + 2f, 2f, r.height - 4f), white);

        // Внешняя чёткая рамка корпуса 2px
        DrawOutline(r, 2f, new Color(CasingDark.r, CasingDark.g, CasingDark.b, alpha));

        // Фирменная 4-цветная полоса кассеты сверху карточки
        if (ribbonAccent && r.width >= 90f && r.height >= 40f)
            DrawCassetteRibbon(new Rect(r.x + 2f, r.y + 2f, r.width - 4f, 6f), alpha);

        GUI.color = Color.white;
    }

    // Полноэкранный фон экрана загрузки (точечный винтажный лист + кассетная лента сверху)
    public static void DrawEditorialBackdrop(Rect r, float alpha)
    {
        EnsureInitialized();
        GUI.color = new Color(1f, 1f, 1f, alpha);
        GUI.DrawTexture(r, stippleTex, ScaleMode.StretchToFill);
        GUI.DrawTextureWithTexCoords(r, microDotTileTex, new Rect(0f, 0f, r.width / 128f, r.height / 128f));

        Rect frame = Inset(r, 16f);
        DrawOutline(frame, 2f, new Color(CasingDark.r, CasingDark.g, CasingDark.b, alpha));
        DrawCassetteRibbon(new Rect(frame.x + 2f, frame.y + 2f, frame.width - 4f, 8f), alpha);
        GUI.color = Color.white;
    }

    // Окно чтения описания (формат вкладыша аудиокассеты T-90 / техпаспорта экспоната)
    public static Rect DrawParchmentDialog(Rect panel, string title, out Rect footerRect)
    {
        EnsureInitialized();
        Texture2D white = Texture2D.whiteTexture;

        DrawWoodPanel(panel, 0.99f, false);

        // Тёмный кассетный блок заголовка + вент-решётка + 4-цветная лента снизу
        float headerH = 48f;
        Rect headerBar = new Rect(panel.x + 2f, panel.y + 2f, panel.width - 4f, headerH);
        GUI.color = CasingDark;
        GUI.DrawTexture(headerBar, white);
        GUI.color = Color.white;
        GUI.Label(new Rect(headerBar.x + 18f, headerBar.y, headerBar.width - 90f, headerBar.height), title.ToUpperInvariant(), ParchmentTitle);
        DrawHardwareVents(new Rect(headerBar.xMax - 64f, headerBar.y + 13f, 48f, 22f), 6, true);
        DrawCassetteRibbon(new Rect(headerBar.x, headerBar.yMax, headerBar.width, 8f), 1f);

        // Разлинованный лист вкладыша кассеты для текста
        float footerH = 38f;
        Rect sheet = new Rect(panel.x + 18f, headerBar.yMax + 20f, panel.width - 36f, panel.height - headerH - footerH - 42f);
        GUI.color = Color.white;
        GUI.DrawTextureWithTexCoords(sheet, labelSheetTex, new Rect(0f, 0f, sheet.width / 128f, sheet.height / 128f));
        DrawOutline(sheet, 1.5f, CasingDark);

        footerRect = new Rect(panel.x + 20f, sheet.yMax + 6f, panel.width - 40f, footerH - 6f);
        GUI.color = Color.white;

        return Inset(sheet, 18f);
    }

    public static void DrawPromptPill(Rect r, string text)
    {
        EnsureInitialized();
        DrawWoodPanel(r, 0.97f, false);
        DrawCassetteRibbon(new Rect(r.x + 2f, r.y + 2f, 8f, r.height - 4f), 1f);
        GUI.Label(new Rect(r.x + 16f, r.y, r.width - 22f, r.height), text, PromptStyle);
    }

    public static void DrawToastPill(float screenW, float centerY, string text)
    {
        if (string.IsNullOrEmpty(text)) return;
        EnsureInitialized();
        Texture2D white = Texture2D.whiteTexture;
        float maxW = Mathf.Min(760f, screenW - 60f);
        GUIContent content = new GUIContent(text);
        Vector2 sz = ToastStyle.CalcSize(content);
        float w = Mathf.Clamp(sz.x + 56f, 240f, maxW);
        float h = Mathf.Max(40f, ToastStyle.CalcHeight(content, w - 36f) + 16f);
        Rect r = new Rect((screenW - w) * 0.5f, centerY - h * 0.5f, w, h);

        GUI.color = new Color(0f, 0f, 0f, 0.30f);
        GUI.DrawTexture(new Rect(r.x + 4f, r.y + 4f, r.width, r.height), white);
        GUI.color = CasingDark;
        GUI.DrawTexture(r, white);
        DrawCassetteRibbon(new Rect(r.x, r.y, 8f, r.height), 1f);
        DrawOutline(r, 1.5f, new Color(0.04f, 0.04f, 0.05f, 1f));
        GUI.color = Color.white;
        GUI.Label(new Rect(r.x + 18f, r.y + 4f, r.width - 28f, r.height - 8f), text, ToastStyle);
    }

    public static void DrawTileBackground(Rect r, bool hover, bool enabled)
    {
        EnsureInitialized();
        GUI.color = enabled ? Color.white : new Color(0.84f, 0.82f, 0.78f, 0.75f);
        GUI.DrawTexture(r, hover ? tileHoverTex : tileNormalTex, ScaleMode.StretchToFill);
        GUI.color = Color.white;
    }

    public static void DrawDivider(Rect r)
    {
        Texture2D white = Texture2D.whiteTexture;
        GUI.color = new Color(CasingDark.r, CasingDark.g, CasingDark.b, 0.32f);
        GUI.DrawTexture(new Rect(r.x, r.y, r.width, 1.5f), white);
        DrawCassetteRibbon(new Rect(r.x, r.y, Mathf.Min(64f, r.width * 0.18f), 4f), 1f);
        GUI.color = Color.white;
    }

    public static void DrawScrollbar(Rect track, float scroll, float maxScroll, float viewHeight, float contentHeight)
    {
        Texture2D white = Texture2D.whiteTexture;
        GUI.color = ShellPutty;
        GUI.DrawTexture(track, white);
        DrawOutline(track, 1.5f, CasingDark);

        float thumbH = Mathf.Max(30f, track.height * (viewHeight / Mathf.Max(contentHeight, 1f)));
        float thumbY = track.y + (track.height - thumbH) * Mathf.Clamp01(scroll / Mathf.Max(maxScroll, 0.001f));
        Rect thumb = new Rect(track.x + 1f, thumbY, track.width - 2f, thumbH);
        GUI.color = CasingDark;
        GUI.DrawTexture(thumb, white);
        GUI.color = TapeOrange;
        GUI.DrawTexture(new Rect(thumb.x, thumb.y, thumb.width, 4f), white);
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

    // ---------- процедурные текстуры кассетного футуризма ----------

    static Texture2D BuildFlatTexture(Color c)
    {
        Texture2D tex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
        Color[] px = new Color[16];
        for (int i = 0; i < px.Length; i++) px[i] = c;
        tex.SetPixels(px);
        tex.Apply();
        return tex;
    }

    // Тёплый винтажный корпус кассеты (#EFE8D6 с лёгким тёплым абрикосово-песочным отливом к углу)
    static Texture2D BuildVintageBaseTexture(int w, int h)
    {
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;

        Color[] px = new Color[w * h];
        Color topLeft = new Color(0.948f, 0.935f, 0.892f, 1f);
        Color midCol = ShellCream;
        Color botRight = new Color(0.930f, 0.820f, 0.720f, 1f);

        for (int y = 0; y < h; y++)
        {
            float v = 1f - (float)y / (h - 1);
            for (int x = 0; x < w; x++)
            {
                float u = (float)x / (w - 1);
                float t = Mathf.Clamp01(u * 0.52f + v * 0.58f - 0.08f);
                px[y * w + x] = t < 0.55f
                    ? Color.Lerp(topLeft, midCol, t / 0.55f)
                    : Color.Lerp(midCol, botRight, (t - 0.55f) / 0.45f);
            }
        }
        tex.SetPixels(px);
        tex.Apply();
        return tex;
    }

    // Бесшовный тайл 1:1 чётких типографских микроточек (risograph / stipple dots — как на референсе Astro-Punk!)
    static Texture2D BuildMicroDotTile(int w, int h)
    {
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Repeat;
        tex.filterMode = FilterMode.Point;

        Color[] px = new Color[w * h];
        Color darkGrain = new Color(0.16f, 0.14f, 0.12f, 1f);
        Color warmGrain = new Color(0.76f, 0.36f, 0.18f, 1f);

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                uint h1 = (uint)(x * 374761393 + y * 668265263);
                h1 = (h1 ^ (h1 >> 13)) * 1274126177u;
                float r1 = (h1 & 1023u) / 1023f;

                uint h2 = (uint)((x + 53) * 2246822519u + (y + 19) * 3266489917u);
                h2 = (h2 ^ (h2 >> 15)) * 668265263u;
                float r2 = (h2 & 1023u) / 1023f;

                // Регулярная деликатная микросетка + живые типографские точки-вкрапления
                bool microGrid = ((x & 3) == 0 && (y & 3) == 0);
                if (r1 < 0.055f)
                    px[y * w + x] = new Color(darkGrain.r, darkGrain.g, darkGrain.b, 0.16f + r2 * 0.14f);
                else if (r2 < 0.055f)
                    px[y * w + x] = new Color(warmGrain.r, warmGrain.g, warmGrain.b, 0.14f + r1 * 0.12f);
                else if (microGrid)
                    px[y * w + x] = new Color(darkGrain.r, darkGrain.g, darkGrain.b, 0.065f);
                else
                    px[y * w + x] = Color.clear;
            }
        }
        tex.SetPixels(px);
        tex.Apply();
        return tex;
    }

    // Разлинованный лист вкладыша кассеты (как index card внутри VHS/аудиокассеты)
    static Texture2D BuildCassetteLabelSheet(int w, int h)
    {
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Repeat;
        tex.filterMode = FilterMode.Point;
        Color[] px = new Color[w * h];
        Color ruleCol = new Color(0.845f, 0.815f, 0.745f, 1f);
        for (int y = 0; y < h; y++)
        {
            bool isLine = (y % 32) == 0;
            for (int x = 0; x < w; x++)
                px[y * w + x] = isLine ? ruleCol : LabelPaper;
        }
        tex.SetPixels(px);
        tex.Apply();
        return tex;
    }

    // Объёмный 3D-кейкап ретро-клавиатуры / магнитофона
    static Texture2D BuildKeycapTexture(int w, int h, Color face, Color topLight, Color botShade, Color outline, Color ledStripe, bool ledOnTop)
    {
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Point;
        Color[] px = new Color[w * h];
        bool hasLed = ledStripe.a > 0.01f;

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                bool isOut = (x == 0 || x == w - 1 || y == 0 || y == h - 1);
                bool isBotLip = !isOut && (y <= 3 || x >= w - 3);
                bool isTopBevel = !isOut && !isBotLip && (y >= h - 3 || x <= 2);

                Color c = face;
                if (isOut) c = outline;
                else if (hasLed && ledOnTop && y >= h - 4 && y <= h - 2) c = ledStripe;
                else if (hasLed && !ledOnTop && x >= 1 && x <= 4) c = ledStripe;
                else if (isBotLip) c = botShade;
                else if (isTopBevel) c = topLight;

                px[y * w + x] = c;
            }
        }
        tex.SetPixels(px);
        tex.Apply();
        return tex;
    }

    // Утопленный слот-этикетка для полей ввода
    static Texture2D BuildRecessedSlotTexture(int w, int h, Color fill, Color innerShadow, Color outline)
    {
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Point;
        Color[] px = new Color[w * h];
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                bool isOut = (x == 0 || x == w - 1 || y == 0 || y == h - 1);
                bool isInnerTop = !isOut && (y >= h - 3 || x <= 2);
                bool isRuleLine = !isOut && y == 2;
                Color c = fill;
                if (isOut) c = outline;
                else if (isInnerTop) c = innerShadow;
                else if (isRuleLine) c = new Color(0.82f, 0.78f, 0.69f, 1f);
                px[y * w + x] = c;
            }
        }
        tex.SetPixels(px);
        tex.Apply();
        return tex;
    }
}
