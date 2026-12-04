using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// 無夢之夢・月光花山谷（桌寵雙擊打開的主畫面）。
/// 養成遊戲風的版面：背景是永夜的月光花山谷、右側大張立繪、左側主選單、底部對話框與名牌。
/// 跟桌面上的她同步：讀桌寵寫的 home_state.json（照顧數值、衣服、她說的話），
/// 把要她做的事寫進 home_cmd.jsonl（桌寵每 0.15 秒讀一次並執行）。
/// </summary>
public class Home : MonoBehaviour
{
    public const int W = 400, H = 250, Zoom = 2;
    const float TypeCps = 22f;

    // ---- 同步
    [Serializable] class CareV { public float hunger = 80, clean = 80, mood = 80, energy = 80; }
    [Serializable] class Ev { public string time, title; }
    [Serializable] class ActS { public string id, name, kind, desc, @short; public int cost; }
    [Serializable] class RaiseS
    {
        public int[] stats; public string[] names; public int stress, petals, today;
        public string title; public string[] titles, schedule, diary; public ActS[] acts;
    }
    [Serializable] class State { public CareV v = new CareV(); public string outfit = ""; public string speech = ""; public float until; public bool sleeping; public bool calendar; public Ev[] events; public RaiseS raising; }
    State st = new State();
    float stateT;
    string lastSpeech = "";

    // ---- 畫面
    Transform world;
    SpriteRenderer bg;
    Sprite[] valley;
    Character her;
    int outfitIdx;
    string[] outfits = { "哥德黑（原本）" };
    float hop, t;
    readonly List<(SpriteRenderer sr, float vx, float vy, float life)> fx = new List<(SpriteRenderer, float, float, float)>();
    AudioSource bgm;
    bool musicOn = true;
    float duck;

    // ---- 選單與對話
    class Item { public string label; public Action act; public Item(string l, Action a) { label = l; act = a; } }
    List<Item> menu;
    string menuTitle = "";
    string dlgText = "……你來了。";
    float dlgT0;
    List<Item> choices;
    Action then;
    int sel;
    string input = "";
    float bubbleUntil;
    string bubble = "";

    static readonly string[] DreamTalk =
    {
        "……我在夢裡種花。月光花，只在夜裡開。",
        "……雲的上面，有很亮的星星。",
        "……夢裡下雪的時候，四周很安靜。",
        "……有時候會夢到你。……只是有時候。",
        "……山谷一直是晚上。我喜歡。",
        "……這首曲子，是山谷的風。",
        "……閉上眼睛，就聽得到花開的聲音。",
    };

    void Start()
    {
        var cam = Camera.main;
        cam.backgroundColor = Color.black;
        world = new GameObject("World").transform;
        valley = new Sprite[48];
        for (int i = 0; i < valley.Length; i++)
        {
            var tex = Resources.Load<Texture2D>($"Pet/valley/v{i:00}");
            if (tex == null) continue;
            tex.filterMode = FilterMode.Point;
            valley[i] = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), Vector2.zero, 0.5f);   // 2 倍
        }
        bg = Pix.Make("Valley", valley[0], -20, world);
        var on = Resources.Load<TextAsset>("outfits");
        if (on != null)
        {
            var names = JsonUtility.FromJson<Names>(on.text);
            if (names?.names != null && names.names.Length > 0) outfits = names.names;
        }
        outfitIdx = Mathf.Clamp(Boot.Outfit, 0, outfits.Length - 1);
        MakeHer();
        bgm = gameObject.AddComponent<AudioSource>();
        bgm.clip = Resources.Load<AudioClip>("Audio/bgm_valley");
        bgm.loop = true;
        bgm.volume = 0.55f;
        musicOn = PlayerPrefs.GetInt("home_music", 1) == 1;
        if (bgm.clip != null && musicOn) bgm.Play();
        MainMenu();
        if (Boot.Talk) TalkMenu("……你來了。");
        else Say(DateTime.Now.Hour >= 18 || DateTime.Now.Hour < 6 ? "……晚上好。山谷的花開了。" : "……你來了。這裡永遠是晚上。");
        ReadState();
        if (Boot.Raise) RaiseMenu();
        if (Boot.Schedule && Rz != null && Rz.stats != null) ScheduleMenu();
    }

    [Serializable] class Names { public string[] names; }

    void MakeHer()
    {
        if (her != null) Destroy(her.gameObject);
        her = Character.Create(outfitIdx, world);
        her.FlapSpeed = 2.4f;
        her.FlapAmp = 0.18f;
        her.transform.localScale = new Vector3(2, 2, 1);
    }

    // ------------------------------------------------------------ 同步
    string DataPath(string f) => string.IsNullOrEmpty(Boot.DataDir) ? null : Path.Combine(Boot.DataDir, f);

    void ReadState()
    {
        var p = DataPath("home_state.json");
        if (p == null || !File.Exists(p)) return;
        try
        {
            var s = JsonUtility.FromJson<State>(File.ReadAllText(p));
            if (s == null) return;
            st = s;
            int idx = Array.IndexOf(outfits, s.outfit);
            if (idx >= 0 && idx != outfitIdx) { outfitIdx = idx; MakeHer(); }
            if (!string.IsNullOrEmpty(s.speech) && s.speech != lastSpeech)
            {
                bubble = s.speech;
                bubbleUntil = Time.time + 2.5f + 0.12f * s.speech.Length;
            }
            lastSpeech = s.speech ?? "";
        }
        catch (Exception) { }
    }

    void Send(string json)
    {
        var p = DataPath("home_cmd.jsonl");
        if (p == null) return;
        try { File.AppendAllText(p, json + "\n"); } catch (Exception) { }
    }

    static string Esc(string s) => s.Replace("\\", "\\\\").Replace("\"", "\\\"");
    void Do(string act) => Send("{\"do\":\"" + act + "\"}");
    void Mood(int n) => Send("{\"mood\":" + n + "}");

    // ------------------------------------------------------------ 對話
    void Say(string text, List<Item> ch = null, Action next = null, bool speak = true)
    {
        if (speak) Send("{\"speak\":\"" + Esc(text) + "\"}");   // 桌寵用她的聲音念出來
        dlgText = text;
        dlgT0 = Time.time;
        choices = ch;
        then = next;
        sel = 0;
    }

    int Shown => Mathf.Min(dlgText.Length, (int)((Time.time - dlgT0) * TypeCps));
    bool Done => Shown >= dlgText.Length;

    void Advance()
    {
        if (!Done) { dlgT0 = -999; return; }
        if (choices != null && choices.Count > 0) { choices[sel].act(); return; }
        var n = then;
        then = null;
        n?.Invoke();
    }

    void TalkMenu(string prompt = "……還有嗎？")
    {
        Say(prompt, new List<Item>
        {
            new Item("最近好嗎？", AskStatus),
            new Item("說說夢的事", () => { Mood(3); Say(DreamTalk[UnityEngine.Random.Range(0, DreamTalk.Length)], null, () => TalkMenu()); }),
            new Item("（摸摸頭）", Pat),
            new Item("再見", () => Say("……嗯。再見。")),
        });
    }

    void AskStatus()
    {
        var v = st.v;
        string line = v.hunger < 30 ? "……肚子有點餓。星星糖……可以嗎？"
            : v.energy < 30 ? "……有點睏。"
            : v.clean < 30 ? "……想洗澡。"
            : v.mood < 40 ? "……還好。……陪我一下就好。"
            : "……還好。夢很安靜。";
        Mood(2);
        Say(line, null, () => TalkMenu());
    }

    void Pat()
    {
        Mood(4);
        Hearts(3);
        hop = 1;
        string[] lines = { "…………", "……頭髮會亂掉。", "……再一下下。", "……（閉上眼睛）" };
        Say(lines[UnityEngine.Random.Range(0, lines.Length)], null, () => TalkMenu());
    }

    void Act(string act, string line, bool music = false)
    {
        Do(act);
        hop = 1;
        if (music) duck = 25f;
        Say(line);
    }

    // ------------------------------------------------------------ 主選單（左側）
    void MainMenu()
    {
        showRaise = false;
        menuTitle = "";
        menu = new List<Item>
        {
            new Item("說話", () => TalkMenu("……嗯？")),
            new Item("照顧", CareMenu),
            new Item("一起玩", PlayMenu),
            new Item("小遊戲", GameMenu),
            new Item("換裝", WardrobeMenu),
            new Item("養成", RaiseMenu),
            new Item("音樂：" + (musicOn ? "開" : "關"), ToggleMusic),
            new Item("離開山谷", () => { Say("……嗯。我在桌面上等你。"); Invoke(nameof(Quit), 1.2f); }),
        };
    }

    void Sub(string title, List<Item> items)
    {
        menuTitle = title;
        items.Add(new Item("← 返回", MainMenu));
        menu = items;
    }

    void CareMenu() => Sub("照顧", new List<Item>
    {
        new Item("餵星星糖", () => Act("eat", "……開動。")),
        new Item("洗澡", () => Act("bath", "……洗。")),
        new Item("哄她睡覺", () => Act("sleep", "……晚安。")),
        new Item("叫醒", () => Act("wake", "……醒了。")),
    });

    void PlayMenu() => Sub("一起玩", new List<Item>
    {
        new Item("跳舞", () => Act("dance", "……跳。", true)),
        new Item("彈豎琴", () => Act("harp", "……彈一首。", true)),
        new Item("抱月光花", () => Act("plush", "……抱抱。")),
        new Item("許願", () => { Act("wish", "……願。"); Stars(); }),
        new Item("種月光花", () => Act("plant", "……種花。")),
    });

    void GameMenu() => Sub("小遊戲", new List<Item>
    {
        new Item("雲端之夢", () => Game("cloud", "……上去。")),
        new Item("星屑之詩", () => Game("stars", "……去接星屑。")),
        new Item("泡影夜航", () => Game("shooter", "……把惡夢趕走。")),
        new Item("月下舞步", () => Game("dance", "……一起跳舞。")),
        new Item("數綿羊・入夢", () => Game("sheep", "……數綿羊。")),
        new Item("月光導流", () => Game("light", "……把月光帶過去。")),
        new Item("夜湖釣星", () => Game("fish", "……去湖邊。")),
        new Item("星星糖工坊", () => Game("candy", "……來打包。")),
    });

    void Game(string kind, string line)
    {
        Send("{\"game\":\"" + kind + "\"}");
        Say(line);
    }

    void WardrobeMenu()
    {
        var items = new List<Item>();
        for (int i = 0; i < outfits.Length; i++)
        {
            int k = i;
            items.Add(new Item((k == outfitIdx ? "● " : "　") + outfits[k], () =>
            {
                outfitIdx = k;
                MakeHer();
                Stars();
                Send("{\"outfit\":\"" + Esc(outfits[k]) + "\"}");
                Say("……換好了。");
                WardrobeMenu();
            }));
        }
        Sub("換裝", items);
    }

    void Schedule()
    {
        if (!st.calendar) { Say("……日曆還沒連上。在桌面上按右鍵「行事曆 → 連結 Google 日曆」。"); return; }
        if (st.events == null || st.events.Length == 0) { Say("……今天沒有行程。可以慢慢來。"); return; }
        var parts = new List<string>();
        foreach (var e in st.events) parts.Add(e.time + "　" + e.title);
        Say("……今天：" + string.Join("／", parts));
    }

    // ------------------------------------------------------------ 養成（每週行程、日記、稱號、能力值）
    static readonly string[] Week = { "一", "二", "三", "四", "五", "六", "日" };
    bool showRaise;

    RaiseS Rz => st.raising;

    ActS FindAct(string id)
    {
        if (Rz?.acts == null) return null;
        foreach (var a in Rz.acts) if (a.id == id) return a;
        return null;
    }

    void RaiseMenu()
    {
        if (Rz == null || Rz.stats == null) { Say("……養成的資料還沒準備好。等一下再看看。"); return; }
        showRaise = true;
        Sub("養成", new List<Item>
        {
            new Item("每週行程", ScheduleMenu),
            new Item("日記", () => Diary(0)),
            new Item("稱號", Titles),
            new Item("今天的行事曆", Schedule),
        });
        Say("……現在的稱號是「" + Rz.title + "」。每天，我照著行程過日子。");
    }

    void ScheduleMenu()
    {
        showRaise = true;
        var items = new List<Item>();
        for (int d = 0; d < 7; d++)
        {
            int k = d;
            var a = Rz.schedule != null && d < Rz.schedule.Length ? FindAct(Rz.schedule[d]) : null;
            string nm = a == null ? "？" : string.IsNullOrEmpty(a.@short) ? a.name : a.@short;
            items.Add(new Item((d == Rz.today ? "●" : "　") + Week[d] + "　" + nm, () => PickAct(k)));
        }
        Sub("每週行程", items);
        menu[menu.Count - 1] = new Item("← 返回", RaiseMenu);
    }

    void PickAct(int day)
    {
        var list = new List<Item>();
        foreach (var a in Rz.acts)
        {
            var act = a;
            string money = act.cost < 0 ? "　" + act.cost + "瓣" : act.cost > 0 ? "　+" + act.cost + "瓣" : "";
            string nm = string.IsNullOrEmpty(act.@short) ? act.name : act.@short;
            list.Add(new Item(nm + money, () =>
            {
                Send("{\"raise_set\":{\"day\":" + day + ",\"act\":\"" + act.id + "\"}}");
                Rz.schedule[day] = act.id;
                Say("……星期" + Week[day] + "，" + act.name + "。（" + act.desc + "）", null, null, false);
                ScheduleMenu();
            }));
        }
        Say("……星期" + Week[day] + "要做什麼？", list, null, false);
    }

    void Diary(int k)
    {
        if (Rz.diary == null || Rz.diary.Length == 0) { Say("……日記還是空的。明天再來看。", null, RaiseMenu, false); return; }
        int idx = Rz.diary.Length - 1 - k;
        if (idx < 0) { RaiseMenu(); return; }
        Say(Rz.diary[idx], null, () => Diary(k + 1), false);
    }

    void Titles()
    {
        string all = Rz.titles != null ? string.Join("、", Rz.titles) : Rz.title;
        Say("……得到的稱號：" + all + "。", null, RaiseMenu, false);
    }

    void DrawRaise()
    {
        if (Rz == null || Rz.stats == null) return;
        int fs = Mathf.RoundToInt(11 * Z);
        float x = 112, y = 4, w = 132;
        Frame(R(x, y, w, 30 + 12 * Rz.stats.Length + 26), Ink);
        GUI.Label(R(x + 6, y + 3, w, 14), "「" + Rz.title + "」", Pix.Label(fs, Gold));
        for (int i = 0; i < Rz.stats.Length; i++)
        {
            float yy = y + 18 + i * 12;
            GUI.Label(R(x + 6, yy - 1, 40, 14), Rz.names[i], Pix.Label(fs, Text));
            GUI.Label(R(x + 44, yy - 1, 30, 14), Rz.stats[i].ToString(), Pix.Label(fs, Cream));
            var old = GUI.color;
            GUI.color = Pix.C(30, 28, 46);
            GUI.DrawTexture(R(x + 70, yy + 3, 56, 5), Texture2D.whiteTexture);
            GUI.color = Pix.C(206, 226, 168);
            GUI.DrawTexture(R(x + 70, yy + 3, 56 * Mathf.Clamp01(Rz.stats[i] / 500f), 5), Texture2D.whiteTexture);
            GUI.color = old;
        }
        float sy = y + 20 + Rz.stats.Length * 12;
        GUI.Label(R(x + 6, sy - 1, 40, 14), "壓力", Pix.Label(fs, Text));
        var o2 = GUI.color;
        GUI.color = Pix.C(30, 28, 46);
        GUI.DrawTexture(R(x + 44, sy + 3, 82, 5), Texture2D.whiteTexture);
        GUI.color = Rz.stress >= 70 ? Pix.C(255, 130, 160) : Pix.C(255, 190, 210);
        GUI.DrawTexture(R(x + 44, sy + 3, 82 * Mathf.Clamp01(Rz.stress / 100f), 5), Texture2D.whiteTexture);
        GUI.color = o2;
        GUI.Label(R(x + 6, sy + 11, w, 14), "月光花瓣 " + Rz.petals, Pix.Label(fs, Cream));
    }

    void ToggleMusic()
    {
        musicOn = !musicOn;
        PlayerPrefs.SetInt("home_music", musicOn ? 1 : 0);
        if (musicOn && bgm.clip != null) bgm.Play(); else bgm.Stop();
        MainMenu();
    }

    void Quit() => Application.Quit();

    // ------------------------------------------------------------ 特效
    void Spawn(string spr, float x, float y, float vx, float vy, float life)
    {
        var sr = Pix.Make("Fx", Pix.Load(spr, new Vector2(0.5f, 0.5f)), 5, world);
        sr.transform.position = new Vector3(x, y, 0);
        sr.transform.localScale = new Vector3(2, 2, 1);
        fx.Add((sr, vx, vy, life));
    }

    void Hearts(int n)
    {
        for (int i = 0; i < n; i++) Spawn("heart", 300 + UnityEngine.Random.Range(-30f, 30f), 165 + UnityEngine.Random.Range(-10f, 10f), 0, 25, 1.4f);
    }

    void Stars()
    {
        for (int i = 0; i < 10; i++) Spawn("spark", 300 + UnityEngine.Random.Range(-45f, 45f), 60 + UnityEngine.Random.Range(0f, 140f), 0, 18, 1.1f);
    }

    // ------------------------------------------------------------ 每幀
    void Update()
    {
        float dt = Time.deltaTime;
        t += dt;
        int f = (int)(t / 0.125f) % valley.Length;
        if (valley[f] != null) bg.sprite = valley[f];
        hop = Mathf.Max(0, hop - dt * 2.5f);
        float breath = Mathf.Sin(t * 2 * Mathf.PI / 3.4f);
        her.transform.position = new Vector3(300, Mathf.Round(46 + Mathf.Sin(hop * Mathf.PI) * 10 + breath * 0.6f), 0);
        for (int i = fx.Count - 1; i >= 0; i--)
        {
            var e = fx[i];
            e.life -= dt;
            var p = e.sr.transform.position;
            e.sr.transform.position = new Vector3(p.x + e.vx * dt + Mathf.Sin(t * 4 + i) * 0.3f, p.y + e.vy * dt, 0);
            e.sr.enabled = !(e.life < 0.4f && (int)(e.life * 14) % 2 == 1);
            if (e.life <= 0) { Destroy(e.sr.gameObject); fx.RemoveAt(i); } else fx[i] = e;
        }
        if (bgm != null && musicOn)
        {
            duck = Mathf.Max(0, duck - dt);
            bgm.volume = Mathf.MoveTowards(bgm.volume, duck > 0 ? 0.12f : 0.55f, dt * 0.5f);
        }
        stateT += dt;
        if (stateT > 0.5f) { stateT = 0; ReadState(); }
        if (GameInput.Escape) { GameInput.Escape = false; if (menuTitle != "") MainMenu(); }
    }

    // ------------------------------------------------------------ 介面（養成遊戲風）
    static readonly Color Gold = Pix.C(232, 210, 120), Ink = Pix.C(14, 14, 34), Border = Pix.C(150, 140, 200),
        Text = Pix.C(236, 232, 255), Cream = Pix.C(255, 248, 206), Dim = Pix.C(170, 164, 210);

    float Z => Screen.height / (float)H;
    Rect R(float x, float y, float w, float h) => new Rect(x * Z, y * Z, w * Z, h * Z);

    void Frame(Rect r, Color fill)
    {
        Pix.Box(r, fill, Border);
        var old = GUI.color;
        GUI.color = Pix.C(70, 64, 110);
        float b = Z;
        GUI.DrawTexture(new Rect(r.x + 3 * b, r.y + 3 * b, r.width - 6 * b, b), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(r.x + 3 * b, r.yMax - 4 * b, r.width - 6 * b, b), Texture2D.whiteTexture);
        GUI.color = old;
    }

    /// <summary>一組按鈕共用的字體大小：預設 11，有任何一個放不下就整組一起縮小（不會大大小小）。</summary>
    int FitSize(IEnumerable<string> labels, float widthUnits)
    {
        int size = Mathf.RoundToInt(11 * Z), min = Mathf.RoundToInt(8 * Z);
        var st = Pix.Label(size, Text);
        float room = (widthUnits - 9) * Z;
        foreach (var l in labels)
            while (st.fontSize > min && st.CalcSize(new GUIContent(l)).x > room) st.fontSize--;
        return st.fontSize;
    }

    bool Button(Rect r, string label, bool selected = false, int size = 0)
    {
        bool hover = r.Contains(Event.current.mousePosition);
        Pix.Box(r, hover || selected ? Pix.C(52, 44, 96) : Pix.C(23, 20, 44), hover ? Gold : Pix.C(96, 88, 150));
        var st = Pix.Label(size > 0 ? size : Mathf.RoundToInt(11 * Z), hover ? Cream : Text);
        float th = st.CalcSize(new GUIContent(label)).y;
        GUI.Label(new Rect(r.x + 5 * Z, r.y + (r.height - th) / 2f, r.width - 6 * Z, th), label, st);
        return Event.current.type == EventType.MouseUp && hover;
    }

    void OnGUI()
    {
        var e = Event.current;
        int fs = Mathf.RoundToInt(11 * Z);
        // 選單太長時（例如每週行程）往上移、暫時收起狀態欄，每一行保持一樣高、字不壓框
        float titleH = menuTitle != "" ? 12 : 0;
        float bottom = H - 58 - 17;
        bool tall = 10 + 14 * menu.Count + titleH > bottom - 69;
        float my = tall ? 4 : 69;
        if (!tall) DrawCare(fs);
        else if (!showRaise) DrawCare(fs, 108);  // 選單上移時，狀態欄改放在選單右邊
        // 主選單
        float avail = bottom - (my + 5) - titleH - 4;
        float rowH = Mathf.Min(14f, avail / Mathf.Max(1, menu.Count));
        Frame(R(4, my, 104, 10 + rowH * menu.Count + titleH), Ink);
        float yy = my + 5;
        if (menuTitle != "")
        {
            GUI.Label(R(10, yy - 2, 96, 14), "【" + menuTitle + "】", Pix.Label(fs, Gold));
            yy += 12;
        }
        int menuSize = FitSize(menu.ConvertAll(m => m.label), 94);
        foreach (var it in menu.ToArray())
        {
            if (Button(R(9, yy, 94, rowH - 1), it.label, false, menuSize)) { it.act(); e.Use(); }
            yy += rowH;
        }
        if (showRaise) DrawRaise();
        OnGUIRest(e, fs);
    }

    void DrawCare(int fs, float ox = 0)
    {
        // 名牌與日期
        Frame(R(4 + ox, 4, 104, 62), Ink);
        GUI.Label(R(10 + ox, 7, 100, 14), "朵莉姆", Pix.Label(fs, Cream));
        GUI.Label(R(52 + ox, 7, 60, 14), DateTime.Now.ToString("HH:mm"), Pix.Label(fs, Dim));
        string[] keys = { "飽食", "清潔", "心情", "體力" };
        float[] vals = { st.v.hunger, st.v.clean, st.v.mood, st.v.energy };
        for (int i = 0; i < 4; i++)
        {
            float y = 19 + i * 11;
            GUI.Label(R(10 + ox, y - 1, 40, 14), keys[i], Pix.Label(fs, Text));
            var old = GUI.color;
            GUI.color = Pix.C(30, 28, 46);
            GUI.DrawTexture(R(38 + ox, y + 3, 64, 6), Texture2D.whiteTexture);
            GUI.color = Pix.C(210, 190, 255);
            GUI.DrawTexture(R(38 + ox, y + 3, 64 * Mathf.Clamp01(vals[i] / 100f), 6), Texture2D.whiteTexture);
            GUI.color = old;
        }
    }

    void OnGUIRest(Event e, int fs)
    {
        // 自由說話
        Frame(R(258, 4, 138, 22), Ink);
        GUI.SetNextControlName("talk");
        var ts = new GUIStyle(GUI.skin.textField) { font = Pix.Font, fontSize = fs };
        ts.normal.textColor = ts.focused.textColor = Text;
        input = GUI.TextField(R(262, 7, 104, 16), input, 40, ts);
        bool enter = e.type == EventType.KeyDown && (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter)
                     && GUI.GetNameOfFocusedControl() == "talk";
        if (Button(R(368, 7, 26, 16), "說") || enter)
        {
            if (input.Trim().Length > 0)
            {
                Send("{\"talk\":\"" + Esc(input.Trim()) + "\"}");
                Mood(1);
                Say("……（聽著）");
                input = "";
            }
            if (enter) e.Use();
        }
        // 立繪上方的泡泡：桌面上的她說的話
        if (!string.IsNullOrEmpty(bubble) && Time.time < bubbleUntil)
        {
            if (dlgText == "……（聽著）") Say(bubble, null, () => TalkMenu(), false);   // 桌面上已經念過了
            var bs = Pix.Label(fs, Pix.C(52, 46, 64));
            float bw = Mathf.Min(150, 8 + bubble.Length * 11);
            Pix.Box(R(300 - bw / 2, 40, bw, 18), Pix.C(250, 250, 252), Pix.C(58, 52, 66));
            GUI.Label(R(304 - bw / 2, 42, bw, 16), bubble, bs);
        }
        // 對話框
        float dy = H - 58;
        Frame(R(4, dy, W - 8, 54), Ink);
        Pix.Box(R(10, dy - 13, 52, 15), Pix.C(36, 30, 66), Border);
        GUI.Label(R(15, dy - 12, 50, 14), "朵莉姆", Pix.Label(fs, Cream));
        var tsy = Pix.Label(fs, Text);
        tsy.wordWrap = true;
        GUI.Label(R(12, dy + 7, W - 24, 44), dlgText.Substring(0, Shown), tsy);
        if (Done && (choices == null || choices.Count == 0) && then != null && (int)(Time.time * 2.5f) % 2 == 0)
            GUI.Label(R(W - 18, dy + 38, 12, 12), "▼", Pix.Label(fs, Cream));
        // 選項（對話框上方）
        if (Done && choices != null && choices.Count > 0)
        {
            float cw = 110, ch = 8 + choices.Count * 15;
            float cx = 228, cy = dy - ch - 18;
            Frame(R(cx, cy, cw, ch), Ink);
            int chSize = FitSize(choices.ConvertAll(c => c.label), cw - 10);
            for (int i = 0; i < choices.Count; i++)
            {
                var r = R(cx + 5, cy + 4 + i * 15, cw - 10, 14);
                if (r.Contains(e.mousePosition)) sel = i;
                if (Button(r, choices[i].label, i == sel, chSize)) { sel = i; var a = choices[i].act; choices = null; a(); e.Use(); return; }
            }
        }
        // 點對話框前進；鍵盤操作
        if (e.type == EventType.MouseUp && R(4, dy, W - 8, 54).Contains(e.mousePosition)) { Advance(); e.Use(); }
        if (e.type == EventType.KeyDown && GUI.GetNameOfFocusedControl() != "talk")
        {
            if (choices != null && choices.Count > 0 && Done)
            {
                if (e.keyCode == KeyCode.UpArrow) { sel = (sel + choices.Count - 1) % choices.Count; e.Use(); }
                if (e.keyCode == KeyCode.DownArrow) { sel = (sel + 1) % choices.Count; e.Use(); }
            }
            if (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.Space || e.keyCode == KeyCode.Z) { Advance(); e.Use(); }
        }
    }
}
