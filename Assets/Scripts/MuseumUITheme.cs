using System.Collections.Generic;
using UnityEngine;

// Единая визуальная тема «LIGHT FROSTED CASSETTE-FUTURISM» (Sony TC-1100 White/Silver · Braun · Astro-Punk Paper):
// - Светлое полупрозрачное матовое стекло цвета тёплого алебастра (#F7F5EF @ 89%) с деликатным 1:1 зерном
// - Тончайшая 1px графитовая обводка, плоские минималистичные кнопки без объёмных рамок
// - Чёткая чёрно-графитовая типографика, активные вкладки в глубоком графите с зелёной меткой Sony
// - Фирменная тонкая 4-цветная сигнальная полоса (Красный Apollo · Янтарный · Зелёный Sony · Синий Panasonic)
// - Единый рендерер правых нижних подсказок управления (стиль stacked keycap rows) для E/F/C, 3D-осмотра и спецобъектов
public static class MuseumUITheme
{
    public struct ControlHint
    {
        public string Key;
        public string Label;
        public Color Accent;

        public ControlHint(string key, string label, Color accent)
        {
            Key = key;
            Label = label;
            Accent = accent;
        }
    }

    // Светлая матовая палитра Sony White / Astro-Punk Paper
    public static readonly Color FrostedPaper = new Color(0.968f, 0.960f, 0.938f, 0.90f);      // основное матовое светлое стекло
    public static readonly Color FrostedHeader = new Color(0.922f, 0.912f, 0.888f, 0.95f);     // светлая шапка окон / верхней панели
    public static readonly Color FrostedCard = new Color(0.992f, 0.988f, 0.978f, 0.92f);       // карточка / плитка
    public static readonly Color FrostedInput = new Color(1.000f, 0.998f, 0.992f, 0.96f);      // чистое поле ввода

    public static readonly Color Hairline = new Color(0.110f, 0.130f, 0.175f, 0.22f);          // тонкая графитовая обводка
    public static readonly Color HairlineStrong = new Color(0.110f, 0.130f, 0.175f, 0.52f);

    public static readonly Color InkGraphite = new Color(0.085f, 0.100f, 0.135f, 1f);          // основной тёмный текст
    public static readonly Color SlateMuted = new Color(0.355f, 0.390f, 0.455f, 1f);           // вторичный текст
    public static readonly Color PureIvory = new Color(0.985f, 0.980f, 0.965f, 1f);            // текст на тёмных/цветных кнопках

    // Фирменные сигнальные акценты Cassette Futurism (Sony / Panasonic / VHS)
    public static readonly Color TapeRed = new Color(0.845f, 0.245f, 0.165f, 1f);              // Apollo Vermilion
    public static readonly Color TapeOrange = new Color(0.865f, 0.460f, 0.125f, 1f);           // Cassette Amber-Orange
    public static readonly Color TapeAmber = new Color(0.785f, 0.425f, 0.105f, 1f);            // тёплый контрастный янтарь на белом
    public static readonly Color TapeGreen = new Color(0.110f, 0.625f, 0.350f, 1f);            // Sony TC-1100 Signal Green
    public static readonly Color TapeBlue = new Color(0.165f, 0.475f, 0.720f, 1f);             // Panasonic Retro Blue/Teal
    public static readonly Color TapeTeal = new Color(0.145f, 0.555f, 0.640f, 1f);             // ретро-бирюзовый для C / 3D

    // Совместимые псевдонимы для всех скриптов проекта
    public static readonly Color IvoryText = InkGraphite;
    public static readonly Color SilverMuted = SlateMuted;
    public static readonly Color SonySilver = new Color(0.925f, 0.918f, 0.900f, 1f);
    public static readonly Color DeepInk = InkGraphite;
    public static readonly Color ShellCream = FrostedPaper;
    public static readonly Color ShellPutty = FrostedHeader;
    public static readonly Color ShellShadow = Hairline;
    public static readonly Color LabelPaper = PureIvory;
    public static readonly Color CasingDark = FrostedHeader;                                   // светлая платиновая шапка (белый UI!)
    public static readonly Color InkBlack = InkGraphite;
    public static readonly Color InkMuted = SlateMuted;
    public static readonly Color SurfacePaper = FrostedPaper;
    public static readonly Color SurfaceSlate = FrostedHeader;
    public static readonly Color NasaRed = TapeRed;
    public static readonly Color NasaRedDark = new Color(0.680f, 0.180f, 0.115f, 1f);
    public static readonly Color WoodDark = FrostedPaper;
    public static readonly Color WoodMid = FrostedCard;
    public static readonly Color WoodHeader = FrostedHeader;
    public static readonly Color BrassBright = TapeAmber;
    public static readonly Color BrassMid = HairlineStrong;
    public static readonly Color BrassDark = Hairline;
    public static readonly Color CreamText = InkGraphite;
    public static readonly Color MutedCream = SlateMuted;
    public static readonly Color GoldText = InkGraphite;
    public static readonly Color ParchmentInk = InkGraphite;
    public static readonly Color AccentOk = new Color(0.100f, 0.575f, 0.315f, 1f);
    public static readonly Color AccentWarn = new Color(0.815f, 0.220f, 0.155f, 1f);

    // Нежные полупастельные акценты для парящего HUD справа снизу (без коробок!)
    public static readonly Color HudPastelMint = new Color(0.46f, 0.90f, 0.68f, 0.96f);        // [E] Телепорт / действие (мята-изумруд)
    public static readonly Color HudPastelLavender = new Color(0.75f, 0.68f, 1.00f, 0.96f);    // [F] Описание / медиа (лавандовый ретро-фиолет)
    public static readonly Color HudPastelAmber = new Color(0.96f, 0.76f, 0.46f, 0.96f);       // Вспомогательный янтарь
    public static readonly Color HudPastelCyan = new Color(0.46f, 0.85f, 0.96f, 0.96f);        // [C] 3D-осмотр (небесно-бирюзовый)
    public static readonly Color HudPastelCoral = new Color(0.98f, 0.56f, 0.50f, 0.96f);       // Закрыть / сброс
    public static readonly Color HudPastelIvory = new Color(0.95f, 0.93f, 0.88f, 0.92f);       // Нейтральное действие

    // Чистые насыщенные оттенки для светлой галерейной 3D-студии (без белой обводки!)
    public static readonly Color StudioInkMint = new Color(0.11f, 0.46f, 0.30f, 0.95f);
    public static readonly Color StudioInkLavender = new Color(0.34f, 0.25f, 0.66f, 0.95f);
    public static readonly Color StudioInkAmber = new Color(0.68f, 0.38f, 0.12f, 0.95f);
    public static readonly Color StudioInkCyan = new Color(0.12f, 0.42f, 0.56f, 0.95f);
    public static readonly Color StudioInkCoral = new Color(0.72f, 0.20f, 0.16f, 0.95f);
    public static readonly Color StudioInkSlate = new Color(0.15f, 0.17f, 0.22f, 0.94f);

    private static Texture2D paperGrainTileTex;
    private static Texture2D topBarTex;
    private static Texture2D keycapOutlineTex;
    private static Texture2D circleOutlineTex;
    private static readonly Dictionary<string, Texture2D> vectorKeyIcons = new Dictionary<string, Texture2D>();
    private static Texture2D btnLightNormal, btnLightHover, btnLightActive;
    private static Texture2D btnDarkTab, btnCtaGreen, btnCtaGreenHover, btnDangerFlat;
    private static Texture2D fieldLightTex;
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

    private static GUIStyle hudHeaderStyle, hudActionStyle, hudKeyStyle;

    public static Font DisplayFont => displayFont;
    public static Font MonoBoldFont => monoBoldFont;
    public static Font MonoFont => monoFont;
    public static Font SansFont => sansFont;
    public static Font SansBoldFont => sansBoldFont;

    public static void EnsureInitialized()
    {
        if (GUI.skin != null)
        {
            GUI.skin.settings.cursorColor = TapeRed;
            GUI.skin.settings.selectionColor = new Color(TapeBlue.r, TapeBlue.g, TapeBlue.b, 0.28f);
        }

        if (paperGrainTileTex != null && TitleGold != null) return;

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

        paperGrainTileTex = BuildPaperGrainTile(128, 128);
        topBarTex = BuildFlatTexture(new Color(0.958f, 0.950f, 0.928f, 0.92f));
        keycapOutlineTex = BuildKeycapOutlineTex(96, 96, 44, 7.2f);
        circleOutlineTex = BuildCircleOutlineTex(96, 7.2f);
        vectorKeyIcons.Clear();
        foreach (string k in new[] { "E", "F", "C", "R", "Q", "H" })
            vectorKeyIcons[k] = BuildVectorKeyCircleIcon(k, 96);

        // Плоские минималистичные светлые кнопки с тончайшей 1px рамкой (никакого объёма!)
        btnLightNormal = BuildFlatBordered(32, 32, new Color(1.00f, 0.996f, 0.988f, 0.92f), new Color(0.11f, 0.13f, 0.18f, 0.24f), Color.clear, false);
        btnLightHover = BuildFlatBordered(32, 32, new Color(0.935f, 0.945f, 0.960f, 0.98f), new Color(0.11f, 0.13f, 0.18f, 0.55f), TapeBlue, false);
        btnLightActive = BuildFlatBordered(32, 32, new Color(0.885f, 0.895f, 0.910f, 1.00f), new Color(0.11f, 0.13f, 0.18f, 0.72f), TapeGreen, false);

        // Активная вкладка / выбранный фильтр: строгий матовый графит с тонкой зелёной сигнальной линией сверху
        btnDarkTab = BuildFlatBordered(32, 32, new Color(0.105f, 0.120f, 0.155f, 0.96f), InkGraphite, TapeGreen, true);

        // Главная кнопка (CTA): чистый плоский Sony Green
        btnCtaGreen = BuildFlatBordered(32, 32, new Color(0.115f, 0.610f, 0.345f, 0.96f), new Color(0.08f, 0.45f, 0.25f, 0.70f), Color.clear, false);
        btnCtaGreenHover = BuildFlatBordered(32, 32, new Color(0.155f, 0.700f, 0.405f, 1.00f), new Color(0.08f, 0.45f, 0.25f, 0.90f), Color.clear, false);
        btnDangerFlat = BuildFlatBordered(32, 32, new Color(0.835f, 0.235f, 0.165f, 0.95f), new Color(0.60f, 0.14f, 0.10f, 0.75f), Color.clear, false);

        fieldLightTex = BuildFlatBordered(32, 32, FrostedInput, new Color(0.11f, 0.13f, 0.18f, 0.32f), Color.clear, false);
        tileNormalTex = BuildFlatBordered(32, 32, new Color(0.992f, 0.988f, 0.978f, 0.90f), new Color(0.11f, 0.13f, 0.18f, 0.20f), Color.clear, false);
        tileHoverTex = BuildFlatBordered(32, 32, new Color(1.000f, 1.000f, 1.000f, 0.98f), new Color(0.11f, 0.13f, 0.18f, 0.60f), TapeAmber, true);

        TitleGold = MakeLabelStyle(sansBoldFont, 17, InkGraphite, TextAnchor.UpperLeft, true);
        HeaderBrass = MakeLabelStyle(sansBoldFont, 12, TapeRed, TextAnchor.UpperLeft, false);
        BodyCream = MakeLabelStyle(sansFont, 15, InkGraphite, TextAnchor.UpperLeft, true);
        SmallCream = MakeLabelStyle(sansFont, 13, SlateMuted, TextAnchor.UpperLeft, true);
        SmallCenter = MakeLabelStyle(sansFont, 13, SlateMuted, TextAnchor.MiddleCenter, true);
        PromptStyle = MakeLabelStyle(sansBoldFont, 15, InkGraphite, TextAnchor.MiddleCenter, false);
        ToastStyle = MakeLabelStyle(sansBoldFont, 14, InkGraphite, TextAnchor.MiddleCenter, true);

        ButtonBronze = MakeFlatBtn(14, sansBoldFont, InkGraphite, InkGraphite, InkGraphite, btnLightNormal, btnLightHover, btnLightActive);
        ButtonSmall = MakeFlatBtn(13, sansBoldFont, InkGraphite, InkGraphite, InkGraphite, btnLightNormal, btnLightHover, btnLightActive);
        ButtonTabActive = MakeFlatBtn(13, sansBoldFont, PureIvory, Color.white, Color.white, btnDarkTab, btnDarkTab, btnDarkTab);
        ButtonFilterActive = MakeFlatBtn(13, sansBoldFont, PureIvory, Color.white, Color.white, btnDarkTab, btnDarkTab, btnDarkTab);
        PrimaryCtaButton = MakeFlatBtn(14, sansBoldFont, Color.white, Color.white, Color.white, btnCtaGreen, btnCtaGreenHover, btnDarkTab);
        ButtonDanger = MakeFlatBtn(13, sansBoldFont, Color.white, Color.white, Color.white, btnDangerFlat, btnDangerFlat, btnDarkTab);

        TextFieldDark = new GUIStyle(GUI.skin.textField)
        {
            font = monoFont ?? sansFont,
            fontSize = 15,
            alignment = TextAnchor.MiddleLeft,
            padding = new RectOffset(10, 10, 5, 5)
        };
        TextFieldDark.normal.background = fieldLightTex;
        TextFieldDark.focused.background = fieldLightTex;
        TextFieldDark.hover.background = fieldLightTex;
        TextFieldDark.active.background = fieldLightTex;
        SetAllTextStates(TextFieldDark, InkGraphite);
        TextFieldDark.focused.textColor = Color.black;
        TextFieldDark.border = new RectOffset(2, 2, 2, 2);

        TextAreaDark = new GUIStyle(GUI.skin.textArea)
        {
            font = sansFont,
            fontSize = 14,
            wordWrap = true,
            padding = new RectOffset(10, 10, 8, 8)
        };
        TextAreaDark.normal.background = fieldLightTex;
        TextAreaDark.focused.background = fieldLightTex;
        TextAreaDark.hover.background = fieldLightTex;
        TextAreaDark.active.background = fieldLightTex;
        SetAllTextStates(TextAreaDark, InkGraphite);
        TextAreaDark.focused.textColor = Color.black;
        TextAreaDark.border = new RectOffset(2, 2, 2, 2);

        TileTitle = MakeLabelStyle(sansBoldFont, 12, InkGraphite, TextAnchor.MiddleCenter, false);
        TileTitle.clipping = TextClipping.Clip;

        TileBig = MakeLabelStyle(monoBoldFont, 32, InkGraphite, TextAnchor.MiddleCenter, false);
        ParchmentTitle = MakeLabelStyle(monoBoldFont, 18, InkGraphite, TextAnchor.MiddleLeft, true);
        ParchmentBody = MakeLabelStyle(sansFont, 18, InkGraphite, TextAnchor.UpperLeft, true);
        ParchmentHint = MakeLabelStyle(monoBoldFont, 12, SlateMuted, TextAnchor.MiddleCenter, false);

        BrandTitle = MakeLabelStyle(monoBoldFont, 15, InkGraphite, TextAnchor.MiddleLeft, false);
        TopBarLabel = MakeLabelStyle(monoFont ?? sansFont, 13, SlateMuted, TextAnchor.MiddleLeft, false);
        TopBarLabel.clipping = TextClipping.Clip;

        ErrorLabel = MakeLabelStyle(sansBoldFont, 13, AccentWarn, TextAnchor.UpperLeft, true);
        BadgeText = MakeLabelStyle(monoBoldFont, 12, Color.white, TextAnchor.MiddleCenter, false);

        hudHeaderStyle = MakeLabelStyle(sansBoldFont, 13, InkGraphite, TextAnchor.MiddleRight, false);
        hudHeaderStyle.padding = new RectOffset(0, 0, 0, 0);
        hudHeaderStyle.margin = new RectOffset(0, 0, 0, 0);

        hudActionStyle = MakeLabelStyle(sansBoldFont, 15, InkGraphite, TextAnchor.MiddleRight, false);
        hudActionStyle.padding = new RectOffset(0, 0, 0, 0);
        hudActionStyle.margin = new RectOffset(0, 0, 0, 0);
        hudActionStyle.contentOffset = new Vector2(0f, -1.5f);

        hudKeyStyle = MakeLabelStyle(sansBoldFont, 12, InkGraphite, TextAnchor.MiddleCenter, false);
        hudKeyStyle.padding = new RectOffset(0, 0, 0, 0);
        hudKeyStyle.margin = new RectOffset(0, 0, 0, 0);
        hudKeyStyle.contentOffset = new Vector2(0f, -2.0f);
    }

    static void PrewarmFont(Font f)
    {
        if (f == null) return;
        const string chars =
            "АБВГДЕЁЖЗИЙКЛМНОПРСТУФХЦЧШЩЪЫЬЭЮЯабвгдеёжзийклмнопрстуфхцчшщъыьэюя" +
            "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789" +
            ".,:;!?-—_/\\()[]{}<>+=*#@%&\"'«»·★✓✕×▸●■□⚙|←→↑↓ ";
        int[] sizes = { 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 24, 26, 32 };
        foreach (int s in sizes)
            f.RequestCharactersInTexture(chars, s, FontStyle.Normal);
    }

    // Фиксирует цвет текста во всех состояниях GUIStyle (иначе в тёмной теме Unity Editor hover делает текст белым и невидимым на светлом фоне!)
    public static void SetAllTextStates(GUIStyle s, Color c)
    {
        if (s == null) return;
        s.normal.textColor = c;
        s.hover.textColor = c;
        s.active.textColor = c;
        s.focused.textColor = c;
        s.onNormal.textColor = c;
        s.onHover.textColor = c;
        s.onActive.textColor = c;
        s.onFocused.textColor = c;
    }

    static GUIStyle MakeLabelStyle(Font fnt, int fontSize, Color col, TextAnchor align, bool wrap)
    {
        GUIStyle s = new GUIStyle(GUI.skin.label)
        {
            font = fnt,
            fontSize = fontSize,
            alignment = align,
            wordWrap = wrap
        };
        SetAllTextStates(s, col);
        return s;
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
        s.onNormal.background = norm;
        s.onHover.background = hov;
        s.onActive.background = act;
        s.onFocused.background = norm;
        s.normal.textColor = normText;
        s.hover.textColor = hovText;
        s.active.textColor = actText;
        s.focused.textColor = normText;
        s.onNormal.textColor = normText;
        s.onHover.textColor = hovText;
        s.onActive.textColor = actText;
        s.onFocused.textColor = normText;
        s.border = new RectOffset(3, 3, 3, 3);
        return s;
    }

    // ---------- светлое матовое стекло Cassette-Futurism + Astro-Punk зерно ----------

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
            GUI.color = new Color(TapeOrange.r, TapeOrange.g, TapeOrange.b, alpha);
            GUI.DrawTexture(new Rect(r.x, r.y + seg, r.width, seg), white);
            GUI.color = new Color(TapeGreen.r, TapeGreen.g, TapeGreen.b, alpha);
            GUI.DrawTexture(new Rect(r.x, r.y + seg * 2f, r.width, seg), white);
            GUI.color = new Color(TapeBlue.r, TapeBlue.g, TapeBlue.b, alpha);
            GUI.DrawTexture(new Rect(r.x, r.y + seg * 3f, r.width, r.height - seg * 3f), white);
        }
        GUI.color = Color.white;
    }

    public static void DrawHardwareVents(Rect r, int count = 5, bool onDark = false)
    {
        Texture2D white = Texture2D.whiteTexture;
        float step = r.width / Mathf.Max(1, count);
        for (int i = 0; i < count; i++)
        {
            float bx = r.x + i * step;
            GUI.color = new Color(InkGraphite.r, InkGraphite.g, InkGraphite.b, 0.20f);
            GUI.DrawTexture(new Rect(bx, r.y, 1.5f, r.height), white);
        }
        GUI.color = Color.white;
    }

    public static void DrawTopBarBackground(Rect r)
    {
        EnsureInitialized();
        GUI.color = Color.white;
        GUI.DrawTexture(r, topBarTex, ScaleMode.StretchToFill);
        GUI.DrawTextureWithTexCoords(r, paperGrainTileTex, new Rect(0f, 0f, r.width / 128f, r.height / 128f));

        DrawCassetteRibbon(new Rect(r.x, r.yMax - 2.5f, r.width, 2.5f), 0.95f);
        GUI.color = Color.white;
    }

    public static void DrawSubCard(Rect r, float alpha = 0.88f)
    {
        EnsureInitialized();
        Texture2D white = Texture2D.whiteTexture;
        GUI.color = new Color(FrostedCard.r, FrostedCard.g, FrostedCard.b, alpha);
        GUI.DrawTexture(r, white);
        GUI.color = new Color(1f, 1f, 1f, alpha);
        GUI.DrawTextureWithTexCoords(r, paperGrainTileTex, new Rect(0f, 0f, r.width / 128f, r.height / 128f));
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

    // Светлая полупрозрачная матовая панель в духе Astro-Punk / Sony TC-1100 White
    public static void DrawWoodPanel(Rect r, float alpha = 0.90f, bool ribbonAccent = true)
    {
        EnsureInitialized();
        Texture2D white = Texture2D.whiteTexture;

        // Мягкая тень отделения от сцены
        GUI.color = new Color(0.05f, 0.06f, 0.09f, 0.16f * alpha);
        GUI.DrawTexture(new Rect(r.x + 3f, r.y + 4f, r.width, r.height), white);

        // Светлое полупрозрачное матовое стекло
        GUI.color = new Color(FrostedPaper.r, FrostedPaper.g, FrostedPaper.b, FrostedPaper.a * alpha);
        GUI.DrawTexture(r, white);

        // 1:1 Astro-Punk микро-зерно бумаги
        GUI.color = new Color(1f, 1f, 1f, alpha);
        GUI.DrawTextureWithTexCoords(r, paperGrainTileTex, new Rect(0f, 0f, r.width / 128f, r.height / 128f));

        // Тончайшая 1px графитовая рамка
        DrawOutline(r, 1f, new Color(HairlineStrong.r, HairlineStrong.g, HairlineStrong.b, 0.44f * alpha));

        if (ribbonAccent && r.width >= 80f && r.height >= 36f)
            DrawCassetteRibbon(new Rect(r.x + 1f, r.y + 1f, r.width - 2f, 2.5f), alpha);

        GUI.color = Color.white;
    }

    // Светлый экран загрузки Astro-Punk (как на референсе с мягкой бумагой, зерном и тонкой рамкой)
    public static void DrawEditorialBackdrop(Rect r, float alpha)
    {
        EnsureInitialized();
        Texture2D white = Texture2D.whiteTexture;

        GUI.color = new Color(0.955f, 0.946f, 0.924f, alpha);
        GUI.DrawTexture(r, white);

        // Мягкое тёплое абрикосовое свечение снизу-справа (отсылка к референсу Astro-Punk Terminal)
        GUI.color = new Color(0.975f, 0.875f, 0.790f, 0.24f * alpha);
        GUI.DrawTexture(new Rect(r.x + r.width * 0.35f, r.y + r.height * 0.42f, r.width * 0.65f, r.height * 0.58f), white);

        GUI.color = new Color(1f, 1f, 1f, alpha);
        GUI.DrawTextureWithTexCoords(r, paperGrainTileTex, new Rect(0f, 0f, r.width / 128f, r.height / 128f));

        Rect frame = Inset(r, 20f);
        DrawOutline(frame, 1f, new Color(InkGraphite.r, InkGraphite.g, InkGraphite.b, 0.45f * alpha));
        DrawCassetteRibbon(new Rect(frame.x + 1f, frame.y + 1f, frame.width - 2f, 3f), alpha);
        GUI.color = Color.white;
    }

    public static Rect DrawParchmentDialog(Rect panel, string title, out Rect footerRect)
    {
        EnsureInitialized();
        Texture2D white = Texture2D.whiteTexture;

        DrawWoodPanel(panel, 0.95f, false);

        float headerH = 48f;
        Rect headerBar = new Rect(panel.x + 1f, panel.y + 1f, panel.width - 2f, headerH);
        GUI.color = FrostedHeader;
        GUI.DrawTexture(headerBar, white);
        GUI.color = Color.white;
        GUI.Label(new Rect(headerBar.x + 22f, headerBar.y, headerBar.width - 90f, headerBar.height), "//  " + title.ToUpperInvariant(), ParchmentTitle);
        DrawHardwareVents(new Rect(headerBar.xMax - 58f, headerBar.y + 15f, 38f, 18f), 5, false);
        DrawCassetteRibbon(new Rect(headerBar.x, headerBar.yMax, headerBar.width, 2.5f), 0.95f);

        float footerH = 38f;
        Rect sheet = new Rect(panel.x + 20f, headerBar.yMax + 14f, panel.width - 40f, panel.height - headerH - footerH - 34f);
        GUI.color = new Color(1f, 0.998f, 0.992f, 0.85f);
        GUI.DrawTexture(sheet, white);
        DrawOutline(sheet, 1f, new Color(Hairline.r, Hairline.g, Hairline.b, 0.25f));

        footerRect = new Rect(panel.x + 20f, sheet.yMax + 6f, panel.width - 40f, footerH - 6f);
        GUI.color = Color.white;

        return Inset(sheet, 20f);
    }

    public static void DrawPromptPill(Rect r, string text)
    {
        EnsureInitialized();
        DrawWoodPanel(r, 0.92f, false);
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

    // ---------- ПРАВЫЙ НИЖНИЙ ПАРЯЩИЙ HUD (жирные SVG-векторные круглые/капсульные клавиши + чистый текст без коробок) ----------
    public static int DrawBottomRightControls(float screenW, float screenH, string headerTag, IList<ControlHint> hints, bool clickable = false, bool onLightBackground = false)
    {
        if (hints == null || hints.Count == 0) return -1;
        EnsureInitialized();
        Texture2D white = Texture2D.whiteTexture;

        const float marginR = 32f;
        const float marginB = 30f;
        const float keySize = 32f;   // крупный уверенный жирный круг, соразмерный жирному 15px шрифту!
        const float rowGap = 9f;

        // Общая ширина правой колонки клавиш
        float maxKeyW = keySize;
        for (int i = 0; i < hints.Count; i++)
        {
            string k = (hints[i].Key ?? "").ToUpperInvariant();
            if (k.Length > 1)
            {
                hudKeyStyle.fontSize = 11;
                float kw = Mathf.Max(56f, hudKeyStyle.CalcSize(new GUIContent(k)).x + 28f);
                if (kw > maxKeyW) maxKeyW = kw;
            }
        }
        hudKeyStyle.fontSize = 12;

        float totalRowsH = hints.Count * keySize + (hints.Count - 1) * rowGap;
        float headerH = string.IsNullOrEmpty(headerTag) ? 0f : 28f;
        float startY = screenH - marginB - totalRowsH - headerH;
        float rightX = screenW - marginR;

        bool drawShadow = !onLightBackground;
        Color shadowCol = new Color(0.02f, 0.03f, 0.05f, 0.45f);

        // Заголовок объекта сверху справа + тонкая полоска (полупрозрачный HUD!)
        if (!string.IsNullOrEmpty(headerTag))
        {
            string tagUp = headerTag.ToUpperInvariant();
            float tagW = Mathf.Clamp(hudHeaderStyle.CalcSize(new GUIContent(tagUp)).x + 10f, 120f, 400f);
            Rect tagR = new Rect(rightX - tagW, startY, tagW, 19f);

            Color hdrCol = onLightBackground
                ? new Color(0.22f, 0.24f, 0.28f, 0.56f)
                : new Color(0.95f, 0.93f, 0.88f, 0.62f);
            DrawCleanHudLabel(tagR, tagUp, hudHeaderStyle, hdrCol, drawShadow, shadowCol);

            float lineW = Mathf.Min(tagW, 190f);
            GUI.color = onLightBackground
                ? new Color(0.20f, 0.22f, 0.26f, 0.20f)
                : new Color(0.95f, 0.92f, 0.86f, 0.24f);
            GUI.DrawTexture(new Rect(rightX - lineW, startY + 21f, lineW, 1.5f), white);
            GUI.color = Color.white;
            startY += headerH;
        }

        int clicked = -1;
        for (int i = 0; i < hints.Count; i++)
        {
            ControlHint h = hints[i];
            float y = startY + i * (keySize + rowGap);

            string keyText = (h.Key ?? "").ToUpperInvariant();
            bool hasVectorIcon = vectorKeyIcons.TryGetValue(keyText, out Texture2D vecIcon) && vecIcon != null;
            bool isSingleChar = keyText.Length <= 1;
            hudKeyStyle.fontSize = isSingleChar ? 14 : 11;

            float keyW = isSingleChar ? keySize : Mathf.Max(56f, hudKeyStyle.CalcSize(new GUIContent(keyText)).x + 28f);
            float keyH = isSingleChar ? keySize : 28f;
            float keyY = y + (keySize - keyH) * 0.5f;
            string actText = (h.Label ?? "").ToUpperInvariant();
            float actW = Mathf.Clamp(hudActionStyle.CalcSize(new GUIContent(actText)).x + 10f, 70f, 380f);

            float keyBoxX = rightX - maxKeyW + (maxKeyW - keyW) * 0.5f;
            Rect keyR = new Rect(Mathf.Round(keyBoxX), Mathf.Round(keyY), Mathf.Round(keyW), Mathf.Round(keyH));
            Rect actR = new Rect(Mathf.Round(rightX - maxKeyW - 14f - actW), Mathf.Round(y), Mathf.Round(actW), keySize);
            Rect hitR = new Rect(actR.x, y, rightX - actR.x, keySize);

            bool hover = clickable && hitR.Contains(Event.current.mousePosition);
            Color c = h.Accent;
            // Воздушная полупрозрачность HUD (~0.68 в покое, ~0.96 при наведении мышкой)
            float hudAlpha = hover ? 0.96f : 0.68f;
            Color ink = new Color(c.r, c.g, c.b, hudAlpha);

            // Жирный парящий полупрозрачный текст действия (без коробки)
            DrawCleanHudLabel(actR, actText, hudActionStyle, ink, drawShadow, shadowCol);

            // Векторная SDF-иконка клавиши или идеальная капсула (stadium pill)
            if (hasVectorIcon)
            {
                if (drawShadow)
                {
                    GUI.color = new Color(shadowCol.r, shadowCol.g, shadowCol.b, 0.42f);
                    GUI.DrawTexture(new Rect(keyR.x + 1.5f, keyR.y + 1.5f, keyR.width, keyR.height), vecIcon, ScaleMode.StretchToFill);
                }
                GUI.color = ink;
                GUI.DrawTexture(keyR, vecIcon, ScaleMode.StretchToFill);
                GUI.color = Color.white;
            }
            else
            {
                if (drawShadow)
                {
                    Rect shR = new Rect(keyR.x + 1.5f, keyR.y + 1.5f, keyR.width, keyR.height);
                    GUI.color = new Color(shadowCol.r, shadowCol.g, shadowCol.b, 0.38f);
                    if (isSingleChar) GUI.DrawTexture(shR, circleOutlineTex, ScaleMode.StretchToFill);
                    else DrawCapsuleOutline(shR, keycapOutlineTex);
                }
                GUI.color = ink;
                if (isSingleChar) GUI.DrawTexture(keyR, circleOutlineTex, ScaleMode.StretchToFill);
                else DrawCapsuleOutline(keyR, keycapOutlineTex);
                GUI.color = Color.white;

                DrawCleanHudLabel(keyR, keyText, hudKeyStyle, ink, drawShadow, shadowCol);
            }

            if (clickable && GUI.Button(hitR, GUIContent.none, GUIStyle.none))
                clicked = i;
        }

        hudKeyStyle.fontSize = 12;
        GUI.color = Color.white;
        return clicked;
    }

    // Зеркальный минималистичный полупрозрачный HUD слева снизу (иконка клавиши слева, жирный текст справа)
    public static int DrawBottomLeftControls(float screenW, float screenH, string header, List<ControlHint> hints, bool onLightBackground = false, bool clickable = false)
    {
        EnsureInitialized();
        if (hints == null || hints.Count == 0) return -1;

        Texture2D white = Texture2D.whiteTexture;
        const float marginX = 24f;
        const float marginY = 22f;
        const float rowGap = 10f;
        const float keySize = 32f;
        const float headerH = 26f;

        float totalH = hints.Count * keySize + Mathf.Max(0, hints.Count - 1) * rowGap + (string.IsNullOrEmpty(header) ? 0f : headerH);
        float startY = screenH - marginY - totalH;
        float leftX = marginX;

        bool drawShadow = !onLightBackground;
        Color shadowCol = new Color(0.03f, 0.04f, 0.06f, 0.56f);

        TextAnchor prevHdrAlign = hudHeaderStyle.alignment;
        TextAnchor prevActAlign = hudActionStyle.alignment;
        hudHeaderStyle.alignment = TextAnchor.MiddleLeft;
        hudActionStyle.alignment = TextAnchor.MiddleLeft;

        float maxKeyW = keySize;
        for (int i = 0; i < hints.Count; i++)
        {
            string k = (hints[i].Key ?? "").ToUpperInvariant();
            if (k.Length > 1)
            {
                hudKeyStyle.fontSize = 11;
                maxKeyW = Mathf.Max(maxKeyW, Mathf.Max(56f, hudKeyStyle.CalcSize(new GUIContent(k)).x + 28f));
            }
        }

        if (!string.IsNullOrEmpty(header))
        {
            string tagUp = header.ToUpperInvariant();
            float tagW = Mathf.Clamp(hudHeaderStyle.CalcSize(new GUIContent(tagUp)).x + 10f, 120f, 360f);
            Rect tagR = new Rect(leftX, startY, tagW, 19f);

            Color hdrCol = onLightBackground
                ? new Color(0.22f, 0.24f, 0.28f, 0.56f)
                : new Color(0.95f, 0.93f, 0.88f, 0.62f);
            DrawCleanHudLabel(tagR, tagUp, hudHeaderStyle, hdrCol, drawShadow, shadowCol);

            float lineW = Mathf.Min(tagW, 190f);
            GUI.color = onLightBackground
                ? new Color(0.20f, 0.22f, 0.26f, 0.20f)
                : new Color(0.95f, 0.92f, 0.86f, 0.24f);
            GUI.DrawTexture(new Rect(leftX, startY + 21f, lineW, 1.5f), white);
            GUI.color = Color.white;
            startY += headerH;
        }

        int clicked = -1;
        for (int i = 0; i < hints.Count; i++)
        {
            ControlHint h = hints[i];
            float y = startY + i * (keySize + rowGap);

            string keyText = (h.Key ?? "").ToUpperInvariant();
            bool hasVectorIcon = vectorKeyIcons.TryGetValue(keyText, out Texture2D vecIcon) && vecIcon != null;
            bool isSingleChar = keyText.Length <= 1;
            hudKeyStyle.fontSize = isSingleChar ? 14 : 11;

            float keyW = isSingleChar ? keySize : Mathf.Max(56f, hudKeyStyle.CalcSize(new GUIContent(keyText)).x + 28f);
            float keyH = isSingleChar ? keySize : 28f;
            float keyY = y + (keySize - keyH) * 0.5f;
            string actText = (h.Label ?? "").ToUpperInvariant();
            float actW = Mathf.Clamp(hudActionStyle.CalcSize(new GUIContent(actText)).x + 10f, 70f, 380f);

            float keyBoxX = leftX + (maxKeyW - keyW) * 0.5f;
            Rect keyR = new Rect(Mathf.Round(keyBoxX), Mathf.Round(keyY), Mathf.Round(keyW), Mathf.Round(keyH));
            Rect actR = new Rect(Mathf.Round(leftX + maxKeyW + 14f), Mathf.Round(y), Mathf.Round(actW), keySize);
            Rect hitR = new Rect(leftX, y, actR.xMax - leftX, keySize);

            bool hover = clickable && hitR.Contains(Event.current.mousePosition);
            Color c = h.Accent;
            float hudAlpha = hover ? 0.96f : 0.68f;
            Color ink = new Color(c.r, c.g, c.b, hudAlpha);

            if (hasVectorIcon)
            {
                if (drawShadow)
                {
                    GUI.color = new Color(shadowCol.r, shadowCol.g, shadowCol.b, 0.42f);
                    GUI.DrawTexture(new Rect(keyR.x + 1.5f, keyR.y + 1.5f, keyR.width, keyR.height), vecIcon, ScaleMode.StretchToFill);
                }
                GUI.color = ink;
                GUI.DrawTexture(keyR, vecIcon, ScaleMode.StretchToFill);
                GUI.color = Color.white;
            }
            else
            {
                if (drawShadow)
                {
                    Rect shR = new Rect(keyR.x + 1.5f, keyR.y + 1.5f, keyR.width, keyR.height);
                    GUI.color = new Color(shadowCol.r, shadowCol.g, shadowCol.b, 0.38f);
                    if (isSingleChar) GUI.DrawTexture(shR, circleOutlineTex, ScaleMode.StretchToFill);
                    else DrawCapsuleOutline(shR, keycapOutlineTex);
                }
                GUI.color = ink;
                if (isSingleChar) GUI.DrawTexture(keyR, circleOutlineTex, ScaleMode.StretchToFill);
                else DrawCapsuleOutline(keyR, keycapOutlineTex);
                GUI.color = Color.white;

                DrawCleanHudLabel(keyR, keyText, hudKeyStyle, ink, drawShadow, shadowCol);
            }

            DrawCleanHudLabel(actR, actText, hudActionStyle, ink, drawShadow, shadowCol);

            if (clickable && GUI.Button(hitR, GUIContent.none, GUIStyle.none))
                clicked = i;
        }

        hudHeaderStyle.alignment = prevHdrAlign;
        hudActionStyle.alignment = prevActAlign;
        hudKeyStyle.fontSize = 12;
        GUI.color = Color.white;
        return clicked;
    }

    // ---------- SDF-генератор жирных векторных иконок клавиш (E, F, C, R, Q) с математически идеальной центровкой ----------

    static float SdfSegment(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 pa = p - a, ba = b - a;
        float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Mathf.Max(Vector2.Dot(ba, ba), 1e-6f));
        return (pa - ba * h).magnitude;
    }

    static float SdfArc(Vector2 p, Vector2 center, float radius, float startDeg, float endDeg)
    {
        Vector2 d = p - center;
        float ang = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
        if (ang < 0f) ang += 360f;
        float a0 = ((startDeg % 360f) + 360f) % 360f;
        float a1 = ((endDeg % 360f) + 360f) % 360f;
        bool inside = a0 <= a1 ? (ang >= a0 && ang <= a1) : (ang >= a0 || ang <= a1);
        if (inside) return Mathf.Abs(d.magnitude - radius);
        Vector2 p0 = center + new Vector2(Mathf.Cos(a0 * Mathf.Deg2Rad), Mathf.Sin(a0 * Mathf.Deg2Rad)) * radius;
        Vector2 p1 = center + new Vector2(Mathf.Cos(a1 * Mathf.Deg2Rad), Mathf.Sin(a1 * Mathf.Deg2Rad)) * radius;
        return Mathf.Min((p - p0).magnitude, (p - p1).magnitude);
    }

    static Texture2D BuildVectorKeyCircleIcon(string key, int size)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        Color[] px = new Color[size * size];

        float aa = 2.6f / size;         // плавный антиалиасинг
        const float ringR = 0.85f;
        const float ringHalf = 0.072f;  // жирный уверенный круг (~2.3px при 32×32)
        const float glyphHalf = 0.068f; // жирная геометрическая буква той же толщины!

        for (int y = 0; y < size; y++)
        {
            // v = +1 сверху, v = -1 снизу (Unity Texture2D y=0 внизу -> v = -1!)
            float v = ((y + 0.5f) / size) * 2f - 1f;
            for (int x = 0; x < size; x++)
            {
                float u = ((x + 0.5f) / size) * 2f - 1f;
                Vector2 p = new Vector2(u, v);

                float dRing = Mathf.Abs(p.magnitude - ringR) - ringHalf;
                float dGlyph = 10f;

                switch (key)
                {
                    case "E":
                        dGlyph = Mathf.Min(dGlyph, SdfSegment(p, new Vector2(-0.21f, -0.33f), new Vector2(-0.21f, 0.33f)));
                        dGlyph = Mathf.Min(dGlyph, SdfSegment(p, new Vector2(-0.21f,  0.33f), new Vector2( 0.22f, 0.33f)));
                        dGlyph = Mathf.Min(dGlyph, SdfSegment(p, new Vector2(-0.21f,  0.00f), new Vector2( 0.16f, 0.00f)));
                        dGlyph = Mathf.Min(dGlyph, SdfSegment(p, new Vector2(-0.21f, -0.33f), new Vector2( 0.22f, -0.33f)));
                        break;
                    case "F":
                        dGlyph = Mathf.Min(dGlyph, SdfSegment(p, new Vector2(-0.18f, -0.33f), new Vector2(-0.18f, 0.33f)));
                        dGlyph = Mathf.Min(dGlyph, SdfSegment(p, new Vector2(-0.18f,  0.33f), new Vector2( 0.22f, 0.33f)));
                        dGlyph = Mathf.Min(dGlyph, SdfSegment(p, new Vector2(-0.18f,  0.01f), new Vector2( 0.15f, 0.01f)));
                        break;
                    case "C":
                        dGlyph = Mathf.Min(dGlyph, SdfArc(p, new Vector2(0.03f, 0.00f), 0.33f, 44f, 316f));
                        break;
                    case "R":
                        dGlyph = Mathf.Min(dGlyph, SdfSegment(p, new Vector2(-0.21f, -0.33f), new Vector2(-0.21f, 0.33f)));
                        dGlyph = Mathf.Min(dGlyph, SdfSegment(p, new Vector2(-0.21f,  0.33f), new Vector2( 0.04f, 0.33f)));
                        dGlyph = Mathf.Min(dGlyph, SdfSegment(p, new Vector2(-0.21f,  0.00f), new Vector2( 0.04f, 0.00f)));
                        dGlyph = Mathf.Min(dGlyph, SdfArc(p, new Vector2(0.04f, 0.165f), 0.165f, 270f, 90f));
                        dGlyph = Mathf.Min(dGlyph, SdfSegment(p, new Vector2( 0.04f,  0.00f), new Vector2( 0.23f, -0.33f)));
                        break;
                    case "Q":
                        dGlyph = Mathf.Min(dGlyph, Mathf.Abs((p - new Vector2(0.0f, 0.03f)).magnitude - 0.31f));
                        dGlyph = Mathf.Min(dGlyph, SdfSegment(p, new Vector2(0.08f, -0.09f), new Vector2(0.28f, -0.33f)));
                        break;
                    case "H":
                        dGlyph = Mathf.Min(dGlyph, SdfSegment(p, new Vector2(-0.21f, -0.33f), new Vector2(-0.21f, 0.33f)));
                        dGlyph = Mathf.Min(dGlyph, SdfSegment(p, new Vector2( 0.21f, -0.33f), new Vector2( 0.21f, 0.33f)));
                        dGlyph = Mathf.Min(dGlyph, SdfSegment(p, new Vector2(-0.21f,  0.00f), new Vector2( 0.21f, 0.00f)));
                        break;
                }
                dGlyph -= glyphHalf;

                float d = Mathf.Min(dRing, dGlyph);
                float a = Mathf.Clamp01(0.5f - d / aa);
                px[y * size + x] = new Color(1f, 1f, 1f, a);
            }
        }
        tex.SetPixels(px);
        tex.Apply();
        return tex;
    }

    static void DrawCleanHudLabel(Rect r, string text, GUIStyle style, Color textCol, bool withShadow, Color shadowCol)
    {
        if (withShadow)
        {
            SetAllTextStates(style, shadowCol);
            GUI.Label(new Rect(r.x + 1f, r.y + 1f, r.width, r.height), text, style);
        }
        SetAllTextStates(style, textCol);
        GUI.Label(r, text, style);
    }

    static Texture2D BuildCircleOutlineTex(int size, float stroke)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        Color[] px = new Color[size * size];

        float half = size * 0.5f;
        float outerR = half - 1.5f;
        float innerR = outerR - stroke;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = x + 0.5f - half;
                float dy = y + 0.5f - half;
                float dist = Mathf.Sqrt(dx * dx + dy * dy);
                float aOuter = Mathf.Clamp01(outerR - dist + 0.75f);
                float aInner = Mathf.Clamp01(dist - innerR + 0.75f);
                px[y * size + x] = new Color(1f, 1f, 1f, Mathf.Min(aOuter, aInner));
            }
        }
        tex.SetPixels(px);
        tex.Apply();
        return tex;
    }

    // 3-slice по горизонтали для идеально ровной капсулы (левое полукольцо + ровная середина + правое полукольцо)
    static void DrawCapsuleOutline(Rect r, Texture2D tex)
    {
        if (tex == null) return;
        float capW = Mathf.Min(r.height * 0.5f, r.width * 0.45f);
        float midW = Mathf.Max(0f, r.width - capW * 2f);

        // Левая полукруглая дуга (UV x: 0..0.48)
        GUI.DrawTextureWithTexCoords(new Rect(r.x, r.y, capW, r.height), tex, new Rect(0f, 0f, 0.48f, 1f));
        // Правая полукруглая дуга (UV x: 0.52..1.0)
        GUI.DrawTextureWithTexCoords(new Rect(r.xMax - capW, r.y, capW, r.height), tex, new Rect(0.52f, 0f, 0.48f, 1f));
        // Прямой верхний и нижний штрих посередине (UV x: 0.48..0.52)
        if (midW > 0.5f)
            GUI.DrawTextureWithTexCoords(new Rect(r.x + capW, r.y, midW, r.height), tex, new Rect(0.48f, 0f, 0.04f, 1f));
    }

    // 9-slice отрисовка скруглённого контура клавиши (не мылится и не растягивается)
    static void DrawSlicedOutline(Rect r, Texture2D tex, float cornerPx)
    {
        if (tex == null) return;
        float b = Mathf.Min(cornerPx, Mathf.Min(r.width, r.height) * 0.45f);
        float uvB = cornerPx / tex.width;

        // 4 угла
        GUI.DrawTextureWithTexCoords(new Rect(r.x, r.y, b, b), tex, new Rect(0f, 1f - uvB, uvB, uvB));
        GUI.DrawTextureWithTexCoords(new Rect(r.xMax - b, r.y, b, b), tex, new Rect(1f - uvB, 1f - uvB, uvB, uvB));
        GUI.DrawTextureWithTexCoords(new Rect(r.x, r.yMax - b, b, b), tex, new Rect(0f, 0f, uvB, uvB));
        GUI.DrawTextureWithTexCoords(new Rect(r.xMax - b, r.yMax - b, b, b), tex, new Rect(1f - uvB, 0f, uvB, uvB));

        // Верхняя и нижняя стороны
        float midW = Mathf.Max(0f, r.width - 2f * b);
        if (midW > 0.5f)
        {
            GUI.DrawTextureWithTexCoords(new Rect(r.x + b, r.y, midW, b), tex, new Rect(uvB, 1f - uvB, 1f - 2f * uvB, uvB));
            GUI.DrawTextureWithTexCoords(new Rect(r.x + b, r.yMax - b, midW, b), tex, new Rect(uvB, 0f, 1f - 2f * uvB, uvB));
        }

        // Левая и правая стороны
        float midH = Mathf.Max(0f, r.height - 2f * b);
        if (midH > 0.5f)
        {
            GUI.DrawTextureWithTexCoords(new Rect(r.x, r.y + b, b, midH), tex, new Rect(0f, uvB, uvB, 1f - 2f * uvB));
            GUI.DrawTextureWithTexCoords(new Rect(r.xMax - b, r.y + b, b, midH), tex, new Rect(1f - uvB, uvB, uvB, 1f - 2f * uvB));
        }
    }

    // Антиалиасный SDF-контур скруглённой клавиши (как чистая SVG-иконка)
    static Texture2D BuildKeycapOutlineTex(int w, int h, float radius, float stroke)
    {
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        Color[] px = new Color[w * h];

        float halfW = w * 0.5f - 1.5f;
        float halfH = h * 0.5f - 1.5f;
        float r = Mathf.Min(radius, Mathf.Min(halfW, halfH));

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                float dx = Mathf.Abs(x + 0.5f - w * 0.5f) - (halfW - r);
                float dy = Mathf.Abs(y + 0.5f - h * 0.5f) - (halfH - r);
                float qx = Mathf.Max(dx, 0f);
                float qy = Mathf.Max(dy, 0f);
                float dist = Mathf.Sqrt(qx * qx + qy * qy) + Mathf.Min(Mathf.Max(dx, dy), 0f) - r;

                // Кольцо толщиной stroke со сглаживанием 1px
                float band = Mathf.Abs(dist + stroke * 0.5f) - stroke * 0.5f;
                float a = Mathf.Clamp01(0.75f - band);
                px[y * w + x] = new Color(1f, 1f, 1f, a);
            }
        }
        tex.SetPixels(px);
        tex.Apply();
        return tex;
    }

    public static void DrawTileBackground(Rect r, bool hover, bool enabled)
    {
        EnsureInitialized();
        GUI.color = enabled ? Color.white : new Color(0.85f, 0.85f, 0.85f, 0.65f);
        GUI.DrawTexture(r, hover ? tileHoverTex : tileNormalTex, ScaleMode.StretchToFill);
        GUI.color = Color.white;
    }

    public static void DrawDivider(Rect r)
    {
        Texture2D white = Texture2D.whiteTexture;
        GUI.color = new Color(Hairline.r, Hairline.g, Hairline.b, 0.30f);
        GUI.DrawTexture(new Rect(r.x, r.y, r.width, 1f), white);
        DrawCassetteRibbon(new Rect(r.x, r.y, Mathf.Min(56f, r.width * 0.16f), 2f), 0.9f);
        GUI.color = Color.white;
    }

    public static void DrawScrollbar(Rect track, float scroll, float maxScroll, float viewHeight, float contentHeight)
    {
        Texture2D white = Texture2D.whiteTexture;
        GUI.color = new Color(0.88f, 0.87f, 0.84f, 0.80f);
        GUI.DrawTexture(track, white);
        DrawOutline(track, 1f, Hairline);

        float thumbH = Mathf.Max(30f, track.height * (viewHeight / Mathf.Max(contentHeight, 1f)));
        float thumbY = track.y + (track.height - thumbH) * Mathf.Clamp01(scroll / Mathf.Max(maxScroll, 0.001f));
        Rect thumb = new Rect(track.x + 1f, thumbY, track.width - 2f, thumbH);
        GUI.color = InkGraphite;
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

    // ---------- процедурные текстуры светлого Astro-Punk зерна и плоских кнопок ----------

    static Texture2D BuildFlatTexture(Color c)
    {
        Texture2D tex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
        Color[] px = new Color[16];
        for (int i = 0; i < px.Length; i++) px[i] = c;
        tex.SetPixels(px);
        tex.Apply();
        return tex;
    }

    // Деликатное 1:1 точечное бумажное зерно Astro-Punk (на светлом фоне даёт благородную печатную фактуру)
    static Texture2D BuildPaperGrainTile(int w, int h)
    {
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Repeat;
        tex.filterMode = FilterMode.Point;

        Color[] px = new Color[w * h];
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                uint h1 = (uint)(x * 374761393 + y * 668265263);
                h1 = (h1 ^ (h1 >> 13)) * 1274126177u;
                float r1 = (h1 & 1023u) / 1023f;

                if (r1 < 0.045f)
                    px[y * w + x] = new Color(0.10f, 0.11f, 0.14f, 0.048f);
                else if (r1 > 0.965f)
                    px[y * w + x] = new Color(1.00f, 1.00f, 1.00f, 0.10f);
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
