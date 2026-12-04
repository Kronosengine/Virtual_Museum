using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class PasswordVisibilityToggle : MonoBehaviour
{
    [Header("Поле пароля (выбери нужное: TMP или обычный UI)")]
    [SerializeField] private TMP_InputField tmpInputField;
    [SerializeField] private InputField legacyInputField;

    [Header("Кнопка и иконки")]
    [SerializeField] private Button toggleButton;
    [SerializeField] private Image buttonIcon;      // Компонент Image на кнопке (или её дочернем объекте)
    [SerializeField] private Sprite openEyeIcon;     // Иконка открытого глаза (когда пароль скрыт звёздочками)
    [SerializeField] private Sprite closedEyeIcon;   // Иконка закрытого глаза / перечёркнутого глаза (когда пароль виден)

    [Header("Состояние при старте")]
    [SerializeField] private bool isPasswordVisible = false;

    private void Awake()
    {
        if (toggleButton != null)
            toggleButton.onClick.AddListener(ToggleVisibility);
    }

    private void Start()
    {
        ApplyState();
    }

    public void ToggleVisibility()
    {
        isPasswordVisible = !isPasswordVisible;
        ApplyState();
    }

    private void ApplyState()
    {
        // Если пароль скрыт (isPasswordVisible == false) — ставим звёздочки и иконку открытого глаза.
        // Если пароль открыт (isPasswordVisible == true) — показываем текст и иконку закрытого глаза.
        if (tmpInputField != null)
        {
            tmpInputField.contentType = isPasswordVisible
                ? TMP_InputField.ContentType.Standard
                : TMP_InputField.ContentType.Password;

            // Обязательно обновляем отображение текста в поле
            tmpInputField.ForceLabelUpdate();
        }

        if (legacyInputField != null)
        {
            legacyInputField.contentType = isPasswordVisible
                ? InputField.ContentType.Standard
                : InputField.ContentType.Password;
        }

        if (buttonIcon != null)
        {
            buttonIcon.sprite = isPasswordVisible ? closedEyeIcon : openEyeIcon;
        }
    }
}