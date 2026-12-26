using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using GLTFast;
using UnityEngine;
using UnityEngine.Rendering;

// Берёт JSON комнаты с сервера (локальная копия в папке контента обновляется перед загрузкой) и собирает её:
// модель комнаты (.glb), свет, объекты (модели .glb, картины, заглушки-фигуры, зоны на кафедрах).
public class RoomLoader : MonoBehaviour
{
    [Header("Настройки")]
    public string startRoomId = "hall";
    public Transform player;                 // перетащить сюда Player

    public string CurrentRoomId { get; private set; }
    public RoomData Data { get; private set; }      // данные текущей комнаты (их же правит редактор)
    public event System.Action RoomChanged;         // комната (пере)загружена
    public Task<bool> LastPush { get; private set; } // отправка последнего сохранения на сервер (true = сервер принял)


    // На сколько метров зона взаимодействия больше самого объекта (чтобы луч попадал в неё раньше, чем в стенку модели)
    private const float AnchorPadding = 0.06f;
    private const float MinBoxColliderSize = 0.25f;   // в режиме box детали меньше этого размера без коллайдера

    private Transform roomRoot;              // родитель всех объектов текущей комнаты
    private Transform roomModelRoot;         // загруженная модель комнаты (внутри неё ищем узлы по anchor)
    private ReflectionProbe roomReflectionProbe;
    private readonly List<GltfImport> loadedModels = new List<GltfImport>();
    private readonly List<UnityEngine.Object> tempAssets = new List<UnityEngine.Object>(); // текстуры картин
    private AmbientMode defaultAmbientMode;
    private Color defaultAmbientLight;

    void Awake()
    {
        // Запоминаем фон сцены, чтобы возвращать его в комнатах без своего ambientColor
        defaultAmbientMode = RenderSettings.ambientMode;
        defaultAmbientLight = RenderSettings.ambientLight;
        RoomLighting.EnsureRenderQuality();
    }

    async void Start()
    {
        try
        {
            ServerLoadingUI.SetCoverInfo("Виртуальный Музей", "Подключение к серверу...", 0.12f);

            Task<string> cfgTask = ContentStore.SyncMuseumConfigAsync();
            Task<bool> lightTask = RoomLighting.SyncPresetsFromServerAsync();
            Task<bool> roomsTask = ContentStore.SyncRooms();
            Task<List<MediaStore.MediaItem>> mediaTask = MediaStore.LoadMediaListAsync();
            Task<bool> manifestTask = ModelStore.LoadManifest();

            await Task.WhenAll(cfgTask, lightTask, roomsTask, mediaTask, manifestTask);

            if (!string.IsNullOrEmpty(cfgTask.Result))
                startRoomId = cfgTask.Result;

            ServerLoadingUI.SetCoverInfo("Виртуальный Музей", "Загрузка стартового зала...", 0.42f);
            bool ok = await LoadRoom(startRoomId);
            if (!ok && !string.Equals(startRoomId, "hall", System.StringComparison.OrdinalIgnoreCase))
                await LoadRoom("hall");
            if (!string.IsNullOrEmpty(CurrentRoomId))
                RoomNavigation.ResetToRoom(CurrentRoomId);
        }
        finally
        {
            await ServerLoadingUI.FadeOutCoverAsync(0.45f);
        }
    }

    // Возвращает true, если комната загружена
    public async Task<bool> LoadRoom(string roomId)
    {
        await ContentStore.RefreshRoom(roomId);   // свежий JSON этой комнаты с сервера (если сервера нет, берётся локальная копия)
        RoomData data = ReadRoomFile(roomId, true);
        if (data == null)
        {
            // Портал в hall.json может указывать символьный id ("ivitsh", "uin", "ifmen"),
            // а на сервере комната создана через редактор под именем "room_8.json" ("ивитш" / ivitsh.glb).
            string resolvedId = FindRoomIdByAlias(roomId);
            if (string.IsNullOrEmpty(resolvedId))
            {
                await ContentStore.SyncRooms();
                resolvedId = FindRoomIdByAlias(roomId);
            }
            if (!string.IsNullOrEmpty(resolvedId))
            {
                Debug.Log($"[RoomLoader] Портал '{roomId}' сопоставлен с комнатой '{resolvedId}'.");
                roomId = resolvedId;
                await ContentStore.RefreshRoom(roomId);
                data = ReadRoomFile(roomId, false);
            }
            else
            {
                Debug.LogError("Не найден файл комнаты: Rooms/" + roomId + ".json");
            }
        }
        if (data == null) return false;      // старая комната остаётся на месте

        ClearRoom();
        CurrentRoomId = roomId;
        Data = data;

        roomRoot = new GameObject("Room_" + roomId).transform;
        Transform root = roomRoot;           // запоминаем: к моменту окончания загрузки комната может смениться

        // Пока грузится комната, игрока замораживаем, иначе он провалится в пустоту
        SetPlayerControl(false);
        string roomLabel = !string.IsNullOrEmpty(data.title) ? data.title : roomId;
        if (ServerLoadingUI.IsFullCoverActive)
            ServerLoadingUI.SetCoverInfo(roomLabel, "Загрузка 3D-зала...", 0.48f);

        ApplyAmbient(data);
        await BuildEnvironment(data, root);
        if (root == null) return false;      // за время загрузки комнату уже сменили

        BuildLights(data, root);

        Bounds envBounds;
        if (TryGetRoomModelBounds(out envBounds))
        {
            float floorY;
            if (!TryGetRoomFloorY(out floorY)) floorY = 0f;
            roomReflectionProbe = RoomLighting.EnhanceRoom(root, roomModelRoot, data, envBounds, floorY);
        }

        MovePlayerToSpawn(data);

        if (ServerLoadingUI.IsFullCoverActive)
            ServerLoadingUI.SetCoverInfo(roomLabel, "Загрузка экспонатов и медиа...", 0.72f);

        // Все объекты грузятся параллельно (предварительно мигрируем поля E/F/C и specialType)
        List<Task> tasks = new List<Task>();
        if (data.objects != null)
            foreach (ObjectData obj in data.objects)
            {
                if (obj != null) obj.EnsureInteractionDefaults();
                tasks.Add(SpawnObject(obj, root));
            }
        await Task.WhenAll(tasks);
        if (root == null) return false;

        FixOrphanedExitPortal(root, data);
        foreach (RoomObject ro in root.GetComponentsInChildren<RoomObject>(true))
            if (ro != null) RoomLighting.EnableProbesOnRenderers(ro.transform, true);
        Physics.SyncTransforms();

        if (ServerLoadingUI.IsFullCoverActive)
        {
            ServerLoadingUI.SetCoverInfo(roomLabel, "Настройка освещения и отражений...", 0.94f);
            await RefreshReflectionsDeferred(root);
        }
        else
        {
            _ = RefreshReflectionsDeferred(root);
        }

        SetPlayerControl(true);
        if (RoomChanged != null) RoomChanged();
        int objCount = data.objects != null ? data.objects.Length : 0;
        int lightCount = data.lights != null ? data.lights.Length : 0;
        Debug.Log("Комната готова: " + data.title + " (" + objCount + " объектов, " + lightCount + " ламп)");
        return true;
    }

    // ---------- чтение файла ----------

    RoomData ReadRoomFile(string roomId, bool silent = false)
    {
        // Читаем локальную копию JSON (она только что обновлена с сервера)
        string json = ContentStore.ReadText("Rooms/" + roomId + ".json");
        if (json == null)
        {
            if (!silent) Debug.LogError("Не найден файл комнаты: Rooms/" + roomId + ".json");
            return null;
        }

        try
        {
            RoomData data = JsonUtility.FromJson<RoomData>(json.TrimStart('\uFEFF'));
            if (data == null) throw new System.Exception("пустой результат");
            return data;
        }
        catch (System.Exception e)
        {
            Debug.LogError("Ошибка в JSON комнаты '" + roomId + "': " + e.Message);
            return null;
        }
    }

    // Ищет существующий JSON комнаты по символьному имени портала ("ivitsh", "uin", "ignist" и т.д.)
    // среди всех комнат (сопоставляя по id, title и имени .glb-модели комнаты).
    string FindRoomIdByAlias(string requestedId)
    {
        if (string.IsNullOrWhiteSpace(requestedId)) return null;
        List<RoomInfo> rooms = ContentStore.ListRooms();
        foreach (RoomInfo info in rooms)
        {
            if (info == null || string.IsNullOrEmpty(info.id)) continue;
            RoomData d = ReadRoomFile(info.id, true);
            string title = d != null ? d.title : info.title;
            string model = d != null ? d.roomModel : null;
            if (Session.MatchesRoomAlias(requestedId, info.id, title, model))
                return info.id;
        }
        return null;
    }

    // ---------- очистка ----------

    void ClearRoom()
    {
        if (roomRoot != null) Destroy(roomRoot.gameObject);
        roomModelRoot = null;
        roomReflectionProbe = null;
        RoomLighting.ResetEnvironment();

        // Освобождаем память, занятую загруженными моделями и картинами
        foreach (GltfImport gltf in loadedModels) gltf.Dispose();
        loadedModels.Clear();

        foreach (UnityEngine.Object a in tempAssets)
            if (a != null) Destroy(a);
        tempAssets.Clear();
    }

    // ---------- окружение и свет ----------

    void ApplyAmbient(RoomData d)
    {
        if (!string.IsNullOrEmpty(d.ambientColor))
        {
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = ParseColor(d.ambientColor);
        }
        else
        {
            RenderSettings.ambientMode = defaultAmbientMode;
            RenderSettings.ambientLight = defaultAmbientLight;
        }
    }

    void BuildLights(RoomData d, Transform root)
    {
        if (d.lights == null) return;

        for (int i = 0; i < d.lights.Length; i++)
        {
            LightData l = d.lights[i];
            GameObject go = new GameObject("Light_" + i + "_" + l.type);
            go.transform.SetParent(root, false);
            go.transform.localPosition = ToVector3(l.pos);
            go.transform.localEulerAngles = ToVector3(l.rot);

            Light light = go.AddComponent<Light>();
            switch ((l.type ?? "").ToLower())
            {
                case "spot": light.type = LightType.Spot; break;
                case "directional": light.type = LightType.Directional; break;
                default: light.type = LightType.Point; break;
            }
            light.color = ParseColor(l.color);
            light.intensity = l.intensity;
            light.range = l.range;
            light.spotAngle = l.spotAngle;
            light.shadows = l.shadows ? LightShadows.Soft : LightShadows.None;
        }
    }

    // Окружение комнаты: параметрический конструктор, 3D-модель (.glb) или простые пол и стены из JSON
    async Task BuildEnvironment(RoomData d, Transform root)
    {
        if (d.isParametric)
        {
            Transform pRoot = await ParametricRoomBuilder.BuildAsync(d, root);
            if (pRoot != null)
            {
                roomModelRoot = pRoot;
                return;
            }
        }

        if (!string.IsNullOrEmpty(d.roomModel))
        {
            bool ok = await SpawnRoomModel(d, root);
            if (ok) return;
            Debug.LogWarning("Не удалось загрузить модель комнаты '" + d.roomModel + "'. Строю простые стены.");
        }

        if (root != null) BuildShell(d, root);
    }

    // Мгновенно пересобирает параметрическую комнату (покраска стен, текстуры, окна, размеры) без перезагрузки объектов!
    public async Task RebuildParametricEnvironmentAsync()
    {
        if (Data == null || !Data.isParametric || roomRoot == null) return;
        if (roomModelRoot != null)
        {
            Destroy(roomModelRoot.gameObject);
            roomModelRoot = null;
        }
        Transform pRoot = await ParametricRoomBuilder.BuildAsync(Data, roomRoot);
        if (pRoot == null) return;
        roomModelRoot = pRoot;
        Physics.SyncTransforms();
        RefreshReflections();
    }

    async Task<bool> SpawnRoomModel(RoomData d, Transform root)
    {
        GltfImport gltf = await ModelStore.LoadGltf(d.roomModel);
        if (gltf == null) return false;

        if (root == null)
        {
            gltf.Dispose();
            return true;
        }

        GameObject go = new GameObject("RoomModel");
        go.transform.SetParent(root, false);
        go.transform.localPosition = ToVector3(d.roomModelPos);
        go.transform.localEulerAngles = ToVector3(d.roomModelRot);
        go.transform.localScale = ToVector3(d.roomModelScale, Vector3.one);

        bool ok = await gltf.InstantiateMainSceneAsync(go.transform);
        if (!ok)
        {
            Destroy(go);
            gltf.Dispose();
            return false;
        }
        loadedModels.Add(gltf);
        roomModelRoot = go.transform;

        if (d.lights != null && d.lights.Length > 0)
            AdjustModelLights(go, d);

        // Автоматический выбор коллайдеров для каждого меша комнаты:
        // если меш доступен для чтения и укладывается в безопасный бюджет (<= 400k треугольников),
        // строится точный MeshCollider (подходит и для обычных комнат, и для замков с лестницами/арками);
        // для нечитаемых или сверхтяжёлых мешей автоматически подставляется BoxCollider.
        const uint MaxAutoMeshColliderTris = 400000;
        bool forceBoxes = string.Equals(d.colliders, "box", System.StringComparison.OrdinalIgnoreCase);
        int meshColliders = 0, boxColliders = 0, skipped = 0;
        foreach (MeshFilter mf in go.GetComponentsInChildren<MeshFilter>())
        {
            Mesh mesh = mf.sharedMesh;
            if (mesh == null || mf.GetComponent<Collider>() != null) continue;

            uint tris = 0;
            for (int sm = 0; sm < mesh.subMeshCount; sm++)
                tris += mesh.GetIndexCount(sm) / 3u;

            bool useBoxHere = forceBoxes || !mesh.isReadable || tris == 0 || tris > MaxAutoMeshColliderTris;
            if (useBoxHere)
            {
                Vector3 size = mesh.bounds.size;
                Vector3 ls = mf.transform.lossyScale;
                float maxDim = Mathf.Max(Mathf.Abs(size.x * ls.x), Mathf.Abs(size.y * ls.y), Mathf.Abs(size.z * ls.z));
                if (forceBoxes && maxDim < MinBoxColliderSize) { skipped++; continue; }

                BoxCollider box = mf.gameObject.AddComponent<BoxCollider>();
                box.center = mesh.bounds.center;
                box.size = Vector3.Max(size, Vector3.one * 0.02f);
                boxColliders++;
            }
            else
            {
                mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mesh;
                meshColliders++;
            }
        }

        Debug.Log("Коллайдеры комнаты: " + meshColliders + " по форме меша, " + boxColliders + " коробками, пропущено мелких: " + skipped + ".");
        if (meshColliders + boxColliders == 0)
            Debug.LogError("В модели комнаты нет ни одного коллайдера: игрок будет проваливаться сквозь пол.");
        return true;
    }

    // Лампы, которые пришли внутри .glb (например, из Blender).
    // В glTF их яркость записана в физических единицах (сотни и тысячи), а в Unity нормальная яркость
    // порядка 1-5, поэтому без поправки комната выжигается в белый. Поправка задаётся в JSON комнаты:
    // modelLightScale (множитель яркости) и modelLightRange (дальность света в метрах).
    void AdjustModelLights(GameObject modelRoot, RoomData d)
    {
        Light[] lights = modelRoot.GetComponentsInChildren<Light>(true);
        if (lights.Length == 0) return;

        if (d.modelLightScale <= 0f)
        {
            foreach (Light l in lights) Destroy(l);
            Debug.Log("Лампы из модели отключены (" + lights.Length + " шт.), свет берётся из блока lights в JSON.");
            return;
        }

        foreach (Light l in lights)
        {
            l.intensity *= d.modelLightScale;
            if (d.modelLightRange > 0f && l.type != LightType.Directional) l.range = d.modelLightRange;
        }
        Debug.Log("Лампы из модели: " + lights.Length + " шт., яркость x" + d.modelLightScale);
    }

    // Пол и четыре стены по размерам из JSON (запасной вариант)
    void BuildShell(RoomData d, Transform root)
    {
        GameObject shell = new GameObject("RoomShell");
        shell.transform.SetParent(root, false);
        roomModelRoot = shell.transform;

        float w = d.size != null && d.size.Length > 0 && d.size[0] > 1f ? d.size[0] : 20f;
        float l = d.size != null && d.size.Length > 1 && d.size[1] > 1f ? d.size[1] : 20f;
        float h = d.wallHeight > 1f ? d.wallHeight : 4.5f;
        float t = 0.3f;
        Color floorC = ParseColor(d.floorColor), wallC = ParseColor(d.wallColor);

        MakeBox(shell.transform, "Floor", new Vector3(0, -t / 2f, 0), new Vector3(w, t, l), floorC);
        MakeBox(shell.transform, "Wall_N", new Vector3(0, h / 2f, l / 2f), new Vector3(w, h, t), wallC);
        MakeBox(shell.transform, "Wall_S", new Vector3(0, h / 2f, -l / 2f), new Vector3(w, h, t), wallC);
        MakeBox(shell.transform, "Wall_E", new Vector3(w / 2f, h / 2f, 0), new Vector3(t, h, l), wallC);
        MakeBox(shell.transform, "Wall_W", new Vector3(-w / 2f, h / 2f, 0), new Vector3(t, h, l), wallC);
    }

    void MakeBox(Transform root, string name, Vector3 pos, Vector3 scale, Color color)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(root, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().material.color = color;
    }

    // ---------- объекты ----------

    async Task SpawnObject(ObjectData o, Transform root)
    {
        // Зона на уже существующем объекте модели комнаты (кафедра с книгой)
        if (!string.IsNullOrEmpty(o.anchor))
        {
            SpawnAnchorZone(o, root);
            return;
        }

        // 1. Если указана модель, пробуем загрузить её
        if (!string.IsNullOrEmpty(o.model))
        {
            bool ok = await SpawnModel(o, root);
            if (ok) return;
            Debug.LogWarning("Не удалось загрузить модель '" + o.model + "' (объект " + o.id + "). Ставлю заглушку.");
        }

        if (root == null) return;   // комнату уже сменили

        // 2. Если указана картинка, делаем «картину» с этой текстурой (кэш живёт в MediaStore)
        Texture2D tex = null;
        if (!string.IsNullOrEmpty(o.image))
        {
            tex = await LoadTexture(o.image);
            if (root == null) return;
        }

        // 3. Иначе (или если ничего не загрузилось) - простая фигура
        SpawnPrimitive(o, root, tex);
    }

    // Невидимая зона по размерам узла из модели комнаты: наводишься на кафедру - появляется подсказка
    void SpawnAnchorZone(ObjectData o, Transform root)
    {
        string label = string.IsNullOrEmpty(o.id) ? o.anchor : o.id;

        if (roomModelRoot == null)
        {
            Debug.LogWarning("Объект '" + label + "': anchor задан, но модель комнаты не загружена.");
            return;
        }

        Transform node = FindDeep(roomModelRoot, o.anchor);
        if (node == null)
        {
            Debug.LogWarning("Объект '" + label + "': в модели комнаты нет узла с именем '" + o.anchor + "'.");
            return;
        }

        Renderer[] renderers = node.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0)
        {
            Debug.LogWarning("Объект '" + label + "': у узла '" + o.anchor + "' нет видимой геометрии.");
            return;
        }

        Bounds b = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);

        // roomRoot стоит в нуле без поворота и масштаба, поэтому мировые размеры можно использовать напрямую
        GameObject go = new GameObject(label);
        go.transform.SetParent(root, false);
        go.transform.position = b.center;

        BoxCollider col = go.AddComponent<BoxCollider>();
        col.size = b.size + Vector3.one * AnchorPadding;

        go.AddComponent<RoomObject>().data = o;
    }

    static Transform FindDeep(Transform parent, string name)
    {
        foreach (Transform child in parent)
        {
            if (child.name == name) return child;
            Transform found = FindDeep(child, name);
            if (found != null) return found;
        }
        return null;
    }

    // Фигура-заглушка; если есть текстура, то с картинкой
    void SpawnPrimitive(ObjectData o, Transform root, Texture2D tex)
    {
        // shape = none: невидимая зона для наведения (без картинки)
        if ((o.shape ?? "").ToLower() == "none")
        {
            GameObject zone = new GameObject(string.IsNullOrEmpty(o.id) ? o.type : o.id);
            zone.transform.SetParent(root, false);
            ApplyTransform(zone.transform, o);
            zone.AddComponent<BoxCollider>();      // единичный куб, размер задаётся через scale
            zone.AddComponent<RoomObject>().data = o;
            Physics.SyncTransforms();
            return;
        }

        // Спецобъекты с процедурным 3D-корпусом (ТВ-экран и 3D-мольберт)
        string spType = o.GetSpecialType();
        if (spType == "tv_screen")
        {
            GameObject tvGo = TVScreenController.BuildProceduralShell(string.IsNullOrEmpty(o.id) ? "tv_screen" : o.id);
            tvGo.transform.SetParent(root, false);
            ApplyTransform(tvGo.transform, o);
            RoomLighting.EnableProbesOnRenderers(tvGo.transform, true);
            tvGo.AddComponent<RoomObject>().data = o;
            tvGo.AddComponent<TVScreenController>().Initialize(o);
            Physics.SyncTransforms();
            return;
        }
        if (spType == "easel")
        {
            GameObject easelGo = GalleryPropController.BuildProceduralEasel(string.IsNullOrEmpty(o.id) ? "easel" : o.id);
            easelGo.transform.SetParent(root, false);
            ApplyTransform(easelGo.transform, o);
            RoomLighting.EnableProbesOnRenderers(easelGo.transform, true);
            easelGo.AddComponent<RoomObject>().data = o;
            easelGo.AddComponent<GalleryPropController>().Initialize(o, true);
            Physics.SyncTransforms();
            return;
        }

        // Готовая мебель из кубов (table, chair, bench, pedestal, shelf)
        if (ProceduralShapes.IsProcedural(o.shape))
        {
            GameObject furniture = ProceduralShapes.Build(o.shape, ParseColor(o.color));
            furniture.name = string.IsNullOrEmpty(o.id) ? o.type : o.id;
            furniture.transform.SetParent(root, false);
            ApplyTransform(furniture.transform, o);
            RoomLighting.EnableProbesOnRenderers(furniture.transform, true);
            furniture.AddComponent<RoomObject>().data = o;
            Physics.SyncTransforms();
            return;
        }

        GameObject go = GameObject.CreatePrimitive(ShapeToPrimitive(o.shape));
        go.name = string.IsNullOrEmpty(o.id) ? o.type : o.id;
        go.transform.SetParent(root, false);
        ApplyTransform(go.transform, o);

        Renderer r = go.GetComponent<Renderer>();
        if (tex != null)
        {
            r.material.mainTexture = tex;
            r.material.color = Color.white;
        }
        else
        {
            r.material.color = ParseColor(o.color);
        }

        RoomLighting.EnableProbesOnRenderers(go.transform, true);
        go.AddComponent<RoomObject>().data = o;
        Physics.SyncTransforms();
    }

    // Настоящая 3D-модель из .glb (с сервера, в памяти)
    async Task<bool> SpawnModel(ObjectData o, Transform root)
    {
        GltfImport gltf = await ModelStore.LoadGltf(o.model);
        if (gltf == null) return false;

        if (root == null)                     // пока грузили, игрок ушёл в другую комнату
        {
            gltf.Dispose();
            return true;
        }

        GameObject go = new GameObject(string.IsNullOrEmpty(o.id) ? o.type : o.id);
        go.transform.SetParent(root, false); // пока без позиции/поворота/масштаба

        bool ok = await gltf.InstantiateMainSceneAsync(go.transform);
        if (!ok)
        {
            Destroy(go);
            gltf.Dispose();
            return false;
        }
        loadedModels.Add(gltf);

        // Если для 3D-модели (например Framed_Painting.glb) задана картинка — натягиваем её на полотно Painting_Canvas
        if (!string.IsNullOrEmpty(o.image))
        {
            Texture2D tex = await LoadTexture(o.image);
            if (root == null || go == null) return true;
            if (tex != null) ApplyTextureToObject(go.transform, tex, ParseColor(o.color), false);
        }

        AddColliderFromBounds(go);            // считаем границы, пока трансформ единичный
        ApplyTransform(go.transform, o);
        AttachSpecialModelComponents(go, o);
        RoomLighting.EnableProbesOnRenderers(go.transform, true);
        go.AddComponent<RoomObject>().data = o;
        Physics.SyncTransforms();
        return true;
    }

    // Автоматически оживляет интерактивные .glb-модели с сервера (бильярд, стойка, картина-галерея, мольберт, ТВ)
    static void AttachSpecialModelComponents(GameObject go, ObjectData o)
    {
        if (go == null || o == null) return;
        string sp = o.GetSpecialType();
        string modelRel = o.model ?? "";
        string name = Path.GetFileNameWithoutExtension(modelRel.Replace('\\', '/')).ToLowerInvariant();

        if (sp == "billiard_table" || (name.Contains("billiard") && name.Contains("table")))
        {
            if (go.GetComponent<BilliardTableController>() == null)
                go.AddComponent<BilliardTableController>();
        }
        else if (sp == "cue_rack" || (name.Contains("cue") && name.Contains("rack")))
        {
            BilliardCueRack rack = go.GetComponent<BilliardCueRack>();
            if (rack == null) rack = go.AddComponent<BilliardCueRack>();

            List<GameObject> cues = new List<GameObject>();
            foreach (Transform t in go.GetComponentsInChildren<Transform>(true))
            {
                if (t == null) continue;
                string tn = t.name;
                if (tn == "RackCue_0" || tn == "RackCue_1" || tn == "RackCue_2" || tn == "RackCue_3")
                    cues.Add(t.gameObject);
            }
            cues.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            rack.rackCues = cues.ToArray();
        }
        else if (sp == "canvas" || sp == "easel")
        {
            GalleryPropController gal = go.GetComponent<GalleryPropController>();
            if (gal == null) gal = go.AddComponent<GalleryPropController>();
            gal.Initialize(o, sp == "easel");
        }
        else if (sp == "tv_screen")
        {
            TVScreenController tv = go.GetComponent<TVScreenController>();
            if (tv == null) tv = go.AddComponent<TVScreenController>();
            tv.Initialize(o);
        }
    }

    // Коробка-коллайдер по размерам модели (считаем в локальном пространстве go без опоры на PhysX-кэш)
    void AddColliderFromBounds(GameObject go)
    {
        Bounds localBounds = new Bounds();
        bool hasBounds = false;

        MeshFilter[] filters = go.GetComponentsInChildren<MeshFilter>();
        foreach (MeshFilter mf in filters)
        {
            Mesh mesh = mf.sharedMesh;
            if (mesh == null) continue;
            Bounds mb = mesh.bounds;
            Vector3 c = mb.center;
            Vector3 e = mb.extents;
            if (!IsFinite(c) || !IsFinite(e)) continue;

            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = new Vector3(
                    c.x + ((i & 1) != 0 ? e.x : -e.x),
                    c.y + ((i & 2) != 0 ? e.y : -e.y),
                    c.z + ((i & 4) != 0 ? e.z : -e.z));
                Vector3 worldPt = mf.transform.TransformPoint(corner);
                Vector3 localPt = go.transform.InverseTransformPoint(worldPt);
                if (!IsFinite(localPt)) continue;

                if (!hasBounds) { localBounds = new Bounds(localPt, Vector3.zero); hasBounds = true; }
                else localBounds.Encapsulate(localPt);
            }
        }

        if (!hasBounds)
        {
            Renderer[] renderers = go.GetComponentsInChildren<Renderer>();
            foreach (Renderer r in renderers)
            {
                Bounds rb = r.bounds;
                if (!IsFinite(rb.center) || !IsFinite(rb.size)) continue;
                Vector3 lc = go.transform.InverseTransformPoint(rb.center);
                if (!hasBounds) { localBounds = new Bounds(lc, rb.size); hasBounds = true; }
                else localBounds.Encapsulate(new Bounds(lc, rb.size));
            }
        }

        BoxCollider col = go.AddComponent<BoxCollider>();
        if (hasBounds && IsFinite(localBounds.center) && IsFinite(localBounds.size))
        {
            col.center = localBounds.center;
            col.size = Vector3.Max(localBounds.size, Vector3.one * 0.05f);
        }
        else
        {
            col.center = new Vector3(0f, 0.25f, 0f);
            col.size = new Vector3(0.5f, 0.5f, 0.5f);
        }
    }

    // Загрузка картинки с сервера (/media/images/...) через MediaStore с офлайн-резервом
    async Task<Texture2D> LoadTexture(string path)
    {
        Texture2D tex = await MediaStore.LoadImageAsync(path);
        if (tex == null)
            Debug.LogWarning("Не удалось загрузить картинку '" + path + "' с сервера.");
        return tex;
    }

    // ---------- правка комнаты (используется редактором) ----------

    // Записывает текущие позиции объектов из сцены в данные комнаты и сохраняет JSON
    public bool SaveRoom()
    {
        if (Data == null || string.IsNullOrEmpty(CurrentRoomId) || roomRoot == null) return false;

        Data.id = CurrentRoomId;
        foreach (RoomObject ro in roomRoot.GetComponentsInChildren<RoomObject>())
        {
            ObjectData o = ro.data;
            if (o == null || !string.IsNullOrEmpty(o.anchor)) continue;   // зоны на кафедрах привязаны к модели
            Transform t = ro.transform;
            o.pos = ToArray(t.localPosition);
            o.rot = ToArray(t.localEulerAngles);
            o.scale = ToArray(t.localScale);
        }

        LastPush = ContentStore.SaveRoom(CurrentRoomId, JsonUtility.ToJson(Data, true));   // пишет локальную копию и отправляет JSON на сервер
        return true;
    }

    public void RefreshReflections()
    {
        if (roomReflectionProbe != null)
            RoomLighting.BakeProbeAndBind(roomReflectionProbe);
    }

    async Task RefreshReflectionsDeferred(Transform expectedRoot)
    {
        // Ждём 2 кадра, чтобы Deferred-свет, SH-окружение и HDR-эмиссия материалов полностью обновились на GPU
        await Task.Yield();
        await Task.Yield();
        if (this == null || roomRoot != expectedRoot || roomReflectionProbe == null) return;
        RoomLighting.BakeProbeAndBind(roomReflectionProbe);
    }

    // ---------- размер комнаты и точка входа (используется редактором) ----------

    public float RoomModelScale
    {
        get { return Data != null && Data.roomModelScale != null && Data.roomModelScale.Length >= 3 ? Data.roomModelScale[0] : 1f; }
    }

    // Размеры загруженной модели комнаты в метрах (с учётом текущего масштаба)
    public bool TryGetRoomModelBounds(out Bounds b)
    {
        b = new Bounds();
        if (roomModelRoot == null) return false;
        Renderer[] rs = roomModelRoot.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return false;
        b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        return true;
    }

    // Высота капсулы игрока в мировых единицах (учитывает масштаб Player)
    public float GetPlayerWorldHeight()
    {
        if (player == null) return 5f;
        CharacterController cc = player.GetComponent<CharacterController>();
        float h = cc != null ? cc.height : 2f;
        return Mathf.Max(1.5f, h * Mathf.Abs(player.lossyScale.y));
    }

    // Уровень пола (Y) текущей модели комнаты
    public bool TryGetRoomFloorY(out float floorY)
    {
        floorY = 0f;
        if (roomModelRoot == null) return false;

        Renderer[] rs = roomModelRoot.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return false;

        bool foundFloor = false;
        float bestArea = 0f;
        float bestTopY = 0f;

        foreach (Renderer r in rs)
        {
            if (r == null) continue;
            string n = r.name.ToLowerInvariant();
            if (n.Contains("полк") || n.Contains("полотн") || n.Contains("потол") || n.Contains("shelf")) continue;
            if (n.Contains("пол") || n.Contains("floor"))
            {
                Bounds rb = r.bounds;
                float area = rb.size.x * rb.size.z;
                if (area > bestArea && rb.size.y < Mathf.Max(2f, rb.size.x * 0.25f))
                {
                    bestArea = area;
                    bestTopY = rb.max.y;
                    foundFloor = true;
                }
            }
        }

        if (foundFloor)
        {
            floorY = bestTopY;
            return true;
        }

        Bounds all;
        if (TryGetRoomModelBounds(out all))
        {
            // У типовых моделей пол около y = 0, фундамент чуть ниже
            floorY = (all.min.y <= 0.1f && all.min.y >= -2f) ? 0f : all.min.y;
            return true;
        }
        return false;
    }

    // Находит мировые границы двери внутри модели комнаты (узлы с «Дверь» / «Door» в имени)
    public bool TryFindDoorBounds(out Bounds doorBounds)
    {
        doorBounds = new Bounds();
        if (roomModelRoot == null) return false;

        Renderer[] rs = roomModelRoot.GetComponentsInChildren<Renderer>();
        bool has = false;
        foreach (Renderer r in rs)
        {
            if (r == null) continue;
            string n = r.name.ToLowerInvariant();
            if (!(n.Contains("дверь") || n.Contains("door"))) continue;
            if (n.Contains("стена") || n.Contains("wall") || n.Contains("фриз") || n.Contains("над двер")) continue;

            Bounds rb = r.bounds;
            if (!IsFinite(rb.center) || !IsFinite(rb.size)) continue;
            if (!has) { doorBounds = rb; has = true; }
            else doorBounds.Encapsulate(rb);
        }
        return has;
    }

    // Автоматическая калибровка только что созданной комнаты по реальной геометрии .glb:
    // 1) Масштаб комнаты под рост персонажа (если потолок слишком низкий или огромный).
    // 2) Телепорт-выход ставится точно в дверь (или у дальней стены, если двери в модели нет).
    // 3) Точка появления ставится внутри комнаты перед дверью, лицом в зал.
    // Возвращает true, если потребовалось поменять масштаб (нужна перезагрузка коллайдеров).
    public bool AutoConfigureNewRoom()
    {
        if (Data == null || roomModelRoot == null) return false;

        Physics.SyncTransforms();
        Bounds roomBounds;
        if (!TryGetRoomModelBounds(out roomBounds) || roomBounds.size.y < 0.01f) return false;

        float playerHeight = GetPlayerWorldHeight();
        float curScale = RoomModelScale > 0.0001f ? RoomModelScale : 1f;
        float nativeHeight = roomBounds.size.y / curScale;

        // Целевая высота модели ~3.1 * рост игрока (~15.5-16 м при игроке 5 м, как в ИУЭФ при масштабе 3).
        // Если нативная модель уже нормального размера (например hall.glb 21 м), оставляем масштаб 1.
        float desiredScale = (nativeHeight >= playerHeight * 2.4f && nativeHeight <= playerHeight * 6.5f)
            ? 1f
            : Mathf.Clamp((playerHeight * 3.2f) / nativeHeight, 0.05f, 50f);

        // Округляем масштаб близкий к целому (например 2.98 -> 3.0) для аккуратных чисел
        float nearestHalf = Mathf.Round(desiredScale * 2f) * 0.5f;
        if (nearestHalf >= 0.5f && Mathf.Abs(desiredScale - nearestHalf) / desiredScale < 0.06f)
            desiredScale = nearestHalf;

        bool scaleChanged = Mathf.Abs(desiredScale - curScale) / Mathf.Max(curScale, 0.01f) > 0.05f;
        if (scaleChanged)
        {
            SetRoomModelScale(desiredScale);
            Physics.SyncTransforms();
            TryGetRoomModelBounds(out roomBounds);
        }

        float floorY;
        if (!TryGetRoomFloorY(out floorY)) floorY = 0f;

        Bounds doorBounds;
        bool hasDoor = TryFindDoorBounds(out doorBounds);

        Vector3 inward;
        Vector3 portalPos;
        Vector3 portalScale;
        Vector3 spawnPos;

        if (hasDoor)
        {
            // Направление от двери внутрь комнаты (по горизонтали, привязываем к ближайшей оси)
            Vector3 toCenter = roomBounds.center - doorBounds.center;
            toCenter.y = 0f;
            if (Mathf.Abs(toCenter.x) > Mathf.Abs(toCenter.z))
                inward = new Vector3(Mathf.Sign(toCenter.x), 0f, 0f);
            else
                inward = new Vector3(0f, 0f, toCenter.z == 0f ? -1f : Mathf.Sign(toCenter.z));

            bool alongZ = Mathf.Abs(inward.z) > 0.5f;
            float doorWidth = alongZ ? doorBounds.size.x : doorBounds.size.z;
            float doorDepth = alongZ ? doorBounds.size.z : doorBounds.size.x;
            float doorHeight = Mathf.Max(doorBounds.size.y, playerHeight * 1.3f);

            // Зона портала чуть выступает внутрь комнаты перед полотном двери, чтобы луч Interactor всегда попадал в неё первым
            float thickness = Mathf.Max(doorDepth + 0.5f, 0.8f);
            portalPos = new Vector3(
                doorBounds.center.x + inward.x * 0.25f,
                Mathf.Max(doorBounds.center.y, floorY + doorHeight * 0.5f),
                doorBounds.center.z + inward.z * 0.25f);

            portalScale = alongZ
                ? new Vector3(Mathf.Max(doorWidth, 3.0f), doorHeight, thickness)
                : new Vector3(thickness, doorHeight, Mathf.Max(doorWidth, 3.0f));

            float roomSpan = alongZ ? roomBounds.size.z : roomBounds.size.x;
            float spawnDist = Mathf.Clamp(roomSpan * 0.18f, 4.0f, 7.5f);
            spawnPos = new Vector3(
                doorBounds.center.x + inward.x * spawnDist,
                floorY + playerHeight * 0.5f + 0.35f,
                doorBounds.center.z + inward.z * spawnDist);
        }
        else
        {
            // В модели нет узла двери: ставим выход вплотную к задней (+Z) стене, а не в центре комнаты
            inward = Vector3.back;
            float doorH = Mathf.Min(roomBounds.size.y * 0.65f, playerHeight * 1.75f);
            float doorW = Mathf.Min(roomBounds.size.x * 0.3f, 6.0f);
            portalPos = new Vector3(roomBounds.center.x, floorY + doorH * 0.5f, roomBounds.max.z - 0.6f);
            portalScale = new Vector3(Mathf.Max(doorW, 2.5f), Mathf.Max(doorH, 4.5f), 0.6f);

            float spawnDist = Mathf.Clamp(roomBounds.size.z * 0.22f, 3.5f, 7.0f);
            spawnPos = new Vector3(roomBounds.center.x, floorY + playerHeight * 0.5f + 0.35f, roomBounds.max.z - spawnDist);
        }

        // Обновляем объект портала выхода в данных и в сцене
        ObjectData exitData = null;
        if (Data.objects != null)
        {
            foreach (ObjectData o in Data.objects)
            {
                if (o != null && o.type == "portal" && (o.id == "exit" || o.id == "exit_to_hall"))
                {
                    exitData = o;
                    break;
                }
            }
        }

        bool shapeChanged = false;
        if (exitData != null)
        {
            string targetShape = hasDoor ? "none" : "cube";
            if (!string.Equals(exitData.shape, targetShape, System.StringComparison.OrdinalIgnoreCase))
                shapeChanged = true;
            exitData.shape = targetShape;
            exitData.pos = ToArray(portalPos);
            exitData.rot = new float[] { 0f, 0f, 0f };
            exitData.scale = ToArray(portalScale);

            if (roomRoot != null)
            {
                foreach (RoomObject ro in roomRoot.GetComponentsInChildren<RoomObject>())
                {
                    if (ro != null && ro.data == exitData)
                    {
                        ro.transform.localPosition = portalPos;
                        ro.transform.localEulerAngles = Vector3.zero;
                        ro.transform.localScale = portalScale;
                        break;
                    }
                }
            }
        }

        Data.spawn = ToArray(spawnPos);
        Data.spawnYaw = Round(Mathf.Atan2(inward.x, inward.z) * Mathf.Rad2Deg);

        Physics.SyncTransforms();
        MovePlayerToSpawn(Data);
        return scaleChanged || shapeChanged;
    }

    // Если в старом JSON комнаты (например ИУЭФ) портал выхода (exit / exit_to_hall) стоит далеко от реальной 3D-двери
    // (висит посреди зала), автоматически подтягиваем его прямо на полотно двери.
    void FixOrphanedExitPortal(Transform root, RoomData d)
    {
        if (root == null || roomModelRoot == null || d == null || d.objects == null) return;

        Bounds roomBounds;
        Bounds doorBounds;
        if (!TryGetRoomModelBounds(out roomBounds)) return;
        if (!TryFindDoorBounds(out doorBounds)) return;

        float floorY;
        if (!TryGetRoomFloorY(out floorY)) floorY = 0f;
        float playerHeight = GetPlayerWorldHeight();

        foreach (RoomObject ro in root.GetComponentsInChildren<RoomObject>(true))
        {
            if (ro == null || ro.data == null) continue;
            ObjectData o = ro.data;
            if (!string.IsNullOrEmpty(o.model)) continue; // настоящую 3D-дверь (Museum_Door.glb) не трогаем
            if (!string.Equals(o.type, "portal", System.StringComparison.OrdinalIgnoreCase)) continue;
            if (!string.Equals(o.id, "exit", System.StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(o.id, "exit_to_hall", System.StringComparison.OrdinalIgnoreCase)) continue;

            Vector3 flatDiff = ro.transform.position - doorBounds.center;
            flatDiff.y = 0f;
            if (flatDiff.magnitude <= 3.5f) continue;

            Vector3 toCenter = roomBounds.center - doorBounds.center;
            toCenter.y = 0f;
            Vector3 inward = Mathf.Abs(toCenter.x) > Mathf.Abs(toCenter.z)
                ? new Vector3(Mathf.Sign(toCenter.x), 0f, 0f)
                : new Vector3(0f, 0f, toCenter.z == 0f ? -1f : Mathf.Sign(toCenter.z));

            bool alongZ = Mathf.Abs(inward.z) > 0.5f;
            float doorWidth = alongZ ? doorBounds.size.x : doorBounds.size.z;
            float doorDepth = alongZ ? doorBounds.size.z : doorBounds.size.x;
            float doorHeight = Mathf.Max(doorBounds.size.y, playerHeight * 1.3f);
            float thickness = Mathf.Max(doorDepth + 0.5f, 0.8f);

            Vector3 portalPos = new Vector3(
                doorBounds.center.x + inward.x * 0.25f,
                Mathf.Max(doorBounds.center.y, floorY + doorHeight * 0.5f),
                doorBounds.center.z + inward.z * 0.25f);

            Vector3 portalScale = alongZ
                ? new Vector3(Mathf.Max(doorWidth, 3.0f), doorHeight, thickness)
                : new Vector3(thickness, doorHeight, Mathf.Max(doorWidth, 3.0f));

            o.pos = ToArray(portalPos);
            o.rot = new float[] { 0f, 0f, 0f };
            o.scale = ToArray(portalScale);

            ro.transform.localPosition = portalPos;
            ro.transform.localEulerAngles = Vector3.zero;
            ro.transform.localScale = portalScale;
            Debug.Log($"[RoomLoader] Портал выхода '{o.id}' в комнате '{d.id}' автоматически выровнен по двери ({portalPos}).");
        }
    }

    public void SetRoomModelScale(float s)
    {
        if (Data == null) return;
        Data.roomModelScale = new float[] { s, s, s };
        if (roomModelRoot != null) roomModelRoot.localScale = Vector3.one * s;
    }

    // Запоминает, где стоит игрок, как точку появления в этой комнате
    public void SetSpawnToPlayer()
    {
        if (Data == null || player == null) return;
        Data.spawn = ToArray(player.position);
        Data.spawnYaw = Round(player.eulerAngles.y);
        Data.needsSpawnSetup = false;
    }

    // Постановка спавна из режима «Свободный полёт»: луч вниз прижимает точку появления ровно к полу под ногами
    public Vector3 SetSpawnFromFreeFly(out bool snappedToFloor)
    {
        snappedToFloor = false;
        if (Data == null || player == null) return Vector3.zero;

        Vector3 targetPos = player.position;
        float halfH = GetPlayerWorldHeight() * 0.5f;

        RaycastHit[] hits = Physics.RaycastAll(player.position + Vector3.up * 0.5f, Vector3.down, 120f, ~0, QueryTriggerInteraction.Ignore);
        if (hits.Length > 0)
        {
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (RaycastHit h in hits)
            {
                if (h.collider == null) continue;
                if (h.collider.transform.IsChildOf(player)) continue;
                RoomObject ro = h.collider.GetComponentInParent<RoomObject>();
                if (ro != null && ro.data != null && (ro.data.shape ?? "").ToLowerInvariant() == "none") continue;
                targetPos = h.point + Vector3.up * (halfH + 0.15f);
                snappedToFloor = true;
                break;
            }
        }

        Data.spawn = ToArray(targetPos);
        Data.spawnYaw = Round(player.eulerAngles.y);
        Data.needsSpawnSetup = false;
        return targetPos;
    }

    // Ищет поверхность холста/экрана внутри 3D-модели (например Painting_Canvas в Framed_Painting.glb)
    public static Renderer FindCanvasRenderer(Transform root, bool allowFallbackToAny = false)
    {
        if (root == null) return null;
        Renderer[] rs = root.GetComponentsInChildren<Renderer>(true);
        foreach (Renderer r in rs)
        {
            if (r == null) continue;
            string n = r.name.ToLowerInvariant();
            if (n.Contains("painting_canvas") || n.Contains("canvas") || n.Contains("picture") || n.Contains("screen"))
                return r;
        }
        return (allowFallbackToAny && rs.Length > 0) ? rs[0] : null;
    }

    // Можно ли менять картинку на поверхности объекта в инспекторе (примитив или 3D-картина с полотном Painting_Canvas)
    public static bool HasEditableImageSurface(RoomObject ro)
    {
        if (ro == null || ro.data == null || !string.IsNullOrEmpty(ro.data.anchor)) return false;
        if (string.IsNullOrEmpty(ro.data.model))
            return (ro.data.shape ?? "").ToLowerInvariant() != "none";
        return FindCanvasRenderer(ro.transform, false) != null;
    }

    static bool ApplyTextureToObject(Transform root, Texture2D tex, Color fallbackColor, bool allowFallbackToAny)
    {
        Renderer r = FindCanvasRenderer(root, allowFallbackToAny);
        if (r == null) return false;

        Material mat = r.material;
        if (mat == null) return false;

        if (mat.HasProperty("baseColorTexture"))
        {
            mat.SetTexture("baseColorTexture", tex);
            if (mat.HasProperty("baseColorFactor"))
                mat.SetColor("baseColorFactor", tex != null ? Color.white : fallbackColor);
        }
        if (mat.HasProperty("_MainTex"))
        {
            mat.mainTexture = tex;
            if (mat.HasProperty("_Color"))
                mat.color = tex != null ? Color.white : fallbackColor;
        }
        return true;
    }

    // Мгновенно обновляет картинку на объекте (как на примитиве, так и на 3D-картине Framed_Painting.glb) без перезагрузки зала
    public async Task<bool> ApplyObjectImageAsync(RoomObject ro, string imagePath)
    {
        if (ro == null || ro.data == null) return false;
        ro.data.image = imagePath ?? "";
        bool isPrimitive = string.IsNullOrEmpty(ro.data.model);

        if (string.IsNullOrEmpty(imagePath))
            return ApplyTextureToObject(ro.transform, null, ParseColor(ro.data.color), isPrimitive);

        Texture2D tex = await MediaStore.LoadImageAsync(imagePath);
        if (this == null || ro == null || tex == null) return false;
        return ApplyTextureToObject(ro.transform, tex, ParseColor(ro.data.color), isPrimitive);
    }

    // Добавляет новый объект в текущую комнату (и в данные, и в сцену) и возвращает его
    public async Task<RoomObject> AddObject(ObjectData o)
    {
        if (roomRoot == null || Data == null) return null;

        List<ObjectData> list = new List<ObjectData>();
        if (Data.objects != null) list.AddRange(Data.objects);
        list.Add(o);
        Data.objects = list.ToArray();

        Transform root = roomRoot;
        await SpawnObject(o, root);
        if (root == null) return null;

        foreach (RoomObject ro in root.GetComponentsInChildren<RoomObject>())
            if (ro.data == o) return ro;

        // Если объект так и не создался, убираем его из Data.objects
        if (Data != null && Data.objects != null)
        {
            List<ObjectData> cleaned = new List<ObjectData>();
            foreach (ObjectData item in Data.objects)
                if (item != o) cleaned.Add(item);
            Data.objects = cleaned.ToArray();
        }
        return null;
    }

    // Удаляет объект из сцены и из данных комнаты
    public void RemoveObject(RoomObject ro)
    {
        if (ro == null) return;

        List<ObjectData> list = new List<ObjectData>();
        if (Data != null && Data.objects != null)
            foreach (ObjectData o in Data.objects)
                if (o != ro.data) list.Add(o);
        if (Data != null) Data.objects = list.ToArray();

        Destroy(ro.gameObject);
    }

    static float[] ToArray(Vector3 v)
    {
        return new float[] { Round(v.x), Round(v.y), Round(v.z) };
    }

    static float Round(float f)
    {
        return Mathf.Round(f * 1000f) / 1000f;
    }

    // ---------- вспомогательное ----------

    void ApplyTransform(Transform t, ObjectData o)
    {
        Vector3 pos = ToVector3(o.pos);
        Vector3 rot = ToVector3(o.rot);
        Vector3 scale = ToVector3(o.scale, Vector3.one);

        t.localPosition = IsFinite(pos) ? pos : Vector3.zero;
        t.localEulerAngles = IsFinite(rot) ? rot : Vector3.zero;
        if (!IsFinite(scale)) scale = Vector3.one;
        scale.x = Mathf.Max(0.01f, Mathf.Abs(scale.x));
        scale.y = Mathf.Max(0.01f, Mathf.Abs(scale.y));
        scale.z = Mathf.Max(0.01f, Mathf.Abs(scale.z));
        t.localScale = scale;
    }

    static bool IsFinite(Vector3 v)
    {
        return !float.IsNaN(v.x) && !float.IsInfinity(v.x)
            && !float.IsNaN(v.y) && !float.IsInfinity(v.y)
            && !float.IsNaN(v.z) && !float.IsInfinity(v.z);
    }

    void SetPlayerControl(bool enabled)
    {
        if (player == null) return;
        FirstPersonController fpc = player.GetComponent<FirstPersonController>();
        if (fpc != null) fpc.enabled = enabled;
    }

    void MovePlayerToSpawn(RoomData d)
    {
        if (player == null) return;

        Vector3 spawnPos = ToVector3(d.spawn);

        // Гарантируем, что ноги персонажа не провалятся в пол при низком spawn.y
        CharacterController cc = player.GetComponent<CharacterController>();
        if (cc != null)
        {
            float halfHeight = (cc.height * 0.5f) * Mathf.Abs(player.lossyScale.y);
            float floorY;
            if (TryGetRoomFloorY(out floorY))
            {
                float minSafeY = floorY + halfHeight + 0.2f;
                if (spawnPos.y < minSafeY) spawnPos.y = minSafeY;
            }
            cc.enabled = false;
        }

        player.position = spawnPos;
        player.rotation = Quaternion.Euler(0f, d.spawnYaw, 0f);
        if (cc != null) cc.enabled = true;
    }

    static PrimitiveType ShapeToPrimitive(string shape)
    {
        switch ((shape ?? "").ToLower())
        {
            case "sphere": return PrimitiveType.Sphere;
            case "cylinder": return PrimitiveType.Cylinder;
            case "capsule": return PrimitiveType.Capsule;
            default: return PrimitiveType.Cube;
        }
    }

    static Vector3 ToVector3(float[] a, Vector3? fallback = null)
    {
        if (a == null || a.Length < 3) return fallback ?? Vector3.zero;
        return new Vector3(a[0], a[1], a[2]);
    }

    static Color ParseColor(string hex)
    {
        if (!string.IsNullOrEmpty(hex) && ColorUtility.TryParseHtmlString(hex, out Color c)) return c;
        return Color.white;
    }
}

// Метка на созданном объекте: хранит его данные из JSON
public class RoomObject : MonoBehaviour
{
    public ObjectData data;
}
