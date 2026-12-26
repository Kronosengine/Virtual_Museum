using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

// Глобальный контроллер экранов загрузки и индикатора сети в стиле NASA-Punk Editorial:
// 1) С нулевого кадра (BeforeSceneLoad) закрывает «голое небо» стильным экраном загрузки + плавный Fade.
// 2) Показывает прогресс-бар и название комнаты при стартах и переходах между залами.
// 3) При любых фоновых запросах к серверу рисует компактный спиннер с сигнальной дугой в правом нижнем углу.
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

    private static Texture2D spinnerTex;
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

    // ---------- отслеживание фоновых запросов (спиннер в правом нижнем углу) ----------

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

    // ---------- полноэкранный Fade и экран загрузки комнат ----------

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
        if (spinnerTex == null)
            spinnerTex = BuildSpinnerTexture(96);

        if (titleStyle == null)
        {
            titleStyle = new GUIStyle(GUI.skin.label)
            {
                font = MuseumUITheme.MonoFont ?? MuseumUITheme.SansFont,
                fontSize = 26,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft,
                wordWrap = true
            };
            titleStyle.normal.textColor = MuseumUITheme.InkBlack;

            statusStyle = new GUIStyle(GUI.skin.label)
            {
                font = MuseumUITheme.MonoFont ?? MuseumUITheme.SansFont,
                fontSize = 14,
                alignment = TextAnchor.MiddleLeft,
                wordWrap = true
            };
            statusStyle.normal.textColor = MuseumUITheme.InkMuted;

            tagStyle = new GUIStyle(GUI.skin.label)
            {
                font = MuseumUITheme.MonoFont ?? MuseumUITheme.SansFont,
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft
            };
            tagStyle.normal.textColor = MuseumUITheme.NasaRed;

            miniStyle = new GUIStyle(GUI.skin.label)
            {
                font = MuseumUITheme.MonoFont ?? MuseumUITheme.SansFont,
                fontSize = 13,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft,
                clipping = TextClipping.Clip
            };
            miniStyle.normal.textColor = MuseumUITheme.InkBlack;
        }
    }

    // Чёткое геометрическое кольцо-спиннер (графит + сигнальный красный NASA)
    static Texture2D BuildSpinnerTexture(int size)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        tex.wrapMode = TextureWrapMode.Clamp;

        Color[] px = new Color[size * size];
        float half = size * 0.5f;
        float rOuter = half * 0.86f;
        float rInner = half * 0.62f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = x + 0.5f - half;
                float dy = y + 0.5f - half;
                float dist = Mathf.Sqrt(dx * dx + dy * dy);
                float edge = Mathf.Clamp01((rOuter - dist) * 1.5f) * Mathf.Clamp01((dist - rInner) * 1.5f);
                if (edge <= 0.001f)
                {
                    px[y * size + x] = Color.clear;
                    continue;
                }

                float ang = (Mathf.Atan2(dy, dx) + Mathf.PI) / (2f * Mathf.PI);
                float arcAlpha = Mathf.Pow(ang, 1.5f);
                Color col = Color.Lerp(MuseumUITheme.InkBlack, MuseumUITheme.NasaRed, Mathf.Clamp01((ang - 0.35f) * 1.6f));
                col.a = edge * arcAlpha;
                px[y * size + x] = col;
            }
        }
        tex.SetPixels(px);
        tex.Apply();
        return tex;
    }

    void DrawSpinner(Rect r, float alpha)
    {
        Matrix4x4 prevMat = GUI.matrix;
        Color prevCol = GUI.color;
        float angle = (Time.unscaledTime * 270f) % 360f;
        GUIUtility.RotateAroundPivot(angle, r.center);
        GUI.color = new Color(1f, 1f, 1f, alpha);
        GUI.DrawTexture(r, spinnerTex, ScaleMode.ScaleToFit);
        GUI.matrix = prevMat;
        GUI.color = prevCol;
    }

    void OnGUI()
    {
        EnsureAssets();
        GUI.depth = -1000;

        float w = Screen.width;
        float h = Screen.height;

        // 1. Полноэкранный Fade + редакционный экран загрузки NASA-Punk
        if (fullCoverVisible && coverAlpha > 0.004f)
        {
            Color prev = GUI.color;
            MuseumUITheme.DrawEditorialBackdrop(new Rect(0f, 0f, w, h), coverAlpha);

            float cardW = Mathf.Clamp(w * 0.44f, 400f, 600f);
            float cardH = 196f;
            Rect card = new Rect((w - cardW) * 0.5f, (h - cardH) * 0.5f, cardW, cardH);

            // Карточка по центру с чёткой рамкой и красной полоской слева
            GUI.color = new Color(0.985f, 0.980f, 0.968f, coverAlpha * 0.95f);
            GUI.DrawTexture(card, Texture2D.whiteTexture);
            MuseumUITheme.DrawOutline(card, 2f, new Color(MuseumUITheme.InkBlack.r, MuseumUITheme.InkBlack.g, MuseumUITheme.InkBlack.b, coverAlpha));
            GUI.color = new Color(MuseumUITheme.NasaRed.r, MuseumUITheme.NasaRed.g, MuseumUITheme.NasaRed.b, coverAlpha);
            GUI.DrawTexture(new Rect(card.x + 2f, card.y + 2f, 6f, card.height - 4f), Texture2D.whiteTexture);

            GUI.color = new Color(1f, 1f, 1f, coverAlpha);
            GUI.Label(new Rect(card.x + 26f, card.y + 18f, card.width - 96f, 20f), "VIRTUAL MUSEUM // ЗАГРУЗКА ЗАЛА", tagStyle);
            GUI.Label(new Rect(card.x + 26f, card.y + 42f, card.width - 96f, 42f), (coverTitle ?? "").ToUpperInvariant(), titleStyle);
            GUI.Label(new Rect(card.x + 26f, card.y + 88f, card.width - 96f, 28f), coverStatus, statusStyle);

            DrawSpinner(new Rect(card.xMax - 68f, card.y + 28f, 44f, 44f), coverAlpha);

            // Прогресс-бар (графитовая рамка + сигнальная красная заливка)
            Rect barBg = new Rect(card.x + 26f, card.y + 138f, card.width - 52f, 16f);
            GUI.color = new Color(0.865f, 0.890f, 0.902f, coverAlpha);
            GUI.DrawTexture(barBg, Texture2D.whiteTexture);
            MuseumUITheme.DrawOutline(barBg, 1.5f, new Color(MuseumUITheme.InkBlack.r, MuseumUITheme.InkBlack.g, MuseumUITheme.InkBlack.b, coverAlpha));

            float fillW = Mathf.Max(6f, (barBg.width - 4f) * Mathf.Clamp01(shownProgress));
            GUI.color = new Color(MuseumUITheme.NasaRed.r, MuseumUITheme.NasaRed.g, MuseumUITheme.NasaRed.b, coverAlpha);
            GUI.DrawTexture(new Rect(barBg.x + 2f, barBg.y + 2f, fillW, barBg.height - 4f), Texture2D.whiteTexture);

            int pct = Mathf.RoundToInt(Mathf.Clamp01(shownProgress) * 100f);
            GUI.color = new Color(1f, 1f, 1f, coverAlpha);
            GUI.Label(new Rect(card.x + 26f, barBg.yMax + 6f, card.width - 52f, 20f), $"{pct}%  //  {AppConfig.URL}", statusStyle);

            GUI.color = prev;
            return;
        }

        // 2. Компактная анимация загрузки в правом нижнем углу при фоновых запросах к серверу
        if (TryGetTopTask(out string taskLabel, out int count))
        {
            string display = count > 1 ? $"{taskLabel} ({count})" : taskLabel;
            float textW = miniStyle.CalcSize(new GUIContent(display)).x;
            float pillW = Mathf.Clamp(textW + 66f, 184f, 390f);
            float pillH = 40f;
            Rect pill = new Rect(w - pillW - 18f, h - pillH - 18f, pillW, pillH);

            MuseumUITheme.DrawWoodPanel(pill, 0.96f, false);
            GUI.color = MuseumUITheme.NasaRed;
            GUI.DrawTexture(new Rect(pill.x + 2f, pill.y + 2f, 4f, pill.height - 4f), Texture2D.whiteTexture);
            GUI.color = Color.white;
            DrawSpinner(new Rect(pill.x + 12f, pill.y + 7f, 26f, 26f), 1f);
            GUI.Label(new Rect(pill.x + 44f, pill.y + 4f, pill.width - 52f, pill.height - 8f), display, miniStyle);
        }
    }
}
