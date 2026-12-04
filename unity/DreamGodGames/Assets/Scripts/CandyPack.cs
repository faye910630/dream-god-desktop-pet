using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 星星糖工坊（打包）：各種星星糖從輸送帶流過來，把最前面那顆放進對的罐子。
/// 罐子：白／粉／藍／金四色＋紫色的「惡夢瓶」；點罐子或按 1～5。一罐裝滿 5 顆就綁上月光花蝴蝶結出貨。
/// 彩虹糖放哪罐都可以（加分），紫色的惡夢糖要丟進惡夢瓶；放錯或讓糖掉下輸送帶會斷連擊。一場 90 秒。
/// </summary>
public class CandyPack : MonoBehaviour
{
    const float W = GameView.W, H = GameView.H;
    const float BeltY = 268f, JarY = 34f, DayLength = 90f;
    const int JarCap = 5;

    static readonly Color[] Fill = { Pix.C(248, 248, 252), Pix.C(255, 184, 206), Pix.C(170, 206, 255), Pix.C(255, 220, 120) };
    static readonly string[] JarNames = { "白", "粉", "藍", "金", "惡夢" };
    const int Rainbow = 4, Nightmare = 5;   // 糖的種類：0～3 一般顏色、4 彩虹、5 惡夢

    class Candy
    {
        public int kind, shape;
        public bool flower;
        public float x, flyT = -1;
        public int target;
        public Vector2 from;
        public SpriteRenderer sr;
    }

    class Jar
    {
        public int count;
        public float shipT = -1, slide;
        public SpriteRenderer glass, label, bow;
        public readonly List<SpriteRenderer> inside = new List<SpriteRenderer>();
    }

    readonly List<Candy> belt = new List<Candy>();
    readonly List<Candy> flying = new List<Candy>();
    readonly Jar[] jars = new Jar[5];
    readonly float[] jarX = { 26, 70, 114, 158, 210 };
    Sprite[,,] candy;
    Sprite rainbowSprite, nightmareSprite, jarSprite, potSprite, mini;
    Transform world;
    Character her;
    SpriteRenderer beltSr;
    float t, spawnT = 0.6f, lineT, stateT, beltShift;
    int score, combo, bestCombo, shipped, packed, mistakes, best;
    string state = "play", line = "";

    void Start()
    {
        world = new GameObject("World").transform;
        NightBg.Build(world, 0, Color.clear);
        candy = new Sprite[4, 3, 2];
        for (int c = 0; c < 4; c++)
            for (int s = 0; s < 3; s++)
                for (int f = 0; f < 2; f++)
                    candy[c, s, f] = MakeCandy(Fill[c], s, f == 1);
        rainbowSprite = MakeCandy(Color.white, 0, true);
        nightmareSprite = MakeCandy(Pix.C(128, 82, 168), 0, false);
        mini = Pix.Dot;
        jarSprite = MakeJar(false);
        potSprite = MakeJar(true);
        // 輸送帶
        var belt0 = Pix.Make("BeltBase", Pix.Dot, -2, world);
        belt0.color = Pix.C(70, 58, 96);
        belt0.transform.position = new Vector3(W / 2, BeltY - 6, 0);
        belt0.transform.localScale = new Vector3(W, 10, 1);
        beltSr = Pix.Make("Belt", MakeBelt(), -1, world);
        beltSr.transform.position = new Vector3(W / 2, BeltY - 1, 0);
        for (int i = 0; i < 4; i++)
        {
            var leg = Pix.Make("Leg", Pix.Dot, -3, world);
            leg.color = Pix.C(46, 38, 70);
            leg.transform.position = new Vector3(20 + i * 66, BeltY - 24, 0);
            leg.transform.localScale = new Vector3(4, 30, 1);
        }
        var end = Pix.Make("Moonflower", Pix.Load("moonflower_glow", new Vector2(0.5f, 0f)), 0, world);
        end.transform.position = new Vector3(W - 8, BeltY, 0);
        end.transform.localScale = new Vector3(0.5f, 0.5f, 1);
        // 罐子
        var shelf = Pix.Make("Shelf", Pix.Dot, -2, world);
        shelf.color = Pix.C(120, 88, 64);
        shelf.transform.position = new Vector3(W / 2, JarY - 4, 0);
        shelf.transform.localScale = new Vector3(W, 6, 1);
        for (int i = 0; i < 5; i++)
        {
            var j = new Jar();
            j.glass = Pix.Make("Jar", i == 4 ? potSprite : jarSprite, 2, world);
            j.label = Pix.Make("Label", i == 4 ? nightmareSprite : candy[i, 0, 0], 4, world);
            j.bow = Pix.Make("Bow", Pix.Load("moonflower", new Vector2(0.5f, 0f)), 5, world);
            j.bow.transform.localScale = new Vector3(0.4f, 0.4f, 1);
            j.bow.enabled = false;
            jars[i] = j;
        }
        her = Character.Create(Boot.Outfit, world);
        her.FlapSpeed = 4f;
        her.FlapAmp = 0.2f;
        her.transform.position = new Vector3(120, 120, 0);
        best = PlayerPrefs.GetInt("best_candy", 0);
        Say("……開工了。", 2f);
    }

    // ---------------------------------------------------------------- 點陣圖
    static bool InShape(int shape, float x, float y)
    {
        if (shape == 0)
        {
            float a = Mathf.Atan2(y, x) + Mathf.PI / 2, r = Mathf.Sqrt(x * x + y * y);
            return r <= 0.45f + 0.5f * (Mathf.Cos(5 * a) * 0.5f + 0.5f);
        }
        if (shape == 1)
        {
            float yy = y + 0.15f;
            bool lobe = (x + 0.42f) * (x + 0.42f) + (yy + 0.3f) * (yy + 0.3f) < 0.2f
                     || (x - 0.42f) * (x - 0.42f) + (yy + 0.3f) * (yy + 0.3f) < 0.2f;
            return lobe || (yy > -0.35f && Mathf.Abs(x) < 0.85f * (1 - (yy + 0.35f) / 1.3f));
        }
        bool big = x * x + y * y < 0.85f;
        bool cut = (x - 0.45f) * (x - 0.45f) + (y + 0.2f) * (y + 0.2f) < 0.6f;
        return big && !cut;
    }

    static Sprite MakeCandy(Color fill, int shape, bool flower)
    {
        var p = new PixTex(16, 16);
        var shade = Color.Lerp(fill, Color.black, 0.18f);
        for (int y = 0; y < 16; y++)
            for (int x = 0; x < 16; x++)
            {
                float fx = (x - 7.5f) / 7f, fy = (y - 7.5f) / 7f;
                if (InShape(shape, fx, fy)) p.Set(x, y, fx + fy > 0.6f ? shade : fill);
            }
        p.Set(5, 5, Color.white);
        p.Set(6, 4, Color.white);
        if (flower) p.Moonflower(shape == 2 ? 6 : 8, 8);
        p.AddOutline(PixTex.Outline);
        return p.Sprite(new Vector2(0.5f, 0.5f));
    }

    static Sprite MakeJar(bool nightmare)
    {
        var p = new PixTex(30, 38);
        var glass = nightmare ? new Color(0.45f, 0.3f, 0.6f, 0.55f) : new Color(0.82f, 0.88f, 1f, 0.32f);
        var rim = nightmare ? Pix.C(120, 80, 160) : Pix.C(200, 214, 245);
        p.Rect(3, 8, 26, 37, glass);
        p.Rect(3, 8, 3, 37, rim);
        p.Rect(26, 8, 26, 37, rim);
        p.Rect(3, 37, 26, 37, rim);
        p.Rect(6, 10, 7, 30, new Color(1, 1, 1, 0.5f));   // 玻璃反光
        p.Rect(5, 3, 24, 7, nightmare ? Pix.C(70, 40, 96) : Pix.C(232, 210, 140));   // 蓋子
        p.Rect(5, 3, 24, 3, nightmare ? Pix.C(100, 60, 130) : Pix.C(250, 236, 180));
        p.Moonflower(14, 1);
        p.AddOutline(PixTex.Outline);
        return p.Sprite(new Vector2(0.5f, 0f));
    }

    static Sprite MakeBelt()
    {
        var p = new PixTex((int)W + 16, 6);
        for (int x = 0; x < p.W; x++)
            for (int y = 0; y < 6; y++)
                p.Set(x, y, (x / 4 + y / 3) % 2 == 0 ? Pix.C(110, 96, 150) : Pix.C(92, 80, 130));
        return p.Sprite(new Vector2(0.5f, 0.5f));
    }

    // ---------------------------------------------------------------- 遊戲
    void Say(string s, float dur) { line = s; lineT = dur; }

    float Speed => Mathf.Lerp(26f, 62f, Mathf.Min(1, t / DayLength));

    void Spawn()
    {
        var c = new Candy { shape = Random.Range(0, 3), flower = Random.value < 0.4f, x = -10 };
        float r = Random.value;
        c.kind = r < 0.06f ? Rainbow : r < 0.06f + 0.1f + 0.06f * (t / DayLength) ? Nightmare : Random.Range(0, 4);
        var sp = c.kind == Rainbow ? rainbowSprite : c.kind == Nightmare ? nightmareSprite : candy[c.kind, c.shape, c.flower ? 1 : 0];
        c.sr = Pix.Make("Candy", sp, 3, world);
        belt.Add(c);
    }

    Candy Front()
    {
        Candy best = null;
        foreach (var c in belt) if (best == null || c.x > best.x) best = c;
        return best;
    }

    bool Fits(Candy c, int jar)
    {
        if (c.kind == Nightmare) return jar == 4;
        if (c.kind == Rainbow) return jar != 4;
        return c.kind == jar;
    }

    void Pack(int jar)
    {
        var c = Front();
        if (c == null || jars[jar].shipT >= 0) return;
        belt.Remove(c);
        c.flyT = 0;
        c.target = jar;
        c.from = new Vector2(c.x, BeltY + 6);
        flying.Add(c);
        her.Face = jarX[jar] < 110 ? -1 : jarX[jar] > 130 ? 1 : 0;
    }

    void Land(Candy c)
    {
        var j = jars[c.target];
        if (Fits(c, c.target))
        {
            combo++;
            bestCombo = Mathf.Max(bestCombo, combo);
            packed++;
            score += 1 + (c.kind == Rainbow ? 3 : 0) + Mathf.Min(combo / 5, 4);
            if (c.target == 4) { Destroy(c.sr.gameObject); her.Squash = 0.3f; return; }   // 惡夢瓶不會滿
            j.count++;
            c.sr.transform.localScale = new Vector3(0.55f, 0.55f, 1);
            j.inside.Add(c.sr);
            her.Squash = 0.4f;
            if (j.count >= JarCap)
            {
                j.shipT = 0;
                j.bow.enabled = true;
                shipped++;
                score += 5;
                Say(shipped % 3 == 0 ? "……又一罐。" : "……出貨。", 1.4f);
            }
        }
        else
        {
            combo = 0;
            mistakes++;
            Say(c.kind == Nightmare ? "……惡夢糖，要丟瓶子裡。" : "……放錯了。", 1.6f);
            Destroy(c.sr.gameObject);
        }
    }

    void Update()
    {
        if (GameInput.Escape) Application.Quit();
        float dt = Mathf.Min(Time.deltaTime, 1f / 20f);
        lineT -= dt;
        stateT += dt;
        her.Squash = Mathf.Max(0, her.Squash - dt * 3);
        bool click = GameInput.ConsumeClick();
        int num = GameInput.ConsumeNumber();
        if (state == "over")
        {
            if (stateT > 0.8f && click) Restart();
            Layout();
            return;
        }
        t += dt;
        // 輸送帶
        beltShift = (beltShift + Speed * dt) % 8;
        beltSr.transform.position = new Vector3(W / 2 + beltShift - 4, BeltY - 1, 0);
        spawnT -= dt;
        if (spawnT <= 0)
        {
            Spawn();
            spawnT = Mathf.Lerp(1.7f, 0.85f, Mathf.Min(1, t / DayLength)) * Random.Range(0.8f, 1.2f);
        }
        for (int i = belt.Count - 1; i >= 0; i--)
        {
            var c = belt[i];
            c.x += Speed * dt;
            if (c.x > W + 4)
            {
                belt.RemoveAt(i);
                Destroy(c.sr.gameObject);
                if (c.kind != Nightmare) { combo = 0; mistakes++; Say("……掉下去了。", 1.2f); }
            }
        }
        // 放糖
        int pick = -1;
        if (num >= 1 && num <= 5) pick = num - 1;
        if (click)
        {
            var p = GameInput.ClickPos;
            for (int i = 0; i < 5; i++)
                if (Mathf.Abs(p.x - jarX[i]) < 20 && p.y > JarY - 6 && p.y < JarY + 48) pick = i;
        }
        if (pick >= 0) Pack(pick);
        for (int i = flying.Count - 1; i >= 0; i--)
        {
            var c = flying[i];
            c.flyT += dt / 0.35f;
            var to = new Vector2(jarX[c.target], JarY + 14);
            var pos = Vector2.Lerp(c.from, to, c.flyT) + Vector2.up * Mathf.Sin(Mathf.PI * Mathf.Min(1, c.flyT)) * 26;
            c.sr.transform.position = new Vector3(Mathf.Round(pos.x), Mathf.Round(pos.y), 0);
            if (c.flyT >= 1) { flying.RemoveAt(i); Land(c); }
        }
        // 出貨動畫：滑出去、換新罐子
        for (int i = 0; i < 4; i++)
        {
            var j = jars[i];
            if (j.shipT < 0) continue;
            j.shipT += dt;
            j.slide = j.shipT < 0.5f ? 0 : -(j.shipT - 0.5f) * 140;
            if (j.shipT > 1.3f)
            {
                foreach (var s in j.inside) Destroy(s.gameObject);
                j.inside.Clear();
                j.count = 0;
                j.shipT = -1;
                j.slide = 0;
                j.bow.enabled = false;
            }
        }
        if (her.Squash <= 0.01f) her.Face = 0;
        Layout();
        if (t >= DayLength)
        {
            state = "over";
            stateT = 0;
            best = Mathf.Max(best, score);
            PlayerPrefs.SetInt("best_candy", best);
            PlayerPrefs.Save();
            GameResult.Add("candy", score, shipped, shipped >= 8);
            Say("……打包完成。", 3f);
        }
    }

    void Layout()
    {
        foreach (var c in belt)
        {
            c.sr.transform.position = new Vector3(Mathf.Round(c.x), BeltY + 6, 0);
            if (c.kind == Rainbow) c.sr.color = Color.HSVToRGB(Mathf.Repeat(t * 0.5f + c.x * 0.01f, 1f), 0.45f, 1f);
        }
        var front = Front();
        foreach (var c in belt) c.sr.transform.localScale = c == front ? new Vector3(1.3f, 1.3f, 1) : Vector3.one;
        for (int i = 0; i < 5; i++)
        {
            var j = jars[i];
            float y = JarY + j.slide;
            j.glass.transform.position = new Vector3(jarX[i], y, 0);
            j.label.transform.position = new Vector3(jarX[i], y + 46, 0);
            j.bow.transform.position = new Vector3(jarX[i], y + 34, 0);
            for (int k = 0; k < j.inside.Count; k++)
                j.inside[k].transform.position = new Vector3(jarX[i] - 6 + (k % 2) * 12, y + 6 + (k / 2) * 9, 0);
        }
    }

    void Restart()
    {
        foreach (var c in belt) Destroy(c.sr.gameObject);
        foreach (var c in flying) Destroy(c.sr.gameObject);
        belt.Clear();
        flying.Clear();
        foreach (var j in jars)
        {
            foreach (var s in j.inside) Destroy(s.gameObject);
            j.inside.Clear();
            j.count = 0;
            j.shipT = -1;
            j.slide = 0;
            j.bow.enabled = false;
        }
        t = 0; score = combo = bestCombo = shipped = packed = mistakes = 0; spawnT = 0.6f;
        state = "play";
    }

    void OnGUI()
    {
        UI.Panel(4, 4, 116, 32);
        UI.Text(8, 6, "分數 " + score + "  剩 " + Mathf.Max(0, Mathf.CeilToInt(DayLength - t)) + " 秒", Pix.C(255, 248, 206));
        UI.Text(8, 19, "出貨 " + shipped + " 罐  連擊 " + combo, Pix.C(206, 200, 236));
        UI.Text(W - 110, 8, "最佳 " + best, Pix.C(206, 226, 168), 11, TextAnchor.UpperRight, 104);
        for (int i = 0; i < 5; i++)
            UI.Text(jarX[i] - 20, H - JarY + 2, (i + 1) + " " + JarNames[i], Pix.C(236, 232, 255), 10, TextAnchor.UpperCenter, 40);
        if (t < 5f && state == "play")
            UI.Text(8, 42, "點罐子（或按 1～5）放進最前面的糖\n彩虹糖哪罐都行・惡夢糖丟惡夢瓶",
                    Pix.C(236, 232, 255), 10, TextAnchor.UpperLeft, 230);
        if (lineT > 0) UI.Say(her.transform.position.x, H - (her.transform.position.y + 70), line);
        if (state == "over")
            UI.Result("……打包完成。", "分數 " + score + "  出貨 " + shipped + " 罐", "最高連擊 " + bestCombo + "  最佳 " + best);
    }
}
