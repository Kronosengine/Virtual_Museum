using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;

// Взаимодействие игрока с объектами: смотришь на картину/кафедру/награду и жмёшь E.
// - portal (с target): затемнение, загрузка другой комнаты, появление
// - info / interactive: открывается панель с текстом (label и info или infoFile из JSON).
//   Пока панель открыта, игрок стоит на месте; текст листается колесом мыши (или стрелками вверх/вниз),
//   закрывается по E или Esc.
// Весь интерфейс рисуется кодом (OnGUI), настраивать Canvas не нужно.
// Повесить на объект Player.
public class Interactor : MonoBehaviour
{
    [Header("Настройки")]
    [Tooltip("Максимальное расстояние ПО ПОЛУ от игрока до объекта. Высоту не учитываем, чтобы можно было взаимодействовать с картинами под потолком.")]
    public float reach = 6f;
    public float fadeTime = 0.35f;   // длительность затемнения при переходе

    private const float MaxRayLength = 40f;   // как далеко вообще смотрит луч

    private Transform cam;
    private RoomLoader loader;
    private FirstPersonController movement;
    private RoomObject looked;       // объект, на который смотрим
    private RoomObject opened;       // объект, чью панель сейчас читаем
    private bool busy;               // идёт переход между комнатами
    private float fade;              // 0 = прозрачно, 1 = чёрный экран
    private string toast;
    private float toastUntil;

    private string openedText = "";
    private float scroll;            // на сколько пикселей прокручен текст
    private float maxScroll;         // максимум прокрутки (считается в OnGUI)
    private int enableMovementAtFrame;   // кадр, на котором вернуть управление (0 = не нужно)
    private readonly Dictionary<string, string> textCache = new Dictionary<string, string>();

    void Start()
    {
        cam = Camera.main.transform;
        loader = FindObjectOfType<RoomLoader>();
        movement = GetComponent<FirstPersonController>();
        if (loader == null) Debug.LogError("Interactor: в сцене нет объекта с RoomLoader");
    }

    void Update()
    {
        // Управление возвращаем не в тот же кадр, когда закрыли панель: иначе Esc сразу отпустит курсор
        if (enableMovementAtFrame != 0 && Time.frameCount >= enableMovementAtFrame)
        {
            enableMovementAtFrame = 0;
            if (movement != null) movement.enabled = true;
        }

        // Режим чтения: игрок заморожен, панель не закрывается, если отвести взгляд
        if (opened != null)
        {
            float keys = (Input.GetKey(KeyCode.DownArrow) ? 1f : 0f) - (Input.GetKey(KeyCode.UpArrow) ? 1f : 0f);
            scroll -= Input.mouseScrollDelta.y * 70f;
            scroll += keys * 500f * Time.unscaledDeltaTime;
            scroll = Mathf.Clamp(scroll, 0f, maxScroll);

            if (Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.Escape)) CloseInfo();
            return;
        }

        looked = null;

        if (busy || RoomEditor.Active || Cursor.lockState != CursorLockMode.Locked) return;

        // Луч из центра экрана. Берём первый объект на пути (стена или мебель перекроет картину).
        // Объект доступен, если он в пределах reach по горизонтали от игрока.
        if (Physics.Raycast(cam.position, cam.forward, out RaycastHit hit, MaxRayLength, ~0, QueryTriggerInteraction.Ignore))
        {
            Vector3 flat = hit.point - transform.position;
            flat.y = 0f;

            if (flat.magnitude <= reach)
            {
                RoomObject ro = hit.collider.GetComponentInParent<RoomObject>();
                if (ro != null && IsUsable(ro.data)) looked = ro;
            }
        }

        if (Input.GetKeyDown(KeyCode.E) && looked != null)
        {
            if (looked.data.type == "portal") UsePortal(looked.data.target);
            else OpenInfo(looked);
        }
    }

    static bool IsUsable(ObjectData d)
    {
        if (d.type == "portal") return !string.IsNullOrEmpty(d.target);
        return d.type == "interactive" || d.type == "info";
    }

    // ---------- панель с текстом ----------

    void OpenInfo(RoomObject ro)
    {
        opened = ro;
        openedText = GetInfoText(ro.data);
        scroll = 0f;
        maxScroll = 0f;
        enableMovementAtFrame = 0;
        if (movement != null) movement.enabled = false;   // пока читаем, не ходим и не вертим камерой
    }

    void CloseInfo()
    {
        opened = null;
        enableMovementAtFrame = Time.frameCount + 1;
    }

    // Текст берём из файла (infoFile) или из поля info
    string GetInfoText(ObjectData d)
    {
        if (string.IsNullOrEmpty(d.infoFile)) return d.info ?? "";

        string cached;
        if (textCache.TryGetValue(d.infoFile, out cached)) return cached;

        string text;
        try
        {
            text = ContentStore.ReadText(d.infoFile);   // файл должен быть в кодировке UTF-8
            if (text == null) throw new System.IO.FileNotFoundException(d.infoFile);
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("Не удалось прочитать текст '" + d.infoFile + "': " + e.Message);
            text = d.info ?? "Текст не найден: " + d.infoFile;
        }

        textCache[d.infoFile] = text;
        return text;
    }

    // ---------- переход ----------

    async void UsePortal(string target)
    {
        busy = true;

        await FadeTo(1f);
        bool ok = await loader.LoadRoom(target);
        if (!ok) ShowToast("Не удалось открыть комнату: " + target);
        await FadeTo(0f);

        busy = false;
    }

    async Task FadeTo(float targetValue)
    {
        float from = fade, t = 0f;
        while (t < fadeTime)
        {
            t += Time.unscaledDeltaTime;
            fade = Mathf.Lerp(from, targetValue, t / fadeTime);
            await Task.Yield();
        }
        fade = targetValue;
    }

    void ShowToast(string text)
    {
        toast = text;
        toastUntil = Time.unscaledTime + 3f;
    }

    // ---------- интерфейс ----------

    static string VerbAction(ObjectData d)
    {
        if (d.type == "portal") return "Войти: ";
        if (d.type == "info") return "Читать: ";
        return "Осмотреть: ";
    }

    void OnGUI()
    {
        MuseumGUIStyle.Ensure();
        GUISkin prevSkin = GUI.skin;
        GUI.skin = MuseumGUIStyle.Skin;
        try
        {
            DrawHUD();
        }
        finally
        {
            GUI.skin = prevSkin;
            GUI.color = Color.white;
        }
    }

    void DrawHUD()
    {
        float w = Screen.width, h = Screen.height;
        Texture2D white = Texture2D.whiteTexture;

        // Точка-прицел в центре с тёмной окантовкой (видна и на светлых, и на тёмных стенах)
        if (opened == null)
        {
            GUI.color = new Color(0.08f, 0.04f, 0.02f, 0.72f);
            GUI.DrawTexture(new Rect(w / 2f - 3f, h / 2f - 3f, 6f, 6f), white);
            GUI.color = looked != null ? MuseumGUIStyle.BrassBright : new Color(0.98f, 0.92f, 0.78f, 0.92f);
            GUI.DrawTexture(new Rect(w / 2f - 2f, h / 2f - 2f, 4f, 4f), white);
            GUI.color = Color.white;
        }

        // Подсказка «[E] Войти / Читать / Осмотреть: ...» в орехово-латунной плашке
        if (looked != null && opened == null && !busy)
        {
            ObjectData d = looked.data;
            string name = !string.IsNullOrEmpty(d.label) ? d.label : (d.type == "portal" ? d.target : d.id);
            string labelText = VerbAction(d) + name;

            GUIContent labelContent = new GUIContent(labelText);
            Vector2 txtSize = MuseumGUIStyle.Prompt.CalcSize(labelContent);
            float pillW = Mathf.Clamp(txtSize.x + 86f, 240f, Mathf.Min(760f, w - 40f));
            float pillH = 50f;
            Rect pill = new Rect(w / 2f - pillW / 2f, h * 0.78f, pillW, pillH);

            MuseumGUIStyle.DrawPillBox(pill);
            GUI.Label(new Rect(pill.x + 14f, pill.y + 10f, 34f, 30f), "E", MuseumGUIStyle.Keycap);
            GUI.Label(new Rect(pill.x + 56f, pill.y + 4f, pill.width - 70f, pill.height - 8f), labelContent, MuseumGUIStyle.Prompt);
        }

        // Панель с текстом (книга на кафедре, награда) — пергамент в деревянно-латунной раме
        if (opened != null)
        {
            GUI.color = new Color(0.05f, 0.03f, 0.015f, 0.56f);
            GUI.DrawTexture(new Rect(0f, 0f, w, h), white);
            GUI.color = Color.white;

            ObjectData d = opened.data;
            float pw = Mathf.Clamp(w * 0.62f, 520f, 980f);
            float ph = Mathf.Clamp(h * 0.78f, 420f, 820f);
            Rect frame = new Rect((w - pw) * 0.5f, (h - ph) * 0.5f, pw, ph);
            MuseumGUIStyle.DrawPanelBox(frame);

            Rect sheet = new Rect(frame.x + 16f, frame.y + 16f, frame.width - 32f, frame.height - 32f);
            MuseumGUIStyle.DrawParchmentBox(sheet);

            string title = !string.IsNullOrEmpty(d.label) ? d.label : d.id;
            float titleH = Mathf.Min(70f, MuseumGUIStyle.ParchmentTitle.CalcHeight(new GUIContent(title), sheet.width - 56f) + 6f);
            GUI.Label(new Rect(sheet.x + 28f, sheet.y + 20f, sheet.width - 56f, titleH), title, MuseumGUIStyle.ParchmentTitle);

            float divY = sheet.y + 24f + titleH;
            MuseumGUIStyle.DrawDivider(sheet.x + 28f, divY, sheet.width - 56f);

            // Область текста: всё, что не влезает, обрезается и листается колесом мыши
            float textTop = divY + 14f;
            float footerH = 44f;
            Rect view = new Rect(sheet.x + 28f, textTop, sheet.width - 72f, sheet.yMax - textTop - footerH - 8f);
            float contentH = MuseumGUIStyle.ParchmentText.CalcHeight(new GUIContent(openedText), view.width);
            maxScroll = Mathf.Max(0f, contentH - view.height);

            GUI.BeginGroup(view);
            GUI.Label(new Rect(0f, -scroll, view.width, contentH), openedText, MuseumGUIStyle.ParchmentText);
            GUI.EndGroup();

            // Латунная полоса прокрутки (только если текст длиннее окна)
            if (maxScroll > 0f)
            {
                float trackX = view.xMax + 14f;
                float thumbH = Mathf.Max(34f, view.height * view.height / contentH);
                float thumbY = view.y + (view.height - thumbH) * (scroll / maxScroll);

                GUI.color = new Color(0.32f, 0.21f, 0.10f, 0.25f);
                GUI.DrawTexture(new Rect(trackX, view.y, 7f, view.height), white);
                GUI.color = MuseumGUIStyle.BrassMid;
                GUI.DrawTexture(new Rect(trackX, thumbY, 7f, thumbH), white);
                GUI.color = Color.white;
            }

            MuseumGUIStyle.DrawDivider(sheet.x + 28f, sheet.yMax - footerH - 4f, sheet.width - 56f);
            string hint = maxScroll > 0f ? "E / Esc — закрыть   ·   колесо мыши или ↑↓ — прокрутка" : "E / Esc — закрыть";
            GUI.Label(new Rect(sheet.x + 20f, sheet.yMax - footerH, sheet.width - 40f, footerH - 4f), hint, MuseumGUIStyle.ParchmentHint);
        }

        // Сообщение об ошибке перехода
        if (Time.unscaledTime < toastUntil && !string.IsNullOrEmpty(toast))
            MuseumGUIStyle.DrawToastBanner(w * 0.5f, h * 0.14f, toast);

        // Затемнение рисуем последним, поверх всего
        if (fade > 0.001f)
        {
            GUI.color = new Color(0.04f, 0.02f, 0.01f, fade);
            GUI.DrawTexture(new Rect(0f, 0f, w, h), white);
        }
        GUI.color = Color.white;
    }
}
