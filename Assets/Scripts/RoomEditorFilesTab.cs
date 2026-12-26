using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;

// Пятая часть RoomEditor: вкладка «ФАЙЛЫ» (полное управление и удаление загруженного контента на сервере).
// Позволяет просматривать, загружать и удалять с сервера:
// 1) Картинки (/media/images/...)
// 2) Видеоролики (/media/videos/...)
// 3) 3D-модели экспонатов и комнат (.glb в models/...)
// (Удаление комнат .json также доступно во вкладке «КОМНАТЫ».)
public partial class RoomEditor
{
    private string confirmDeleteFileKey;
    private bool filesBusy;
    private int filesSubFilter; // 0 = Все, 1 = Картинки, 2 = Видео, 3 = 3D-модели

    void DrawFilesTab()
    {
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Все", filesSubFilter == 0 ? MuseumUITheme.ButtonFilterActive : filterStyle, GUILayout.Height(28f)))
            Defer(() => { filesSubFilter = 0; confirmDeleteFileKey = null; });
        if (GUILayout.Button("Картинки", filesSubFilter == 1 ? MuseumUITheme.ButtonFilterActive : filterStyle, GUILayout.Height(28f)))
            Defer(() => { filesSubFilter = 1; confirmDeleteFileKey = null; });
        if (GUILayout.Button("Видео", filesSubFilter == 2 ? MuseumUITheme.ButtonFilterActive : filterStyle, GUILayout.Height(28f)))
            Defer(() => { filesSubFilter = 2; confirmDeleteFileKey = null; });
        if (GUILayout.Button("3D-модели", filesSubFilter == 3 ? MuseumUITheme.ButtonFilterActive : filterStyle, GUILayout.Height(28f)))
            Defer(() => { filesSubFilter = 3; confirmDeleteFileKey = null; });
        GUILayout.EndHorizontal();

        GUILayout.Space(6f);
        GUILayout.BeginHorizontal();
        GUI.enabled = !filesBusy;
        if (GUILayout.Button("+ Загрузить фото", MuseumUITheme.PrimaryCtaButton, GUILayout.Height(30f)))
            Defer(() => _ = UploadAnyMediaFromFilesTabAsync(false));
        GUILayout.Space(4f);
        if (GUILayout.Button("+ Загрузить видео (.mp4)", buttonStyle, GUILayout.Height(30f)))
            Defer(() => _ = UploadAnyMediaFromFilesTabAsync(true));
        GUI.enabled = true;
        GUILayout.Space(4f);
        if (GUILayout.Button("?", filterStyle, GUILayout.Width(30f), GUILayout.Height(30f)))
            Defer(() => OpenRequirements(2));
        GUILayout.EndHorizontal();
        GUILayout.Space(6f);

        scrollFiles = GUILayout.BeginScrollView(scrollFiles, false, false, GUILayout.ExpandHeight(true));

        // 1. Картинки на сервере
        if (filesSubFilter == 0 || filesSubFilter == 1)
        {
            List<MediaStore.MediaItem> imgs = MediaStore.GetByType("image");
            GUILayout.Label($"КАРТИНКИ НА СЕРВЕРЕ ({imgs.Count})", headerStyle);
            if (imgs.Count == 0) GUILayout.Label("Загруженных картинок нет.", smallStyle);
            foreach (MediaStore.MediaItem it in imgs)
                DrawMediaDeleteRow(it);
            GUILayout.Space(10f);
        }

        // 2. Видеоролики на сервере
        if (filesSubFilter == 0 || filesSubFilter == 2)
        {
            List<MediaStore.MediaItem> vids = MediaStore.GetByType("video");
            GUILayout.Label($"ВИДЕОРОЛИКИ НА СЕРВЕРЕ ({vids.Count})", headerStyle);
            if (vids.Count == 0) GUILayout.Label("Загруженных видео нет.", smallStyle);
            foreach (MediaStore.MediaItem it in vids)
                DrawMediaDeleteRow(it);
            GUILayout.Space(10f);
        }

        // 3. 3D-модели (.glb) на сервере (экспонаты + комнаты)
        if (filesSubFilter == 0 || filesSubFilter == 3)
        {
            List<string> models = CollectAllServerModels();
            GUILayout.Label($"3D-МОДЕЛИ (.GLB) НА СЕРВЕРЕ ({models.Count})", headerStyle);
            if (!Session.IsAdmin)
                GUILayout.Label("Удаление 3D-моделей на сервере доступно администратору.", smallStyle);
            foreach (string rel in models)
                DrawModelDeleteRow(rel);
        }

        GUILayout.EndScrollView();
    }

    void DrawMediaDeleteRow(MediaStore.MediaItem it)
    {
        if (it == null) return;
        string key = "media:" + it.path;
        bool confirming = confirmDeleteFileKey == key;

        GUILayout.BeginHorizontal();
        GUILayout.Label($"{it.name}  ({FormatFileSize(it.size)})", labelStyle, GUILayout.ExpandWidth(true));
        GUI.enabled = !filesBusy;
        if (GUILayout.Button(confirming ? "Точно?" : "Удалить", confirming ? MuseumUITheme.ButtonDanger : filterStyle, GUILayout.Width(82f), GUILayout.Height(26f)))
        {
            string capturedPath = it.path;
            string capturedName = it.name;
            Defer(() =>
            {
                if (confirmDeleteFileKey == key)
                    _ = DeleteMediaItemNowAsync(capturedPath, capturedName);
                else
                {
                    confirmDeleteFileKey = key;
                    menuMessage = $"Нажмите «Точно?», чтобы удалить файл «{capturedName}» с сервера.";
                }
            });
        }
        GUI.enabled = true;
        GUILayout.EndHorizontal();
        GUILayout.Space(2f);
    }

    void DrawModelDeleteRow(string relModelPath)
    {
        string key = "model:" + relModelPath;
        bool confirming = confirmDeleteFileKey == key;
        bool isProtected = relModelPath.Replace('\\', '/').EndsWith("/hall.glb", StringComparison.OrdinalIgnoreCase);

        GUILayout.BeginHorizontal();
        GUILayout.Label(relModelPath, smallStyle, GUILayout.ExpandWidth(true));
        GUI.enabled = !filesBusy && Session.IsAdmin && !isProtected;
        string btnTxt = isProtected ? "Базовая" : (confirming ? "Точно?" : "Удалить");
        if (GUILayout.Button(btnTxt, confirming ? MuseumUITheme.ButtonDanger : filterStyle, GUILayout.Width(82f), GUILayout.Height(25f)))
        {
            string captured = relModelPath;
            Defer(() =>
            {
                if (confirmDeleteFileKey == key)
                    _ = DeleteModelNowAsync(captured);
                else
                {
                    confirmDeleteFileKey = key;
                    menuMessage = $"Нажмите «Точно?», чтобы удалить 3D-модель «{Path.GetFileName(captured)}» с сервера.";
                }
            });
        }
        GUI.enabled = true;
        GUILayout.EndHorizontal();
        GUILayout.Space(2f);
    }

    static List<string> CollectAllServerModels()
    {
        List<string> list = new List<string>();
        list.AddRange(ModelStore.ListFiles("Models"));
        foreach (string dir in ModelStore.ListSubfolders())
            list.AddRange(ModelStore.ListFiles(dir));
        list.Sort(StringComparer.OrdinalIgnoreCase);
        return list;
    }

    async Task UploadAnyMediaFromFilesTabAsync(bool isVideo)
    {
        if (filesBusy) return;
        string filter = isVideo
            ? "Видео (*.mp4;*.webm)\0*.mp4;*.webm\0Все файлы (*.*)\0*.*\0"
            : "Изображения (*.jpg;*.jpeg;*.png;*.webp)\0*.jpg;*.jpeg;*.png;*.webp\0Все файлы (*.*)\0*.*\0";
        string path = MediaStore.PickFileDialog(isVideo ? "Выберите видео (.mp4)" : "Выберите изображение", filter, isVideo ? "mp4" : "jpg");
        if (string.IsNullOrEmpty(path)) return;

        filesBusy = true;
        menuMessage = "Загружаю файл на сервер...";
        try
        {
            MediaStore.UploadResult res = await MediaStore.UploadMediaFileAsync(path);
            if (this == null) return;
            if (res != null && res.ok)
            {
                await MediaStore.LoadMediaListAsync();
                menuMessage = "Файл загружен: " + res.name;
            }
            else
            {
                menuMessage = res != null && !string.IsNullOrEmpty(res.res) ? res.res : "Ошибка загрузки.";
            }
        }
        finally
        {
            filesBusy = false;
        }
    }

    async Task DeleteMediaItemNowAsync(string mediaPath, string displayName)
    {
        if (filesBusy) return;
        filesBusy = true;
        confirmDeleteFileKey = null;
        menuMessage = "Удаляю «" + displayName + "» с сервера...";
        try
        {
            MediaStore.UploadResult res = await MediaStore.DeleteMediaFileAsync(mediaPath);
            if (this == null) return;
            menuMessage = (res != null && res.ok)
                ? "Файл удалён с сервера: " + displayName
                : (res != null && !string.IsNullOrEmpty(res.res) ? res.res : "Не удалось удалить файл.");
        }
        finally
        {
            filesBusy = false;
        }
    }

    async Task DeleteModelNowAsync(string modelRelPath)
    {
        if (filesBusy) return;
        filesBusy = true;
        confirmDeleteFileKey = null;
        string fn = Path.GetFileName(modelRelPath);
        menuMessage = "Удаляю модель «" + fn + "» с сервера...";
        try
        {
            MediaStore.UploadResult res = await MediaStore.DeleteModelFileAsync(modelRelPath);
            if (this == null) return;
            if (res != null && res.ok)
            {
                if (newRoomModel != null && string.Equals(newRoomModel.model, modelRelPath, StringComparison.OrdinalIgnoreCase))
                    newRoomModel = null;
                RefreshCatalog();
                menuMessage = "3D-модель удалена с сервера: " + fn;
            }
            else
            {
                menuMessage = res != null && !string.IsNullOrEmpty(res.res) ? res.res : "Не удалось удалить модель.";
            }
        }
        finally
        {
            filesBusy = false;
        }
    }

    static string FormatFileSize(long bytes)
    {
        if (bytes < 1024) return bytes + " Б";
        if (bytes < 1024 * 1024) return (bytes / 1024f).ToString("0.0") + " КБ";
        return (bytes / (1024f * 1024f)).ToString("0.0") + " МБ";
    }
}
