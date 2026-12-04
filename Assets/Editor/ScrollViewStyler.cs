#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

// Оформляет выделенные Scroll View под стиль музея: убирает серый и белый фон Unity,
// настраивает раскладку списка и делает тонкую полосу прокрутки.
// Положить в папку Assets/Editor.
// Использование: выделить в Hierarchy один или несколько объектов Scroll View → меню Museum → Оформить выбранный Scroll View.
public static class ScrollViewStyler
{
    [MenuItem("Museum/Оформить выбранный Scroll View")]
    static void StyleSelected()
    {
        int count = 0;
        foreach (GameObject go in Selection.gameObjects)
        {
            ScrollRect sr = go.GetComponent<ScrollRect>();
            if (sr == null) continue;
            Apply(sr);
            count++;
        }

        if (count == 0)
            EditorUtility.DisplayDialog("Museum", "Выделите в Hierarchy объект Scroll View (с компонентом Scroll Rect).", "Ок");
        else
            Debug.Log("Оформлено списков: " + count);
    }

    static void Apply(ScrollRect sr)
    {
        Undo.RecordObject(sr, "Style Scroll View");

        // 1. Фон самого Scroll View: прозрачный, но остаётся, чтобы список листался мышкой
        Image bg = sr.GetComponent<Image>();
        if (bg != null)
        {
            Undo.RecordObject(bg, "Style Scroll View");
            bg.sprite = null;
            bg.color = new Color(1f, 1f, 1f, 0f);
            bg.raycastTarget = true;
        }

        // 2. Viewport: вместо Mask с белой картинкой ставим Rect Mask 2D
        if (sr.viewport != null)
        {
            GameObject vp = sr.viewport.gameObject;
            Mask mask = vp.GetComponent<Mask>();
            if (mask != null) Undo.DestroyObjectImmediate(mask);
            Image vpImage = vp.GetComponent<Image>();
            if (vpImage != null) Undo.DestroyObjectImmediate(vpImage);
            if (vp.GetComponent<RectMask2D>() == null) Undo.AddComponent<RectMask2D>(vp);
        }

        // 3. Content: карточки друг под другом
        if (sr.content != null)
        {
            RectTransform c = sr.content;
            Undo.RecordObject(c, "Style Scroll View");
            c.anchorMin = new Vector2(0f, 1f);
            c.anchorMax = new Vector2(1f, 1f);
            c.pivot = new Vector2(0.5f, 1f);
            c.anchoredPosition = Vector2.zero;

            VerticalLayoutGroup v = c.GetComponent<VerticalLayoutGroup>();
            if (v == null) v = Undo.AddComponent<VerticalLayoutGroup>(c.gameObject);
            Undo.RecordObject(v, "Style Scroll View");
            v.spacing = 10f;
            v.padding = new RectOffset(8, 8, 8, 8);
            v.childAlignment = TextAnchor.UpperCenter;
            v.childControlWidth = true;
            v.childControlHeight = true;
            v.childForceExpandWidth = true;
            v.childForceExpandHeight = false;

            ContentSizeFitter f = c.GetComponent<ContentSizeFitter>();
            if (f == null) f = Undo.AddComponent<ContentSizeFitter>(c.gameObject);
            Undo.RecordObject(f, "Style Scroll View");
            f.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            f.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        }

        sr.horizontal = false;
        sr.vertical = true;
        sr.movementType = ScrollRect.MovementType.Clamped;
        sr.scrollSensitivity = 25f;

        // 4. Полоса прокрутки: тонкая, в цветах дерева, прячется, если список короткий
        Scrollbar sb = sr.verticalScrollbar;
        if (sb != null)
        {
            sr.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHideAndExpandViewport;

            RectTransform r = sb.GetComponent<RectTransform>();
            Undo.RecordObject(r, "Style Scroll View");
            r.sizeDelta = new Vector2(10f, r.sizeDelta.y);

            Image track = sb.GetComponent<Image>();
            if (track != null)
            {
                Undo.RecordObject(track, "Style Scroll View");
                track.color = new Color(0.16f, 0.086f, 0.047f, 0.4f);
            }

            if (sb.handleRect != null)
            {
                Image handle = sb.handleRect.GetComponent<Image>();
                if (handle != null)
                {
                    Undo.RecordObject(handle, "Style Scroll View");
                    handle.color = new Color(0.54f, 0.416f, 0.231f, 1f);
                }
            }
        }

        EditorUtility.SetDirty(sr);
    }
}
#endif
