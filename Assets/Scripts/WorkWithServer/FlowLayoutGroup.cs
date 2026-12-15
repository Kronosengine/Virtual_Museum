using UnityEngine;
using UnityEngine.UI;

public class FlowLayoutGroup : LayoutGroup
{
    public Vector2 spacing = new Vector2(8f, 8f);
    private float _totalHeight;

    public override void CalculateLayoutInputHorizontal()
    {
        base.CalculateLayoutInputHorizontal();
        SetLayoutInputForAxis(0, 0, -1, 0);
    }

    public override void CalculateLayoutInputVertical()
    {
        RunLayout(false);
        SetLayoutInputForAxis(_totalHeight, _totalHeight, -1, 1);
    }

    public override void SetLayoutHorizontal() => RunLayout(true);
    public override void SetLayoutVertical() => RunLayout(true);

    private void RunLayout(bool apply)
    {
        float maxWidth = rectTransform.rect.width - padding.horizontal;
        float x = padding.left, y = padding.top, rowH = 0f;

        foreach (var child in rectChildren)
        {
            float w = LayoutUtility.GetPreferredWidth(child);
            float h = LayoutUtility.GetPreferredHeight(child);

            if (x > padding.left && x - padding.left + w > maxWidth)
            {
                x = padding.left;
                y += rowH + spacing.y;
                rowH = 0f;
            }

            if (apply)
            {
                SetChildAlongAxis(child, 0, x, w);
                SetChildAlongAxis(child, 1, y, h);
            }

            x += w + spacing.x;
            rowH = Mathf.Max(rowH, h);
        }

        _totalHeight = y + rowH + padding.bottom;
    }
}