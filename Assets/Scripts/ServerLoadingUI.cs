using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

// Глобальный контроллер экранов загрузки и индикатора сети в стиле Cassette Futurism:
// 1) С нулевого кадра закрывает «голое небо» экраном кассетной деки (точечная бумага, 4-цветная полоса, LED-сегменты прогресса).
// 2) Показывает прогресс и название зала при переходах между комнатами.
// 3) В правом нижнем углу при фоновых запросах к серверу вращается мини-бобина аудиокассеты (6-зубцовая ступица).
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

    private static Texture2D reelTex;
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
        if (reelTex == null)
            reelTex = BuildCassetteReelTexture(96);

        if (titleStyle == null)
        {
            titleStyle = new GUIStyle(GUI.skin.label)
            {
                font = MuseumUITheme.DisplayFont ?? MuseumUITheme.MonoBoldFont,
                fontSize = 24,
                alignment = TextAnchor.MiddleLeft,
                wordWrap = true
            };
            titleStyle.normal.textColor = MuseumUITheme.InkBlack;

            statusStyle = new GUIStyle(GUI.skin.label)
            {
                font = MuseumUITheme.MonoBoldFont,
                fontSize = 14,
                alignment = TextAnchor.MiddleLeft,
                wordWrap = true
            };
            statusStyle.normal.textColor = MuseumUITheme.InkMuted;

            tagStyle = new GUIStyle(GUI.skin.label)
            {
                font = MuseumUITheme.MonoBoldFont,
                fontSize = 12,
                alignment = TextAnchor.MiddleLeft
            };
            tagStyle.normal.textColor = MuseumUITheme.TapeAmber;

            miniStyle = new GUIStyle(GUI.skin.label)
            {
                font = MuseumUITheme.MonoBoldFont,
                fontSize = 13,
                alignment = TextAnchor.MiddleLeft,
                clipping = TextClipping.Clip
            };
            miniStyle.normal.textColor = MuseumUITheme.InkBlack;
        }
    }

    // 6-зубцовая ступица бобины аудиокассеты (узнаваемая ретро-анимация загрузки!)
    static Texture2D BuildCassetteReelTexture(int size)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        tex.wrapMode = TextureWrapMode.Clamp;

        Color[] px = new Color[size * size];
        float half = size * 0.5f;
        float rOuter = half * 0.90f;
        float rRingIn = half * 0.68f;
        float rHubOut = half * 0.44f;
        float rHubIn = half * 0.25f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = x + 0.5f - half;
                float dy = y + 0.5f - half;
                float dist = Mathf.Sqrt(dx * dx + dy * dy);
                float ang = Mathf.Atan2(dy, dx);
                if (ang < 0f) ang += Mathf.PI * 2f;

                Color col = Color.clear;

                // Светлое серебристое кольцо катушки с сигнальным зелёным/оранжевым маркером
                if (dist <= rOuter && dist >= rRingIn)
                {
                    bool isMarker = ang < 1.15f;
                    col = isMarker ? MuseumUITheme.TapeGreen : MuseumUITheme.SonySilver;
                }
                // 3 радиальные спицы
                else if (dist < rRingIn && dist > rHubOut)
                {
                    float sector = (ang * 3f / (Mathf.PI * 2f)) % 1f;
                    if (sector < 0.20f) col = MuseumUITheme.SonySilver;
                }
                // Внутренний зубчатый венец кассетной ступицы (6 зубцов)
                else if (dist <= rHubOut && dist >= rHubIn)
                {
                    float tooth = (ang * 6f / (Mathf.PI * 2f)) % 1f;
                    if (tooth < 0.52f || dist > rHubOut - 4f)
                        col = MuseumUITheme.SonySilver;
                }

                px[y * size + x] = col;
            }
        }
        tex.SetPixels(px);
        tex.Apply();
        return tex;
    }

    void DrawCassetteReel(Rect r, float alpha, float speed = 220f)
    {
        Matrix4x4 prevMat = GUI.matrix;
        Color prevCol = GUI.color;
        float angle = (Time.unscaledTime * speed) % 360f;
        GUIUtility.RotateAroundPivot(angle, r.center);
        GUI.color = new Color(1f, 1f, 1f, alpha);
        GUI.DrawTexture(r, reelTex, ScaleMode.ScaleToFit);
        GUI.matrix = prevMat;
        GUI.color = prevCol;
    }

    void OnGUI()
    {
        EnsureAssets();
        GUI.depth = -1000;

        float w = Screen.width;
        float h = Screen.height;

        // 1. Полноэкранный Fade + кассетный экран загрузки зала
        if (fullCoverVisible && coverAlpha > 0.004f)
        {
            Color prev = GUI.color;
            MuseumUITheme.DrawEditorialBackdrop(new Rect(0f, 0f, w, h), coverAlpha);

            float cardW = Mathf.Clamp(w * 0.46f, 430f, 620f);
            float cardH = 228f;
            Rect card = new Rect((w - cardW) * 0.5f, (h - cardH) * 0.5f, cardW, cardH);

            // Карточка кассеты по центру
            MuseumUITheme.DrawWoodPanel(card, coverAlpha, false);

            // Верхняя тёмная плашка кассетной деки + вент-прорези + 4-цветная лента
            Rect hdr = new Rect(card.x + 2f, card.y + 2f, card.width - 4f, 38f);
            GUI.color = new Color(MuseumUITheme.CasingDark.r, MuseumUITheme.CasingDark.g, MuseumUITheme.CasingDark.b, coverAlpha);
            GUI.DrawTexture(hdr, Texture2D.whiteTexture);
            GUI.color = new Color(1f, 1f, 1f, coverAlpha);
            GUI.Label(new Rect(hdr.x + 16f, hdr.y, hdr.width - 100f, hdr.height), "DECK T-90  //  MUSEUM TAPE SYSTEM", tagStyle);
            MuseumUITheme.DrawHardwareVents(new Rect(hdr.xMax - 68f, hdr.y + 9f, 52f, 20f), 6, true);
            MuseumUITheme.DrawCassetteRibbon(new Rect(hdr.x, hdr.yMax, hdr.width, 3.5f), coverAlpha);

            // Заголовок и две вращающиеся бобины кассеты справа
            GUI.color = new Color(1f, 1f, 1f, coverAlpha);
            GUI.Label(new Rect(card.x + 22f, hdr.yMax + 18f, card.width - 126f, 38f), (coverTitle ?? "").ToUpperInvariant(), titleStyle);
            GUI.Label(new Rect(card.x + 22f, hdr.yMax + 58f, card.width - 126f, 26f), coverStatus, statusStyle);

            DrawCassetteReel(new Rect(card.xMax - 104f, hdr.yMax + 24f, 38f, 38f), coverAlpha, 210f);
            DrawCassetteReel(new Rect(card.xMax - 58f, hdr.yMax + 24f, 38f, 38f), coverAlpha, 210f);

            // Сегментированная LED-шкала прогресса (18 блоков: красный → оранжевый → янтарный → бирюзовый)
            Rect barBg = new Rect(card.x + 22f, card.y + 154f, card.width - 44f, 24f);
            GUI.color = new Color(MuseumUITheme.CasingDark.r, MuseumUITheme.CasingDark.g, MuseumUITheme.CasingDark.b, coverAlpha);
            GUI.DrawTexture(barBg, Texture2D.whiteTexture);

            const int segs = 18;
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
                             : (i < 10 ? MuseumUITheme.TapeAmber
                             : (i < 14 ? MuseumUITheme.TapeGreen : MuseumUITheme.TapeBlue));
                    GUI.color = new Color(sc.r, sc.g, sc.b, coverAlpha);
                }
                else
                {
                    GUI.color = new Color(0.22f, 0.24f, 0.27f, coverAlpha);
                }
                GUI.DrawTexture(sr, Texture2D.whiteTexture);
            }

            int pct = Mathf.RoundToInt(Mathf.Clamp01(shownProgress) * 100f);
            GUI.color = new Color(1f, 1f, 1f, coverAlpha);
            GUI.Label(new Rect(card.x + 22f, barBg.yMax + 8f, card.width - 44f, 22f), $"LOAD [{pct:000}%]   ·   SERVER: {AppConfig.URL}", statusStyle);

            GUI.color = prev;
            return;
        }

        // 2. Компактная вращающаяся бобина кассеты в правом нижнем углу при фоновых запросах
        if (TryGetTopTask(out string taskLabel, out int count))
        {
            string display = count > 1 ? $"{taskLabel} ({count})" : taskLabel;
            float textW = miniStyle.CalcSize(new GUIContent(display)).x;
            float pillW = Mathf.Clamp(textW + 70f, 192f, 400f);
            float pillH = 42f;
            Rect pill = new Rect(w - pillW - 18f, h - pillH - 18f, pillW, pillH);

            MuseumUITheme.DrawWoodPanel(pill, 0.97f, false);
            MuseumUITheme.DrawCassetteRibbon(new Rect(pill.x + 1.5f, pill.y + 1.5f, 4f, pill.height - 3f), 1f);
            DrawCassetteReel(new Rect(pill.x + 15f, pill.y + 8f, 26f, 26f), 1f, 260f);
            GUI.Label(new Rect(pill.x + 48f, pill.y + 4f, pill.width - 56f, pill.height - 8f), display, miniStyle);
        }
    }
}
