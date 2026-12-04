using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 星屑之詩（原本的「接星星」）：在暮色的月光花原上，接住落下的星屑（+1）與流星（+3）。
/// 每接一顆星，夜空就連出一段星座；每 8 顆星，天上浮現一句短詩。灰藍色的「嘆息」碰到會讓她低下頭。
/// 無生命值，Esc 離開。
/// </summary>
public class StarCatch : MonoBehaviour
{
    const float W = GameView.W, H = GameView.H;
    const float Floor = 30f;
    const float Speed = 150f;
    const float Catch = 20f;
    const float BodyH = 58f;

    class Obj { public float x, y, vy, vx, ph; public string kind; public SpriteRenderer sr; public List<SpriteRenderer> tail; }
    class Fx { public float x, y, vx, vy, life; public SpriteRenderer sr; }

    readonly List<Obj> objs = new List<Obj>();
    readonly List<Fx> fxs = new List<Fx>();
    readonly List<SpriteRenderer> bgStars = new List<SpriteRenderer>();
    float x, vx, t, spawnT, hurt;
    // 星座與詩
    readonly List<(Vector2 p, SpriteRenderer sr, float ph)> constel = new List<(Vector2, SpriteRenderer, float)>();
    readonly List<SpriteRenderer> constLines = new List<SpriteRenderer>();
    readonly List<SpriteRenderer> oldConst = new List<SpriteRenderer>();
    float oldFade;
    int poemIdx = -1;
    float poemT = -99;
    static readonly string[] Poem =
    {
        "掌心裡的星屑，是誰遺落的夢。",
        "月光花開了，沒有人看見。",
        "風很輕，像一句沒說出口的話。",
        "我把今夜的星光，縫進你的枕頭。",
        "每一顆落下的星，都記得自己的名字。",
        "寂靜，也是一種溫柔的聲音。",
        "夜空沒有盡頭，所以我們一直走。",
        "等你醒來的時候，花還會在這裡。",
    };
    int score, best;
    Character her;
    Transform world;

    void Start()
    {
        var cam = Camera.main != null ? Camera.main : FindAnyObjectByType<Camera>();
        cam.backgroundColor = Pix.C(10, 9, 28);
        best = PlayerPrefs.GetInt("best_stars", 0);
        world = new GameObject("World").transform;
        // 暮色：靠近地平線的地方透著淡紫，往上漸漸沉進靛藍
        for (int i = 0; i < 12; i++)
        {
            var band = Pix.Make("Dusk", Pix.Dot, -12, world);
            float k = i / 11f;
            band.color = Color.Lerp(Pix.C(58, 42, 86), Pix.C(10, 9, 28), Mathf.Pow(k, 0.7f));
            float h0 = Floor + i * 14;
            band.transform.position = new Vector3(W / 2, h0 + 7, 0);
            band.transform.localScale = new Vector3(W, 14, 1);
        }
        for (int i = 0; i < 5; i++)   // 薄霧
        {
            var mist = Pix.Make("Mist", Pix.Load("cloud", new Vector2(0.5f, 0.5f)), -6, world);
            mist.color = new Color(0.8f, 0.78f, 0.95f, 0.12f);
            mist.transform.localScale = new Vector3(3, 2, 1);
            mist.transform.position = new Vector3(i * 60, Floor + 12 + (i % 2) * 8, 0);
        }
        var rng = new System.Random(9);
        for (int i = 0; i < 60; i++)
        {
            var s = Pix.Make("Star", Pix.Dot, -10, world);
            s.transform.position = new Vector3(rng.Next(0, (int)W), rng.Next((int)Floor + 10, (int)H), 0);
            bgStars.Add(s);
        }
        var moon = Pix.Make("Moon", Pix.Circle(15, Pix.C(226, 228, 214), Pix.C(204, 206, 194)), -9, world);
        moon.transform.position = new Vector3(150, H - 70, 0);
        var ground = Pix.Make("Ground", Pix.Dot, -5, world);
        ground.color = Pix.C(8, 8, 12);
        ground.transform.position = new Vector3(W / 2, Floor / 2, 0);
        ground.transform.localScale = new Vector3(W, Floor, 1);
        var line = Pix.Make("Line", Pix.Dot, -4, world);
        line.color = Pix.C(40, 44, 60);
        line.transform.position = new Vector3(W / 2, Floor, 0);
        line.transform.localScale = new Vector3(W, 1, 1);
        var flower = Pix.Load("moonflower_glow", new Vector2(0.5f, 0f));
        foreach (var fx in new[] { 12f, 48f, 192f, 228f })
        {
            var f = Pix.Make("Moonflower", flower, -3, world);
            f.transform.position = new Vector3(fx, 2, 0);
            f.transform.localScale = new Vector3(0.5f, 0.5f, 1);
        }
        her = Character.Create(Boot.Outfit, world);
        her.FlapSpeed = 6f;
        her.FlapAmp = 0.25f;
        ResetGame();
    }

    void ResetGame()
    {
        foreach (var o in objs) DestroyObj(o);
        objs.Clear();
        x = W / 2; vx = 0; t = 0; spawnT = 0.6f; score = 0; hurt = 0;
    }

    void DestroyObj(Obj o)
    {
        if (o.sr) Destroy(o.sr.gameObject);
        if (o.tail != null) foreach (var s in o.tail) if (s) Destroy(s.gameObject);
    }

    float Level => Mathf.Min(1f, t / 90f);

    void Update()
    {
        if (GameInput.Escape)
        {
            best = Mathf.Max(best, score);
            PlayerPrefs.SetInt("best_stars", best);
            PlayerPrefs.Save();
            GameResult.Add("stars", score, score, false);
            Application.Quit();
            return;
        }
        float dt = Mathf.Min(Time.deltaTime, 1f / 20f);
        her.Squash = Mathf.Max(0, her.Squash - dt * 4);
        hurt = Mathf.Max(0, hurt - dt);
        UpdateFx(dt);
        GameInput.ConsumeClick();
        Step(dt);
        Draw();
    }

    void Step(float dt)
    {
        t += dt;
        int dx = GameInput.Dx;
        if (dx != 0) vx = dx * Speed;
        else if (GameInput.MouseX.HasValue) vx = Mathf.Clamp((GameInput.MouseX.Value - x) * 6, -Speed, Speed);
        else vx *= 0.8f;
        her.Face = Mathf.Abs(vx) > 14 ? (vx > 0 ? 1 : -1) : 0;
        x = Mathf.Clamp(x + vx * dt, 16, W - 16);
        spawnT -= dt;
        if (spawnT <= 0)
        {
            spawnT = Random.Range(0.9f, 1.3f) * (1 - 0.6f * Level);
            float r = Random.value;
            string kind = r < 0.12f ? "gold" : (r < 0.12f + 0.18f + 0.12f * Level ? "nightmare" : "star");
            float sp = Random.Range(75f, 100f) + 120 * Level;
            if (kind == "gold") sp *= 1.5f;
            var o = new Obj { x = Random.Range(12f, W - 12), y = H + 8, vy = sp, kind = kind,
                              vx = kind == "gold" ? Random.Range(-12f, 12f) : 0, ph = Random.Range(0f, 6f) };
            string spr = kind == "nightmare" ? "nightmare" : "star0";
            o.sr = Pix.Make(kind, Pix.Load(spr, new Vector2(0.5f, 0.5f)), 1, world);
            if (kind == "nightmare") o.sr.color = new Color(0.62f, 0.66f, 0.82f, 0.55f);   // 嘆息
            if (kind == "gold")
            {
                o.sr.color = new Color(1f, 0.93f, 0.6f);
                o.tail = new List<SpriteRenderer>();
                for (int k = 1; k <= 5; k++)
                {
                    var tsr = Pix.Make("Tail", Pix.Dot, 0, world);
                    tsr.color = new Color(1f, 0.94f, 0.67f, 1f - k * 0.15f);
                    o.tail.Add(tsr);
                }
            }
            objs.Add(o);
        }
        float top = Floor + BodyH;
        objs.RemoveAll(o =>
        {
            o.y -= o.vy * dt;
            o.x = Mathf.Clamp(o.x + o.vx * dt, 6, W - 6);
            if (o.y <= top && o.y >= Floor && Mathf.Abs(o.x - x) < Catch)
            {
                if (o.kind == "nightmare")
                {
                    hurt = 0.35f;
                    Burst(o.x, o.y, Pix.C(150, 90, 180));
                }
                else
                {
                    int before = score;
                    score += o.kind == "gold" ? 3 : 1;
                    best = Mathf.Max(best, score);
                    AddStar(o.x);
                    if (score / 8 > before / 8) { poemIdx = (poemIdx + 1) % Poem.Length; poemT = t; }
                    her.Squash = 1;
                    Burst(o.x, o.y, Pix.C(255, 248, 206));
                }
                DestroyObj(o);
                return true;
            }
            if (o.y < Floor - 4)
            {
                DestroyObj(o);
                return true; // 漏接：不扣命
            }
            return false;
        });
    }

    /// <summary>接到的星升上夜空，跟上一顆連成星座；連滿 12 顆就完成，淡去後開始新的一座。</summary>
    void AddStar(float cx)
    {
        Vector2 p;
        if (constel.Count == 0) p = new Vector2(Random.Range(50f, W - 50), Random.Range(H - 150, H - 70));
        else
        {
            var last = constel[constel.Count - 1].p;
            float a = Random.Range(0f, Mathf.PI * 2), d = Random.Range(18f, 34f);
            p = new Vector2(Mathf.Clamp(last.x + Mathf.Cos(a) * d + (cx - W / 2) * 0.08f, 20, W - 20),
                            Mathf.Clamp(last.y + Mathf.Sin(a) * d, H - 190, H - 40));
        }
        var sr = Pix.Make("ConstStar", Pix.Load("spark", new Vector2(0.5f, 0.5f)), -7, world);
        sr.transform.position = new Vector3(Mathf.Round(p.x), Mathf.Round(p.y), 0);
        if (constel.Count > 0)
        {
            var q = constel[constel.Count - 1].p;
            var line = Pix.Make("ConstLine", Pix.Dot, -8, world);
            line.color = new Color(0.86f, 0.84f, 1f, 0.28f);
            var mid = (p + q) / 2;
            line.transform.position = new Vector3(mid.x, mid.y, 0);
            line.transform.localScale = new Vector3((p - q).magnitude, 1, 1);
            line.transform.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(p.y - q.y, p.x - q.x) * Mathf.Rad2Deg);
            constLines.Add(line);
        }
        constel.Add((p, sr, Random.Range(0f, 6f)));
        if (constel.Count >= 12)
        {
            foreach (var c in constel) { Burst(c.p.x, c.p.y, Pix.C(255, 248, 206)); oldConst.Add(c.sr); }
            oldConst.AddRange(constLines);
            constel.Clear();
            constLines.Clear();
            oldFade = 1f;
        }
    }

    void Burst(float bx, float by, Color c)
    {
        for (int i = 0; i < 6; i++)
        {
            float a = Random.Range(0f, Mathf.PI * 2);
            var sr = Pix.Make("Fx", Pix.Dot, 3, world);
            sr.color = c;
            fxs.Add(new Fx { x = bx, y = by, vx = Mathf.Cos(a) * 35, vy = Mathf.Sin(a) * 35 + 20, life = 0.5f, sr = sr });
        }
    }

    void UpdateFx(float dt)
    {
        fxs.RemoveAll(f =>
        {
            f.life -= dt;
            f.x += f.vx * dt;
            f.y += f.vy * dt;
            f.vy -= 60 * dt;
            f.sr.transform.position = new Vector3(Mathf.Round(f.x), Mathf.Round(f.y), 0);
            if (f.life > 0) return false;
            Destroy(f.sr.gameObject);
            return true;
        });
    }

    void Draw()
    {
        for (int i = 0; i < bgStars.Count; i++)
        {
            float tw = 0.5f + 0.5f * Mathf.Sin(Time.time * (1 + i % 3) + i);
            float v = tw > 0.35f ? 0.55f + 0.43f * tw : 0f;
            bgStars[i].color = new Color(v, v, Mathf.Min(1, v + 0.08f), v > 0 ? 1 : 0);
        }
        foreach (var o in objs)
        {
            float wob = o.kind == "nightmare" ? Mathf.Round(Mathf.Sin(Time.time * 8 + o.ph)) : 0;
            o.sr.transform.position = new Vector3(Mathf.Round(o.x + wob), Mathf.Round(o.y), 0);
            if (o.tail != null)
                for (int k = 0; k < o.tail.Count; k++)
                    o.tail[k].transform.position = new Vector3(Mathf.Round(o.x - o.vx * 0.02f * (k + 1)), Mathf.Round(o.y + (k + 1) * 3), 0);
        }
        for (int i = 0; i < constel.Count; i++)
        {
            float tw = 0.75f + 0.25f * Mathf.Sin(Time.time * 2 + constel[i].ph);
            constel[i].sr.color = new Color(1, 0.97f, 0.85f, tw);
        }
        if (oldConst.Count > 0)
        {
            oldFade -= Time.deltaTime * 0.25f;
            foreach (var sr in oldConst) { var c = sr.color; c.a = Mathf.Min(c.a, Mathf.Max(0, oldFade) * 0.5f); sr.color = c; }
            if (oldFade <= 0) { foreach (var sr in oldConst) Destroy(sr.gameObject); oldConst.Clear(); }
        }
        her.Hidden = hurt > 0 && ((int)(hurt * 12)) % 2 == 1;
        her.transform.position = new Vector3(Mathf.Round(x), Floor, 0);
    }

    void OnGUI()
    {
        float z = Screen.height / H;
        int fs = Mathf.RoundToInt(11 * z);
        Pix.Box(new Rect(2 * z, 2 * z, 64 * z, 30 * z), Pix.C(14, 12, 32), Pix.C(70, 64, 110));
        GUI.Label(new Rect(5 * z, 3 * z, 200, 40), "星屑 " + score, Pix.Label(fs, Pix.C(255, 248, 206)));
        GUI.Label(new Rect(5 * z, 16 * z, 200, 40), "最多 " + best, Pix.Label(fs, Pix.C(206, 200, 236)));
        // 詩：淡入、停留、淡出
        float pt = t - poemT;
        if (poemIdx >= 0 && pt < 8f)
        {
            float a = Mathf.Clamp01(pt / 1.2f) * Mathf.Clamp01((8f - pt) / 1.5f);
            var st = Pix.Label(fs, new Color(0.93f, 0.91f, 1f, a));
            st.alignment = TextAnchor.MiddleCenter;
            GUI.Label(new Rect(0, 44 * z, Screen.width, 20 * z), Poem[poemIdx], st);
        }
    }
}
