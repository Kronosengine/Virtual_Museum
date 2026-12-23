using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static TMPro.TMP_InputField;

public class CloseOrOpenPass : MonoBehaviour
{
    [SerializeField] private Button[] buttons;
    [SerializeField] private TMP_InputField[] textBoxes;
    [SerializeField] private Sprite openEye;
    [SerializeField] private Sprite closeEye;
    private bool[] isPressed;
    private Image[] buttonImages;
    public static CloseOrOpenPass Instance { get; private set; }
    private void Awake()
    {
        Instance = this;
    }
    private void Start()
    {
        if (buttons.Length != textBoxes.Length)
        {
            throw new System.Exception("buttons length must be equals textBoxes length");
        }
        isPressed = new bool[buttons.Length];
        buttonImages = new Image[buttons.Length];
        for (int i = 0; i < buttons.Length; i++)
        {
            int index = i;
            Button button = buttons[i];
            button.GetComponent<Image>().sprite = closeEye;
            textBoxes[index].contentType = ContentType.Password;
            buttonImages[index] = button.GetComponent<Image>();
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(() => OnButtonClick(index, button));
        }
    }
    private void OnButtonClick(int index, Button button)
    {
        isPressed[index] = !isPressed[index];
        TMP_InputField textBox = textBoxes[index];
        if (!isPressed[index])
        {
            buttonImages[index].sprite = closeEye;
            textBox.contentType = ContentType.Password;
        }
        else
        {
            buttonImages[index].sprite = openEye;
            textBox.contentType = ContentType.Standard;
        }
        textBox.ForceLabelUpdate();
    }
    public void ButtonParentClose(Button button)
    {
        try
        {
            int index = Array.IndexOf(buttons, button);
            if (index < 0 || buttonImages == null || index >= buttonImages.Length) return;
            buttonImages[index].sprite = closeEye;
            textBoxes[index].contentType = ContentType.Password;
            isPressed[index] = false;
        }
        catch (Exception ex)
        {
            Debug.Log($"Error: {ex}");
        }
    }
}
