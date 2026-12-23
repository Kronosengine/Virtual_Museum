using System.Collections.Generic;
using UnityEngine;

// Готовая мебель, собранная из простых кубов: стол, стул, скамья, пьедестал, стеллаж.
// Не нужны никакие модели: в JSON достаточно написать "shape": "table" (и т. д.).
// Масштаб 1 = реальный размер в метрах. Точка опоры объекта стоит на полу под его центром.
public static class ProceduralShapes
{
    private static readonly HashSet<string> Names = new HashSet<string>
    {
        "table", "chair", "bench", "pedestal", "shelf", "billiard_table", "cue_rack"
    };

    public static bool IsProcedural(string shape)
    {
        return !string.IsNullOrEmpty(shape) && Names.Contains(shape.ToLower());
    }

    private struct Part
    {
        public Vector3 pos, size;
        public Part(float px, float py, float pz, float sx, float sy, float sz)
        {
            pos = new Vector3(px, py, pz);
            size = new Vector3(sx, sy, sz);
        }
    }

    public static GameObject Build(string shape, Color color, bool attachGameplay = true)
    {
        string key = (shape ?? "").ToLower();
        if (key == "billiard_table") return BilliardModels.BuildTable(attachGameplay);
        if (key == "cue_rack") return BilliardModels.BuildCueRack(attachGameplay);

        List<Part> parts = new List<Part>();
        switch (key)
        {
            case "table":      // столешница 1.4 x 0.8, высота 0.775
                parts.Add(new Part(0f, 0.75f, 0f, 1.4f, 0.05f, 0.8f));
                foreach (float sx in new float[] { -0.64f, 0.64f })
                    foreach (float sz in new float[] { -0.34f, 0.34f })
                        parts.Add(new Part(sx, 0.36f, sz, 0.06f, 0.72f, 0.06f));
                break;

            case "chair":      // сиденье 0.45 x 0.45, спинка до 0.92
                parts.Add(new Part(0f, 0.45f, 0f, 0.45f, 0.04f, 0.45f));
                parts.Add(new Part(0f, 0.70f, -0.205f, 0.45f, 0.46f, 0.04f));
                foreach (float sx in new float[] { -0.195f, 0.195f })
                    foreach (float sz in new float[] { -0.195f, 0.195f })
                        parts.Add(new Part(sx, 0.215f, sz, 0.04f, 0.43f, 0.04f));
                break;

            case "bench":      // скамья 1.6 x 0.4, высота 0.48
                parts.Add(new Part(0f, 0.45f, 0f, 1.6f, 0.06f, 0.4f));
                foreach (float sx in new float[] { -0.7f, 0.7f })
                    parts.Add(new Part(sx, 0.21f, 0f, 0.06f, 0.42f, 0.36f));
                break;

            case "pedestal":   // пьедестал для экспоната: колонна и плита сверху, высота 1.05
                parts.Add(new Part(0f, 0.5f, 0f, 0.5f, 1.0f, 0.5f));
                parts.Add(new Part(0f, 1.025f, 0f, 0.62f, 0.05f, 0.62f));
                break;

            case "shelf":      // стеллаж 0.9 x 0.35, высота 1.8
                foreach (float sx in new float[] { -0.435f, 0.435f })
                    parts.Add(new Part(sx, 0.9f, 0f, 0.03f, 1.8f, 0.35f));
                foreach (float sy in new float[] { 0.015f, 0.5f, 0.95f, 1.4f, 1.785f })
                    parts.Add(new Part(0f, sy, 0f, 0.9f, 0.03f, 0.35f));
                parts.Add(new Part(0f, 0.9f, -0.165f, 0.9f, 1.8f, 0.02f));
                break;
        }

        GameObject root = new GameObject(shape);
        Material mat = null;
        Bounds bounds = new Bounds();
        bool first = true;

        foreach (Part p in parts)
        {
            GameObject c = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Collider old = c.GetComponent<Collider>();
            if (old != null) Object.DestroyImmediate(old);   // у деталей коллайдеров нет, один общий на всём предмете
            c.transform.SetParent(root.transform, false);
            c.transform.localPosition = p.pos;
            c.transform.localScale = p.size;

            Renderer r = c.GetComponent<Renderer>();
            if (mat == null)
            {
                mat = new Material(r.sharedMaterial);
                mat.color = color;
            }
            r.sharedMaterial = mat;

            Bounds b = new Bounds(p.pos, p.size);
            if (first) { bounds = b; first = false; }
            else bounds.Encapsulate(b);
        }

        BoxCollider col = root.AddComponent<BoxCollider>();
        col.center = bounds.center;
        col.size = bounds.size;
        return root;
    }
}
