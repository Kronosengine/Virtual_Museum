using System;
using System.IO;

// Классы, описывающие структуру JSON-файла комнаты.
// Имена полей должны совпадать с именами в JSON (JsonUtility читает по именам).

[Serializable]
public class RoomData
{
    public string id;
    public string title;
    public float[] size = new float[] { 20f, 20f };   // ширина (X) и глубина (Z), если нет roomModel
    public float wallHeight = 4f;
    public string roomModel;                          // путь к .glb со всей комнатой
    public float[] roomModelPos = new float[] { 0f, 0f, 0f };
    public float[] roomModelRot = new float[] { 0f, 0f, 0f };
    public float[] roomModelScale = new float[] { 1f, 1f, 1f };
    public float modelLightScale = 1f;                // множитель яркости ламп, которые пришли внутри .glb
    public float modelLightRange = 0f;                // дальность ламп из .glb в метрах
    public string colliders = "mesh";                 // "mesh" = точная форма (для замков/арок), "box" = коробки по границам
    public string floorColor = "#BFBFBF";
    public string wallColor = "#F2EFE6";
    public float[] spawn = new float[] { 0f, 1f, 0f }; // где появляется игрок
    public float spawnYaw = 0f;                        // куда смотрит игрок при появлении (0 = вдоль +Z)
    public string ambientColor;                        // общий фоновый свет комнаты
    public LightData[] lights = new LightData[0];      // источники света комнаты
    public ObjectData[] objects = new ObjectData[0];

    // Индивидуальные настройки света и параметрического конструктора (Этапы 2-3)
    public float lightBrightness = 1f;                 // общий множитель яркости освещения зала (0.3 .. 2.2)
    public float lightWarmth = 0f;                     // сдвиг цветовой температуры (-1 холоднее .. +1 теплее)
    public bool outdoorSun = false;                    // мягкое уличное солнце (для замков / открытых дворов)
    public bool needsSpawnSetup = false;               // true у только что импортированной комнаты до постановки спавна
    public bool isParametric = false;                  // true для комнаты из встроенного параметрического конструктора
    public string parametricJson = "";                 // JSON стен, потолка, пола и окон параметрической комнаты
}

[Serializable]
public class LightData
{
    public string type = "point";       // point, spot, directional
    public float[] pos = new float[] { 0f, 3f, 0f };
    public float[] rot = new float[] { 90f, 0f, 0f };
    public string color = "#FFFFFF";
    public float intensity = 1f;
    public float range = 10f;
    public float spotAngle = 60f;
    public bool shadows = false;
}

[Serializable]
public class ObjectData
{
    public string id;
    public string type = "furniture";   // legacy: furniture, portal, interactive, info
    public string shape = "cube";       // cube, sphere, cylinder, capsule, none
    public string model;                // путь к .glb
    public string image;                // путь к картинке (.jpg/.png)
    public string anchor;               // имя узла внутри roomModel (например, кафедры)
    public float[] pos = new float[] { 0f, 0f, 0f };
    public float[] rot = new float[] { 0f, 0f, 0f };
    public float[] scale = new float[] { 1f, 1f, 1f };
    public string color = "#FFFFFF";
    public string label;                // название для подсказок и заголовка
    public string author = "";          // автор / подпись экспоната
    public string target;               // для E-телепорта (eMode == "room"): id комнаты назначения
    public string info;                 // редактируемое текстовое описание (живёт на сервере)
    public string infoFile;             // legacy .txt-файл (если info пустое)

    // Универсальная система взаимодействия E / F / C (каждая кнопка включается/выключается независимо)
    public bool interactionConfigured = false;
    public bool eEnabled = false;
    public string eMode = "room";       // "room" = переход в target, "back" = вернуться назад по маршруту
    public bool fEnabled = false;
    public string fType = "text";       // "text" | "video" | "image"
    public string fMediaPath = "";      // путь на сервере "/media/images/..." или "/media/videos/..."
    public bool cEnabled = false;       // 3D-осмотр предмета на C

    // Спецобъекты ("", "billiard_table", "cue_rack", "tv_screen", "easel", "canvas")
    // При непустом specialType редактор открывает спец-меню вместо стандартного E/F/C.
    public string specialType = "";
    public string specialJson = "";

    // Определяет specialType (включая авто-детект бильярда из имени модели/shape для обратной совместимости)
    public string GetSpecialType()
    {
        if (!string.IsNullOrEmpty(specialType))
            return specialType.Trim().ToLowerInvariant();

        string sh = (shape ?? "").ToLowerInvariant();
        if (sh == "billiard_table" || sh == "cue_rack" || sh == "tv_screen" || sh == "easel" || sh == "canvas")
            return sh;

        if (!string.IsNullOrEmpty(model))
        {
            string n = Path.GetFileNameWithoutExtension(model.Replace('\\', '/')).ToLowerInvariant();
            if (n.Contains("billiard") && n.Contains("table")) return "billiard_table";
            if (n.Contains("cue") && n.Contains("rack")) return "cue_rack";
            if (n.Contains("framed_painting")) return "canvas";
            if (n.Contains("easel")) return "easel";
            if (n.Contains("tv_screen")) return "tv_screen";
        }
        return "";
    }

    // Мягкая миграция старых JSON-комнат КГУ (где interactionConfigured == false) на модель E / F / C:
    // - старые порталы выхода (exit / exit_to_hall) становятся E -> "back" («Вернуться назад»)
    // - старые порталы-картины становятся E -> "room"
    // - кафедры (info) становятся F -> "text"
    // - награды/интерактив (interactive) получают F -> "text" (если есть текст) и C -> 3D-осмотр
    public void EnsureInteractionDefaults()
    {
        if (interactionConfigured) return;

        string sp = GetSpecialType();
        if (!string.IsNullOrEmpty(sp))
        {
            specialType = sp;
            interactionConfigured = true;
            return;
        }

        string t = (type ?? "").ToLowerInvariant();
        string objId = (id ?? "").ToLowerInvariant();

        if (t == "portal")
        {
            bool isExit = objId == "exit" || objId == "exit_to_hall" || objId.StartsWith("exit_");
            eEnabled = isExit || !string.IsNullOrEmpty(target);
            eMode = isExit ? "back" : "room";
            fEnabled = false;
            cEnabled = false;
        }
        else if (t == "info")
        {
            eEnabled = false;
            fEnabled = true;
            fType = "text";
            cEnabled = false;
        }
        else if (t == "interactive")
        {
            eEnabled = false;
            bool hasText = !string.IsNullOrWhiteSpace(info) || !string.IsNullOrWhiteSpace(infoFile);
            fEnabled = hasText;
            fType = "text";
            // Для 3D-моделей наград и стендов сразу включаем 3D-осмотр по C
            cEnabled = !string.IsNullOrEmpty(model) || (shape != "none");
        }
        else
        {
            eEnabled = false;
            fEnabled = false;
            cEnabled = false;
        }

        interactionConfigured = true;
    }

    public bool IsExitBackPortal()
    {
        EnsureInteractionDefaults();
        string sp = GetSpecialType();
        bool allowed = string.IsNullOrEmpty(sp) || sp == "canvas" || sp == "easel";
        return allowed
            && eEnabled
            && string.Equals(eMode, "back", StringComparison.OrdinalIgnoreCase);
    }

    public bool IsRoomTeleportPortal()
    {
        EnsureInteractionDefaults();
        return eEnabled
            && string.Equals(eMode, "room", StringComparison.OrdinalIgnoreCase)
            && !string.IsNullOrEmpty(target);
    }
}
