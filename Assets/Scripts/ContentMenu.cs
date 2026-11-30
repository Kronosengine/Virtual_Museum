#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

// Меню Museum в редакторе Unity: служебные действия с локальным контентом.
// Положить в папку Assets/Editor.
public static class ContentMenu
{
    [MenuItem("Museum/Открыть папку контента")]
    static void OpenFolder()
    {
        Directory.CreateDirectory(ContentStore.Root);
        EditorUtility.RevealInFinder(ContentStore.Root);
    }

    [MenuItem("Museum/Сбросить локальный контент (вернуть заводские комнаты)")]
    static void Reset()
    {
        if (!Directory.Exists(ContentStore.Root))
        {
            EditorUtility.DisplayDialog("Museum", "Локальных правок нет, сбрасывать нечего.", "Ок");
            return;
        }

        if (EditorUtility.DisplayDialog("Museum",
                "Удалить все правки менеджера (комнаты, загруженные файлы, пароль)?\nИгра снова будет читать данные из StreamingAssets.",
                "Удалить", "Отмена"))
        {
            Directory.Delete(ContentStore.Root, true);
            Debug.Log("Локальный контент удалён: " + ContentStore.Root);
        }
    }
}
#endif
