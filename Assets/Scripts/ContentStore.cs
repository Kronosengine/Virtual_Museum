using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

// Единое место, откуда игра берёт и куда кладёт контент (комнаты, модели, картинки, тексты).
// Сейчас всё хранится локально, позже этот же класс начнёт ходить на сервер, а остальной код менять не придётся.
//
// Правило поиска файла: сначала папка контента (туда пишет менеджер), потом StreamingAssets (заводские данные).
// Поэтому изменённая комната «перекрывает» заводскую, а неизменённые читаются как раньше.
//
// Папка контента на Windows: C:\Users\<имя>\AppData\LocalLow\<Company>\<Product>\Content
// (в Unity: меню Museum -> Открыть папку контента)
public static class ContentStore
{
    public static string Root
    {
        get { return Path.Combine(Application.persistentDataPath, "Content"); }
    }

    // Полный путь к существующему файлу (rel вида "Rooms/hall.json") или null
    public static string Find(string rel)
    {
        string p = Path.Combine(Root, rel);
        if (File.Exists(p)) return p;

        p = Path.Combine(Application.streamingAssetsPath, rel);
        return File.Exists(p) ? p : null;
    }

    public static string ReadText(string rel)
    {
        if (rel.StartsWith("Rooms/") && rel.EndsWith(".json") && IsRoomDeleted(rel.Substring(6, rel.Length - 11))) return null;
        string p = Find(rel);
        return p == null ? null : File.ReadAllText(p);
    }

    // Адрес для загрузки картинок и моделей (file:///...). Если файла нет, адрес всё равно строится, и загрузка честно упадёт с ошибкой.
    public static string ToUri(string rel)
    {
        string p = Find(rel) ?? Path.Combine(Application.streamingAssetsPath, rel);
        return new Uri(p).AbsoluteUri;
    }

    public static void WriteText(string rel, string text)
    {
        string p = Path.Combine(Root, rel);
        Directory.CreateDirectory(Path.GetDirectoryName(p));
        File.WriteAllText(p, text, new System.Text.UTF8Encoding(false));
    }

    // Список всех комнат (и из папки контента, и заводских)
    public static List<RoomInfo> ListRooms()
    {
        HashSet<string> ids = new HashSet<string>();
        CollectRoomIds(Path.Combine(Root, "Rooms"), ids);
        CollectRoomIds(Path.Combine(Application.streamingAssetsPath, "Rooms"), ids);

        List<RoomInfo> result = new List<RoomInfo>();
        foreach (string id in ids)
        {
            string title = id;
            try
            {
                RoomData d = JsonUtility.FromJson<RoomData>(ReadText("Rooms/" + id + ".json"));
                if (d != null && !string.IsNullOrEmpty(d.title)) title = d.title;
            }
            catch (Exception) { }
            result.Add(new RoomInfo { id = id, title = title });
        }
        result.Sort((a, b) => string.CompareOrdinal(a.id, b.id));
        return result;
    }

    static void CollectRoomIds(string dir, HashSet<string> ids)
    {
        if (!Directory.Exists(dir)) return;
        foreach (string f in Directory.GetFiles(dir, "*.json"))
        {
            string id = Path.GetFileNameWithoutExtension(f);
            if (!IsRoomDeleted(id)) ids.Add(id);
        }
    }

    // Файлы из папки (relDir вида "Models/Items") и из контента, и из StreamingAssets, без повторов.
    // Возвращает пути вида "Models/Items/chair.glb".
    public static List<string> ListFiles(string relDir, string pattern)
    {
        HashSet<string> names = new HashSet<string>();
        foreach (string root in new string[] { Root, Application.streamingAssetsPath })
        {
            string dir = Path.Combine(root, relDir);
            if (!Directory.Exists(dir)) continue;
            foreach (string f in Directory.GetFiles(dir, pattern))
                names.Add(relDir + "/" + Path.GetFileName(f));
        }
        List<string> result = new List<string>(names);
        result.Sort(string.CompareOrdinal);
        return result;
    }

    // Удалённая комната: если файл заводской (в StreamingAssets), стереть его нельзя, поэтому ставим пометку .deleted
    static string DeletedMark(string id)
    {
        return Path.Combine(Root, "Rooms", id + ".deleted");
    }

    public static bool IsRoomDeleted(string id)
    {
        return File.Exists(DeletedMark(id));
    }

    public static void DeleteRoom(string id)
    {
        string existing = Path.Combine(Root, "Rooms", id + ".json");
        if (File.Exists(existing))
        {
            string hist = Path.Combine(Root, "_history");
            Directory.CreateDirectory(hist);
            File.Copy(existing, Path.Combine(hist, id + "." + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".deleted.json"), true);
            File.Delete(existing);
        }
        Directory.CreateDirectory(Path.Combine(Root, "Rooms"));
        File.WriteAllText(DeletedMark(id), "deleted");
    }

    // Сохраняет комнату. Прежняя версия (если была) уходит в Content/_history.
    public static void SaveRoom(string id, string json)
    {
        if (IsRoomDeleted(id)) File.Delete(DeletedMark(id));   // комната создана заново с тем же id
        string rel = "Rooms/" + id + ".json";
        string existing = Path.Combine(Root, rel);
        if (File.Exists(existing))
        {
            string hist = Path.Combine(Root, "_history");
            Directory.CreateDirectory(hist);
            string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
            File.Copy(existing, Path.Combine(hist, id + "." + stamp + ".json"), true);
        }
        WriteText(rel, json);
    }
}

public class RoomInfo
{
    public string id;
    public string title;
}
