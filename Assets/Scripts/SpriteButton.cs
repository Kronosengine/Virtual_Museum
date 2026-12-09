using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Меняет вид кнопки: обычный, при наведении (Hover), при нажатии (Pressed).
// Поддерживает три режима:
//   1. Спрайтовый (normal / hover / pressed спрайты — основной режим музея).
//   2. Прозрачный оверлей (кнопки с alpha == 0 поверх фоновых панелей авторизации/админки —
//      мягкая золотистая подсветка при наведении и тёплая тень при нажатии).
//   3. Динамический спрайт (например, кнопка «глаз» пароля, чей спрайт меняет другой скрипт —
//      меняет оттенок и микромасштаб, не перетирая спрайт).
// Повесить на объект кнопки (там, где компонент Image). У Button поставьте Transition = None.
[RequireComponent(typeof(Image))]
public class SpriteButton : MonoBehaviour,
    IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
{
    [Header("Спрайты состояний")]
    public Sprite normal;    // если пусто — берётся текущий спрайт из Image
    public Sprite hover;     // спрайт при наведении (если пусто — затемнение/подсветка)
    public Sprite pressed;   // спрайт при нажатии (если пусто — затемнение)

    [Header("Запасное затемнение (если спрайт не задан)")]
    [Range(0.5f, 1f)] public float hoverDarken = 0.85f;
    [Range(0.4f, 1f)] public float pressedDarken = 0.7f;

    [Header("Тактильный отклик")]
    public bool useScaleFeedback = true;
    [Range(1f, 1.08f)] public float hoverScale = 1.022f;
    [Range(0.90f, 1f)] public float pressedScale = 0.972f;
    public float scaleSpeed = 18f;

    [Header("Прозрачные кнопки поверх панелей")]
    public Color overlayHoverColor = new Color(1f, 0.86f, 0.48f, 0.22f);
    public Color overlayPressedColor = new Color(0.10f, 0.05f, 0.02f, 0.36f);

    [HideInInspector] public bool preserveDynamicSprite;

    private Image image;
    private Selectable selectable;
    private Vector3 baseScale = Vector3.one;
    private Color baseColor = Color.white;
    private bool isTransparentOverlay;
    private bool initialized;
    private bool isOver;
    private bool isDown;
    private float targetScale = 1f;

    void Awake()
    {
        EnsureInit();
        Refresh();
    }

    void EnsureInit()
    {
        if (initialized) return;
        initialized = true;

        image = GetComponent<Image>();
        selectable = GetComponent<Selectable>();
        baseScale = transform.localScale;
        if (image != null)
        {
            baseColor = image.color;
            isTransparentOverlay = baseColor.a < 0.05f && normal == null && hover == null && pressed == null;
            if (!isTransparentOverlay && !preserveDynamicSprite && normal == null)
                normal = image.sprite;
        }
    }

    // Вызывается при автопривязке во время запуска (после Awake)
    public void InitializeRuntime(Sprite norm, Sprite hov, Sprite prs, bool dynamicSprite)
    {
        EnsureInit();
        preserveDynamicSprite = dynamicSprite;
        if (!dynamicSprite)
        {
            if (norm != null) normal = norm;
            if (hov != null) hover = hov;
            if (prs != null) pressed = prs;
            isTransparentOverlay = baseColor.a < 0.05f && normal == null && hover == null && pressed == null;
        }
        else
        {
            isTransparentOverlay = false;
        }
        Refresh();
    }

    void OnEnable()
    {
        EnsureInit();
        isOver = false;
        isDown = false;
        targetScale = 1f;
        transform.localScale = baseScale;
        Refresh();
    }

    void OnDisable()
    {
        // чтобы кнопка не осталась «нажатой» или увеличенной после закрытия окна
        isOver = false;
        isDown = false;
        targetScale = 1f;
        transform.localScale = baseScale;
        if (image != null) Refresh();
    }

    void Update()
    {
        if (!useScaleFeedback) return;
        Vector3 desired = baseScale * targetScale;
        if ((transform.localScale - desired).sqrMagnitude > 0.000001f)
        {
            float t = 1f - Mathf.Exp(-scaleSpeed * Time.unscaledDeltaTime);
            transform.localScale = Vector3.Lerp(transform.localScale, desired, t);
            if ((transform.localScale - desired).sqrMagnitude <= 0.000004f)
                transform.localScale = desired;
        }
    }

    bool IsInteractable()
    {
        return selectable == null || selectable.IsInteractable();
    }

    public void OnPointerEnter(PointerEventData e)
    {
        if (!IsInteractable()) return;
        isOver = true;
        Refresh();
    }

    public void OnPointerExit(PointerEventData e)
    {
        isOver = false;
        isDown = false;
        Refresh();
    }

    public void OnPointerDown(PointerEventData e)
    {
        if (!IsInteractable()) return;
        isDown = true;
        Refresh();
    }

    public void OnPointerUp(PointerEventData e)
    {
        isDown = false;
        Refresh();
    }

    void Refresh()
    {
        if (image == null) return;

        bool interactable = IsInteractable();
        bool activeDown = interactable && isDown;
        bool activeOver = interactable && isOver;

        targetScale = !useScaleFeedback ? 1f : (activeDown ? pressedScale : (activeOver ? hoverScale : 1f));

        // Режим 1: прозрачная кнопка поверх нарисованной на фоне панели кнопки
        if (isTransparentOverlay)
        {
            if (activeDown) image.color = overlayPressedColor;
            else if (activeOver) image.color = overlayHoverColor;
            else image.color = baseColor;
            return;
        }

        // Режим 2: кнопка с динамическим спрайтом (например, показ/скрытие пароля)
        if (preserveDynamicSprite)
        {
            if (!interactable)
                image.color = new Color(baseColor.r * 0.65f, baseColor.g * 0.65f, baseColor.b * 0.65f, baseColor.a * 0.7f);
            else if (activeDown)
                image.color = new Color(baseColor.r * 0.74f, baseColor.g * 0.68f, baseColor.b * 0.58f, baseColor.a);
            else if (activeOver)
                image.color = new Color(Mathf.Min(1f, baseColor.r * 1.06f), Mathf.Min(1f, baseColor.g * 1.02f), baseColor.b * 0.88f, baseColor.a);
            else
                image.color = baseColor;
            return;
        }

        // Режим 3: полноценная замена спрайта (Normal / Hover / Pressed)
        Sprite s = normal;
        float k = 1f;

        if (!interactable)
        {
            k = 0.6f;
        }
        else if (activeDown)
        {
            if (pressed != null) s = pressed;
            else k = pressedDarken;
        }
        else if (activeOver)
        {
            if (hover != null) s = hover;
            else k = hoverDarken;
        }

        if (s != null) image.sprite = s;
        image.color = new Color(baseColor.r * k, baseColor.g * k, baseColor.b * k, baseColor.a);
    }

    // ---------- автоподключение hover/pressed ко всем кнопкам сцены при запуске ----------

    private static bool hookedSceneEvent;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void InstallOnStartup()
    {
        if (!hookedSceneEvent)
        {
            hookedSceneEvent = true;
            SceneManager.sceneLoaded += (_, __) => EnhanceAllButtonsInLoadedScenes();
        }
        EnhanceAllButtonsInLoadedScenes();
    }

    public static void EnhanceAllButtonsInLoadedScenes()
    {
        Button[] buttons = FindObjectsOfType<Button>(true);
        foreach (Button btn in buttons)
        {
            if (btn == null || !btn.gameObject.scene.IsValid()) continue;

            SpriteButton existing = btn.GetComponent<SpriteButton>();
            if (existing != null)
            {
                if (btn.transition != Selectable.Transition.None)
                    btn.transition = Selectable.Transition.None;
                continue;
            }

            Image img = btn.GetComponent<Image>();
            if (img == null) continue;

            // Если в сцене на Button уже назначены SpriteSwap спрайты — переносим в SpriteButton
            // для плавного микромасштаба поверх смены спрайта
            if (btn.transition == Selectable.Transition.SpriteSwap &&
                (btn.spriteState.highlightedSprite != null || btn.spriteState.pressedSprite != null))
            {
                SpriteButton sb = btn.gameObject.AddComponent<SpriteButton>();
                sb.InitializeRuntime(img.sprite, btn.spriteState.highlightedSprite, btn.spriteState.pressedSprite, false);
                btn.transition = Selectable.Transition.None;
                continue;
            }

            // Прозрачные кнопки поверх панелей авторизации/админки
            if (img.color.a < 0.05f)
            {
                btn.gameObject.AddComponent<SpriteButton>();
                btn.transition = Selectable.Transition.None;
                continue;
            }

            // Остальные кнопки (включая динамические, как «глаз» пароля)
            SpriteButton dyn = btn.gameObject.AddComponent<SpriteButton>();
            dyn.InitializeRuntime(null, null, null, true);
            btn.transition = Selectable.Transition.None;
        }
    }
}
