using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

// Глобальный контроллер экранов загрузки и индикатора сети (Light Frosted Cassette-Futurism):
// 1) С нулевого кадра закрывает «голое небо» светлым экраном Astro-Punk с тонкой 4-цветной полосой и прецизионным индикатором-волной.
// 2) Показывает прогресс и название зала при переходах между комнатами.
// 3) В правом нижнем углу при фоновых запросах к серверу плавно работает чистый минималистичный орбитальный/волновой индикатор.
public class ServerLoadingUI : MonoBehaviour
{
    private class Scope : IDisposable
    {
        private int id;
        private bool disposed;
        public Scope(int taskId) { id = taskId; }
        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            EndTask(id);
        }
    }

    private static ServerLoadingUI instance;
    private static readonly Dictionary<int, string> activeTasks = new Dictionary<int, string>();
    private static int nextTaskId = 1;
    private static readonly object taskLock = new object();

    private static bool fullCoverVisible = true;
    private static float coverAlpha = 1f;
    private static float targetCoverAlpha = 1f;
    private static string coverTitle = "ВИРТУАЛЬНЫЙ МУЗЕЙ";
    private static string coverStatus = "Подключение к серверу...";
    private static float coverProgress = 0.08f;
    private static float shownProgress = 0.08f;

    private static Texture2D arcSpinnerTex;
    private static GUIStyle titleStyle;
    private static GUIStyle statusStyle;
    private static GUIStyle tagStyle;
    private static GUIStyle miniStyle;

    public static bool IsFullCoverActive => fullCoverVisible && coverAlpha > 0.02f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Bootstrap()
    {
        EnsureInstance();
        fullCoverVisible = true;
        coverAlpha = 1f;
        targetCoverAlpha = 1f;
        coverTitle = "ВИРТУАЛЬНЫЙ МУЗЕЙ";
        coverStatus = "Подключение к серверу...";
        coverProgress = 0.08f;
        shownProgress = 0.08f;
    }

    static void EnsureInstance()
    {
        if (instance != null) return;
        GameObject go = new GameObject("ServerLoadingUI");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<ServerLoadingUI>();
    }

    public static IDisposable Track(string label = "Загрузка с сервера...")
    {
        EnsureInstance();
        int id;
        lock (taskLock)
        {
            id = nextTaskId++;
            activeTasks[id] = string.IsNullOrEmpty(label) ? "Загрузка..." : label;
        }
        return new Scope(id);
    }

    static void EndTask(int id)
    {
        lock (taskLock)
        {
            activeTasks.Remove(id);
        }
    }

    static bool TryGetTopTask(out string label, out int count)
    {
        lock (taskLock)
        {
            count = activeTasks.Count;
            if (count == 0)
            {
                label = null;
                return false;
            }
            label = "Загрузка...";
            int latest = -1;
            foreach (var kv in activeTasks)
            {
                if (kv.Key > latest)
                {
                    latest = kv.Key;
                    label = kv.Value;
                }
            }
            return true;
        }
    }

    public static void SetCoverInfo(string title, string status, float progress01)
    {
        EnsureInstance();
        if (!string.IsNullOrEmpty(title)) coverTitle = title;
        if (status != null) coverStatus = status;
        coverProgress = Mathf.Clamp01(progress01);
    }

    public static async Task FadeInCoverAsync(string title, string status, float duration = 0.28f)
    {
        EnsureInstance();
        fullCoverVisible = true;
        if (!string.IsNullOrEmpty(title)) coverTitle = title;
        coverStatus = status ?? "Загрузка зала...";
        coverProgress = 0.05f;
        shownProgress = 0.05f;
        targetCoverAlpha = 1f;

        float t = 0f;
        float start = coverAlpha;
        while (t < duration && coverAlpha < 0.999f)
        {
            t += Time.unscaledDeltaTime;
            coverAlpha = Mathf.Lerp(start, 1f, duration > 0.001f ? t / duration : 1f);
            await Task.Yield();
        }
        coverAlpha = 1f;
    }

    public static async Task FadeOutCoverAsync(float duration = 0.42f)
    {
        EnsureInstance();
        coverProgress = 1f;
        shownProgress = 1f;
        targetCoverAlpha = 0f;

        float t = 0f;
        float start = coverAlpha;
        while (t < duration && coverAlpha > 0.001f)
        {
            t += Time.unscaledDeltaTime;
            coverAlpha = Mathf.Lerp(start, 0f, duration > 0.001f ? t / duration : 1f);
            await Task.Yield();
        }
        coverAlpha = 0f;
        fullCoverVisible = false;
    }

    void Update()
    {
        shownProgress = Mathf.MoveTowards(shownProgress, coverProgress, Time.unscaledDeltaTime * 1.4f);
        if (targetCoverAlpha < 0.5f && coverAlpha > 0f)
        {
            coverAlpha = Mathf.MoveTowards(coverAlpha, 0f, Time.unscaledDeltaTime * 2.5f);
            if (coverAlpha <= 0.001f)
            {
                coverAlpha = 0f;
                fullCoverVisible = false;
            }
        }
    }

    static void EnsureAssets()
    {
        MuseumUITheme.EnsureInitialized();
        if (arcSpinnerTex == null)
            arcSpinnerTex = BuildMinimalArcRingTexture(96);

        if (titleStyle == null)
        {
            titleStyle = new GUIStyle(GUI.skin.label)
            {
                font = MuseumUITheme.DisplayFont ?? MuseumUITheme.MonoBoldFont,
                fontSize = 24,
                alignment = TextAnchor.MiddleLeft,
                wordWrap = true
            };
            MuseumUITheme.SetAllTextStates(titleStyle, MuseumUITheme.InkGraphite);

            statusStyle = new GUIStyle(GUI.skin.label)
            {
                font = MuseumUITheme.MonoBoldFont,
                fontSize = 13,
                alignment = TextAnchor.MiddleLeft,
                wordWrap = true
            };
            MuseumUITheme.SetAllTextStates(statusStyle, MuseumUITheme.SlateMuted);

            tagStyle = new GUIStyle(GUI.skin.label)
            {
                font = MuseumUITheme.MonoBoldFont,
                fontSize = 12,
                alignment = TextAnchor.MiddleLeft
            };
            MuseumUITheme.SetAllTextStates(tagStyle, MuseumUITheme.TapeRed);

            miniStyle = new GUIStyle(GUI.skin.label)
            {
                font = MuseumUITheme.MonoBoldFont,
                fontSize = 13,
                alignment = TextAnchor.MiddleLeft,
                clipping = TextClipping.Clip
            };
            MuseumUITheme.SetAllTextStates(miniStyle, MuseumUITheme.InkGraphite);
        }
    }

    // Чистое минималистичное прецизионное кольцо с плавным хвостом (в стиле Braun / Sony Hi-Fi)
    static Texture2D BuildMinimalArcRingTexture(int size)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        tex.wrapMode = TextureWrapMode.Clamp;

        Color[] px = new Color[size * size];
        float half = size * 0.5f;
        float rOuter = half * 0.88f;
        float rInner = half * 0.70f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = x + 0.5f - half;
                float dy = y + 0.5f - half;
                float dist = Mathf.Sqrt(dx * dx + dy * dy);
                float ang = Mathf.Atan2(dy, dx);
                if (ang < 0f) ang += Mathf.PI * 2f;
                float t = ang / (Mathf.PI * 2f);

                Color col = Color.clear;
                if (dist <= rOuter && dist >= rInner)
                {
                    float edge = Mathf.Clamp01(Mathf.Min(rOuter - dist, dist - rInner) * 0.8f);
                    if (t < 0.74f)
                    {
                        float tail = Mathf.Pow(t / 0.74f, 1.8f);
                        Color headCol = Color.Lerp(MuseumUITheme.TapeBlue, MuseumUITheme.TapeGreen, tail);
                        col = new Color(headCol.r, headCol.g, headCol.b, tail * edge);
                    }
                    else
                    {
                        col = new Color(MuseumUITheme.InkGraphite.r, MuseumUITheme.InkGraphite.g, MuseumUITheme.InkGraphite.b, 0.12f * edge);
                    }
                }
                px[y * size + x] = col;
            }
        }
        tex.SetPixels(px);
        tex.Apply();
        return tex;
    }

    // Прецизионный 5-канальный волновой индикатор загрузки (минимализм + кассетный футуризм, без катушек)
    static void DrawSpectrumWave(Rect r, float alpha)
    {
        Texture2D white = Texture2D.whiteTexture;
        const int bars = 5;
        float gap = 5f;
        float bw = (r.width - gap * (bars - 1)) / bars;
        Color[] cols =
        {
            MuseumUITheme.TapeRed,
            MuseumUITheme.TapeOrange,
            MuseumUITheme.TapeGreen,
            MuseumUITheme.TapeTeal,
            MuseumUITheme.TapeBlue
        };

        float t = Time.unscaledTime * 5.2f;
        for (int i = 0; i < bars; i++)
        {
            float wave = 0.24f + 0.76f * (0.5f + 0.5f * Mathf.Sin(t - i * 0.85f));
            float bh = Mathf.Max(5f, r.height * wave);
            float bx = r.x + i * (bw + gap);
            float by = r.yMax - bh;

            // Тонкий фон-трек канала
            GUI.color = new Color(MuseumUITheme.InkGraphite.r, MuseumUITheme.InkGraphite.g, MuseumUITheme.InkGraphite.b, 0.10f * alpha);
            GUI.DrawTexture(new Rect(bx, r.y, bw, r.height), white);

            // Активный столбик сигнала
            Color c = cols[i];
            GUI.color = new Color(c.r, c.g, c.b, 0.92f * alpha);
            GUI.DrawTexture(new Rect(bx, by, bw, bh), white);
        }
        GUI.color = Color.white;
    }

    void DrawArcSpinner(Rect r, float alpha)
    {
        Matrix4x4 prevMat = GUI.matrix;
        Color prevCol = GUI.color;
        float angle = (Time.unscaledTime * 290f) % 360f;
        GUIUtility.RotateAroundPivot(angle, r.center);
        GUI.color = new Color(1f, 1f, 1f, alpha);
        GUI.DrawTexture(r, arcSpinnerTex, ScaleMode.ScaleToFit);
        GUI.matrix = prevMat;
        GUI.color = prevCol;
    }

    void OnGUI()
    {
        EnsureAssets();
        GUI.depth = -1000;

        float w = Screen.width;
        float h = Screen.height;

        // 1. Полноэкранный светлый Fade + чистый экран загрузки зала
        if (fullCoverVisible && coverAlpha > 0.004f)
        {
            Color prev = GUI.color;
            MuseumUITheme.DrawEditorialBackdrop(new Rect(0f, 0f, w, h), coverAlpha);

            float cardW = Mathf.Clamp(w * 0.46f, 440f, 620f);
            float cardH = 220f;
            Rect card = new Rect((w - cardW) * 0.5f, (h - cardH) * 0.5f, cardW, cardH);

            MuseumUITheme.DrawWoodPanel(card, coverAlpha, false);

            // Светлая платиновая шапка + 4-цветная сигнальная линия
            Rect hdr = new Rect(card.x + 1f, card.y + 1f, card.width - 2f, 36f);
            GUI.color = new Color(MuseumUITheme.FrostedHeader.r, MuseumUITheme.FrostedHeader.g, MuseumUITheme.FrostedHeader.b, coverAlpha);
            GUI.DrawTexture(hdr, Texture2D.whiteTexture);
            GUI.color = new Color(1f, 1f, 1f, coverAlpha);
            GUI.Label(new Rect(hdr.x + 18f, hdr.y, hdr.width - 100f, hdr.height), "MUSEUM OS  //  СИСТЕМА ЗАГРУЗКИ", tagStyle);
            MuseumUITheme.DrawHardwareVents(new Rect(hdr.xMax - 64f, hdr.y + 9f, 48f, 18f), 6, false);
            MuseumUITheme.DrawCassetteRibbon(new Rect(hdr.x, hdr.yMax, hdr.width, 3f), coverAlpha);

            // Заголовок и чистый 5-канальный волновой индикатор справа
            GUI.color = new Color(1f, 1f, 1f, coverAlpha);
            GUI.Label(new Rect(card.x + 22f, hdr.yMax + 18f, card.width - 130f, 36f), (coverTitle ?? "").ToUpperInvariant(), titleStyle);
            GUI.Label(new Rect(card.x + 22f, hdr.yMax + 56f, card.width - 130f, 24f), coverStatus, statusStyle);

            DrawSpectrumWave(new Rect(card.xMax - 88f, hdr.yMax + 24f, 64f, 44f), coverAlpha);

            // Сегментированная шкала прогресса на светлом треке
            Rect barBg = new Rect(card.x + 22f, card.y + 148f, card.width - 44f, 22f);
            GUI.color = new Color(MuseumUITheme.InkGraphite.r, MuseumUITheme.InkGraphite.g, MuseumUITheme.InkGraphite.b, 0.08f * coverAlpha);
            GUI.DrawTexture(barBg, Texture2D.whiteTexture);
            MuseumUITheme.DrawOutline(barBg, 1f, new Color(MuseumUITheme.InkGraphite.r, MuseumUITheme.InkGraphite.g, MuseumUITheme.InkGraphite.b, 0.25f * coverAlpha));

            const int segs = 20;
            float pad = 4f;
            float gap = 3f;
            float segW = (barBg.width - pad * 2f - gap * (segs - 1)) / segs;
            int lit = Mathf.Clamp(Mathf.CeilToInt(Mathf.Clamp01(shownProgress) * segs), 1, segs);
            for (int i = 0; i < segs; i++)
            {
                Rect sr = new Rect(barBg.x + pad + i * (segW + gap), barBg.y + pad, segW, barBg.height - pad * 2f);
                if (i < lit)
                {
                    Color sc = i < 5 ? MuseumUITheme.TapeRed
                             : (i < 10 ? MuseumUITheme.TapeOrange
                             : (i < 15 ? MuseumUITheme.TapeGreen : MuseumUITheme.TapeBlue));
                    GUI.color = new Color(sc.r, sc.g, sc.b, coverAlpha);
                }
                else
                {
                    GUI.color = new Color(MuseumUITheme.InkGraphite.r, MuseumUITheme.InkGraphite.g, MuseumUITheme.InkGraphite.b, 0.12f * coverAlpha);
                }
                GUI.DrawTexture(sr, Texture2D.whiteTexture);
            }

            int pct = Mathf.RoundToInt(Mathf.Clamp01(shownProgress) * 100f);
            GUI.color = new Color(1f, 1f, 1f, coverAlpha);
            GUI.Label(new Rect(card.x + 22f, barBg.yMax + 8f, card.width - 44f, 22f), $"LOAD [{pct:000}%]   ·   SERVER: {AppConfig.URL}", statusStyle);

            GUI.color = prev;
            return;
        }

        // 2. Компактный светлый индикатор в правом нижнем углу при фоновой загрузке с сервера
        if (TryGetTopTask(out string taskLabel, out int count))
        {
            string display = count > 1 ? $"{taskLabel} ({count})" : taskLabel;
            float textW = miniStyle.CalcSize(new GUIContent(display)).x;
            float pillW = Mathf.Clamp(textW + 64f, 192f, 400f);
            float pillH = 40f;
            // Если показаны подсказки управления справа снизу, сдвигаемся чуть выше них, чтобы не пересекаться
            Rect pill = new Rect(w - pillW - 18f, h - pillH - 18f, pillW, pillH);

            MuseumUITheme.DrawWoodPanel(pill, 0.94f, false);
            MuseumUITheme.DrawCassetteRibbon(new Rect(pill.x + 1f, pill.y + 1f, 3.5f, pill.height - 2f), 1f);
            DrawArcSpinner(new Rect(pill.x + 14f, pill.y + 8f, 24f, 24f), 1f);
            GUI.Label(new Rect(pill.x + 46f, pill.y + 4f, pill.width - 54f, pill.height - 8f), display, miniStyle);
        }
    }
}
