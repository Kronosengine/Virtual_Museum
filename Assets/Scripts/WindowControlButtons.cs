using System;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if UNITY_EDITOR
using UnityEditor;
#endif

// Оживляет 3 системные кнопки в правом верхнем углу шапки (Canvas/Panel):
// - Button_close (—): свернуть окно
// - Button_openfull (□): развернуть на весь экран / вернуть оконный режим (в Unity Editor — Maximize Game View)
// - Button_exit (✕): закрыть приложение (в Unity Editor — остановить Play Mode)
public class WindowControlButtons : MonoBehaviour
{
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
    [DllImport("user32.dll")]
    private static extern IntPtr GetActiveWindow();

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    private const int SW_MINIMIZE = 6;
#endif

    private static int savedWindowW = 1280;
    private static int savedWindowH = 720;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        if (FindObjectOfType<WindowControlButtons>() != null) return;
        Canvas canvas = FindObjectOfType<Canvas>();
        if (canvas == null) return;
        Transform panel = canvas.transform.Find("Panel");
        GameObject host = panel != null ? panel.gameObject : canvas.gameObject;
        host.AddComponent<WindowControlButtons>();
    }

    void Start()
    {
        if (!Screen.fullScreen && Screen.width >= 640 && Screen.height >= 480)
        {
            savedWindowW = Screen.width;
            savedWindowH = Screen.height;
        }

        BindButton("Button_close", OnMinimizeClick);
        BindButton("Button_openfull", OnToggleFullscreenClick);
        BindButton("Button_exit", OnExitClick);
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.F11))
            ToggleFullscreen();
    }

    void BindButton(string childName, UnityEngine.Events.UnityAction action)
    {
        Transform t = transform.Find(childName);
        if (t == null)
        {
            Canvas canvas = FindObjectOfType<Canvas>();
            if (canvas != null) t = FindDeep(canvas.transform, childName);
        }
        if (t == null)
        {
            Debug.LogWarning("[WindowControlButtons] Не найдена кнопка: " + childName);
            return;
        }

        Button btn = t.GetComponent<Button>();
        if (btn == null) btn = t.gameObject.AddComponent<Button>();
        btn.onClick.RemoveListener(action);
        btn.onClick.AddListener(action);
    }

    static Transform FindDeep(Transform parent, string name)
    {
        for (int i = 0; i < parent.childCount; i++)
        {
            Transform c = parent.GetChild(i);
            if (c.name == name) return c;
            Transform found = FindDeep(c, name);
            if (found != null) return found;
        }
        return null;
    }

    static void ClearButtonFocus()
    {
        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(null);
    }

    // — Свернуть окно
    public static void MinimizeWindow()
    {
        ClearButtonFocus();
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        IntPtr hwnd = GetActiveWindow();
        if (hwnd == IntPtr.Zero) hwnd = GetForegroundWindow();
        if (hwnd != IntPtr.Zero)
            ShowWindow(hwnd, SW_MINIMIZE);
#endif
    }

    // □ Развернуть на весь экран / оконный режим
    public static void ToggleFullscreen()
    {
        ClearButtonFocus();
#if UNITY_EDITOR
        Type gameViewType = typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView");
        if (gameViewType != null)
        {
            EditorWindow gv = EditorWindow.GetWindow(gameViewType);
            if (gv != null)
            {
                gv.maximized = !gv.maximized;
                gv.Repaint();
                return;
            }
        }
#else
        if (Screen.fullScreen || Screen.fullScreenMode != FullScreenMode.Windowed)
        {
            int w = Mathf.Clamp(savedWindowW, 960, Mathf.Max(960, Display.main.systemWidth - 80));
            int h = Mathf.Clamp(savedWindowH, 540, Mathf.Max(540, Display.main.systemHeight - 80));
            Screen.SetResolution(w, h, FullScreenMode.Windowed);
        }
        else
        {
            if (Screen.width >= 640 && Screen.height >= 480)
            {
                savedWindowW = Screen.width;
                savedWindowH = Screen.height;
            }
            Screen.SetResolution(Display.main.systemWidth, Display.main.systemHeight, FullScreenMode.FullScreenWindow);
        }
#endif
    }

    // ✕ Закрыть приложение (в Unity Editor — выйти из Play Mode)
    public static void QuitApplication()
    {
#if UNITY_EDITOR
        EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    void OnMinimizeClick() => MinimizeWindow();
    void OnToggleFullscreenClick() => ToggleFullscreen();
    void OnExitClick() => QuitApplication();
}
