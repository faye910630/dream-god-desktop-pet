using System;
using System.Runtime.InteropServices;
using UnityEngine;

/// <summary>
/// 夢境神明 Unity 程式的進入點。命令列參數：
///   -home               月光花山谷（桌寵雙擊打開的主畫面）
///   -game cloud|stars|shooter|sheep|light|fish|candy
///                       雲端之夢／星屑之詩／泡影夜航／數綿羊・入夢／月光導流／夜湖釣星／星星糖工坊（打包）
///   -outfit N           衣服編號（對應 Resources/outfits.json）
///   -result path        遊戲結束時把成績寫到這個 JSON 檔（給桌寵讀）
///   -data dir           桌寵的存檔資料夾（山谷用來跟桌面上的她同步）
///   -talk               山谷打開後直接進入對話
/// 場景裡只有一個掛著 Boot 的物件，其餘全部在執行時用程式產生。
/// </summary>
public class Boot : MonoBehaviour
{
    public static string Game = "cloud";
    public static int Outfit = 0;
    public static string ResultPath = "";
    public static string DataDir = "";
    public static bool Talk;
    public static bool Raise;   // -raise：山谷打開後直接進入養成畫面
    public static bool Schedule;   // -schedule：直接打開每週行程表
    string shotPath = "";
    float shotDelay = 4f;

    [DllImport("user32.dll")] static extern IntPtr GetActiveWindow();
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool SetWindowText(IntPtr h, string s);

    void Awake()
    {
        var args = Environment.GetCommandLineArgs();
        bool home = Array.IndexOf(args, "-home") >= 0;
        Talk = Array.IndexOf(args, "-talk") >= 0;
        Raise = Array.IndexOf(args, "-raise") >= 0;
        Schedule = Array.IndexOf(args, "-schedule") >= 0;
        for (int i = 0; i < args.Length - 1; i++)
        {
            if (args[i] == "-game") Game = args[i + 1];
            else if (args[i] == "-outfit") int.TryParse(args[i + 1], out Outfit);
            else if (args[i] == "-result") ResultPath = args[i + 1];
            else if (args[i] == "-data") DataDir = args[i + 1];
            else if (args[i] == "-shot") shotPath = args[i + 1];   // 測試用：幾秒後存截圖並結束
            else if (args[i] == "-shotdelay") float.TryParse(args[i + 1], out shotDelay);
        }
        if (home) Game = "home";

        Application.targetFrameRate = 60;
        QualitySettings.vSyncCount = 0;
        int w = home ? Home.W * Home.Zoom : GameView.W * GameView.Zoom;
        int h = home ? Home.H * Home.Zoom : GameView.H * GameView.Zoom;
        Screen.SetResolution(w, h, FullScreenMode.Windowed);

        var camGo = new GameObject("Camera") { tag = "MainCamera" };
        var cam = camGo.AddComponent<Camera>();
        camGo.AddComponent<AudioListener>();   // 沒有聽者就完全不會出聲（BGM、音效）
        cam.orthographic = true;
        float vw = home ? Home.W : GameView.W, vh = home ? Home.H : GameView.H;
        cam.orthographicSize = vh / 2f;
        cam.transform.position = new Vector3(vw / 2f, vh / 2f, -10f);
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.black;

        gameObject.AddComponent<GameInput>();
        if (!string.IsNullOrEmpty(shotPath)) StartCoroutine(Shot());
        if (home) gameObject.AddComponent<Home>();
        else if (Game == "stars") gameObject.AddComponent<StarCatch>();
        else if (Game == "shooter") gameObject.AddComponent<Shooter>();
        else if (Game == "sheep") gameObject.AddComponent<SheepCount>();
        else if (Game == "light") gameObject.AddComponent<MoonLight>();
        else if (Game == "fish") gameObject.AddComponent<StarFishing>();
        else if (Game == "candy") gameObject.AddComponent<CandyPack>();
        else gameObject.AddComponent<CloudJump>();
        if (!home) gameObject.AddComponent<GameMusic>();
        StartCoroutine(Title(home ? "無夢之夢・月光花山谷 — 朵莉姆" : GameTitle(Game) + " — 朵莉姆"));
    }

    public static string GameTitle(string g) => g switch
    {
        "stars" => "星屑之詩",
        "shooter" => "泡影夜航",
        "sheep" => "數綿羊・入夢",
        "light" => "月光導流",
        "fish" => "夜湖釣星",
        "candy" => "星星糖工坊",
        _ => "雲端之夢",
    };

    System.Collections.IEnumerator Title(string title)
    {
        yield return null;
        yield return null;
#if !UNITY_EDITOR
        var h = GetActiveWindow();
        if (h != IntPtr.Zero) SetWindowText(h, title);
#endif
    }

    System.Collections.IEnumerator Shot()
    {
        yield return new WaitForSeconds(shotDelay);
        yield return new WaitForEndOfFrame();
        ScreenCapture.CaptureScreenshot(shotPath);
        yield return new WaitForSeconds(0.5f);
        Application.Quit();
    }
}

/// <summary>畫面尺寸：遊戲內以「點陣格」為單位，1 格 = 1 world unit。</summary>
public static class GameView
{
    public const int W = 240;
    public const int H = 360;
    public const int Zoom = 2;
}

/// <summary>小遊戲的 BGM：每個遊戲一首（Resources/Audio/bgm_遊戲名），循環播放；按 M 開關（會記住）。</summary>
public class GameMusic : MonoBehaviour
{
    AudioSource src;

    void Start()
    {
        src = gameObject.AddComponent<AudioSource>();
        src.clip = Resources.Load<AudioClip>("Audio/bgm_" + Boot.Game);
        src.loop = true;
        src.volume = 0.5f;
        if (src.clip != null && PlayerPrefs.GetInt("game_music", 1) == 1) src.Play();
    }

    void OnGUI()
    {
        var e = Event.current;
        if (e.type != EventType.KeyDown || e.keyCode != KeyCode.M || src.clip == null) return;
        bool on = !src.isPlaying;
        if (on) src.Play(); else src.Stop();
        PlayerPrefs.SetInt("game_music", on ? 1 : 0);
        PlayerPrefs.Save();
    }
}
