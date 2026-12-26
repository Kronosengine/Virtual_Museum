using UnityEngine;

// Единая визуальная тема «NASA-Punk / Astro-Punk Editorial»:
// - Матовая светлая керамика (#F4F2EC) с тёплым персиково-абрикосовым редакционным градиентом и мелким зерном
// - Чёткие графитовые рамки (#15181E), техническая типографика Bahnschrift + Cascadia Mono
// - Фирменный сигнальный красно-оранжевый акцент Apollo (#DF3B26) и стальной сланец (#6A7E89)
// - 100% процедурные текстуры — идеальная резкость на 16:9, 21:9 ultrawide, 4:3 и 4K без растягивания.
public static class MuseumUITheme
{
    // Основные цвета палитры (имена полей сохранены для совместимости со всеми модулями)
    public static readonly Color SurfacePaper = new Color(0.955f, 0.945f, 0.922f, 0.98f);
    public static readonly Color SurfacePeach = new Color(0.965f, 0.855f, 0.775f, 0.98f);
    public static readonly Color SurfaceSlate = new Color(0.865f, 0.890f, 0.902f, 1f);
    public static readonly Color InkBlack = new Color(0.082f, 0.092f, 0.115f, 1f);
    public static readonly Color InkMuted = new Color(0.320f, 0.365f, 0.415f, 1f);
    public static readonly Color NasaRed = new Color(0.875f, 0.231f, 0.149f, 1f);
    public static readonly Color NasaRedDark = new Color(0.710f, 0.165f, 0.105f, 1f);
    public static readonly Color SteelBlue = new Color(0.455f, 0.545f, 0.592f, 1f);

    // Псевдонимы для существующих скриптов (теперь в светлой технической эстетике)
    public static readonly Color WoodDark = new Color(0.935f, 0.925f, 0.902f, 0.97f);
    public static readonly Color WoodMid = new Color(0.895f, 0.890f, 0.872f, 0.98f);
    public static readonly Color WoodHeader = new Color(0.086f, 0.096f, 0.120f, 1f);
    public static readonly Color BrassBright = NasaRed;
    public static readonly Color BrassMid = InkBlack;
    public static readonly Color BrassDark = SteelBlue;
    public static readonly Color CreamText = InkBlack;
    public static readonly Color MutedCream = InkMuted;
    public static readonly Color GoldText = InkBlack;
    public static readonly Color ParchmentInk = InkBlack;
    public static readonly Color ParchmentBorder = new Color(0.082f, 0.092f, 0.115f, 0.45f);
    public static readonly Color AccentOk = new Color(0.085f, 0.495f, 0.335f, 1f);
    public static readonly Color AccentWarn = new Color(0.820f, 0.185f, 0.135f, 1f);

    private static Texture2D editorialTex;
    private static Texture2D topBarTex;
    private static Texture2D sheetTex;
    private static Texture2D btnNormalTex, btnHoverTex, btnActiveTex, btnSelectedTex, btnDangerTex;
    private static Texture2D fieldTex;
    private static Texture2D tileNormalTex, tileHoverTex;

    private static Font sansFont;
    private static Font monoFont;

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
    public static GUIStyle PrimaryCtaButton { get; private set; }

    public static Font SansFont => sansFont;
    public static Font MonoFont => monoFont;

    public static void EnsureInitialized()
    {
        if (GUI.skin != null)
        {
            // Тёмный курсор ввода на светлых полях (иначе белый курсор по умолчанию не виден)
            GUI.skin.settings.cursorColor = InkBlack;
            GUI.skin.settings.selectionColor = new Color(NasaRed.r, NasaRed.g, NasaRed.b, 0.28f);
        }

        if (editorialTex != null && TitleGold != null) return;

        try
        {
            sansFont = Font.CreateDynamicFontFromOSFont(new[] { "Bahnschrift", "Segoe UI Semibold", "Segoe UI", "Arial" }, 16);
            monoFont = Font.CreateDynamicFontFromOSFont(new[] { "Cascadia Mono", "Consolas", "Courier New", "Bahnschrift" }, 14);
        }
        catch
        {
            sansFont = null;
            monoFont = null;
        }

        editorialTex = BuildEditorialGradientTexture(256, 256);
        topBarTex = BuildFlatTexture(new Color(0.945f, 0.940f, 0.922f, 0.97f));
        sheetTex = BuildFlatTexture(new Color(0.985f, 0.980f, 0.968f, 1f));

        btnNormalTex = BuildFramedButtonTexture(32, 32, new Color(0.975f, 0.970f, 0.955f, 1f), InkBlack, Color.clear);
        btnHoverTex = BuildFramedButtonTexture(32, 32, new Color(0.875f, 0.905f, 0.922f, 1f), InkBlack, NasaRed);
        btnActiveTex = BuildFramedButtonTexture(32, 32, new Color(0.790f, 0.835f, 0.860f, 1f), InkBlack, NasaRed);
        btnSelectedTex = BuildFramedButtonTexture(32, 32, InkBlack, InkBlack, NasaRed);
        btnDangerTex = BuildFramedButtonTexture(32, 32, NasaRed, InkBlack, Color.clear);

        fieldTex = BuildFramedButtonTexture(32, 32, Color.white, new Color(0.24f, 0.28f, 0.33f, 1f), Color.clear);
        tileNormalTex = BuildFramedButtonTexture(32, 32, new Color(0.970f, 0.965f, 0.950f, 0.98f), new Color(0.22f, 0.25f, 0.30f, 0.85f), Color.clear);
        tileHoverTex = BuildFramedButtonTexture(32, 32, new Color(0.910f, 0.935f, 0.948f, 1f), InkBlack, NasaRed);

        TitleGold = new GUIStyle(GUI.skin.label)
        {
            font = monoFont ?? sansFont,
            fontSize = 18,
            fontStyle = FontStyle.Bold,
            wordWrap = true
        };
        TitleGold.normal.textColor = InkBlack;

        HeaderBrass = new GUIStyle(GUI.skin.label)
        {
            font = monoFont ?? sansFont,
            fontSize = 13,
            fontStyle = FontStyle.Bold
        };
        HeaderBrass.normal.textColor = NasaRed;

        BodyCream = new GUIStyle(GUI.skin.label)
        {
            font = sansFont,
            fontSize = 16,
            wordWrap = true
        };
        BodyCream.normal.textColor = InkBlack;

        SmallCream = new GUIStyle(GUI.skin.label)
        {
            font = sansFont,
            fontSize = 14,
            wordWrap = true
        };
        SmallCream.normal.textColor = InkMuted;

        SmallCenter = new GUIStyle(SmallCream) { alignment = TextAnchor.MiddleCenter };

        PromptStyle = new GUIStyle(GUI.skin.label)
        {
            font = monoFont ?? sansFont,
            fontSize = 17,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };
        PromptStyle.normal.textColor = InkBlack;

        ToastStyle = new GUIStyle(GUI.skin.label)
        {
            font = monoFont ?? sansFont,
            fontSize = 15,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            wordWrap = true
        };
        ToastStyle.normal.textColor = new Color(0.97f, 0.96f, 0.94f, 1f);

        ButtonBronze = MakeButtonStyle(15, FontStyle.Bold, sansFont, InkBlack, InkBlack, InkBlack, btnNormalTex, btnHoverTex, btnActiveTex);
        ButtonSmall = MakeButtonStyle(13, FontStyle.Bold, monoFont ?? sansFont, InkBlack, InkBlack, InkBlack, btnNormalTex, btnHoverTex, btnActiveTex);

        Color whiteOff = new Color(0.975f, 0.970f, 0.955f, 1f);
        ButtonTabActive = MakeButtonStyle(15, FontStyle.Bold, monoFont ?? sansFont, whiteOff, Color.white, Color.white, btnSelectedTex, btnSelectedTex, btnSelectedTex);
        ButtonFilterActive = MakeButtonStyle(13, FontStyle.Bold, monoFont ?? sansFont, whiteOff, Color.white, Color.white, btnSelectedTex, btnSelectedTex, btnSelectedTex);

        Texture2D ctaNorm = BuildFramedButtonTexture(32, 32, NasaRed, InkBlack, Color.clear);
        Texture2D ctaHov = BuildFramedButtonTexture(32, 32, NasaRedDark, InkBlack, Color.clear);
        PrimaryCtaButton = MakeButtonStyle(15, FontStyle.Bold, monoFont ?? sansFont, Color.white, Color.white, Color.white, ctaNorm, ctaHov, ctaHov);
        ButtonDanger = MakeButtonStyle(14, FontStyle.Bold, monoFont ?? sansFont, Color.white, Color.white, Color.white, btnDangerTex, ctaHov, ctaHov);

        TextFieldDark = new GUIStyle(GUI.skin.textField)
        {
            font = monoFont ?? sansFont,
            fontSize = 16,
            alignment = TextAnchor.MiddleLeft,
            padding = new RectOffset(10, 10, 5, 5)
        };
        TextFieldDark.normal.background = fieldTex;
        TextFieldDark.focused.background = fieldTex;
        TextFieldDark.hover.background = fieldTex;
        TextFieldDark.normal.textColor = InkBlack;
        TextFieldDark.focused.textColor = InkBlack;
        TextFieldDark.hover.textColor = InkBlack;
        TextFieldDark.border = new RectOffset(3, 3, 3, 3);

        TextAreaDark = new GUIStyle(GUI.skin.textArea)
        {
            font = sansFont,
            fontSize = 15,
            wordWrap = true,
            padding = new RectOffset(10, 10, 8, 8)
        };
        TextAreaDark.normal.background = fieldTex;
        TextAreaDark.focused.background = fieldTex;
        TextAreaDark.hover.background = fieldTex;
        TextAreaDark.normal.textColor = InkBlack;
        TextAreaDark.focused.textColor = InkBlack;
        TextAreaDark.hover.textColor = InkBlack;
        TextAreaDark.border = new RectOffset(3, 3, 3, 3);

        TileTitle = new GUIStyle(GUI.skin.label)
        {
            font = sansFont,
            fontSize = 13,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            clipping = TextClipping.Clip,
            wordWrap = false
        };
        TileTitle.normal.textColor = InkBlack;

        TileBig = new GUIStyle(GUI.skin.label)
        {
            font = monoFont ?? sansFont,
            fontSize = 36,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };
        TileBig.normal.textColor = InkBlack;

        ParchmentTitle = new GUIStyle(GUI.skin.label)
        {
            font = monoFont ?? sansFont,
            fontSize = 22,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft,
            wordWrap = true
        };
        ParchmentTitle.normal.textColor = Color.white;

        ParchmentBody = new GUIStyle(GUI.skin.label)
        {
            font = sansFont,
            fontSize = 19,
            wordWrap = true
        };
        ParchmentBody.normal.textColor = InkBlack;

        ParchmentHint = new GUIStyle(GUI.skin.label)
        {
            font = monoFont ?? sansFont,
            fontSize = 13,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };
        ParchmentHint.normal.textColor = InkMuted;

        BrandTitle = new GUIStyle(GUI.skin.label)
        {
            font = monoFont ?? sansFont,
            fontSize = 17,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft,
            wordWrap = false
        };
        BrandTitle.normal.textColor = InkBlack;

        TopBarLabel = new GUIStyle(GUI.skin.label)
        {
            font = monoFont ?? sansFont,
            fontSize = 13,
            alignment = TextAnchor.MiddleLeft,
            wordWrap = false,
            clipping = TextClipping.Clip
        };
        TopBarLabel.normal.textColor = InkMuted;

        ErrorLabel = new GUIStyle(GUI.skin.label)
        {
            font = sansFont,
            fontSize = 14,
            fontStyle = FontStyle.Bold,
            wordWrap = true
        };
        ErrorLabel.normal.textColor = AccentWarn;

        BadgeText = new GUIStyle(GUI.skin.label)
        {
            font = monoFont ?? sansFont,
            fontSize = 12,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            wordWrap = false
        };
        BadgeText.normal.textColor = Color.white;
    }

    static GUIStyle MakeButtonStyle(int fontSize, FontStyle style, Font fnt, Color normText, Color hovText, Color actText, Texture2D norm, Texture2D hov, Texture2D act)
    {
        GUIStyle s = new GUIStyle(GUI.skin.button)
        {
            font = fnt,
            fontSize = fontSize,
            fontStyle = style,
            alignment = TextAnchor.MiddleCenter,
            padding = new RectOffset(8, 8, 4, 4)
        };
        s.normal.background = norm;
        s.hover.background = hov;
        s.active.background = act;
        s.focused.background = norm;
        s.normal.textColor = normText;
        s.hover.textColor = hovText;
        s.active.textColor = actText;
        s.focused.textColor = normText;
        s.border = new RectOffset(4, 4, 4, 4);
        return s;
    }

    // ---------- рисование панелей в стиле NASA-Punk / Astro-Punk Editorial ----------

    public static void DrawTopBarBackground(Rect r)
    {
        EnsureInitialized();
        Texture2D white = Texture2D.whiteTexture;

        // Мягкая тень под шапкой
        GUI.color = new Color(0f, 0f, 0f, 0.16f);
        GUI.DrawTexture(new Rect(r.x, r.yMax, r.width, 6f), white);

        // Светлая матовая керамика
        GUI.color = Color.white;
        GUI.DrawTexture(r, topBarTex, ScaleMode.StretchToFill);

        // Фирменная сигнальная полоса NASA слева + чёткая графитовая линия снизу
        GUI.color = NasaRed;
        GUI.DrawTexture(new Rect(r.x, r.y, 5f, r.height), white);
        GUI.color = InkBlack;
        GUI.DrawTexture(new Rect(r.x, r.yMax - 2f, r.width, 2f), white);
        GUI.color = Color.white;
    }

    public static void DrawSubCard(Rect r, float alpha = 0.94f)
    {
        EnsureInitialized();
        Texture2D white = Texture2D.whiteTexture;
        GUI.color = new Color(0.905f, 0.922f, 0.930f, alpha);
        GUI.DrawTexture(r, white);
        DrawOutline(r, 1f, new Color(InkBlack.r, InkBlack.g, InkBlack.b, 0.45f * alpha));
        GUI.color = Color.white;
    }

    public static void DrawPillBadge(Rect r, string text, Color fillColor, Color textColor)
    {
        EnsureInitialized();
        Texture2D white = Texture2D.whiteTexture;
        GUI.color = fillColor;
        GUI.DrawTexture(r, white);
        DrawOutline(r, 1.5f, InkBlack);
        Color prev = BadgeText.normal.textColor;
        BadgeText.normal.textColor = textColor;
        GUI.color = Color.white;
        GUI.Label(r, text, BadgeText);
        BadgeText.normal.textColor = prev;
    }

    // Основная панель (сохраняем сигнатуру DrawWoodPanel, но рисуем стильную керамическую карточку NASA-Punk!)
    public static void DrawWoodPanel(Rect r, float alpha = 0.97f, bool cornerAccent = true)
    {
        EnsureInitialized();
        Texture2D white = Texture2D.whiteTexture;

        // Графическая «бумажная» тень со смещением
        GUI.color = new Color(0.05f, 0.06f, 0.08f, 0.24f * alpha);
        GUI.DrawTexture(new Rect(r.x + 6f, r.y + 6f, r.width, r.height), white);

        // Тёплый матовый керамический градиент (как в референсе Astro-Punk)
        GUI.color = new Color(1f, 1f, 1f, alpha);
        GUI.DrawTexture(r, editorialTex, ScaleMode.StretchToFill);

        // Чёткая графитовая рамка 2px
        DrawOutline(r, 2f, new Color(InkBlack.r, InkBlack.g, InkBlack.b, alpha));

        // Минималистичная красная техническая полоска-акцент сверху слева
        if (cornerAccent && r.width >= 80f)
        {
            GUI.color = new Color(NasaRed.r, NasaRed.g, NasaRed.b, alpha);
            GUI.DrawTexture(new Rect(r.x + 2f, r.y + 2f, Mathf.Min(56f, r.width * 0.22f), 4f), white);
        }

        GUI.color = Color.white;
    }

    // Полноразмерный светлый фон с редакционным градиентом и тонкой рамкой (для экрана загрузки)
    public static void DrawEditorialBackdrop(Rect r, float alpha)
    {
        EnsureInitialized();
        GUI.color = new Color(1f, 1f, 1f, alpha);
        GUI.DrawTexture(r, editorialTex, ScaleMode.StretchToFill);

        Rect insetFrame = Inset(r, 18f);
        DrawOutline(insetFrame, 2f, new Color(InkBlack.r, InkBlack.g, InkBlack.b, alpha));
        GUI.color = Color.white;
    }

    // Окно чтения описания (выставочная табличка в стиле NASA / Swiss Editorial)
    public static Rect DrawParchmentDialog(Rect panel, string title, out Rect footerRect)
    {
        EnsureInitialized();
        Texture2D white = Texture2D.whiteTexture;

        DrawWoodPanel(panel, 0.99f, false);

        // Контрастная тёмная шапка-плашка заголовка с красной полоской слева
        float headerH = 52f;
        Rect headerBar = new Rect(panel.x + 2f, panel.y + 2f, panel.width - 4f, headerH);
        GUI.color = InkBlack;
        GUI.DrawTexture(headerBar, white);
        GUI.color = NasaRed;
        GUI.DrawTexture(new Rect(headerBar.x, headerBar.y, 7f, headerBar.height), white);
        GUI.color = Color.white;
        GUI.Label(new Rect(headerBar.x + 22f, headerBar.y, headerBar.width - 34f, headerBar.height), title.ToUpperInvariant(), ParchmentTitle);

        // Чистый светлый лист для текста
        float footerH = 38f;
        Rect sheet = new Rect(panel.x + 20f, headerBar.yMax + 14f, panel.width - 40f, panel.height - headerH - footerH - 36f);
        GUI.color = Color.white;
        GUI.DrawTexture(sheet, sheetTex, ScaleMode.StretchToFill);
        DrawOutline(sheet, 1f, new Color(InkBlack.r, InkBlack.g, InkBlack.b, 0.25f));

        footerRect = new Rect(panel.x + 22f, sheet.yMax + 6f, panel.width - 44f, footerH - 6f);
        GUI.color = Color.white;

        return Inset(sheet, 18f);
    }

    public static void DrawPromptPill(Rect r, string text)
    {
        EnsureInitialized();
        DrawWoodPanel(r, 0.96f, false);
        GUI.color = NasaRed;
        GUI.DrawTexture(new Rect(r.x + 2f, r.y + 2f, 5f, r.height - 4f), Texture2D.whiteTexture);
        GUI.color = Color.white;
        GUI.Label(new Rect(r.x + 12f, r.y, r.width - 18f, r.height), text, PromptStyle);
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
        float h = Mathf.Max(38f, ToastStyle.CalcHeight(content, w - 36f) + 16f);
        Rect r = new Rect((screenW - w) * 0.5f, centerY - h * 0.5f, w, h);

        // Контрастная графитовая плашка с красной полоской — отлично читается на любом фоне
        GUI.color = new Color(0f, 0f, 0f, 0.22f);
        GUI.DrawTexture(new Rect(r.x + 4f, r.y + 4f, r.width, r.height), white);
        GUI.color = new Color(InkBlack.r, InkBlack.g, InkBlack.b, 0.96f);
        GUI.DrawTexture(r, white);
        GUI.color = NasaRed;
        GUI.DrawTexture(new Rect(r.x, r.y, 5f, r.height), white);
        GUI.color = Color.white;
        GUI.Label(new Rect(r.x + 16f, r.y + 4f, r.width - 28f, r.height - 8f), text, ToastStyle);
    }

    public static void DrawTileBackground(Rect r, bool hover, bool enabled)
    {
        EnsureInitialized();
        GUI.color = enabled ? Color.white : new Color(0.85f, 0.85f, 0.85f, 0.72f);
        GUI.DrawTexture(r, hover ? tileHoverTex : tileNormalTex, ScaleMode.StretchToFill);
        if (hover)
        {
            DrawOutline(r, 2f, InkBlack);
            GUI.color = NasaRed;
            GUI.DrawTexture(new Rect(r.x + 2f, r.y + 2f, r.width - 4f, 3f), Texture2D.whiteTexture);
        }
        GUI.color = Color.white;
    }

    public static void DrawDivider(Rect r)
    {
        Texture2D white = Texture2D.whiteTexture;
        GUI.color = new Color(InkBlack.r, InkBlack.g, InkBlack.b, 0.22f);
        GUI.DrawTexture(new Rect(r.x, r.y, r.width, 1f), white);
        GUI.color = NasaRed;
        GUI.DrawTexture(new Rect(r.x, r.y, Mathf.Min(36f, r.width * 0.12f), 2f), white);
        GUI.color = Color.white;
    }

    public static void DrawScrollbar(Rect track, float scroll, float maxScroll, float viewHeight, float contentHeight)
    {
        Texture2D white = Texture2D.whiteTexture;
        GUI.color = new Color(0.82f, 0.85f, 0.87f, 0.85f);
        GUI.DrawTexture(track, white);
        DrawOutline(track, 1f, new Color(InkBlack.r, InkBlack.g, InkBlack.b, 0.35f));

        float thumbH = Mathf.Max(30f, track.height * (viewHeight / Mathf.Max(contentHeight, 1f)));
        float thumbY = track.y + (track.height - thumbH) * Mathf.Clamp01(scroll / Mathf.Max(maxScroll, 0.001f));
        Rect thumb = new Rect(track.x + 1f, thumbY, track.width - 2f, thumbH);
        GUI.color = InkBlack;
        GUI.DrawTexture(thumb, white);
        GUI.color = NasaRed;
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

    // Тёплая матовая бумага с редакционным диагональным абрикосово-керамическим свечением и лёгким пленочным зерном
    static Texture2D BuildEditorialGradientTexture(int w, int h)
    {
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        Color[] px = new Color[w * h];

        Color topLeft = new Color(0.955f, 0.958f, 0.952f, 1f);     // прохладный матовый алебастр
        Color midTone = new Color(0.960f, 0.935f, 0.895f, 1f);     // тёплый бумажный кремовый
        Color botRight = new Color(0.965f, 0.830f, 0.745f, 1f);    // мягкий персиково-абрикосовый (как в Astro-Punk референсе!)

        for (int y = 0; y < h; y++)
        {
            float v = 1f - (float)y / (h - 1); // 0 = top, 1 = bottom
            for (int x = 0; x < w; x++)
            {
                float u = (float)x / (w - 1);  // 0 = left, 1 = right
                float diag = Mathf.Clamp01(u * 0.58f + v * 0.62f - 0.12f);
                Color col = diag < 0.55f
                    ? Color.Lerp(topLeft, midTone, diag / 0.55f)
                    : Color.Lerp(midTone, botRight, (diag - 0.55f) / 0.45f);

                // Деликатное плёночное зерно (детерминированный хэш)
                uint hash = (uint)(x * 374761393 + y * 668265263);
                hash = (hash ^ (hash >> 13)) * 1274126177u;
                float grain = (((hash & 255u) / 255f) - 0.5f) * 0.022f;

                col.r = Mathf.Clamp01(col.r + grain);
                col.g = Mathf.Clamp01(col.g + grain);
                col.b = Mathf.Clamp01(col.b + grain);
                px[y * w + x] = col;
            }
        }
        tex.SetPixels(px);
        tex.Apply();
        return tex;
    }

    static Texture2D BuildFramedButtonTexture(int w, int h, Color fill, Color border, Color leftBar)
    {
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Point;
        Color[] px = new Color[w * h];
        bool hasBar = leftBar.a > 0.01f;

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                bool isBorder = (x == 0 || x == w - 1 || y == 0 || y == h - 1);
                Color c = fill;
                if (isBorder) c = border;
                else if (hasBar && x <= 3) c = leftBar;
                px[y * w + x] = c;
            }
        }
        tex.SetPixels(px);
        tex.Apply();
        return tex;
    }
}
