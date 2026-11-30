using UnityEngine;

/// <summary>
/// 夜湖釣星：在倒映星空的湖邊釣星星。點一下拋竿 → 等浮標下沉，馬上點一下上鉤 →
/// 收線條上的光點左右擺，停在亮區時點一下（成功三次就釣起來，失手三次會跑掉）。
/// 釣到的星星收進圖鑑（會保存）；惡夢魚要放回湖裡。每次 8 竿。
/// </summary>
public class StarFishing : MonoBehaviour
{
    const float W = GameView.W, H = GameView.H;
    const float Shore = 196f, LakeBottom = 24f;
    const int Casts = 10;          // 釣起來 10 次就收竿（沒釣到不算）
    const int MaxMisses = 4;

    class Kind
    {
        public string name, sprite, line;
        public int points, weight, need;   // need：收線要成功幾次
        public float zone, speed;
        public Color tint;
    }

    static readonly Kind[] Kinds =
    {
        new Kind { name = "小星星", sprite = "star1", points = 10, weight = 46, need = 2, zone = 0.48f, speed = 1.0f, tint = Color.white, line = "……亮亮的。" },
        new Kind { name = "月光花星", sprite = "moonflower", points = 25, weight = 24, need = 2, zone = 0.40f, speed = 1.35f, tint = Color.white, line = "……是月光花。" },
        new Kind { name = "流星", sprite = "star0", points = 50, weight = 12, need = 3, zone = 0.32f, speed = 1.8f, tint = new Color(1f, 0.9f, 0.55f), line = "……流星。許願。" },
        new Kind { name = "彩虹星", sprite = "star0", points = 100, weight = 5, need = 3, zone = 0.26f, speed = 2.2f, tint = Color.white, line = "…………好漂亮。" },
        new Kind { name = "惡夢魚", sprite = "", points = 0, weight = 9, need = 2, zone = 0.38f, speed = 1.5f, tint = Color.white, line = "……放回去。" },
    };

    Transform world;
    Character her;
    SpriteRenderer bobber, rodLine, caughtSr, bang;
    Sprite fishSprite;
    string state = "ready", line = "……釣星星。";
    float stateT, lineT = 2.5f, waitFor, marker, markerDir = 1, zoneC;
    int cast, hits, misses, score, best, caughtKind = -1;
    Vector2 bob, castTarget;
    int[] dex = new int[5];

    Vector2 RodTip => new Vector2(her.transform.position.x + 26, her.transform.position.y + 50);

    void Start()
    {
        world = new GameObject("World").transform;
        NightBg.Build(world, 0, Color.clear);
        // 湖面
        var lake = Pix.Make("Lake", Pix.Dot, -8, world);
        lake.color = Pix.C(16, 18, 44);
        lake.transform.position = new Vector3(W / 2, (Shore + LakeBottom) / 2, 0);
        lake.transform.localScale = new Vector3(W, Shore - LakeBottom, 1);
        var bank = Pix.Make("Bank", Pix.Dot, -7, world);
        bank.color = Pix.C(10, 14, 16);
        bank.transform.position = new Vector3(W / 2, LakeBottom / 2, 0);
        bank.transform.localScale = new Vector3(W, LakeBottom, 1);
        var rng = new System.Random(2);
        for (int i = 0; i < 40; i++)   // 湖裡的星星倒影
        {
            var s = Pix.Make("Reflect", Pix.Dot, -6, world);
            s.color = new Color(0.7f, 0.74f, 1f, 0.35f + (float)rng.NextDouble() * 0.4f);
            s.transform.position = new Vector3(rng.Next(0, (int)W), rng.Next((int)LakeBottom + 4, (int)Shore - 4), 0);
            s.transform.localScale = new Vector3(rng.Next(1, 4), 1, 1);
        }
        var moonR = Pix.Make("MoonReflect", Pix.Circle(10, new Color(0.85f, 0.87f, 0.8f, 0.35f), new Color(0.8f, 0.82f, 0.75f, 0.35f)), -6, world);
        moonR.transform.position = new Vector3(W - 36, Shore - 34, 0);
        moonR.transform.localScale = new Vector3(1.2f, 0.45f, 1);
        // 碼頭
        var dock = Pix.Make("Dock", Pix.Dot, -2, world);
        dock.color = Pix.C(118, 86, 62);
        dock.transform.position = new Vector3(34, Shore - 70, 0);
        dock.transform.localScale = new Vector3(68, 6, 1);
        foreach (var px in new[] { 8f, 58f })
        {
            var post = Pix.Make("Post", Pix.Dot, -3, world);
            post.color = Pix.C(88, 62, 46);
            post.transform.position = new Vector3(px, Shore - 90, 0);
            post.transform.localScale = new Vector3(4, 40, 1);
        }
        var lamp = Pix.Make("Moonflower", Pix.Load("moonflower_glow", new Vector2(0.5f, 0f)), -1, world);
        lamp.transform.position = new Vector3(8, Shore - 70, 0);
        lamp.transform.localScale = new Vector3(0.7f, 0.7f, 1);
        her = Character.Create(Boot.Outfit, world);
        her.Face = 1;
        her.FlapSpeed = 3f;
        her.FlapAmp = 0.15f;
        her.transform.position = new Vector3(34, Shore - 67, 0);
        rodLine = Pix.Make("Line", Pix.Dot, 3, world);
        rodLine.color = new Color(0.9f, 0.9f, 1f, 0.8f);
        var bp = new PixTex(5, 7);
        bp.Rect(1, 0, 3, 3, Pix.C(250, 120, 150));
        bp.Rect(1, 4, 3, 6, Pix.C(250, 250, 255));
        bp.AddOutline(PixTex.Outline);
        bobber = Pix.Make("Bobber", bp.Sprite(new Vector2(0.5f, 0.3f)), 4, world);
        var ex = new PixTex(3, 9);
        ex.Rect(1, 0, 1, 5, Pix.C(255, 248, 206));
        ex.Set(1, 7, Pix.C(255, 248, 206));
        ex.AddOutline(PixTex.Outline);
        bang = Pix.Make("Bang", ex.Sprite(new Vector2(0.5f, 0f)), 6, world);
        caughtSr = Pix.Make("Caught", Pix.Dot, 6, world);
        fishSprite = MakeNightmareFish();
        best = PlayerPrefs.GetInt("best_fish", 0);
        for (int i = 0; i < dex.Length; i++) dex[i] = PlayerPrefs.GetInt("fish_dex_" + i, 0);
        Ready();
    }

    static Sprite MakeNightmareFish()
    {
        var p = new PixTex(16, 10);
        p.Ellipse(7, 5, 6, 3.5f, Pix.C(110, 70, 150));
        p.Line(12, 5, 15, 2, Pix.C(110, 70, 150), 2);
        p.Line(12, 5, 15, 8, Pix.C(110, 70, 150), 2);
        p.Set(4, 4, Pix.C(255, 110, 150));
        p.Line(6, 3, 9, 3, Pix.C(150, 110, 190));
        p.AddOutline(PixTex.Outline);
        return p.Sprite(new Vector2(0.5f, 0.5f));
    }

    void Ready()
    {
        state = cast >= Casts ? "over" : "ready";
        stateT = 0;
        bobber.enabled = rodLine.enabled = bang.enabled = caughtSr.enabled = false;
        if (state == "over") Finish();
    }

    void Say(string s, float dur) { line = s; lineT = dur; }

    int PickKind()
    {
        int sum = 0;
        foreach (var k in Kinds) sum += k.weight;
        int r = Random.Range(0, sum);
        for (int i = 0; i < Kinds.Length; i++) { r -= Kinds[i].weight; if (r < 0) return i; }
        return 0;
    }

    void Update()
    {
        if (GameInput.Escape) Application.Quit();
        float dt = Mathf.Min(Time.deltaTime, 1f / 20f);
        stateT += dt;
        lineT -= dt;
        her.Squash = Mathf.Max(0, her.Squash - dt * 3);
        bool click = GameInput.ConsumeClick();
        switch (state)
        {
            case "ready":
                if (click)
                {
                    castTarget = new Vector2(Random.Range(110f, W - 20), Random.Range(LakeBottom + 30, Shore - 40));
                    state = "cast";
                    stateT = 0;
                    bobber.enabled = rodLine.enabled = true;
                }
                break;
            case "cast":
            {
                float p = Mathf.Min(1, stateT / 0.6f);
                bob = Vector2.Lerp(RodTip, castTarget, p) + Vector2.up * Mathf.Sin(Mathf.PI * p) * 40;
                if (p >= 1) { state = "wait"; stateT = 0; waitFor = Random.Range(1.2f, 3.0f); }
                break;
            }
            case "wait":
                bob = castTarget + Vector2.up * Mathf.Round(Mathf.Sin(stateT * 3) * 1.2f);
                if (Random.value < dt * 0.8f) bob += Vector2.down;   // 小小的試探
                if (click) Say("……還沒。", 1.0f);   // 太早點不會失去這一竿
                if (stateT > waitFor) { state = "bite"; stateT = 0; caughtKind = PickKind(); }
                break;
            case "bite":
                bob = castTarget + Vector2.down * 3;
                bang.enabled = true;
                bang.transform.position = new Vector3(bob.x, bob.y + 8, 0);
                if (click)
                {
                    state = "reel";
                    stateT = 0;
                    hits = misses = 0;
                    marker = 0.5f;
                    zoneC = Random.Range(0.2f, 0.8f);
                    bang.enabled = false;
                }
                else if (stateT > 1.6f) { Say("……跑掉了。再一次。", 1.6f); Ready(); }
                break;
            case "reel":
            {
                var k = Kinds[caughtKind];
                marker += markerDir * k.speed * dt * (0.9f + 0.2f * Mathf.Sin(stateT * 2.3f));
                if (marker > 1) { marker = 1; markerDir = -1; }
                if (marker < 0) { marker = 0; markerDir = 1; }
                bob = castTarget + new Vector2(Mathf.Sin(stateT * 9) * 2, -2);
                if (click)
                {
                    if (Mathf.Abs(marker - zoneC) <= k.zone / 2)
                    {
                        hits++;
                        her.Squash = 0.4f;
                        zoneC = Mathf.Clamp(zoneC + Random.Range(-0.2f, 0.2f), k.zone / 2, 1 - k.zone / 2);   // 亮區只小小移動
                        castTarget = Vector2.Lerp(castTarget, RodTip + new Vector2(30, -30), 0.3f);
                    }
                    else misses++;
                }
                if (hits >= k.need) Catch();
                else if (misses >= MaxMisses) { Say("……跑掉了。再一次。", 1.6f); Ready(); }
                break;
            }
            case "caught":
                caughtSr.transform.position = new Vector3(RodTip.x + 18, RodTip.y + 8 + Mathf.Sin(stateT * 4) * 2, 0);
                if (stateT > 0.5f && click) Ready();
                break;
            case "over":
                if (stateT > 0.8f && click) { cast = 0; score = 0; Ready(); }
                break;
        }
        if (bobber.enabled)
        {
            bobber.transform.position = new Vector3(Mathf.Round(bob.x), Mathf.Round(bob.y), 0);
            var a = RodTip;
            var d = bob - a;
            rodLine.transform.position = new Vector3((a.x + bob.x) / 2, (a.y + bob.y) / 2, 0);
            rodLine.transform.localScale = new Vector3(d.magnitude, 1, 1);
            rodLine.transform.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
        }
        if (state == "caught" && caughtKind == 3)
            caughtSr.color = Color.HSVToRGB(Mathf.Repeat(stateT * 0.6f, 1f), 0.45f, 1f);
    }

    void Catch()
    {
        var k = Kinds[caughtKind];
        cast++;
        state = "caught";
        stateT = 0;
        bobber.enabled = rodLine.enabled = false;
        caughtSr.enabled = true;
        caughtSr.sprite = caughtKind == 4 ? fishSprite : Pix.Load(k.sprite, new Vector2(0.5f, 0.5f));
        caughtSr.color = k.tint;
        caughtSr.transform.localScale = caughtKind == 1 ? new Vector3(0.6f, 0.6f, 1) : new Vector3(1.6f, 1.6f, 1);
        score += k.points;
        dex[caughtKind]++;
        PlayerPrefs.SetInt("fish_dex_" + caughtKind, dex[caughtKind]);
        PlayerPrefs.Save();
        her.Squash = 0.8f;
        Say(k.line, 2.4f);
    }

    int DexDone() { int c = 0; foreach (var d in dex) if (d > 0) c++; return c; }

    void Finish()
    {
        bool full = DexDone() == Kinds.Length;
        best = Mathf.Max(best, score);
        PlayerPrefs.SetInt("best_fish", best);
        PlayerPrefs.Save();
        GameResult.Add("fish", score, DexDone(), full);
        Say(full ? "……圖鑑，集滿了。" : "……今天，釣到很多。", 3f);
    }

    void OnGUI()
    {
        UI.Panel(4, 4, 100, 32);
        UI.Text(8, 6, "分數 " + score + "  釣到 " + Mathf.Min(cast, Casts) + "/" + Casts, Pix.C(255, 248, 206));
        UI.Text(8, 19, "最佳 " + best, Pix.C(206, 200, 236));
        // 圖鑑
        UI.Panel(W - 74, 4, 70, 76);
        UI.Text(W - 70, 6, "圖鑑 " + DexDone() + "/" + Kinds.Length, Pix.C(206, 226, 168));
        for (int i = 0; i < Kinds.Length; i++)
            UI.Text(W - 70, 20 + i * 11, (dex[i] > 0 ? Kinds[i].name : "？？？") + (dex[i] > 0 ? " ×" + dex[i] : ""),
                    dex[i] > 0 ? Pix.C(236, 232, 255) : Pix.C(110, 104, 140), 9, TextAnchor.UpperLeft, 70);
        if (state == "ready") UI.Text(10, H - 20, "點一下拋竿", Pix.C(176, 214, 244));
        if (state == "wait") UI.Text(10, H - 20, "等浮標沉下去……", Pix.C(176, 214, 244));
        if (state == "bite") UI.Text(10, H - 24, "上鉤了！點一下！", Pix.C(255, 248, 206), 16);
        if (state == "reel")
        {
            var k = Kinds[caughtKind];
            float bx = 30, by = H - 34, bw = 180;
            Pix.Box(UI.R(bx, by, bw, 12), Pix.C(30, 28, 46), Pix.C(150, 140, 200));
            Pix.Box(UI.R(bx + bw * (zoneC - k.zone / 2), by + 2, bw * k.zone, 8), Pix.C(206, 226, 168), Pix.C(206, 226, 168));
            Pix.Box(UI.R(bx + bw * marker - 2, by - 3, 4, 18), Pix.C(255, 248, 206), PixTex.Outline);
            UI.Text(bx, by - 16, "光點停在綠色時點一下  " + new string('●', hits) + new string('○', Mathf.Max(0, k.need - hits))
                    + "  失手 " + misses + "/" + MaxMisses, Pix.C(236, 232, 255), 10, TextAnchor.UpperLeft, 220);
        }
        if (state == "caught")
            UI.Text(10, H - 20, "釣到「" + Kinds[caughtKind].name + "」 +" + Kinds[caughtKind].points + "　（點一下繼續）",
                    Pix.C(255, 248, 206), 11, TextAnchor.UpperLeft, 230);
        if (lineT > 0) UI.Say(her.transform.position.x + 6, H - (her.transform.position.y + 70), line);
        if (state == "over")
            UI.Result("……收竿。", "分數 " + score + "  圖鑑 " + DexDone() + "/" + Kinds.Length, "最佳 " + best);
    }
}
