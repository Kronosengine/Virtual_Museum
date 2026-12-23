using System;
using System.Collections;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

public class LoadMosels : MonoBehaviour
{
    [SerializeField] private Button btn;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct OpenFileName
    {
        public int lStructSize;
        public IntPtr hwndOwner;
        public IntPtr hInstance;
        public string lpstrFilter;
        public string lpstrCustomFilter;
        public int nMaxCustFilter;
        public int nFilterIndex;
        public string lpstrFile;
        public int nMaxFile;
        public string lpstrFileTitle;
        public int nMaxFileTitle;
        public string lpstrInitialDir;
        public string lpstrTitle;
        public int Flags;
        public short nFileOffset;
        public short nFileExtension;
        public string lpstrDefExt;
        public IntPtr lCustData;
        public IntPtr lpfnHook;
        public string lpTemplateName;
        public IntPtr pvReserved;
        public int dwReserved;
        public int FlagsEx;
    }

    [DllImport("comdlg32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool GetOpenFileNameW(ref OpenFileName lpofn);

    private const int OFN_PATHMUSTEXIST = 0x00000800;
    private const int OFN_FILEMUSTEXIST = 0x00001000;
    private const int OFN_NOCHANGEDIR = 0x00000008;
    private void Start()
    {
        btn.onClick.AddListener(PickAndUploadGlb);
    }
    // Повесь на OnClick кнопки
    public void PickAndUploadGlb()
    {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        var ofn = new OpenFileName();
        ofn.lStructSize = Marshal.SizeOf(ofn);
        ofn.lpstrFilter = "GLB 3D Model (*.glb)\0*.glb\0All Files (*.*)\0*.*\0";
        ofn.lpstrFile = new string('\0', 1024);
        ofn.nMaxFile = ofn.lpstrFile.Length;
        ofn.lpstrTitle = "Выбери .glb файл";
        ofn.lpstrDefExt = "glb";
        ofn.Flags = OFN_PATHMUSTEXIST | OFN_FILEMUSTEXIST | OFN_NOCHANGEDIR;

        if (!GetOpenFileNameW(ref ofn))
            return;

        string filePath = ofn.lpstrFile.TrimEnd('\0');
        if (string.IsNullOrEmpty(filePath))
            return;

        StartCoroutine(UploadMultipartStream(filePath));
#else
        Debug.LogWarning("Нативный Win32-диалог доступен только на Windows.");
#endif
    }

    private IEnumerator UploadMultipartStream(string filePath)
    {
        string fileName = Path.GetFileName(filePath);
        string boundary = "----UnityBoundary" + Guid.NewGuid().ToString("N");

        string header =
            $"--{boundary}\r\n" +
            $"Content-Disposition: form-data; name=\"file\"; filename=\"{fileName}\"\r\n" +
            $"Content-Type: model/gltf-binary\r\n\r\n";
        string footer = $"\r\n--{boundary}--\r\n";

        byte[] headerBytes = Encoding.UTF8.GetBytes(header);
        byte[] footerBytes = Encoding.UTF8.GetBytes(footer);

        using var fileStream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read);
        long totalLength = headerBytes.Length + fileStream.Length + footerBytes.Length;

        byte[] body = new byte[totalLength];
        Buffer.BlockCopy(headerBytes, 0, body, 0, headerBytes.Length);

        int offset = headerBytes.Length;
        byte[] buffer = new byte[81920];
        int read;
        while ((read = fileStream.Read(buffer, 0, buffer.Length)) > 0)
        {
            Buffer.BlockCopy(buffer, 0, body, offset, read);
            offset += read;
        }
        Buffer.BlockCopy(footerBytes, 0, body, offset, footerBytes.Length);

        // Маршрут загрузки модели на сервере: POST /uploadModel
        using var req = new UnityWebRequest(AppConfig.URL + "/uploadModel", UnityWebRequest.kHttpVerbPOST);
        req.uploadHandler = new UploadHandlerRaw(body);
        req.uploadHandler.contentType = $"multipart/form-data; boundary={boundary}";
        req.downloadHandler = new DownloadHandlerBuffer();

        yield return req.SendWebRequest();

        if (req.result != UnityWebRequest.Result.Success)
        {
            Debug.LogError($"Upload error: {req.responseCode} | {req.error} | {req.downloadHandler.text}");
            _ = ShowNotification.Instance?.Show("Не удалось загрузить модель");
        }
        else
        {
            Debug.Log($"Uploaded: {req.downloadHandler.text}");
            _ = ModelStore.ReloadManifest();
            _ = ShowNotification.Instance?.Show("Модель загружена на сервер");
        }
    }
}
