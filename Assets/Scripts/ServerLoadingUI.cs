using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

// Глобальный контроллер экранов загрузки и индикатора сети:
// 1) С нулевого кадра (BeforeSceneLoad) закрывает «голое небо» оформленным музейным экраном загрузки + плавный Fade.
// 2) Показывает прогресс-бар и название комнаты при стартах и переходах между залами (вместо пустого чёрного экрана).
// 3) При любых фоновых запросах к серверу (сохранение, загрузка .glb/.blend/медиа) рисует вращающийся латунный спиннер в правом нижнем углу.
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

    // Полноэкранный Fade + экран загрузки зала (сразу активен с alpha=1 при старте игры!)
    private static bool fullCoverVisible = true;
    private static float coverAlpha = 1f;
    private static float targetCoverAlpha = 1f;
    private static string coverTitle = "Виртуальный Музей";
    private static string coverStatus = "Подключение к серверу...";
    private static float coverProgress = 0.08f;
    private static float shownProgress = 0.08f;

    private static Texture2D spinnerTex;
    private static GUIStyle titleStyle;
    private static GUIStyle statusStyle;
    private static GUIStyle miniStyle;

    public static bool IsFullCoverActive => fullCoverVisible && coverAlpha > 0.02f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Bootstrap()
    {
        EnsureInstance();
        fullCoverVisible = true;
        coverAlpha = 1f;
        targetCoverAlpha = 1f;
        coverTitle = "Виртуальный Музей";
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
        if (spinnerTex == null)
            spinnerTex = BuildSpinnerTexture(96);

        if (titleStyle == null)
        {
            titleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 26,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = true
            };
            titleStyle.normal.textColor = new Color(0.95f, 0.80f, 0.44f, 1f);

            statusStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 15,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = true
            };
            statusStyle.normal.textColor = new Color(0.92f, 0.87f, 0.76f, 0.95f);

            miniStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft,
                clipping = TextClipping.Clip
            };
            miniStyle.normal.textColor = new Color(0.95f, 0.89f, 0.76f, 1f);
        }
    }

    // Процедурное антично-латунное незамкнутое кольцо-спиннер (чётка при любом разрешении)
    static Texture2D BuildSpinnerTexture(int size)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        tex.wrapMode = TextureWrapMode.Clamp;

        Color[] px = new Color[size * size];
        float half = size * 0.5f;
        float rOuter = half * 0.86f;
        float rInner = half * 0.60f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = x + 0.5f - half;
                float dy = y + 0.5f - half;
                float dist = Mathf.Sqrt(dx * dx + dy * dy);
                float edge = Mathf.Clamp01((rOuter - dist) * 1.4f) * Mathf.Clamp01((dist - rInner) * 1.4f);
                if (edge <= 0.001f)
                {
                    px[y * size + x] = Color.clear;
                    continue;
                }

                // Градиент по окружности 0..1 (от яркой золотой головы к прозрачному хвосту)
                float ang = (Mathf.Atan2(dy, dx) + Mathf.PI) / (2f * Mathf.PI);
                float arcAlpha = Mathf.Pow(ang, 1.8f);
                Color col = Color.Lerp(new Color(0.68f, 0.48f, 0.18f, 1f), new Color(1.0f, 0.88f, 0.48f, 1f), ang);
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
        GUI.depth = -1000;   // всегда поверх остальных IMGUI-окон

        float w = Screen.width;
        float h = Screen.height;

        // 1. Полноэкранный Fade + музейный экран загрузки зала
        if (fullCoverVisible && coverAlpha > 0.004f)
        {
            Color prev = GUI.color;
            // Глубокий тёплый тёмно-ореховый градиентный фон вместо пустого чёрного экрана
            GUI.color = new Color(0.085f, 0.055f, 0.035f, coverAlpha);
            GUI.DrawTexture(new Rect(0f, 0f, w, h), Texture2D.whiteTexture);

            // Карточка загрузки по центру (адаптивна под любые экраны включая 21:9)
            float cardW = Mathf.Clamp(w * 0.38f, 380f, 560f);
            float cardH = 210f;
            Rect card = new Rect((w - cardW) * 0.5f, (h - cardH) * 0.5f, cardW, cardH);

            MuseumUITheme.DrawWoodPanel(card, coverAlpha * 0.96f, true);

            // Вращающийся латунный спиннер сверху по центру карточки
            DrawSpinner(new Rect(card.center.x - 24f, card.y + 18f, 48f, 48f), coverAlpha);

            GUI.color = new Color(1f, 1f, 1f, coverAlpha);
            GUI.Label(new Rect(card.x + 20f, card.y + 72f, card.width - 40f, 36f), coverTitle, titleStyle);
            GUI.Label(new Rect(card.x + 20f, card.y + 110f, card.width - 40f, 28f), coverStatus, statusStyle);

            // Прогресс-бар
            Rect barBg = new Rect(card.x + 34f, card.y + 154f, card.width - 68f, 14f);
            GUI.color = new Color(0.06f, 0.035f, 0.02f, coverAlpha * 0.92f);
            GUI.DrawTexture(barBg, Texture2D.whiteTexture);

            float fillW = Mathf.Max(8f, (barBg.width - 4f) * Mathf.Clamp01(shownProgress));
            GUI.color = new Color(0.88f, 0.70f, 0.30f, coverAlpha);
            GUI.DrawTexture(new Rect(barBg.x + 2f, barBg.y + 2f, fillW, barBg.height - 4f), Texture2D.whiteTexture);

            GUI.color = prev;
            return;
        }

        // 2. Компактная анимация загрузки в правом нижнем углу при фоновых запросах к серверу
        if (TryGetTopTask(out string taskLabel, out int count))
        {
            string display = count > 1 ? $"{taskLabel} ({count})" : taskLabel;
            float textW = miniStyle.CalcSize(new GUIContent(display)).x;
            float pillW = Mathf.Clamp(textW + 64f, 180f, 380f);
            float pillH = 42f;
            Rect pill = new Rect(w - pillW - 18f, h - pillH - 18f, pillW, pillH);

            MuseumUITheme.DrawWoodPanel(pill, 0.94f, false);
            DrawSpinner(new Rect(pill.x + 10f, pill.y + 7f, 28f, 28f), 1f);
            GUI.Label(new Rect(pill.x + 44f, pill.y + 4f, pill.width - 54f, pill.height - 8f), display, miniStyle);
        }
    }
}
