using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// Утилита редактора: одним кликом привязывает спрайты *-ховер и *-прессд
// ко всем кнопкам открытой сцены (Menu: Museum -> Настроить Hover и Pressed).
public static class MuseumButtonStyler
{
    [MenuItem("Museum/Настроить Hover и Pressed на всех кнопках сцены")]
    public static void WireAllSceneButtons()
    {
        Button[] buttons = Object.FindObjectsOfType<Button>(true);
        int updatedSpriteButtons = 0;
        int updatedOverlays = 0;

        foreach (Button btn in buttons)
        {
            if (btn == null || !btn.gameObject.scene.IsValid()) continue;
            Image img = btn.GetComponent<Image>();
            if (img == null) continue;

            if (img.sprite != null)
            {
                string assetPath = AssetDatabase.GetAssetPath(img.sprite);
                if (!string.IsNullOrEmpty(assetPath))
                {
                    string dir = Path.GetDirectoryName(assetPath).Replace('\\', '/');
                    string stem = Path.GetFileNameWithoutExtension(assetPath);
                    string ext = Path.GetExtension(assetPath);

                    Sprite hoverSprite = AssetDatabase.LoadAssetAtPath<Sprite>(dir + "/" + stem + "-ховер" + ext);
                    Sprite pressedSprite = AssetDatabase.LoadAssetAtPath<Sprite>(dir + "/" + stem + "-прессд" + ext);

                    if (hoverSprite != null || pressedSprite != null)
                    {
                        SpriteButton sb = btn.GetComponent<SpriteButton>();
                        if (sb == null) sb = Undo.AddComponent<SpriteButton>(btn.gameObject);
                        Undo.RecordObject(sb, "Assign Museum Hover/Pressed Sprites");
                        sb.normal = img.sprite;
                        sb.hover = hoverSprite;
                        sb.pressed = pressedSprite;
                        EditorUtility.SetDirty(sb);

                        Undo.RecordObject(btn, "Set Button Transition None");
                        btn.transition = Selectable.Transition.None;
                        EditorUtility.SetDirty(btn);
                        updatedSpriteButtons++;
                        continue;
                    }
                }
            }

            // Прозрачные кнопки поверх панелей авторизации/админки
            if (img.color.a < 0.05f)
            {
                SpriteButton sb = btn.GetComponent<SpriteButton>();
                if (sb == null) sb = Undo.AddComponent<SpriteButton>(btn.gameObject);
                Undo.RecordObject(btn, "Set Overlay Button Transition None");
                btn.transition = Selectable.Transition.None;
                EditorUtility.SetDirty(btn);
                updatedOverlays++;
            }
        }

        EditorSceneManager.MarkAllScenesDirty();
        Debug.Log($"[MuseumButtonStyler] Готово! Спрайтовых кнопок настроено: {updatedSpriteButtons}, прозрачных кнопок на панелях: {updatedOverlays}.");
    }
}
