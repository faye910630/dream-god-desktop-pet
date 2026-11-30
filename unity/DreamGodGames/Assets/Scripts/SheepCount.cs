using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 數綿羊・入夢：夢之綿羊一隻隻跳過柵欄，數對跳過去的「白綿羊」，朵莉姆就會睡得更沉。
/// 有快有慢、有的走到柵欄前會折返、有的兩隻一起跳；紫色的惡夢羊不算。數錯三次就醒了。
/// </summary>
public class SheepCount : MonoBehaviour
{
    const float W = GameView.W, H = GameView.H;
    const float Ground = 96f, FenceX = 140f, JumpHalf = 20f;
    const int MaxLevel = 6;

    class Sheep
    {
        public float x, at, speed, y;
        public bool dark, turnBack, turned, crossed, gone, started;
        public SpriteRenderer sr;
    }

    readonly List<Sheep> flock = new List<Sheep>();
    readonly List<SpriteRenderer> zs = new List<SpriteRenderer>();
    Sprite[] white, dark;
    Character her;
    Transform world;
    int level = 1, lives = 3, score = 0, answer, truth, best;
    string state = "intro", line = "……數綿羊。";
    float t, stateT, lineT = 2.5f, sleepy;

    void Start()
    {
        world = new GameObject("World").transform;
        NightBg.Build(world, Ground, Pix.C(14, 26, 24));
        var edge = Pix.Make("Grass", Pix.Dot, -4, world);
        edge.color = Pix.C(46, 74, 58);
        edge.transform.position = new Vector3(W / 2, Ground, 0);
        edge.transform.localScale = new Vector3(W, 1, 1);
        var fence = Pix.Make("Fence", MakeFence(), 0, world);
        fence.transform.position = new Vector3(FenceX, Ground - 2, 0);
        foreach (var fx in new[] { 18f, 214f, 226f })
        {
            var f = Pix.Make("Moonflower", Pix.Load("moonflower_glow", new Vector2(0.5f, 0f)), -3, world);
            f.transform.position = new Vector3(fx, Ground - 30, 0);
            f.transform.localScale = new Vector3(0.6f, 0.6f, 1);
        }
        white = new[] { MakeSheep(false, 0), MakeSheep(false, 1) };
        dark = new[] { MakeSheep(true, 0), MakeSheep(true, 1) };
        her = Character.Create(Boot.Outfit, world);
        her.FlapSpeed = 2f;
        her.FlapAmp = 0.12f;
        her.transform.position = new Vector3(40, 8, 0);
        best = PlayerPrefs.GetInt("best_sheep", 0);
        StartRound();
    }

    // ---------------------------------------------------------------- 點陣圖
    static Sprite MakeSheep(bool nightmare, int frame)
    {
        var p = new PixTex(22, 17);
        var wool = nightmare ? Pix.C(128, 86, 170) : Pix.C(246, 246, 250);
        var shade = nightmare ? Pix.C(96, 60, 132) : Pix.C(212, 212, 226);
        var face = nightmare ? Pix.C(40, 24, 56) : Pix.C(64, 58, 74);
        int[] legs = frame == 0 ? new[] { 5, 8, 12, 15 } : new[] { 6, 7, 13, 14 };
        foreach (var lx in legs) p.Rect(lx, 11, lx, 15, face);
        p.Ellipse(10, 8, 8.5f, 5.5f, wool);
        p.Ellipse(5, 4.5f, 3, 2.6f, wool);
        p.Ellipse(10, 3.5f, 3.2f, 2.8f, wool);
        p.Ellipse(15, 4.5f, 3, 2.6f, wool);
        p.Ellipse(10, 11, 7, 2, shade);
        p.Ellipse(18.5f, 8, 2.8f, 3.2f, face);
        p.Set(17, 5, face);
        p.Set(19, 7, nightmare ? Pix.C(255, 110, 150) : Pix.C(250, 250, 255));
        p.AddOutline(PixTex.Outline);
        return p.Sprite(new Vector2(0.5f, 0f));
    }

    static Sprite MakeFence()
    {
        var p = new PixTex(44, 26);
        var wood = Pix.C(150, 112, 82);
        var dark = Pix.C(112, 80, 58);
        p.Rect(4, 4, 7, 25, wood);
        p.Rect(36, 4, 39, 25, wood);
        p.Rect(0, 9, 43, 11, wood);
        p.Rect(0, 17, 43, 19, wood);
        p.Rect(0, 11, 43, 11, dark);
        p.Rect(0, 19, 43, 19, dark);
        p.Moonflower(5, 2);
        p.Moonflower(38, 2);
        p.AddOutline(PixTex.Outline);
        return p.Sprite(new Vector2(0.5f, 0f));
    }

    // ---------------------------------------------------------------- 回合
    void StartRound()
    {
        foreach (var s in flock) if (s.sr) Destroy(s.sr.gameObject);
        flock.Clear();
        int n = Mathf.Min(16, 4 + level * 2);
        float at = 0.8f, gap = 1.35f / (1f + 0.14f * level);
        for (int i = 0; i < n; i++)
        {
            var s = new Sheep
            {
                at = at, x = -14,
                speed = Random.Range(48f, 72f) + level * 7 + (Random.value < 0.2f ? 40 : 0),
                dark = level >= 2 && Random.value < 0.16f + 0.02f * level,
                turnBack = level >= 2 && Random.value < 0.12f + 0.02f * level,
            };
            flock.Add(s);
            if (level >= 3 && Random.value < 0.22f)   // 兩隻一起跳
            {
                flock.Add(new Sheep { at = at + 0.22f, x = -14, speed = s.speed, dark = Random.value < 0.25f });
                i++;
            }
            at += Random.Range(gap * 0.55f, gap * 1.5f);
        }
        truth = 0;
        state = "count";
        stateT = 0;
        Say(level == 1 ? "……一隻、兩隻……" : "……第" + level + "晚。", 2f);
    }

    void Say(string s, float dur)
    {
        line = s;
        lineT = dur;
    }

    void Update()
    {
        if (GameInput.Escape) Application.Quit();
        float dt = Mathf.Min(Time.deltaTime, 1f / 20f);
        t += dt;
        stateT += dt;
        lineT -= dt;
        for (int i = zs.Count - 1; i >= 0; i--)
        {
            var z = zs[i];
            z.transform.position += new Vector3(6 * dt, 14 * dt, 0);
            var c = z.color;
            c.a -= dt * 0.5f;
            z.color = c;
            if (c.a <= 0) { Destroy(z.gameObject); zs.RemoveAt(i); }
        }
        if (state == "count") UpdateFlock(dt);
        else if (state == "ask")
        {
            int dy = GameInput.Dy;
            answer = Mathf.Clamp(answer + dy, 0, 30);   // 方向鍵上下也能調整；按「確定」送出
        }
        else if (state == "next" && stateT > 2.2f) StartRound();
        else if ((state == "over" || state == "won") && stateT > 0.8f && GameInput.ConsumeClick())
        {
            level = 1; lives = 3; score = 0; sleepy = 0;
            StartRound();
        }
        her.Squash = Mathf.Max(0, her.Squash - dt * 3);
        her.Face = 0;
        if (state != "count") GameInput.ConsumeClick();
    }

    void UpdateFlock(float dt)
    {
        bool allGone = true;
        foreach (var s in flock)
        {
            if (s.gone) continue;
            allGone = false;
            if (!s.started)
            {
                if (stateT < s.at) continue;
                s.started = true;
                s.sr = Pix.Make("Sheep", (s.dark ? dark : white)[0], 1, world);
            }
            float dir = s.turned ? -1 : 1;
            s.x += s.speed * dir * dt;
            if (s.turnBack && !s.turned && s.x > FenceX - JumpHalf - 10)
            {
                s.turned = true;   // 走到柵欄前，又不想跳了
                s.sr.flipX = true;
            }
            float jx = s.x - (FenceX - JumpHalf);
            s.y = (!s.turned && jx > 0 && jx < JumpHalf * 2) ? 26f * Mathf.Sin(Mathf.PI * jx / (JumpHalf * 2)) : 0f;
            if (!s.crossed && !s.turned && s.x > FenceX + JumpHalf)
            {
                s.crossed = true;
                if (!s.dark) truth++;
            }
            var frames = s.dark ? dark : white;
            s.sr.sprite = s.y > 0 ? frames[1] : frames[(int)(t * 8 + s.at * 3) % 2];
            s.sr.transform.position = new Vector3(Mathf.Round(s.x), Mathf.Round(Ground + s.y), 0);
            if (s.x > W + 16 || s.x < -18)
            {
                s.gone = true;
                Destroy(s.sr.gameObject);
            }
        }
        if (allGone && stateT > 1f)
        {
            state = "ask";
            stateT = 0;
            answer = Mathf.Max(0, truth + Random.Range(-2, 3));
            Say("……幾隻？", 30f);
        }
    }

    void Check()
    {
        stateT = 0;
        if (answer == truth)
        {
            score += 10 * level + truth;
            sleepy = Mathf.Min(1f, sleepy + 1f / MaxLevel);
            her.Squash = 0.6f;
            for (int i = 0; i < 3; i++) Zz(i * 0.3f);
            if (level >= MaxLevel)
            {
                state = "won";
                Say("…………（睡著了）", 99f);
                Finish(true);
                return;
            }
            Say("……對。（呼……）", 2f);
            level++;
            state = "next";
        }
        else
        {
            lives--;
            Say("……不對。是" + truth + "隻。", 2.2f);
            if (lives <= 0)
            {
                state = "over";
                Finish(false);
                return;
            }
            state = "next";
        }
    }

    void Zz(float delay)
    {
        var p = new PixTex(5, 5);
        var c = Pix.C(226, 226, 255);
        p.Rect(0, 0, 4, 0, c); p.Set(3, 1, c); p.Set(2, 2, c); p.Set(1, 3, c); p.Rect(0, 4, 4, 4, c);
        var z = Pix.Make("Z", p.Sprite(new Vector2(0.5f, 0.5f)), 3, world);
        z.transform.position = new Vector3(52 - delay * 10, 70 + delay * 6, 0);
        zs.Add(z);
    }

    void Finish(bool won)
    {
        best = Mathf.Max(best, score);
        PlayerPrefs.SetInt("best_sheep", best);
        PlayerPrefs.Save();
        GameResult.Add("sheep", score, level - (won ? 0 : 1), won);
    }

    void OnGUI()
    {
        UI.Panel(4, 4, 96, 32);
        UI.Text(8, 6, "第 " + level + " 晚  分數 " + score, Pix.C(255, 248, 206));
        UI.Text(8, 19, "最佳 " + best, Pix.C(206, 200, 236));
        for (int i = 0; i < 3; i++)
        {
            var c = i < lives ? Pix.C(255, 150, 182) : Pix.C(60, 56, 80);
            Pix.Box(UI.R(W - 16 - i * 11, 8, 7, 6), c, c);
        }
        // 睡意
        UI.Text(W - 92, 18, "睡意", Pix.C(206, 200, 236));
        Pix.Box(UI.R(W - 62, 21, 54, 6), Pix.C(30, 28, 46), Pix.C(30, 28, 46));
        if (sleepy > 0) Pix.Box(UI.R(W - 62, 21, 54 * sleepy, 6), Pix.C(176, 214, 244), Pix.C(176, 214, 244));
        if (state == "count" && stateT < 3f)
            UI.Text(10, 44, "數一數跳過柵欄的白綿羊\n（紫色的惡夢羊不算）", Pix.C(236, 232, 255), 11, TextAnchor.UpperLeft, 230);
        if (state == "ask")
        {
            UI.Panel(70, H - 96, 160, 86);
            UI.Text(76, H - 92, "跳過去的白綿羊有幾隻？", Pix.C(236, 232, 255), 11, TextAnchor.UpperLeft, 150);
            if (UI.Button(84, H - 72, 28, 26, "－")) answer = Mathf.Max(0, answer - 1);
            UI.Text(112, H - 74, answer.ToString(), Pix.C(255, 248, 206), 22, TextAnchor.UpperCenter, 46);
            if (UI.Button(158, H - 72, 28, 26, "＋")) answer = Mathf.Min(30, answer + 1);
            if (UI.Button(110, H - 40, 66, 22, "確定")) Check();
        }
        if (lineT > 0) UI.Say(40, H - 80, line);
        if (state == "over") UI.Result("……醒了。", "分數 " + score + "（第 " + level + " 晚）", "最佳 " + best);
        if (state == "won") UI.Result("……朵莉姆睡著了。", "分數 " + score + "  六晚都數對了", "最佳 " + best);
    }
}
