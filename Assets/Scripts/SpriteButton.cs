using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Меняет вид кнопки: обычный, при наведении, при нажатии.
// Если спрайт для состояния не задан, кнопка просто затемняется.
// Повесить на объект кнопки (там, где компонент Image).
// У компонента Button поставьте Transition = None, чтобы он не мешал.
[RequireComponent(typeof(Image))]
public class SpriteButton : MonoBehaviour,
    IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
{
    public Sprite normal;    // можно оставить пустым: возьмётся спрайт, который уже стоит в Image
    public Sprite hover;     // можно оставить пустым: будет затемнение
    public Sprite pressed;   // можно оставить пустым: будет сильное затемнение

    [Range(0.5f, 1f)] public float hoverDarken = 0.85f;     // 1 = без затемнения
    [Range(0.4f, 1f)] public float pressedDarken = 0.7f;

    private Image image;
    private bool isOver, isDown;

    void Awake()
    {
        image = GetComponent<Image>();
        if (normal == null) normal = image.sprite;
        Refresh();
    }

    void OnDisable()
    {
        // чтобы кнопка не осталась «нажатой» после закрытия окна
        isOver = false;
        isDown = false;
        if (image != null) Refresh();
    }

    public void OnPointerEnter(PointerEventData e) { isOver = true; Refresh(); }
    public void OnPointerExit(PointerEventData e) { isOver = false; isDown = false; Refresh(); }
    public void OnPointerDown(PointerEventData e) { isDown = true; Refresh(); }
    public void OnPointerUp(PointerEventData e) { isDown = false; Refresh(); }

    void Refresh()
    {
        Sprite s = normal;
        float k = 1f;

        if (isDown)
        {
            if (pressed != null) s = pressed; else k = pressedDarken;
        }
        else if (isOver)
        {
            if (hover != null) s = hover; else k = hoverDarken;
        }

        image.sprite = s;
        image.color = new Color(k, k, k, 1f);   // Image.color умножается на спрайт, поэтому серый цвет затемняет картинку
    }
}