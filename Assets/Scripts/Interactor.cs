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
    private bool relockCursorAfterClose; // true = закрыли по E (продолжаем ходить), false = закрыли по Esc (отпускаем курсор)
    private readonly Dictionary<string, string> textCache = new Dictionary<string, string>();

    private GUIStyle promptStyle, titleStyle, textStyle, toastStyle, hintStyle;

    void Start()
    {
        cam = Camera.main.transform;
        loader = FindObjectOfType<RoomLoader>();
        movement = GetComponent<FirstPersonController>();
        if (loader == null) Debug.LogError("Interactor: в сцене нет объекта с RoomLoader");
    }

    void Update()
    {
        // Управление возвращаем не в тот же кадр, когда закрыли панель
        if (enableMovementAtFrame != 0 && Time.frameCount >= enableMovementAtFrame)
        {
            enableMovementAtFrame = 0;
            if (relockCursorAfterClose)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
            else
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            if (movement != null) movement.enabled = true;
        }

        // Режим чтения: игрок заморожен, панель не закрывается, если отвести взгляд
        if (opened != null)
        {
            float keys = (Input.GetKey(KeyCode.DownArrow) ? 1f : 0f) - (Input.GetKey(KeyCode.UpArrow) ? 1f : 0f);
            scroll -= Input.mouseScrollDelta.y * 70f;
            scroll += keys * 500f * Time.unscaledDeltaTime;
            scroll = Mathf.Clamp(scroll, 0f, maxScroll);

            if (Input.GetKeyDown(KeyCode.E)) CloseInfo(true);
            else if (Input.GetKeyDown(KeyCode.Escape)) CloseInfo(false);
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

    void CloseInfo(bool relockCursor)
    {
        opened = null;
        relockCursorAfterClose = relockCursor;
        if (!relockCursor)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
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

    void EnsureStyles()
    {
        if (promptStyle != null) return;

        promptStyle = new GUIStyle(GUI.skin.label) { fontSize = 22, alignment = TextAnchor.MiddleCenter };
        promptStyle.normal.textColor = Color.white;

        hintStyle = new GUIStyle(promptStyle) { fontSize = 18 };
        hintStyle.normal.textColor = new Color(0.7f, 0.7f, 0.7f);

        toastStyle = new GUIStyle(promptStyle) { fontSize = 20 };
        toastStyle.normal.textColor = new Color(1f, 0.8f, 0.5f);

        titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 28, fontStyle = FontStyle.Bold, wordWrap = true };
        titleStyle.normal.textColor = Color.white;

        textStyle = new GUIStyle(GUI.skin.label) { fontSize = 22, wordWrap = true };
        textStyle.normal.textColor = new Color(0.92f, 0.92f, 0.92f);
    }

    static string Verb(ObjectData d)
    {
        if (d.type == "portal") return "E — войти: ";
        if (d.type == "info") return "E — читать: ";
        return "E — осмотреть: ";
    }

    void OnGUI()
    {
        EnsureStyles();
        float w = Screen.width, h = Screen.height;
        Texture2D white = Texture2D.whiteTexture;

        // Точка-прицел в центре (пока читаем или открыт курсор/окна, не нужна)
        if (opened == null && Cursor.lockState == CursorLockMode.Locked && !Cursor.visible)
        {
            GUI.color = new Color(1f, 1f, 1f, 0.8f);
            GUI.DrawTexture(new Rect(w / 2f - 2f, h / 2f - 2f, 4f, 4f), white);
        }

        // Подсказка «E - ...»
        if (looked != null && opened == null && !busy)
        {
            ObjectData d = looked.data;
            string name = !string.IsNullOrEmpty(d.label) ? d.label : (d.type == "portal" ? d.target : d.id);
            string text = Verb(d) + name;

            GUI.color = new Color(0f, 0f, 0f, 0.6f);
            GUI.DrawTexture(new Rect(w / 2f - 350f, h * 0.78f, 700f, 46f), white);
            GUI.color = Color.white;
            GUI.Label(new Rect(w / 2f - 350f, h * 0.78f, 700f, 46f), text, promptStyle);
        }

        // Панель с текстом (книга на кафедре, награда)
        if (opened != null)
        {
            ObjectData d = opened.data;
            Rect panel = new Rect(w * 0.2f, h * 0.12f, w * 0.6f, h * 0.76f);

            GUI.color = new Color(0f, 0f, 0f, 0.88f);
            GUI.DrawTexture(panel, white);
            GUI.color = Color.white;

            string title = !string.IsNullOrEmpty(d.label) ? d.label : d.id;
            GUI.Label(new Rect(panel.x + 28f, panel.y + 18f, panel.width - 56f, 60f), title, titleStyle);

            // Область текста: всё, что не влезает, обрезается и листается колесом мыши
            Rect view = new Rect(panel.x + 28f, panel.y + 86f, panel.width - 70f, panel.height - 150f);
            float contentH = textStyle.CalcHeight(new GUIContent(openedText), view.width);
            maxScroll = Mathf.Max(0f, contentH - view.height);

            GUI.BeginGroup(view);
            GUI.Label(new Rect(0f, -scroll, view.width, contentH), openedText, textStyle);
            GUI.EndGroup();

            // Полоса прокрутки (только если текст длиннее окна)
            if (maxScroll > 0f)
            {
                float trackX = view.xMax + 14f;
                float thumbH = Mathf.Max(30f, view.height * view.height / contentH);
                float thumbY = view.y + (view.height - thumbH) * (scroll / maxScroll);

                GUI.color = new Color(1f, 1f, 1f, 0.15f);
                GUI.DrawTexture(new Rect(trackX, view.y, 6f, view.height), white);
                GUI.color = new Color(1f, 1f, 1f, 0.6f);
                GUI.DrawTexture(new Rect(trackX, thumbY, 6f, thumbH), white);
                GUI.color = Color.white;
            }

            string hint = maxScroll > 0f ? "E / Esc — закрыть   ·   колесо мыши — прокрутка" : "E / Esc — закрыть";
            GUI.Label(new Rect(panel.x, panel.yMax - 50f, panel.width, 40f), hint, hintStyle);
        }

        // Сообщение об ошибке перехода
        if (Time.unscaledTime < toastUntil)
            GUI.Label(new Rect(0f, h * 0.15f, w, 40f), toast, toastStyle);

        // Затемнение рисуем последним, поверх всего
        if (fade > 0.001f)
        {
            GUI.color = new Color(0f, 0f, 0f, fade);
            GUI.DrawTexture(new Rect(0f, 0f, w, h), white);
        }
        GUI.color = Color.white;
    }
}
