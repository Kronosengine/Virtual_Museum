using System;
using UnityEngine;
using UnityEngine.Video;

// Полноэкранный просмотрщик изображений и видеороликов с сервера (кнопка F и спецобъекты):
// - Картинки (.jpg/.png/.webp): загрузка через MediaStore.LoadImageAsync с сохранением пропорций + подпись/автор
// - Видеоролики (.mp4/.webm): потоковый стриминг с сервера (/media/videos/..., HTTP Range) через Unity VideoPlayer
//   с управлением Play/Pause (Пробел), перемоткой по таймлайну, громкостью и зацикливанием.
public class MediaViewerUI : MonoBehaviour
{
    private enum Mode { None, Image, Video }

    private static MediaViewerUI instance;

    public static bool IsOpen => instance != null && instance.mode != Mode.None;
    public static int LastClosedAtFrame { get; private set; } = -1;

    private Mode mode = Mode.None;
    private int openedAtFrame = -1;
    private string title = "";
    private string author = "";
    private string caption = "";
    private string statusText = "";

    private Texture2D shownImage;
    private bool loadingImage;

    private VideoPlayer videoPlayer;
    private AudioSource audioSource;
    private RenderTexture videoRt;
    private float volume = 0.85f;
    private bool muted;
    private bool loopVideo = true;

    private GUIStyle titleStyle, metaStyle, hintStyle;

    static MediaViewerUI EnsureInstance()
    {
        if (instance != null) return instance;
        GameObject go = new GameObject("MediaViewerUI");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<MediaViewerUI>();
        return instance;
    }

    public static void OpenImage(string mediaPath, string title, string author = "", string caption = "")
    {
        MediaViewerUI v = EnsureInstance();
        v.OpenImageInternal(mediaPath, title, author, caption);
    }

    public static void OpenVideo(string mediaPath, string title, string author = "", bool loop = true)
    {
        MediaViewerUI v = EnsureInstance();
        v.OpenVideoInternal(mediaPath, title, author, loop);
    }

    public static void Close(bool relockCursor = true)
    {
        if (instance != null && instance.mode != Mode.None)
            instance.CloseInternal(relockCursor);
    }

    async void OpenImageInternal(string mediaPath, string t, string a, string cap)
    {
        StopVideo();
        mode = Mode.Image;
        openedAtFrame = Time.frameCount;
        title = string.IsNullOrEmpty(t) ? "Изображение" : t;
        author = a ?? "";
        caption = cap ?? "";
        shownImage = null;
        loadingImage = true;
        statusText = "Загрузка изображения с сервера...";

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        Texture2D tex = await MediaStore.LoadImageAsync(mediaPath);
        if (this == null || mode != Mode.Image) return;

        loadingImage = false;
        shownImage = tex;
        statusText = tex == null ? "Не удалось загрузить изображение: " + mediaPath : "";
    }

    void OpenVideoInternal(string mediaPath, string t, string a, bool loop)
    {
        StopVideo();
        mode = Mode.Video;
        openedAtFrame = Time.frameCount;
        title = string.IsNullOrEmpty(t) ? "Видеоролик" : t;
        author = a ?? "";
        caption = "";
        loopVideo = loop;
        statusText = "Буферизация видео с сервера...";

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        string url = MediaStore.BuildMediaUrl(mediaPath);
        if (string.IsNullOrEmpty(url))
        {
            statusText = "Не указан файл видео.";
            return;
        }

        if (audioSource == null) audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.volume = muted ? 0f : volume;

        if (videoPlayer == null) videoPlayer = gameObject.AddComponent<VideoPlayer>();
        videoPlayer.playOnAwake = false;
        videoPlayer.source = VideoSource.Url;
        videoPlayer.url = url;
        videoPlayer.isLooping = loopVideo;
        videoPlayer.audioOutputMode = VideoAudioOutputMode.AudioSource;
        videoPlayer.SetTargetAudioSource(0, audioSource);

        if (videoRt == null)
        {
            videoRt = new RenderTexture(1280, 720, 0, RenderTextureFormat.ARGB32);
            videoRt.Create();
        }
        videoPlayer.renderMode = VideoRenderMode.RenderTexture;
        videoPlayer.targetTexture = videoRt;

        videoPlayer.prepareCompleted -= OnVideoPrepared;
        videoPlayer.errorReceived -= OnVideoError;
        videoPlayer.prepareCompleted += OnVideoPrepared;
        videoPlayer.errorReceived += OnVideoError;
        videoPlayer.Prepare();
    }

    void OnVideoPrepared(VideoPlayer vp)
    {
        if (mode != Mode.Video) return;
        statusText = "";
        if (vp.width > 0 && vp.height > 0)
        {
            int rw = (int)Mathf.Clamp(vp.width, 320, 1920);
            int rh = (int)Mathf.Clamp(vp.height, 240, 1080);
            if (videoRt == null || videoRt.width != rw || videoRt.height != rh)
            {
                if (videoRt != null) { videoRt.Release(); Destroy(videoRt); }
                videoRt = new RenderTexture(rw, rh, 0, RenderTextureFormat.ARGB32);
                videoRt.Create();
                vp.targetTexture = videoRt;
            }
        }
        vp.Play();
    }

    void OnVideoError(VideoPlayer vp, string msg)
    {
        statusText = "Ошибка видео: " + msg;
    }

    void StopVideo()
    {
        if (videoPlayer != null)
        {
            videoPlayer.prepareCompleted -= OnVideoPrepared;
            videoPlayer.errorReceived -= OnVideoError;
            videoPlayer.Stop();
        }
    }

    void CloseInternal(bool relockCursor)
    {
        StopVideo();
        mode = Mode.None;
        shownImage = null;
        LastClosedAtFrame = Time.frameCount;

        if (relockCursor && !MuseumAppUI.BlocksGameplayInput)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }

    void OnDestroy()
    {
        StopVideo();
        if (videoRt != null)
        {
            videoRt.Release();
            Destroy(videoRt);
            videoRt = null;
        }
        if (instance == this) instance = null;
    }

    void Update()
    {
        if (mode == Mode.None) return;

        // Защита от мгновенного закрытия тем же нажатием клавиши F, которым только что открыли просмотр
        if (Time.frameCount > openedAtFrame && (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.F)))
        {
            CloseInternal(true);
            return;
        }

        if (mode == Mode.Video && videoPlayer != null && videoPlayer.isPrepared && Input.GetKeyDown(KeyCode.Space))
        {
            if (videoPlayer.isPlaying) videoPlayer.Pause();
            else videoPlayer.Play();
        }

        if (audioSource != null)
            audioSource.volume = muted ? 0f : volume;
    }

    void EnsureStyles()
    {
        MuseumUITheme.EnsureInitialized();
        if (titleStyle != null) return;
        titleStyle = new GUIStyle(MuseumUITheme.ParchmentTitle) { fontSize = 18 };
        metaStyle = new GUIStyle(MuseumUITheme.HeaderBrass) { fontSize = 13 };
        hintStyle = new GUIStyle(MuseumUITheme.SmallCream) { fontSize = 12, alignment = TextAnchor.MiddleCenter };
    }

    void OnGUI()
    {
        if (mode == Mode.None || ServerLoadingUI.IsFullCoverActive) return;
        EnsureStyles();
        GUI.depth = -200;

        float w = Screen.width;
        float h = Screen.height;
        float topOffset = MuseumAppUI.IsTopBarVisible ? MuseumAppUI.TopBarHeight : 0f;

        GUI.color = new Color(0.03f, 0.04f, 0.06f, 0.80f);
        GUI.DrawTexture(new Rect(0f, topOffset, w, h - topOffset), Texture2D.whiteTexture);
        GUI.color = Color.white;

        float pw = Mathf.Clamp(w * 0.90f, 680f, 1480f);
        float ph = Mathf.Clamp((h - topOffset) * 0.90f, 460f, 920f);
        Rect panel = new Rect((w - pw) * 0.5f, topOffset + (h - topOffset - ph) * 0.5f, pw, ph);

        MuseumUITheme.DrawWoodPanel(panel, 0.92f, false);

        float hdrH = 44f;
        Rect hdr = new Rect(panel.x + 1.5f, panel.y + 1.5f, panel.width - 3f, hdrH);
        GUI.color = MuseumUITheme.CasingDark;
        GUI.DrawTexture(hdr, Texture2D.whiteTexture);
        GUI.color = Color.white;
        string prefix = mode == Mode.Video ? "ВИДЕО // " : "ИЗОБРАЖЕНИЕ // ";
        GUI.Label(new Rect(hdr.x + 18f, hdr.y, hdr.width - 96f, hdr.height), prefix + title.ToUpperInvariant(), titleStyle);

        if (GUI.Button(new Rect(panel.xMax - 40f, panel.y + 8f, 30f, 30f), "✕", MuseumUITheme.ButtonDanger))
        {
            CloseInternal(true);
            return;
        }
        MuseumUITheme.DrawCassetteRibbon(new Rect(hdr.x, hdr.yMax, hdr.width, 3f), 1f);

        float pad = 16f;
        float contentTop = hdr.yMax + 14f;
        float controlsH = mode == Mode.Video ? 74f : (string.IsNullOrWhiteSpace(author) && string.IsNullOrWhiteSpace(caption) ? 34f : 62f);
        Rect frame = new Rect(panel.x + pad, contentTop, panel.width - pad * 2f, panel.yMax - contentTop - controlsH - 12f);

        // Тёмная кино-подложка внутри светлого окна, чтобы фото и видео не слепили рамкой
        GUI.color = new Color(0.075f, 0.085f, 0.105f, 1f);
        GUI.DrawTexture(frame, Texture2D.whiteTexture);
        GUI.color = Color.white;

        if (mode == Mode.Image)
        {
            if (shownImage != null)
            {
                GUI.DrawTexture(frame, shownImage, ScaleMode.ScaleToFit);
            }
            else
            {
                GUIStyle wait = new GUIStyle(MuseumUITheme.ToastStyle) { alignment = TextAnchor.MiddleCenter };
                wait.normal.textColor = Color.white;
                GUI.Label(frame, loadingImage ? "ЗАГРУЗКА ИЗОБРАЖЕНИЯ..." : statusText, wait);
            }

            float fy = frame.yMax + 8f;
            if (!string.IsNullOrWhiteSpace(author))
            {
                GUI.Label(new Rect(panel.x + pad, fy, panel.width - pad * 2f, 20f), "АВТОР: " + author, metaStyle);
                fy += 20f;
            }
            if (!string.IsNullOrWhiteSpace(caption))
            {
                GUI.Label(new Rect(panel.x + pad, fy, panel.width - pad * 2f, 22f), caption, MuseumUITheme.SmallCream);
                fy += 22f;
            }
            GUI.Label(new Rect(panel.x + pad, panel.yMax - 28f, panel.width - pad * 2f, 20f), "F / Esc — закрыть", hintStyle);
        }
        else if (mode == Mode.Video)
        {
            if (videoPlayer != null && videoPlayer.isPrepared && videoRt != null)
            {
                GUI.DrawTexture(frame, videoRt, ScaleMode.ScaleToFit, false);
            }
            else
            {
                GUIStyle wait = new GUIStyle(MuseumUITheme.ToastStyle) { alignment = TextAnchor.MiddleCenter };
                wait.normal.textColor = Color.white;
                GUI.Label(frame, statusText, wait);
            }

            // Панель управления видео
            float cy = frame.yMax + 10f;
            bool prepared = videoPlayer != null && videoPlayer.isPrepared;
            double dur = prepared ? Math.Max(0.1, videoPlayer.length) : 1.0;
            double cur = prepared ? videoPlayer.time : 0.0;

            // Таймлайн-ползунок
            Rect timeR = new Rect(panel.x + pad, cy, 110f, 22f);
            GUI.Label(timeR, $"{FormatTime(cur)} / {FormatTime(dur)}", MuseumUITheme.SmallCream);

            Rect sliderR = new Rect(timeR.xMax + 8f, cy + 4f, panel.width - pad * 2f - 118f, 16f);
            float pos = (float)(cur / dur);
            float newPos = GUI.HorizontalSlider(sliderR, pos, 0f, 1f);
            if (prepared && Mathf.Abs(newPos - pos) > 0.008f)
                videoPlayer.time = newPos * dur;

            // Нижний ряд кнопок
            float by = cy + 28f;
            GUI.enabled = prepared;
            bool playing = prepared && videoPlayer.isPlaying;
            if (GUI.Button(new Rect(panel.x + pad, by, 124f, 32f), playing ? "❚❚ ПАУЗА" : "▸ ИГРАТЬ", MuseumUITheme.PrimaryCtaButton))
            {
                if (playing) videoPlayer.Pause();
                else videoPlayer.Play();
            }
            GUI.enabled = true;

            if (GUI.Button(new Rect(panel.x + pad + 132f, by, 108f, 32f), muted ? "ЗВУК: ВЫКЛ" : "ЗВУК: ВКЛ", MuseumUITheme.ButtonSmall))
                muted = !muted;

            GUI.Label(new Rect(panel.x + pad + 248f, by + 6f, 46f, 20f), "ГРОМ.", MuseumUITheme.SmallCream);
            volume = GUI.HorizontalSlider(new Rect(panel.x + pad + 296f, by + 9f, 110f, 16f), volume, 0f, 1f);

            if (GUI.Button(new Rect(panel.x + pad + 418f, by, 126f, 32f), loopVideo ? "ПОВТОР: ВКЛ" : "ПОВТОР: ВЫКЛ", loopVideo ? MuseumUITheme.ButtonFilterActive : MuseumUITheme.ButtonSmall))
            {
                loopVideo = !loopVideo;
                if (videoPlayer != null) videoPlayer.isLooping = loopVideo;
            }

            GUI.Label(new Rect(panel.xMax - 220f, by + 6f, 204f, 20f), "Пробел — пауза · F / Esc — закрыть", hintStyle);
        }
    }

    static string FormatTime(double sec)
    {
        if (double.IsNaN(sec) || sec < 0) sec = 0;
        int total = (int)sec;
        return $"{total / 60:D2}:{total % 60:D2}";
    }
}
