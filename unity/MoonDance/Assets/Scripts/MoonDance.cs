using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// 月下舞步：朵莉姆的方向鍵跳舞節奏遊戲（獨立的 Unity 程式）。
/// 選曲 → 音符從上往下落，落到判定線時按對應的方向鍵（← ↓ ↑ →）→ 結算評價（月／花／星／露）。
/// 她會依你按的方向擺出不同的舞姿。曲子都是原創，安靜、憂傷、空洞。
/// 命令列：-outfit N（衣服）、-result path（把成績寫成 JSON，給桌寵加心情）。
/// 操作：↑↓ 選曲、Enter 開始、Tab 換衣服、[ ] 調整延遲、Esc 返回／離開。
/// </summary>
public class MoonDance : MonoBehaviour
{
    public const int W = 400, H = 250, Zoom = 2;
    const float LaneX0 = 236, LaneW = 36, JudgeY = 44, Speed = 170f;
    const float Perfect = 0.07f, Good = 0.14f, MissAfter = 0.18f;

    [Serializable] class Song { public string name, title, desc; public float bpm; public float[][] notes; }
    [Serializable] class SongFile { public SongRaw[] songs; }
    [Serializable] class SongRaw { public string name, title, desc; public float bpm; public List<NotePair> notes; }
    [Serializable] class NotePair { public float t; public int d; }

    class Note { public float t; public int d; public bool done; public SpriteRenderer sr; }
    class Fx { public float x, y, vx, vy, life; public SpriteRenderer sr; }

    enum Mode { Select, Play, Result }
    Mode mode = Mode.Select;

    readonly List<(string name, string title, string desc, float bpm, List<(float t, int d)> notes)> songs = new List<(string, string, string, float, List<(float, int)>)>();
    readonly List<Note> notes = new List<Note>();
    readonly List<Fx> fxs = new List<Fx>();
    readonly List<(SpriteRenderer sr, float vx, float vy, float ph)> petals = new List<(SpriteRenderer, float, float, float)>();
    readonly SpriteRenderer[] receptors = new SpriteRenderer[4];
    readonly float[] flash = new float[4];

    Transform world;
    Character her;
    AudioSource src;
    Sprite arrow, arrowHollow;
    int sel, outfit, outfitCount = 1;
    double startDsp;
    float offset, songLen;
    int combo, maxCombo, perfect, good, miss, score;
    string judge = "";
    float judgeT, poseT, hop, lean;
    int pose = -1;
    string resultPath = "";
    bool wroteResult;

    static readonly string[] Dirs = { "←", "↓", "↑", "→" };
    static readonly int[] Rot = { 90, 180, 0, -90 };
    static readonly KeyCode[][] Keys =
    {
        new[] { KeyCode.LeftArrow, KeyCode.A }, new[] { KeyCode.DownArrow, KeyCode.S },
        new[] { KeyCode.UpArrow, KeyCode.W }, new[] { KeyCode.RightArrow, KeyCode.D },
    };

    static readonly Color Ink = Pix.C(14, 14, 34), Border = Pix.C(150, 140, 200), Text = Pix.C(236, 232, 255),
        Cream = Pix.C(255, 248, 206), Dim = Pix.C(160, 154, 200), Lav = Pix.C(206, 196, 255);

    void Awake()
    {
        var args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++)
        {
            if (args[i] == "-outfit") int.TryParse(args[i + 1], out outfit);
            else if (args[i] == "-result") resultPath = args[i + 1];
        }
        Application.targetFrameRate = 120;
        QualitySettings.vSyncCount = 0;
        Screen.SetResolution(W * Zoom, H * Zoom, FullScreenMode.Windowed);
        var cam = new GameObject("Camera") { tag = "MainCamera" }.AddComponent<Camera>();
        cam.gameObject.AddComponent<AudioListener>();
        cam.orthographic = true;
        cam.orthographicSize = H / 2f;
        cam.transform.position = new Vector3(W / 2f, H / 2f, -10);
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Pix.C(8, 7, 20);
    }

    void Start()
    {
        world = new GameObject("World").transform;
        src = gameObject.AddComponent<AudioSource>();
        offset = PlayerPrefs.GetFloat("offset", 0f);
        LoadSongs();
        while (Resources.Load<Texture2D>("Pixel/outfit" + outfitCount + "/front") != null) outfitCount++;
        outfit = Mathf.Clamp(PlayerPrefs.GetInt("outfit", outfit), 0, outfitCount - 1);
        BuildStage();
        MakeHer();
        arrow = MakeArrow(true);
        arrowHollow = MakeArrow(false);
        for (int i = 0; i < 4; i++)
        {
            receptors[i] = Pix.Make("Receptor", arrowHollow, 5, world);
            receptors[i].transform.position = new Vector3(LaneCenter(i), JudgeY, 0);
            receptors[i].transform.rotation = Quaternion.Euler(0, 0, Rot[i]);
        }
    }

    void LoadSongs()
    {
        var ta = Resources.Load<TextAsset>("Dance/songs");
        if (ta == null) return;
        // JsonUtility 不支援巢狀陣列：notes 是 [[t, d], ...]，手動拆
        string json = ta.text;
        int idx = 0;
        while (true)
        {
            int n = json.IndexOf("\"name\"", idx, StringComparison.Ordinal);
            if (n < 0) break;
            string name = Str(json, n), title = Str(json, json.IndexOf("\"title\"", n, StringComparison.Ordinal));
            string desc = Str(json, json.IndexOf("\"desc\"", n, StringComparison.Ordinal));
            int b = json.IndexOf("\"bpm\"", n, StringComparison.Ordinal);
            float bpm = float.Parse(json.Substring(json.IndexOf(':', b) + 1, json.IndexOfAny(new[] { ',', '}' }, b) - json.IndexOf(':', b) - 1).Trim(),
                System.Globalization.CultureInfo.InvariantCulture);
            int ns = json.IndexOf("\"notes\"", n, StringComparison.Ordinal);
            int a0 = json.IndexOf('[', ns) + 1, depth = 1, k = a0;
            while (depth > 0) { if (json[k] == '[') depth++; else if (json[k] == ']') depth--; k++; }
            var list = new List<(float, int)>();
            foreach (var part in json.Substring(a0, k - a0 - 1).Split(new[] { "], [", "],[" }, StringSplitOptions.None))
            {
                var nums = part.Trim('[', ']', ' ').Split(',');
                if (nums.Length < 2) continue;
                list.Add((float.Parse(nums[0].Trim(), System.Globalization.CultureInfo.InvariantCulture), int.Parse(nums[1].Trim())));
            }
            songs.Add((name, title, desc, bpm, list));
            idx = k;
        }
    }

    static string Str(string json, int keyPos)
    {
        int c = json.IndexOf(':', keyPos);
        int q0 = json.IndexOf('"', c) + 1, q1 = json.IndexOf('"', q0);
        return json.Substring(q0, q1 - q0);
    }

    float LaneCenter(int i) => LaneX0 + LaneW * i + LaneW / 2f;

    // ------------------------------------------------------------ 舞台
    void BuildStage()
    {
        for (int i = 0; i < 10; i++)   // 夜色漸層
        {
            var band = Pix.Make("Sky", Pix.Dot, -20, world);
            band.color = Color.Lerp(Pix.C(40, 30, 70), Pix.C(8, 7, 20), i / 9f);
            band.transform.position = new Vector3(W / 2f, 40 + i * 21 + 10, 0);
            band.transform.localScale = new Vector3(W, 21, 1);
        }
        var rng = new System.Random(5);
        for (int i = 0; i < 50; i++)
        {
            var s = Pix.Make("Star", Pix.Dot, -19, world);
            float v = 0.4f + (float)rng.NextDouble() * 0.5f;
            s.color = new Color(v, v, Mathf.Min(1, v + 0.1f));
            s.transform.position = new Vector3(rng.Next(0, W), rng.Next(90, H), 0);
        }
        var moon = Pix.Make("Moon", Pix.Circle(13, Pix.C(226, 228, 214), Pix.C(204, 206, 194)), -18, world);
        moon.transform.position = new Vector3(60, H - 40, 0);
        var floor = Pix.Make("Floor", Pix.Dot, -10, world);
        floor.color = Pix.C(12, 10, 22);
        floor.transform.position = new Vector3(W / 2f, 20, 0);
        floor.transform.localScale = new Vector3(W, 40, 1);
        var edge = Pix.Make("Edge", Pix.Dot, -9, world);
        edge.color = Pix.C(70, 64, 110);
        edge.transform.position = new Vector3(W / 2f, 40, 0);
        edge.transform.localScale = new Vector3(W, 1, 1);
        // 聚光燈：從上方斜照到她站的地方
        var tex = new Texture2D(64, 128, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        for (int y = 0; y < 128; y++)
            for (int x = 0; x < 64; x++)
            {
                float half = 6 + 26 * (1 - y / 127f);
                float d = Mathf.Abs(x - 32) / half;
                float a = d < 1 ? (1 - d) * 0.16f * (0.5f + 0.5f * (1 - y / 127f)) : 0;
                tex.SetPixel(x, y, new Color(0.85f, 0.82f, 1f, Mathf.Round(a * 40) / 40));
            }
        tex.Apply();
        var spot = Pix.Make("Spot", Sprite.Create(tex, new Rect(0, 0, 64, 128), new Vector2(0.5f, 0f), 1f), -8, world);
        spot.transform.position = new Vector3(120, 36, 0);
        spot.transform.localScale = new Vector3(1.6f, 1.7f, 1);
        var flower = Pix.Load("moonflower_glow", new Vector2(0.5f, 0f));
        foreach (var fx in new[] { 20f, 52f, 190f, 214f })
        {
            var f = Pix.Make("Moonflower", flower, -7, world);
            f.transform.position = new Vector3(fx, 34, 0);
            f.transform.localScale = new Vector3(0.8f, 0.8f, 1);
        }
        // 車道
        for (int i = 0; i < 4; i++)
        {
            var lane = Pix.Make("Lane", Pix.Dot, -6, world);
            lane.color = new Color(0.1f, 0.09f, 0.2f, 0.75f);
            lane.transform.position = new Vector3(LaneCenter(i), H / 2f + 10, 0);
            lane.transform.localScale = new Vector3(LaneW - 2, H - 20, 1);
        }
        var line = Pix.Make("JudgeLine", Pix.Dot, -5, world);
        line.color = new Color(0.8f, 0.76f, 1f, 0.5f);
        line.transform.position = new Vector3(LaneX0 + LaneW * 2, JudgeY, 0);
        line.transform.localScale = new Vector3(LaneW * 4, 1, 1);
        // 飄落的花瓣
        var petal = MakePetal();
        for (int i = 0; i < 14; i++)
        {
            var p = Pix.Make("Petal", petal, -4, world);
            p.transform.position = new Vector3(rng.Next(0, 220), rng.Next(40, H), 0);
            petals.Add((p, (float)rng.NextDouble() * 6 - 3, -(8 + (float)rng.NextDouble() * 10), (float)rng.NextDouble() * 6));
        }
    }

    static Sprite MakePetal()
    {
        var t = new Texture2D(3, 2, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        var w = new Color(0.97f, 0.96f, 1f, 0.85f);
        t.SetPixels(new[] { Color.clear, w, w, w, w, Color.clear });
        t.Apply();
        return Sprite.Create(t, new Rect(0, 0, 3, 2), new Vector2(0.5f, 0.5f), 1f);
    }

    /// <summary>點陣箭頭（朝上）；filled＝落下的音符，否則是判定線上的空心箭頭。</summary>
    static Sprite MakeArrow(bool filled)
    {
        string[] rows =
        {
            ".......o.......", "......oxo......", ".....oxxxo.....", "....oxxxxxo....", "...oxxxxxxxo...",
            "..oxxxxxxxxxo..", ".oooooxxxoooooo", ".....oxxxo.....", ".....oxxxo.....", ".....oxxxo.....",
            ".....oxxxo.....", ".....oxxxo.....", ".....ooooo.....",
        };
        int h = rows.Length, w = rows[0].Length;
        var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                char c = rows[h - 1 - y][x];
                Color col = Color.clear;
                if (c == 'o') col = filled ? Pix.C(70, 60, 120) : Pix.C(150, 140, 200);
                else if (c == 'x') col = filled ? (y > h / 2 ? Pix.C(246, 244, 255) : Pix.C(212, 204, 250)) : new Color(0.4f, 0.37f, 0.6f, 0.35f);
                t.SetPixel(x, y, col);
            }
        t.Apply();
        return Sprite.Create(t, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 1f);
    }

    void MakeHer()
    {
        if (her != null) Destroy(her.gameObject);
        her = Character.Create(outfit, world);
        her.transform.localScale = new Vector3(2, 2, 1);
        her.FlapSpeed = 3f;
        her.FlapAmp = 0.2f;
    }

    // ------------------------------------------------------------ 遊戲流程
    float SongTime => (float)(AudioSettings.dspTime - startDsp) - offset;

    void StartSong()
    {
        var s = songs[sel];
        var clip = Resources.Load<AudioClip>("Audio/rhythm_" + s.name);
        foreach (var n in notes) if (n.sr) Destroy(n.sr.gameObject);
        notes.Clear();
        foreach (var (t, d) in s.notes) notes.Add(new Note { t = t, d = d });
        combo = maxCombo = perfect = good = miss = score = 0;
        judge = "";
        wroteResult = false;
        src.clip = clip;
        startDsp = AudioSettings.dspTime + 1.5;
        if (clip != null) { src.PlayScheduled(startDsp); songLen = clip.length; }
        else songLen = s.notes.Count > 0 ? s.notes[s.notes.Count - 1].t + 3 : 5;
        mode = Mode.Play;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        StepPetals(dt);
        StepFx(dt);
        StepHer(dt);
        for (int i = 0; i < 4; i++)
        {
            flash[i] = Mathf.Max(0, flash[i] - dt * 4);
            receptors[i].color = Color.Lerp(Color.white, Pix.C(255, 248, 206), flash[i]);
            float sc = 1 + 0.25f * flash[i];
            receptors[i].transform.localScale = new Vector3(sc, sc, 1);
        }
        if (mode == Mode.Play) StepPlay();
    }

    void StepPlay()
    {
        float st = SongTime;
        for (int d = 0; d < 4; d++)
        {
            bool down = Input.GetKeyDown(Keys[d][0]) || Input.GetKeyDown(Keys[d][1]);
            if (!down) continue;
            flash[d] = 0.5f;
            Note best = null;
            foreach (var n in notes)
                if (!n.done && n.d == d && Mathf.Abs(n.t - st) <= Good && (best == null || Mathf.Abs(n.t - st) < Mathf.Abs(best.t - st))) best = n;
            if (best == null) continue;
            float err = Mathf.Abs(best.t - st);
            best.done = true;
            if (best.sr) { Destroy(best.sr.gameObject); best.sr = null; }
            combo++;
            maxCombo = Mathf.Max(maxCombo, combo);
            if (err <= Perfect) { perfect++; score += 100 + Mathf.Min(combo, 50) * 2; Judge("完美"); }
            else { good++; score += 50 + Mathf.Min(combo, 50); Judge("不錯"); }
            flash[d] = 1f;
            Burst(LaneCenter(d), JudgeY, err <= Perfect ? Cream : Lav);
            Pose(d);
        }
        foreach (var n in notes)
        {
            if (n.done) continue;
            if (st - n.t > MissAfter)
            {
                n.done = true;
                miss++;
                combo = 0;
                Judge("錯過");
                if (n.sr) { Destroy(n.sr.gameObject); n.sr = null; }
                continue;
            }
            float y = JudgeY + (n.t - st) * Speed;
            if (y > H + 10) continue;
            if (n.sr == null)
            {
                n.sr = Pix.Make("Note", arrow, 6, world);
                n.sr.transform.rotation = Quaternion.Euler(0, 0, Rot[n.d]);
            }
            n.sr.transform.position = new Vector3(LaneCenter(n.d), Mathf.Round(y), 0);
        }
        if (st > songLen + 0.5f || (Input.GetKeyDown(KeyCode.Escape)))
        {
            bool quit = st <= songLen + 0.5f;
            src.Stop();
            foreach (var n in notes) if (n.sr) Destroy(n.sr.gameObject);
            if (quit) { mode = Mode.Select; return; }
            mode = Mode.Result;
            SaveBest();
            WriteResult();
        }
    }

    void Judge(string j) { judge = j; judgeT = Time.time; }

    int Total => Mathf.Max(1, perfect + good + miss);
    float Acc => (perfect + good * 0.6f) / Total;
    string Rank => Acc >= 0.95f ? "月" : Acc >= 0.85f ? "花" : Acc >= 0.7f ? "星" : "露";
    string RankLine => Rank switch
    {
        "月" => "……像月光一樣。完美。",
        "花" => "……花開了。很好看。",
        "星" => "……星星在看。還不錯。",
        _ => "……露水。下次再一起跳。",
    };

    void SaveBest()
    {
        string key = "best_" + songs[sel].name;
        if (score > PlayerPrefs.GetInt(key, 0)) { PlayerPrefs.SetInt(key, score); PlayerPrefs.SetString(key + "_rank", Rank); }
        PlayerPrefs.Save();
    }

    void WriteResult()
    {
        if (string.IsNullOrEmpty(resultPath) || wroteResult) return;
        wroteResult = true;
        try
        {
            File.WriteAllText(resultPath, "{\"rounds\":[{\"game\":\"dance\",\"score\":" + score + ",\"stars\":" + maxCombo
                                          + ",\"reached\":" + (Rank == "月" || Rank == "花" ? "true" : "false") + "}]}");
        }
        catch (Exception) { }
    }

    // ------------------------------------------------------------ 她的舞姿
    void Pose(int d)
    {
        pose = d;
        poseT = 0.32f;
        if (d == 2) hop = 1;
    }

    void StepHer(float dt)
    {
        poseT = Mathf.Max(0, poseT - dt);
        hop = Mathf.Max(0, hop - dt * 3.5f);
        float beat = 0;
        if (mode == Mode.Play && songs.Count > 0) beat = SongTime * songs[sel].bpm / 60f;
        int face = 0;
        float targetLean = Mathf.Sin(beat * Mathf.PI) * 3f;   // 平常隨著拍子輕輕搖
        float squash = 0;
        if (poseT > 0)
        {
            switch (pose)
            {
                case 0: face = -1; targetLean = 8; break;
                case 3: face = 1; targetLean = -8; break;
                case 1: squash = 0.9f; break;
            }
        }
        lean += (targetLean - lean) * Mathf.Min(1, dt * 14);
        her.Face = face;
        her.Squash = Mathf.Max(her.Squash - dt * 5, squash);
        her.FlapSpeed = hop > 0 ? 18 : 3;
        her.transform.position = new Vector3(120, 40 + Mathf.Round(Mathf.Sin(hop * Mathf.PI) * 14), 0);
        her.transform.rotation = Quaternion.Euler(0, 0, Mathf.Round(lean));
    }

    void StepPetals(float dt)
    {
        for (int i = 0; i < petals.Count; i++)
        {
            var (sr, vx, vy, ph) = petals[i];
            var p = sr.transform.position;
            p.x += (vx + Mathf.Sin(Time.time * 0.8f + ph) * 6) * dt;
            p.y += vy * dt;
            if (p.y < 38) { p.y = H + 4; p.x = UnityEngine.Random.Range(0, 220); }
            sr.transform.position = p;
        }
    }

    void Burst(float x, float y, Color c)
    {
        for (int i = 0; i < 7; i++)
        {
            float a = UnityEngine.Random.Range(0f, Mathf.PI * 2), s = UnityEngine.Random.Range(20f, 55f);
            var sr = Pix.Make("Fx", Pix.Dot, 8, world);
            sr.color = c;
            fxs.Add(new Fx { x = x, y = y, vx = Mathf.Cos(a) * s, vy = Mathf.Sin(a) * s, life = 0.35f, sr = sr });
        }
    }

    void StepFx(float dt)
    {
        fxs.RemoveAll(f =>
        {
            f.life -= dt;
            f.x += f.vx * dt;
            f.y += f.vy * dt;
            f.sr.transform.position = new Vector3(Mathf.Round(f.x), Mathf.Round(f.y), 0);
            if (f.life > 0) return false;
            Destroy(f.sr.gameObject);
            return true;
        });
    }

    // ------------------------------------------------------------ 介面
    float Z => Screen.height / (float)H;
    Rect R(float x, float y, float w, float h) => new Rect(x * Z, y * Z, w * Z, h * Z);
    GUIStyle L(Color c) => Pix.Label(Mathf.RoundToInt(11 * Z), c);

    void Frame(Rect r) => Pix.Box(r, Ink, Border);

    void OnGUI()
    {
        var e = Event.current;
        if (mode == Mode.Select) SelectGUI(e);
        else if (mode == Mode.Play) PlayGUI();
        else ResultGUI(e);
    }

    void SelectGUI(Event e)
    {
        Frame(R(8, 8, 204, 30));
        GUI.Label(R(14, 10, 200, 14), "月下舞步", L(Cream));
        GUI.Label(R(14, 23, 200, 14), "跟著拍子按 ← ↓ ↑ →", L(Dim));
        float y = 46;
        for (int i = 0; i < songs.Count; i++)
        {
            var r = R(8, y, 204, 40);
            bool on = i == sel;
            Pix.Box(r, on ? Pix.C(44, 38, 86) : Ink, on ? Pix.C(232, 210, 120) : Pix.C(96, 88, 150));
            GUI.Label(R(14, y + 3, 200, 14), (on ? "▶ " : "　") + songs[i].title + $"　{songs[i].bpm:0} BPM", L(on ? Cream : Text));
            GUI.Label(R(14, y + 17, 200, 14), songs[i].desc, L(Dim));
            string key = "best_" + songs[i].name;
            int b = PlayerPrefs.GetInt(key, 0);
            if (b > 0) GUI.Label(R(150, y + 3, 60, 14), PlayerPrefs.GetString(key + "_rank", "") + " " + b, L(Lav));
            if (e.type == EventType.MouseDown && r.Contains(e.mousePosition)) { if (sel == i) StartSong(); sel = i; e.Use(); }
            y += 44;
        }
        GUI.Label(R(8, H - 30, 300, 14), $"Enter 開始　Tab 換衣服　[ ] 延遲 {offset * 1000:+0;-0;0} ms　Esc 離開", L(Dim));
        if (e.type != EventType.KeyDown || songs.Count == 0) return;
        switch (e.keyCode)
        {
            case KeyCode.UpArrow: sel = (sel + songs.Count - 1) % songs.Count; e.Use(); break;
            case KeyCode.DownArrow: sel = (sel + 1) % songs.Count; e.Use(); break;
            case KeyCode.Return: case KeyCode.KeypadEnter: case KeyCode.Space: StartSong(); e.Use(); break;
            case KeyCode.Tab:
                outfit = (outfit + 1) % outfitCount;
                PlayerPrefs.SetInt("outfit", outfit);
                MakeHer();
                e.Use();
                break;
            case KeyCode.LeftBracket: offset -= 0.01f; PlayerPrefs.SetFloat("offset", offset); e.Use(); break;
            case KeyCode.RightBracket: offset += 0.01f; PlayerPrefs.SetFloat("offset", offset); e.Use(); break;
            case KeyCode.Escape: Application.Quit(); break;
        }
    }

    void PlayGUI()
    {
        var s = songs[sel];
        Frame(R(8, 8, 150, 30));
        GUI.Label(R(14, 10, 150, 14), s.title, L(Cream));
        GUI.Label(R(14, 23, 150, 14), "分數 " + score, L(Text));
        if (combo >= 3) GUI.Label(R(LaneX0, 60, 150, 14), combo + " 連擊", L(Lav));
        float jt = Time.time - judgeT;
        if (judge != "" && jt < 0.6f)
        {
            var c = judge == "完美" ? Cream : judge == "不錯" ? Lav : Pix.C(150, 140, 180);
            c.a = 1 - jt / 0.6f;
            var st = L(c);
            st.alignment = TextAnchor.MiddleCenter;
            GUI.Label(R(LaneX0, H - JudgeY - 40 - jt * 10, LaneW * 4, 16), judge, st);
        }
        float lead = (float)(startDsp - AudioSettings.dspTime);
        if (lead > 0) GUI.Label(R(LaneX0 + 40, 120, 100, 14), "……準備。", L(Dim));
    }

    void ResultGUI(Event e)
    {
        Frame(R(20, 40, 200, 150));
        GUI.Label(R(30, 46, 200, 14), songs[sel].title, L(Cream));
        GUI.Label(R(30, 66, 200, 14), "評價　" + Rank, L(Pix.C(232, 210, 120)));
        GUI.Label(R(30, 82, 200, 14), RankLine, L(Text));
        GUI.Label(R(30, 102, 200, 14), $"完美 {perfect}　不錯 {good}　錯過 {miss}", L(Text));
        GUI.Label(R(30, 118, 200, 14), $"最大連擊 {maxCombo}　準確 {Acc * 100:0}%", L(Text));
        GUI.Label(R(30, 134, 200, 14), "分數 " + score, L(Cream));
        GUI.Label(R(30, 164, 200, 14), "Enter 再跳一次　Esc 選曲", L(Dim));
        if (e.type != EventType.KeyDown) return;
        if (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.Space) { StartSong(); e.Use(); }
        else if (e.keyCode == KeyCode.Escape) { mode = Mode.Select; e.Use(); }
    }
}
