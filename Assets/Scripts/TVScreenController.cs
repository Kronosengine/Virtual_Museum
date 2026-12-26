using System;
using UnityEngine;
using UnityEngine.Video;

// Спецобъект «ТВ-экран» (specialType = "tv_screen"):
// - Строит чистый 3D-экран (настенный или на стойке) в корпусе Sony/Panasonic Cassette-Futurism
// - Поддерживает обложку-превью, тихую предбуферизацию видео с сервера (/media/videos/...),
//   режим «Автовоспроизведение при подходе (≤ 2 м)» (при отходе — пауза и возврат превью)
//   и режим «Сразу при входе в зал», повтор, громкость и открытие во весь экран (F).
public class TVScreenController : MonoBehaviour
{
    [Serializable]
    public class TVConfig
    {
        public string videoPath = "";
        public string previewImagePath = "";
        public bool proximityMode = true;    // true = играть при подходе на triggerDistance, false = сразу при входе
        public bool manualOnly = false;      // true = автовоспроизведение выключено (запуск только вручную по E или F)
        public float triggerDistance = 2.0f; // дистанция в метрах от экрана
        public bool loop = true;
        public float volume = 0.70f;
        public bool floorStand = false;      // false = настенный экран, true = напольная стойка
    }

    private ObjectData data;
    private TVConfig cfg = new TVConfig();

    private Renderer screenRenderer;
    private Material screenMat;
    private GameObject standGroup;
    private Collider proximityCollider;
    private Transform playerTransform;

    private VideoPlayer videoPlayer;
    private AudioSource audioSource;
    private RenderTexture videoRt;
    private Texture2D previewTex;
    private Texture2D placeholderTex;

    private string loadedVideoPath = "";
    private string loadedPreviewPath = "";
    private bool videoReady;
    private bool userPaused;
    private bool proximityInside;
    private bool pausedForFullscreen;

    public TVConfig Config => cfg;
    public bool IsPlaying => videoPlayer != null && videoPlayer.isPlaying;

    public static GameObject BuildProceduralShell(string name)
    {
        GameObject root = new GameObject(name);

        // Тонкий тёмно-графитовый корпус экрана (16:9, ширина 3.6 м × высота 2.08 м — отлично смотрится в музейных залах)
        Material bodyMat = new Material(Shader.Find("Standard"));
        bodyMat.color = new Color(0.11f, 0.12f, 0.145f, 1f);
        bodyMat.SetFloat("_Metallic", 0.35f);
        bodyMat.SetFloat("_Glossiness", 0.52f);

        Material metalMat = new Material(Shader.Find("Standard"));
        metalMat.color = new Color(0.76f, 0.75f, 0.72f, 1f);
        metalMat.SetFloat("_Metallic", 0.72f);
        metalMat.SetFloat("_Glossiness", 0.65f);

        // Задняя панель и рамка
        GameObject body = GameObject.CreatePrimitive(PrimitiveType.Cube);
        body.name = "TV_Body";
        Destroy(body.GetComponent<Collider>());
        body.transform.SetParent(root.transform, false);
        body.transform.localPosition = new Vector3(0f, 0f, 0f);
        body.transform.localScale = new Vector3(3.60f, 2.08f, 0.14f);
        body.GetComponent<Renderer>().sharedMaterial = bodyMat;

        // Тонкий серебристый кант снизу (в духе Sony Trinitron)
        GameObject trim = GameObject.CreatePrimitive(PrimitiveType.Cube);
        trim.name = "TV_SilverTrim";
        Destroy(trim.GetComponent<Collider>());
        trim.transform.SetParent(root.transform, false);
        trim.transform.localPosition = new Vector3(0f, -1.00f, 0.075f);
        trim.transform.localScale = new Vector3(3.56f, 0.06f, 0.02f);
        trim.GetComponent<Renderer>().sharedMaterial = metalMat;

        // Индикатор питания Sony Green
        GameObject led = GameObject.CreatePrimitive(PrimitiveType.Cube);
        led.name = "TV_PowerLed";
        Destroy(led.GetComponent<Collider>());
        led.transform.SetParent(root.transform, false);
        led.transform.localPosition = new Vector3(1.62f, -1.00f, 0.088f);
        led.transform.localScale = new Vector3(0.10f, 0.025f, 0.01f);
        Shader ledShader = Shader.Find("Unlit/Color") ?? Shader.Find("Sprites/Default") ?? Shader.Find("Standard");
        Material ledMat = new Material(ledShader);
        ledMat.color = MuseumUITheme.TapeGreen;
        led.GetComponent<Renderer>().sharedMaterial = ledMat;

        // Экран 16:9 на передней грани (+Z; при спавне разворачивается к зрителю)
        GameObject screen = GameObject.CreatePrimitive(PrimitiveType.Quad);
        screen.name = "TV_Screen";
        Destroy(screen.GetComponent<Collider>());
        screen.transform.SetParent(root.transform, false);
        screen.transform.localPosition = new Vector3(0f, 0.03f, 0.076f);
        screen.transform.localRotation = Quaternion.Euler(0f, 180f, 0f); // Quad лицевой стороной к +Z
        screen.transform.localScale = new Vector3(3.42f, 1.92f, 1f);

        // Опциональная напольная стойка (включается флагом floorStand)
        GameObject stand = new GameObject("TV_FloorStand");
        stand.transform.SetParent(root.transform, false);

        GameObject pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Destroy(pole.GetComponent<Collider>());
        pole.transform.SetParent(stand.transform, false);
        pole.transform.localPosition = new Vector3(0f, -1.75f, -0.02f);
        pole.transform.localScale = new Vector3(0.14f, 0.72f, 0.14f);
        pole.GetComponent<Renderer>().sharedMaterial = bodyMat;

        GameObject basePlate = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Destroy(basePlate.GetComponent<Collider>());
        basePlate.transform.SetParent(stand.transform, false);
        basePlate.transform.localPosition = new Vector3(0f, -2.47f, 0f);
        basePlate.transform.localScale = new Vector3(1.45f, 0.06f, 0.85f);
        basePlate.GetComponent<Renderer>().sharedMaterial = metalMat;

        BoxCollider box = root.AddComponent<BoxCollider>();
        box.center = new Vector3(0f, 0f, 0f);
        box.size = new Vector3(3.64f, 2.12f, 0.24f);

        return root;
    }

    public void Initialize(ObjectData objData)
    {
        data = objData;
        ParseConfig();

        Transform screenTr = FindChildByName(transform, "tv_screen");
        if (screenTr != null) screenRenderer = screenTr.GetComponent<Renderer>();
        if (screenRenderer == null) screenRenderer = RoomLoader.FindCanvasRenderer(transform, true);

        Transform standTr = FindChildByName(transform, "tv_floorstand");
        if (standTr != null) standGroup = standTr.gameObject;

        proximityCollider = GetComponent<Collider>();

        // Светящийся экранный материал (Unlit/Texture -> Sprites/Default -> Standard — гарантированно работает в standalone .exe!)
        Shader unlit = Shader.Find("Unlit/Texture") ?? Shader.Find("Sprites/Default") ?? Shader.Find("Standard");
        screenMat = new Material(unlit);
        screenMat.color = Color.white;
        placeholderTex = BuildStandbyTexture(512, 288);
        screenMat.mainTexture = placeholderTex;
        if (screenRenderer != null)
            screenRenderer.sharedMaterial = screenMat;

        ApplyConfigToHardware();
    }

    public void SaveConfigToData()
    {
        if (data == null) return;
        data.specialType = "tv_screen";
        data.specialJson = JsonUtility.ToJson(cfg);
        ApplyConfigToHardware();
    }

    void ParseConfig()
    {
        cfg = new TVConfig();
        if (data != null && !string.IsNullOrWhiteSpace(data.specialJson))
        {
            try { JsonUtility.FromJsonOverwrite(data.specialJson, cfg); }
            catch { }
        }
        if (cfg.triggerDistance < 1.0f) cfg.triggerDistance = 2.0f;
        cfg.volume = Mathf.Clamp01(cfg.volume);
    }

    public void ApplyConfigToHardware()
    {
        if (standGroup != null)
            standGroup.SetActive(cfg.floorStand);

        if (!string.Equals(loadedPreviewPath, cfg.previewImagePath ?? "", StringComparison.OrdinalIgnoreCase))
            _ = LoadPreviewAsync(cfg.previewImagePath ?? "");

        if (!string.Equals(loadedVideoPath, cfg.videoPath ?? "", StringComparison.OrdinalIgnoreCase))
            SetupVideoSource(cfg.videoPath ?? "");

        if (videoPlayer != null)
            videoPlayer.isLooping = cfg.loop;

        if (audioSource != null && videoPlayer != null && videoPlayer.isPlaying)
            audioSource.volume = cfg.volume;

        UpdatePlaybackState(true);
    }

    async System.Threading.Tasks.Task LoadPreviewAsync(string path)
    {
        loadedPreviewPath = path;
        if (string.IsNullOrEmpty(path))
        {
            previewTex = null;
            if (!IsPlaying && screenMat != null) screenMat.mainTexture = placeholderTex;
            return;
        }

        Texture2D tex = await MediaStore.LoadImageAsync(path);
        if (this == null) return;
        previewTex = tex;
        if (!IsPlaying && screenMat != null)
            screenMat.mainTexture = previewTex != null ? previewTex : placeholderTex;
    }

    void SetupVideoSource(string path)
    {
        loadedVideoPath = path;
        videoReady = false;
        userPaused = false;

        if (videoPlayer != null)
        {
            videoPlayer.prepareCompleted -= OnVideoPrepared;
            videoPlayer.errorReceived -= OnVideoError;
            videoPlayer.Stop();
        }

        if (string.IsNullOrEmpty(path))
        {
            ShowCoverTexture();
            return;
        }

        string url = MediaStore.BuildMediaUrl(path);
        if (string.IsNullOrEmpty(url)) return;

        if (audioSource == null)
        {
            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            audioSource.spatialBlend = 1f;
            audioSource.minDistance = 2f;
            audioSource.maxDistance = 16f;
            audioSource.rolloffMode = AudioRolloffMode.Linear;
        }
        audioSource.volume = 0f;

        if (videoPlayer == null) videoPlayer = gameObject.AddComponent<VideoPlayer>();
        videoPlayer.playOnAwake = false;
        videoPlayer.source = VideoSource.Url;
        videoPlayer.url = url;
        videoPlayer.isLooping = cfg.loop;
        videoPlayer.audioOutputMode = VideoAudioOutputMode.AudioSource;
        videoPlayer.SetTargetAudioSource(0, audioSource);

        if (videoRt == null)
        {
            videoRt = new RenderTexture(1280, 720, 0, RenderTextureFormat.ARGB32);
            videoRt.Create();
        }
        videoPlayer.renderMode = VideoRenderMode.RenderTexture;
        videoPlayer.targetTexture = videoRt;

        videoPlayer.prepareCompleted += OnVideoPrepared;
        videoPlayer.errorReceived += OnVideoError;
        // Тихая предбуферизация заранее — при подходе зрителя видео стартует мгновенно!
        videoPlayer.Prepare();
    }

    void OnVideoPrepared(VideoPlayer vp)
    {
        if (this == null) return;
        videoReady = true;
        if (vp.width > 0 && vp.height > 0)
        {
            int rw = (int)Mathf.Clamp(vp.width, 320, 1280);
            int rh = (int)Mathf.Clamp(vp.height, 180, 720);
            if (videoRt == null || videoRt.width != rw || videoRt.height != rh)
            {
                if (videoRt != null) { videoRt.Release(); Destroy(videoRt); }
                videoRt = new RenderTexture(rw, rh, 0, RenderTextureFormat.ARGB32);
                videoRt.Create();
                vp.targetTexture = videoRt;
            }
        }
        UpdatePlaybackState(true);
    }

    void OnVideoError(VideoPlayer vp, string msg)
    {
        Debug.LogWarning("[TVScreenController] Ошибка видео: " + msg);
        videoReady = false;
        ShowCoverTexture();
    }

    public void TogglePlayPause()
    {
        if (!videoReady || videoPlayer == null) return;
        if (videoPlayer.isPlaying)
        {
            userPaused = true;
            videoPlayer.Pause();
            if (audioSource != null) audioSource.volume = 0f;
            ShowCoverTexture();
        }
        else
        {
            userPaused = false;
            StartVideoNow();
        }
    }

    public void OpenFullscreen()
    {
        if (string.IsNullOrEmpty(cfg.videoPath)) return;
        if (videoPlayer != null && videoPlayer.isPlaying)
        {
            videoPlayer.Pause();
            if (audioSource != null) audioSource.volume = 0f;
            pausedForFullscreen = true;
        }
        string title = data != null && !string.IsNullOrEmpty(data.label) ? data.label : "Видеоролик";
        MediaViewerUI.OpenVideo(cfg.videoPath, title, data != null ? data.author : "", cfg.loop);
    }

    void Update()
    {
        if (pausedForFullscreen && !MediaViewerUI.IsOpen)
        {
            pausedForFullscreen = false;
            UpdatePlaybackState(true);
        }

        if (!videoReady || videoPlayer == null || pausedForFullscreen) return;
        UpdatePlaybackState(false);
    }

    void UpdatePlaybackState(bool force)
    {
        if (!videoReady || videoPlayer == null || pausedForFullscreen) return;
        if (RoomEditor.Active || ServerLoadingUI.IsFullCoverActive)
        {
            if (videoPlayer.isPlaying)
            {
                videoPlayer.Pause();
                if (audioSource != null) audioSource.volume = 0f;
            }
            return;
        }

        if (userPaused) return;

        // Режим без автовоспроизведения: видео не запускается само, только по нажатию E (TogglePlayPause) или F
        if (cfg.manualOnly)
        {
            if (force)
            {
                if (videoPlayer.isPlaying) videoPlayer.Pause();
                if (audioSource != null) audioSource.volume = 0f;
                ShowCoverTexture();
            }
            return;
        }

        bool shouldPlay;
        if (!cfg.proximityMode)
        {
            shouldPlay = true;
        }
        else
        {
            float dist = MeasureDistanceToPlayer();
            // Гистерезис +1.2 м, чтобы на границе 2 метров видео не дёргалось туда-сюда
            float threshold = proximityInside ? (cfg.triggerDistance + 1.2f) : cfg.triggerDistance;
            proximityInside = dist <= threshold;
            shouldPlay = proximityInside;
        }

        if (shouldPlay && !videoPlayer.isPlaying)
            StartVideoNow();
        else if (!shouldPlay && (videoPlayer.isPlaying || force))
        {
            if (videoPlayer.isPlaying) videoPlayer.Pause();
            if (audioSource != null) audioSource.volume = 0f;
            ShowCoverTexture();
        }
    }

    void StartVideoNow()
    {
        if (videoPlayer == null || !videoReady) return;
        if (screenMat != null && videoRt != null)
            screenMat.mainTexture = videoRt;
        if (audioSource != null)
            audioSource.volume = cfg.volume;
        videoPlayer.Play();
    }

    void ShowCoverTexture()
    {
        if (screenMat != null)
            screenMat.mainTexture = previewTex != null ? previewTex : placeholderTex;
    }

    float MeasureDistanceToPlayer()
    {
        if (playerTransform == null)
        {
            Camera cam = Camera.main;
            if (cam != null) playerTransform = cam.transform;
        }
        if (playerTransform == null) return 999f;

        Vector3 p = playerTransform.position;
        Vector3 nearest = proximityCollider != null ? proximityCollider.ClosestPoint(p) : transform.position;
        Vector3 flat = p - nearest;
        flat.y = 0f;
        return flat.magnitude;
    }

    void OnDestroy()
    {
        if (videoPlayer != null)
        {
            videoPlayer.prepareCompleted -= OnVideoPrepared;
            videoPlayer.errorReceived -= OnVideoError;
            videoPlayer.Stop();
        }
        if (videoRt != null)
        {
            videoRt.Release();
            Destroy(videoRt);
            videoRt = null;
        }
        if (placeholderTex != null) Destroy(placeholderTex);
        if (screenMat != null) Destroy(screenMat);
    }

    static Transform FindChildByName(Transform root, string lowerName)
    {
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            if (t != null && string.Equals(t.name, lowerName, StringComparison.OrdinalIgnoreCase)) return t;
        return null;
    }

    static Texture2D BuildStandbyTexture(int w, int h)
    {
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        Color[] px = new Color[w * h];
        Color bg = new Color(0.08f, 0.095f, 0.125f, 1f);
        for (int y = 0; y < h; y++)
        {
            bool stripe = y >= 18 && y <= 24;
            for (int x = 0; x < w; x++)
            {
                Color c = bg;
                if (stripe)
                {
                    float u = (float)x / w;
                    c = u < 0.25f ? MuseumUITheme.TapeRed
                      : (u < 0.50f ? MuseumUITheme.TapeOrange
                      : (u < 0.75f ? MuseumUITheme.TapeGreen : MuseumUITheme.TapeBlue));
                }
                else if ((y % 4) == 0)
                {
                    c = new Color(0.065f, 0.08f, 0.105f, 1f);
                }
                px[y * w + x] = c;
            }
        }
        tex.SetPixels(px);
        tex.Apply();
        return tex;
    }
}
