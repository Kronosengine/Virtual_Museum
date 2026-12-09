using UnityEngine;

// Единая визуальная тема внутриигрового интерфейса музея (панель инструментов, каталог,
// окно входа менеджера, HUD подсказок и панель чтения экспонатов).
// Выполнена в стиле проекта: тёмный полированный орех + состаренная латунь + тёплый пергамент,
// с полноценными состояниями кнопок Normal / Hover / Pressed.
public static class MuseumGUIStyle
{
    // --- Палитра музея ---
    public static readonly Color WoodDark       = new Color(0.125f, 0.071f, 0.043f, 0.96f);
    public static readonly Color WoodMid        = new Color(0.212f, 0.125f, 0.075f, 0.98f);
    public static readonly Color WoodLight      = new Color(0.298f, 0.180f, 0.106f, 1.00f);
    public static readonly Color BrassBright    = new Color(0.945f, 0.788f, 0.431f, 1.00f);
    public static readonly Color BrassMid       = new Color(0.761f, 0.588f, 0.286f, 1.00f);
    public static readonly Color BrassDark      = new Color(0.451f, 0.322f, 0.145f, 1.00f);
    public static readonly Color CreamText      = new Color(0.965f, 0.918f, 0.824f, 1.00f);
    public static readonly Color MutedText      = new Color(0.816f, 0.741f, 0.620f, 1.00f);
    public static readonly Color EspressoText   = new Color(0.145f, 0.082f, 0.043f, 1.00f);
    public static readonly Color ParchmentTop   = new Color(0.957f, 0.914f, 0.812f, 0.99f);
    public static readonly Color ParchmentBot   = new Color(0.902f, 0.835f, 0.694f, 0.99f);
    public static readonly Color WarnCoral      = new Color(0.965f, 0.561f, 0.435f, 1.00f);
    public static readonly Color EmeraldGlow    = new Color(0.329f, 0.847f, 0.514f, 1.00f);
    public static readonly Color GoldHighlight  = new Color(0.957f, 0.784f, 0.365f, 1.00f);

    // --- Кэшированные текстуры (создаются один раз) ---
    private static Texture2D panelTex;
    private static Texture2D cardTex;
    private static Texture2D parchmentTex;
    private static Texture2D pillTex;
    private static Texture2D keycapTex;

    private static Texture2D btnNormalTex, btnHoverTex, btnActiveTex;
    private static Texture2D primaryNormalTex, primaryHoverTex, primaryActiveTex;
    private static Texture2D dangerNormalTex, dangerHoverTex, dangerActiveTex;
    private static Texture2D fieldNormalTex, fieldFocusTex;
    private static Texture2D tileNormalTex, tileHoverTex, tileActiveTex;
    private static Texture2D scrollTrackTex, scrollThumbNormalTex, scrollThumbHoverTex, scrollThumbActiveTex;

    // --- Готовые стили ---
    public static GUISkin Skin { get; private set; }
    public static GUIStyle Panel { get; private set; }
    public static GUIStyle Card { get; private set; }
    public static GUIStyle Parchment { get; private set; }
    public static GUIStyle Pill { get; private set; }
    public static GUIStyle Keycap { get; private set; }

    public static GUIStyle Title { get; private set; }
    public static GUIStyle SectionHeader { get; private set; }
    public static GUIStyle Label { get; private set; }
    public static GUIStyle Small { get; private set; }
    public static GUIStyle SmallCenter { get; private set; }
    public static GUIStyle SmallRightBold { get; private set; }
    public static GUIStyle Toast { get; private set; }
    public static GUIStyle Prompt { get; private set; }
    public static GUIStyle ParchmentTitle { get; private set; }
    public static GUIStyle ParchmentText { get; private set; }
    public static GUIStyle ParchmentHint { get; private set; }
    public static GUIStyle TileTitle { get; private set; }
    public static GUIStyle TileMonogram { get; private set; }

    public static GUIStyle Button { get; private set; }
    public static GUIStyle ToolButton { get; private set; }
    public static GUIStyle PrimaryToolButton { get; private set; }
    public static GUIStyle PrimaryButton { get; private set; }
    public static GUIStyle DangerButton { get; private set; }
    public static GUIStyle Field { get; private set; }

    private static GUIStyle tileNormalStyle;
    private static GUIStyle tileHoverStyle;
    private static GUIStyle tileActiveStyle;

    public static void Ensure()
    {
        if (panelTex != null && Skin != null) return;
        BuildTextures();
        BuildStyles();
    }

    // ---------- процедурная генерация 9-slice текстур дерева и латуни ----------

    private static Texture2D MakeTex(int w, int h, Color[] pixels)
    {
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.hideFlags = HideFlags.HideAndDontSave;
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        tex.SetPixels(pixels);
        tex.Apply(false, true);
        return tex;
    }

    private static Texture2D MakeWoodPanelTex(int size, Color top, Color bot, Color borderOuter, Color borderInner, bool brassCorners, bool woodGrain)
    {
        Color[] px = new Color[size * size];
        int corner = 8;

        for (int y = 0; y < size; y++)
        {
            float v = y / (float)(size - 1);   // 0 = низ, 1 = верх в Texture2D
            Color grad = Color.Lerp(bot, top, v);

            for (int x = 0; x < size; x++)
            {
                Color c = grad;

                // Мягкая текстура древесных волокон
                if (woodGrain)
                {
                    float g1 = Mathf.Sin(y * 0.55f + Mathf.Sin(x * 0.14f) * 1.4f) * 0.018f;
                    float g2 = Mathf.Sin(x * 0.35f + y * 0.08f) * 0.008f;
                    c.r = Mathf.Clamp01(c.r + g1 + g2);
                    c.g = Mathf.Clamp01(c.g + (g1 + g2) * 0.72f);
                    c.b = Mathf.Clamp01(c.b + (g1 + g2) * 0.45f);
                }

                int dLeft = x;
                int dRight = size - 1 - x;
                int dBot = y;
                int dTop = size - 1 - y;
                int dEdge = Mathf.Min(Mathf.Min(dLeft, dRight), Mathf.Min(dBot, dTop));

                // Скругление 1 пикселя по самым углам
                bool cutCorner = (dLeft == 0 || dRight == 0) && (dTop == 0 || dBot == 0);
                if (cutCorner)
                {
                    px[y * size + x] = new Color(0f, 0f, 0f, 0f);
                    continue;
                }

                // Многослойная рамка: тёмный контур -> латунный кант -> внутренняя фаска
                if (dEdge == 0)
                {
                    c = new Color(0.06f, 0.03f, 0.015f, c.a);
                }
                else if (dEdge == 1)
                {
                    // Светлая грань сверху/слева, более тёмная снизу/справа
                    float bevel = (dTop == 1 || dLeft == 1) ? 1.12f : 0.78f;
                    c = new Color(
                        Mathf.Clamp01(borderOuter.r * bevel),
                        Mathf.Clamp01(borderOuter.g * bevel),
                        Mathf.Clamp01(borderOuter.b * bevel),
                        borderOuter.a);
                }
                else if (dEdge == 2)
                {
                    c = borderInner;
                }
                else if (dEdge == 3)
                {
                    // Тонкая внутренняя тень/блик
                    c = dTop == 3
                        ? Color.Lerp(c, new Color(1f, 0.90f, 0.65f, c.a), 0.12f)
                        : Color.Lerp(c, new Color(0f, 0f, 0f, c.a), 0.22f);
                }

                // Декоративные латунные уголки (как на спрайтах музея)
                if (brassCorners)
                {
                    bool inCornerX = dLeft < corner || dRight < corner;
                    bool inCornerY = dTop < corner || dBot < corner;
                    if (inCornerX && inCornerY && dEdge >= 2)
                    {
                        int cx = Mathf.Min(dLeft, dRight);
                        int cy = Mathf.Min(dTop, dBot);
                        if (cx + cy <= corner)
                        {
                            if ((cx == 4 && cy == 4))
                                c = BrassBright; // крошечная заклёпка
                            else if (cx + cy == corner)
                                c = BrassDark;
                            else
                                c = Color.Lerp(BrassMid, BrassBright, (dTop < corner ? 0.35f : 0.1f));
                        }
                    }
                }

                px[y * size + x] = c;
            }
        }
        return MakeTex(size, size, px);
    }

    private static Texture2D MakeButtonTex(int size, Color top, Color bot, Color rimTop, Color rimBot, bool pressed, bool innerGlow)
    {
        Color[] px = new Color[size * size];
        for (int y = 0; y < size; y++)
        {
            float v = y / (float)(size - 1);
            Color grad = Color.Lerp(bot, top, v);
            for (int x = 0; x < size; x++)
            {
                int dL = x, dR = size - 1 - x, dB = y, dT = size - 1 - y;
                int dEdge = Mathf.Min(Mathf.Min(dL, dR), Mathf.Min(dB, dT));

                if ((dL == 0 || dR == 0) && (dT == 0 || dB == 0))
                {
                    px[y * size + x] = new Color(0f, 0f, 0f, 0f);
                    continue;
                }

                Color c = grad;
                // Нежный древесный/металлический отлив
                float streak = Mathf.Sin(y * 0.7f + x * 0.08f) * 0.012f;
                c.r = Mathf.Clamp01(c.r + streak);
                c.g = Mathf.Clamp01(c.g + streak * 0.8f);
                c.b = Mathf.Clamp01(c.b + streak * 0.5f);

                if (dEdge == 0)
                {
                    c = new Color(0.08f, 0.04f, 0.02f, 0.96f);
                }
                else if (dEdge == 1)
                {
                    c = (dT == 1 || dL == 1) ? rimTop : rimBot;
                }
                else if (dEdge == 2)
                {
                    if (pressed)
                    {
                        // Вдавленная верхняя тень (ощущение нажатия)
                        c = (dT == 2 || dL == 2)
                            ? Color.Lerp(c, Color.black, 0.42f)
                            : Color.Lerp(c, rimBot, 0.25f);
                    }
                    else if (innerGlow)
                    {
                        c = Color.Lerp(c, BrassBright, 0.34f);
                    }
                    else
                    {
                        c = (dT == 2)
                            ? Color.Lerp(c, new Color(1f, 0.92f, 0.70f, 1f), 0.22f)
                            : Color.Lerp(c, Color.black, 0.22f);
                    }
                }
                else if (pressed && dT <= 4)
                {
                    c = Color.Lerp(c, Color.black, 0.25f);
                }
                else if (innerGlow && dT <= 4)
                {
                    c = Color.Lerp(c, BrassBright, 0.16f);
                }

                // Небольшие латунные точки по углам
                int cx = Mathf.Min(dL, dR);
                int cy = Mathf.Min(dT, dB);
                if (cx == 3 && cy == 3)
                    c = Color.Lerp(c, rimTop, pressed ? 0.45f : 0.85f);

                px[y * size + x] = c;
            }
        }
        return MakeTex(size, size, px);
    }

    private static Texture2D MakeSolidRoundedTex(int size, Color fill, Color border)
    {
        Color[] px = new Color[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                int dL = x, dR = size - 1 - x, dB = y, dT = size - 1 - y;
                int dEdge = Mathf.Min(Mathf.Min(dL, dR), Mathf.Min(dB, dT));
                if ((dL == 0 || dR == 0) && (dT == 0 || dB == 0))
                    px[y * size + x] = new Color(0f, 0f, 0f, 0f);
                else if (dEdge == 0)
                    px[y * size + x] = border;
                else
                    px[y * size + x] = fill;
            }
        }
        return MakeTex(size, size, px);
    }

    private static void BuildTextures()
    {
        // Главная панель: тёмный полированный орех + двойная латунная рамка + уголки
        panelTex = MakeWoodPanelTex(
            48,
            new Color(0.184f, 0.106f, 0.063f, 0.96f),
            new Color(0.114f, 0.063f, 0.035f, 0.97f),
            BrassMid,
            BrassDark,
            true,
            true);

        // Внутренняя врезная карточка (секции каталога, комнаты, подсказки)
        cardTex = MakeWoodPanelTex(
            36,
            new Color(0.125f, 0.071f, 0.043f, 0.92f),
            new Color(0.165f, 0.094f, 0.055f, 0.92f),
            new Color(0.55f, 0.40f, 0.19f, 0.85f),
            new Color(0.24f, 0.15f, 0.08f, 0.90f),
            false,
            false);

        // Пергаментный лист для чтения экспонатов и книг
        parchmentTex = MakeWoodPanelTex(
            48,
            ParchmentTop,
            ParchmentBot,
            BrassMid,
            new Color(0.56f, 0.42f, 0.22f, 0.95f),
            true,
            false);

        // Плашка подсказок / тостов / прицельного названия
        pillTex = MakeWoodPanelTex(
            32,
            new Color(0.175f, 0.102f, 0.059f, 0.94f),
            new Color(0.115f, 0.063f, 0.035f, 0.95f),
            BrassMid,
            BrassDark,
            false,
            true);

        // Клавишный бейдж [Tab], [E], [Ctrl+S]
        keycapTex = MakeButtonTex(
            24,
            new Color(0.32f, 0.20f, 0.11f, 1f),
            new Color(0.21f, 0.12f, 0.065f, 1f),
            BrassBright,
            BrassDark,
            false,
            false);

        // Обычная кнопка (орех + латунь) — Normal / Hover / Pressed
        btnNormalTex = MakeButtonTex(
            32,
            new Color(0.295f, 0.178f, 0.105f, 1f),
            new Color(0.195f, 0.112f, 0.064f, 1f),
            BrassMid,
            BrassDark,
            false,
            false);
        btnHoverTex = MakeButtonTex(
            32,
            new Color(0.415f, 0.258f, 0.145f, 1f),
            new Color(0.280f, 0.165f, 0.090f, 1f),
            BrassBright,
            BrassMid,
            false,
            true);
        btnActiveTex = MakeButtonTex(
            32,
            new Color(0.140f, 0.078f, 0.044f, 1f),
            new Color(0.190f, 0.110f, 0.062f, 1f),
            BrassDark,
            new Color(0.35f, 0.24f, 0.11f, 1f),
            true,
            false);

        // Акцентная золотая кнопка (активная вкладка, Сохранить, Войти, Создать)
        primaryNormalTex = MakeButtonTex(
            32,
            new Color(0.815f, 0.635f, 0.295f, 1f),
            new Color(0.585f, 0.425f, 0.165f, 1f),
            new Color(0.98f, 0.85f, 0.52f, 1f),
            new Color(0.42f, 0.29f, 0.10f, 1f),
            false,
            false);
        primaryHoverTex = MakeButtonTex(
            32,
            new Color(0.925f, 0.745f, 0.375f, 1f),
            new Color(0.695f, 0.515f, 0.210f, 1f),
            new Color(1.00f, 0.92f, 0.65f, 1f),
            BrassMid,
            false,
            true);
        primaryActiveTex = MakeButtonTex(
            32,
            new Color(0.495f, 0.355f, 0.130f, 1f),
            new Color(0.605f, 0.440f, 0.175f, 1f),
            new Color(0.38f, 0.26f, 0.09f, 1f),
            BrassDark,
            true,
            false);

        // Кнопка удаления (благородный бордовый + медь)
        dangerNormalTex = MakeButtonTex(
            32,
            new Color(0.460f, 0.150f, 0.125f, 1f),
            new Color(0.320f, 0.095f, 0.080f, 1f),
            new Color(0.76f, 0.40f, 0.31f, 1f),
            new Color(0.42f, 0.17f, 0.14f, 1f),
            false,
            false);
        dangerHoverTex = MakeButtonTex(
            32,
            new Color(0.610f, 0.205f, 0.165f, 1f),
            new Color(0.440f, 0.130f, 0.105f, 1f),
            new Color(0.95f, 0.56f, 0.44f, 1f),
            new Color(0.60f, 0.24f, 0.19f, 1f),
            false,
            true);
        dangerActiveTex = MakeButtonTex(
            32,
            new Color(0.260f, 0.075f, 0.065f, 1f),
            new Color(0.330f, 0.100f, 0.085f, 1f),
            new Color(0.35f, 0.13f, 0.11f, 1f),
            new Color(0.45f, 0.18f, 0.15f, 1f),
            true,
            false);

        // Пергаментные поля ввода (обычное и в фокусе)
        fieldNormalTex = MakeButtonTex(
            24,
            new Color(0.945f, 0.898f, 0.795f, 1f),
            new Color(0.910f, 0.852f, 0.735f, 1f),
            BrassDark,
            BrassMid,
            true,
            false);
        fieldFocusTex = MakeButtonTex(
            24,
            new Color(0.992f, 0.968f, 0.906f, 1f),
            new Color(0.960f, 0.920f, 0.828f, 1f),
            BrassBright,
            BrassMid,
            false,
            true);

        // Плитки каталога (Normal / Hover / Pressed)
        tileNormalTex = MakeWoodPanelTex(
            32,
            new Color(0.220f, 0.130f, 0.078f, 1f),
            new Color(0.155f, 0.088f, 0.052f, 1f),
            new Color(0.56f, 0.41f, 0.20f, 0.92f),
            BrassDark,
            false,
            true);
        tileHoverTex = MakeWoodPanelTex(
            32,
            new Color(0.345f, 0.212f, 0.122f, 1f),
            new Color(0.235f, 0.138f, 0.078f, 1f),
            BrassBright,
            BrassMid,
            true,
            true);
        tileActiveTex = MakeWoodPanelTex(
            32,
            new Color(0.130f, 0.074f, 0.043f, 1f),
            new Color(0.175f, 0.100f, 0.058f, 1f),
            BrassDark,
            new Color(0.24f, 0.15f, 0.08f, 1f),
            false,
            false);

        // Скроллбар (в тон ScrollViewStyler.cs: тёмное дерево + латунный бегунок)
        scrollTrackTex = MakeSolidRoundedTex(16, new Color(0.11f, 0.06f, 0.035f, 0.65f), new Color(0.35f, 0.24f, 0.12f, 0.6f));
        scrollThumbNormalTex = MakeSolidRoundedTex(16, new Color(0.58f, 0.44f, 0.23f, 0.95f), BrassMid);
        scrollThumbHoverTex = MakeSolidRoundedTex(16, new Color(0.78f, 0.61f, 0.31f, 1.00f), BrassBright);
        scrollThumbActiveTex = MakeSolidRoundedTex(16, new Color(0.45f, 0.33f, 0.16f, 1.00f), BrassDark);
    }

    private static GUIStyle MakeButtonStyle(Texture2D norm, Texture2D hov, Texture2D act, Color txtNorm, Color txtHov, Color txtAct, int fontSize, bool bold, RectOffset pad)
    {
        GUIStyle s = new GUIStyle(GUI.skin.button)
        {
            fontSize = fontSize,
            fontStyle = bold ? FontStyle.Bold : FontStyle.Normal,
            alignment = TextAnchor.MiddleCenter,
            wordWrap = false,
            border = new RectOffset(8, 8, 8, 8),
            padding = pad,
            margin = new RectOffset(3, 3, 3, 3)
        };
        s.normal.background = norm;
        s.normal.textColor = txtNorm;
        s.hover.background = hov;
        s.hover.textColor = txtHov;
        s.active.background = act;
        s.active.textColor = txtAct;
        s.focused.background = hov;
        s.focused.textColor = txtHov;
        return s;
    }

    private static void BuildStyles()
    {
        Panel = new GUIStyle(GUIStyle.none)
        {
            border = new RectOffset(12, 12, 12, 12),
            padding = new RectOffset(14, 14, 12, 12)
        };
        Panel.normal.background = panelTex;

        Card = new GUIStyle(GUIStyle.none)
        {
            border = new RectOffset(8, 8, 8, 8),
            padding = new RectOffset(12, 12, 10, 10)
        };
        Card.normal.background = cardTex;

        Parchment = new GUIStyle(GUIStyle.none)
        {
            border = new RectOffset(12, 12, 12, 12),
            padding = new RectOffset(24, 24, 20, 20)
        };
        Parchment.normal.background = parchmentTex;

        Pill = new GUIStyle(GUIStyle.none)
        {
            border = new RectOffset(8, 8, 8, 8),
            padding = new RectOffset(14, 14, 6, 6)
        };
        Pill.normal.background = pillTex;

        Keycap = new GUIStyle(GUI.skin.label)
        {
            fontSize = 14,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            border = new RectOffset(6, 6, 6, 6),
            padding = new RectOffset(7, 7, 2, 2)
        };
        Keycap.normal.background = keycapTex;
        Keycap.normal.textColor = BrassBright;

        Title = new GUIStyle(GUI.skin.label)
        {
            fontSize = 19,
            fontStyle = FontStyle.Bold,
            wordWrap = true
        };
        Title.normal.textColor = BrassBright;

        SectionHeader = new GUIStyle(GUI.skin.label)
        {
            fontSize = 13,
            fontStyle = FontStyle.Bold
        };
        SectionHeader.normal.textColor = BrassBright;

        Label = new GUIStyle(GUI.skin.label)
        {
            fontSize = 17,
            wordWrap = true
        };
        Label.normal.textColor = CreamText;

        Small = new GUIStyle(GUI.skin.label)
        {
            fontSize = 15,
            wordWrap = true
        };
        Small.normal.textColor = MutedText;

        SmallCenter = new GUIStyle(Small)
        {
            alignment = TextAnchor.MiddleCenter
        };

        SmallRightBold = new GUIStyle(Small)
        {
            alignment = TextAnchor.MiddleRight,
            fontStyle = FontStyle.Bold,
            wordWrap = false,
            clipping = TextClipping.Clip
        };

        Toast = new GUIStyle(GUI.skin.label)
        {
            fontSize = 18,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            wordWrap = true
        };
        Toast.normal.textColor = BrassBright;

        Prompt = new GUIStyle(GUI.skin.label)
        {
            fontSize = 20,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };
        Prompt.normal.textColor = CreamText;

        ParchmentTitle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 26,
            fontStyle = FontStyle.Bold,
            wordWrap = true
        };
        ParchmentTitle.normal.textColor = new Color(0.24f, 0.13f, 0.06f, 1f);

        ParchmentText = new GUIStyle(GUI.skin.label)
        {
            fontSize = 20,
            wordWrap = true
        };
        ParchmentText.normal.textColor = EspressoText;

        ParchmentHint = new GUIStyle(GUI.skin.label)
        {
            fontSize = 16,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };
        ParchmentHint.normal.textColor = new Color(0.45f, 0.30f, 0.14f, 1f);

        TileTitle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 14,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            clipping = TextClipping.Clip,
            wordWrap = false
        };
        TileTitle.normal.textColor = CreamText;

        TileMonogram = new GUIStyle(GUI.skin.label)
        {
            fontSize = 42,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };
        TileMonogram.normal.textColor = new Color(0.96f, 0.85f, 0.62f, 0.90f);

        tileNormalStyle = new GUIStyle(GUIStyle.none) { border = new RectOffset(8, 8, 8, 8) };
        tileNormalStyle.normal.background = tileNormalTex;

        tileHoverStyle = new GUIStyle(GUIStyle.none) { border = new RectOffset(8, 8, 8, 8) };
        tileHoverStyle.normal.background = tileHoverTex;

        tileActiveStyle = new GUIStyle(GUIStyle.none) { border = new RectOffset(8, 8, 8, 8) };
        tileActiveStyle.normal.background = tileActiveTex;

        Button = MakeButtonStyle(
            btnNormalTex, btnHoverTex, btnActiveTex,
            CreamText, new Color(1f, 0.97f, 0.88f, 1f), new Color(0.84f, 0.76f, 0.62f, 1f),
            17, true, new RectOffset(10, 10, 5, 5));

        ToolButton = MakeButtonStyle(
            btnNormalTex, btnHoverTex, btnActiveTex,
            CreamText, new Color(1f, 0.97f, 0.88f, 1f), new Color(0.84f, 0.76f, 0.62f, 1f),
            13, true, new RectOffset(6, 6, 3, 3));

        PrimaryToolButton = MakeButtonStyle(
            primaryNormalTex, primaryHoverTex, primaryActiveTex,
            EspressoText, new Color(0.09f, 0.045f, 0.02f, 1f), CreamText,
            13, true, new RectOffset(6, 6, 3, 3));

        PrimaryButton = MakeButtonStyle(
            primaryNormalTex, primaryHoverTex, primaryActiveTex,
            EspressoText, new Color(0.09f, 0.045f, 0.02f, 1f), CreamText,
            17, true, new RectOffset(10, 10, 5, 5));

        DangerButton = MakeButtonStyle(
            dangerNormalTex, dangerHoverTex, dangerActiveTex,
            new Color(0.99f, 0.92f, 0.89f, 1f), Color.white, new Color(0.85f, 0.72f, 0.68f, 1f),
            16, true, new RectOffset(10, 10, 5, 5));

        Field = new GUIStyle(GUI.skin.textField)
        {
            fontSize = 19,
            alignment = TextAnchor.MiddleLeft,
            border = new RectOffset(6, 6, 6, 6),
            padding = new RectOffset(10, 10, 6, 6)
        };
        Field.normal.background = fieldNormalTex;
        Field.normal.textColor = EspressoText;
        Field.hover.background = fieldFocusTex;
        Field.hover.textColor = EspressoText;
        Field.focused.background = fieldFocusTex;
        Field.focused.textColor = EspressoText;
        Field.active.background = fieldFocusTex;
        Field.active.textColor = EspressoText;

        // Кастомный GUISkin для красивых деревянно-латунных скроллбаров и тёмного курсора ввода
        Skin = Object.Instantiate(GUI.skin);
        Skin.hideFlags = HideFlags.HideAndDontSave;
        Skin.settings.cursorColor = EspressoText;
        Skin.settings.selectionColor = new Color(0.78f, 0.58f, 0.24f, 0.45f);

        Skin.verticalScrollbar = new GUIStyle(GUI.skin.verticalScrollbar)
        {
            fixedWidth = 12f,
            border = new RectOffset(4, 4, 4, 4)
        };
        Skin.verticalScrollbar.normal.background = scrollTrackTex;

        Skin.verticalScrollbarThumb = new GUIStyle(GUI.skin.verticalScrollbarThumb)
        {
            fixedWidth = 12f,
            border = new RectOffset(4, 4, 4, 4)
        };
        Skin.verticalScrollbarThumb.normal.background = scrollThumbNormalTex;
        Skin.verticalScrollbarThumb.hover.background = scrollThumbHoverTex;
        Skin.verticalScrollbarThumb.active.background = scrollThumbActiveTex;

        Skin.verticalScrollbarUpButton = GUIStyle.none;
        Skin.verticalScrollbarDownButton = GUIStyle.none;

        Skin.horizontalScrollbar = new GUIStyle(GUI.skin.horizontalScrollbar)
        {
            fixedHeight = 12f,
            border = new RectOffset(4, 4, 4, 4)
        };
        Skin.horizontalScrollbar.normal.background = scrollTrackTex;

        Skin.horizontalScrollbarThumb = new GUIStyle(GUI.skin.horizontalScrollbarThumb)
        {
            fixedHeight = 12f,
            border = new RectOffset(4, 4, 4, 4)
        };
        Skin.horizontalScrollbarThumb.normal.background = scrollThumbNormalTex;
        Skin.horizontalScrollbarThumb.hover.background = scrollThumbHoverTex;
        Skin.horizontalScrollbarThumb.active.background = scrollThumbActiveTex;

        Skin.horizontalScrollbarLeftButton = GUIStyle.none;
        Skin.horizontalScrollbarRightButton = GUIStyle.none;
    }

    // ---------- вспомогательные методы отрисовки ----------

    public static void DrawPanelBox(Rect r)
    {
        GUI.Box(r, GUIContent.none, Panel);
    }

    public static void DrawCardBox(Rect r)
    {
        GUI.Box(r, GUIContent.none, Card);
    }

    public static void DrawParchmentBox(Rect r)
    {
        GUI.Box(r, GUIContent.none, Parchment);
    }

    public static void DrawPillBox(Rect r)
    {
        GUI.Box(r, GUIContent.none, Pill);
    }

    public static void DrawDivider(float x, float y, float width)
    {
        Color old = GUI.color;
        GUI.color = new Color(BrassMid.r, BrassMid.g, BrassMid.b, 0.55f);
        GUI.DrawTexture(new Rect(x, y, width, 1.5f), Texture2D.whiteTexture);
        GUI.color = old;
    }

    public static void DrawLayoutDivider()
    {
        Rect r = GUILayoutUtility.GetRect(1f, 2f, GUILayout.ExpandWidth(true));
        DrawDivider(r.x, r.y, r.width);
    }

    public static void DrawTileFrame(Rect r, bool hover, bool pressed)
    {
        GUIStyle s = pressed ? tileActiveStyle : (hover ? tileHoverStyle : tileNormalStyle);
        GUI.Box(r, GUIContent.none, s);
    }

    public static void DrawToastBanner(float centerX, float y, string text, float maxWidth = 760f)
    {
        if (string.IsNullOrEmpty(text)) return;
        GUIContent gc = new GUIContent(text);
        Vector2 sz = Toast.CalcSize(gc);
        float w = Mathf.Clamp(sz.x + 44f, 240f, maxWidth);
        float h = Mathf.Max(42f, Toast.CalcHeight(gc, w - 32f) + 16f);
        Rect r = new Rect(centerX - w * 0.5f, y, w, h);
        DrawPillBox(r);
        GUI.Label(new Rect(r.x + 16f, r.y + 4f, r.width - 32f, r.height - 8f), gc, Toast);
    }
}
