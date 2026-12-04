using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 泡影夜航（直向彈幕射擊）：朵莉姆在夢的夜空飛行，自動吐出夢泡泡，打散飄來的惡夢、閃過它們的彈幕。
/// 操作：方向鍵／WASD 移動（或滑鼠帶著走）、按住 Shift 慢速精準移動（顯示判定點）、Esc 離開。
/// 收集星星糖會提升泡泡火力；每 60 秒出現「惡夢之繭」頭目，打倒會掉月光花回復一顆心。
/// 擦過子彈（擦彈）也會加分。五顆心用完就醒來，可以馬上再玩一次。
/// </summary>
public class Shooter : MonoBehaviour
{
    const float W = GameView.W, H = GameView.H;
    const float Speed = 150f, Slow = 65f, HitR = 1.5f, Graze = 12f, BulletK = 0.5f;   // BulletK：子彈速度倍率（調簡單）

    class Bullet { public float x, y, vx, vy, r; public bool grazed; public SpriteRenderer sr; }
    class Enemy
    {
        public string kind; public float x, y, vx, vy, hp, maxHp, t, fireT, ph, size; public bool boss;
        public SpriteRenderer sr; public int pattern;
    }
    class Item { public string kind; public float x, y, vy; public SpriteRenderer sr; }
    class Fx { public float x, y, vx, vy, life; public SpriteRenderer sr; }

    readonly List<Bullet> shots = new List<Bullet>(), foes = new List<Bullet>();
    readonly List<Enemy> enemies = new List<Enemy>();
    readonly List<Item> items = new List<Item>();
    readonly List<Fx> fxs = new List<Fx>();
    readonly List<(SpriteRenderer sr, float speed)> sky = new List<(SpriteRenderer, float)>();
    readonly List<(SpriteRenderer sr, float speed)> clouds = new List<(SpriteRenderer, float)>();

    Transform world;
    SpriteRenderer body, wingL, wingR, core;
    Sprite bubbleSpr, bulletSpr, bulletSpr2, nightmare, starSpr, flowerSpr;
    float px, py, t, fireT, spawnT, invuln, bossT, wingT;
    int hearts, score, best, stars, power, grazes, bosses;
    bool over, bossAlive;
    Vector3 lastMouse;
    bool mouseMode;

    void Start()
    {
        var cam = Camera.main;
        cam.backgroundColor = Pix.C(10, 8, 24);
        best = PlayerPrefs.GetInt("best_shooter", 0);
        world = new GameObject("World").transform;
        bubbleSpr = Pix.Circle(3, Pix.C(196, 226, 255), Color.white);
        bulletSpr = Pix.Circle(2, Pix.C(214, 120, 230), Pix.C(255, 220, 255));
        bulletSpr2 = Pix.Circle(3, Pix.C(150, 90, 220), Pix.C(240, 200, 255));
        nightmare = Pix.Load("nightmare", new Vector2(0.5f, 0.5f));
        starSpr = Pix.Load("star1", new Vector2(0.5f, 0.5f));
        flowerSpr = Pix.Load("moonflower_glow", new Vector2(0.5f, 0.5f));
        var rng = new System.Random(3);
        for (int i = 0; i < 90; i++)
        {
            var s = Pix.Make("Star", Pix.Dot, -10, world);
            float layer = i % 3;
            float v = 0.35f + 0.25f * layer;
            s.color = new Color(v, v, Mathf.Min(1, v + 0.1f));
            s.transform.position = new Vector3(rng.Next(0, (int)W), rng.Next(0, (int)H), 0);
            sky.Add((s, 12 + 22 * layer));
        }
        var moon = Pix.Make("Moon", Pix.Circle(14, Pix.C(226, 228, 214), Pix.C(204, 206, 194)), -9, world);
        moon.transform.position = new Vector3(190, H - 50, 0);
        for (int i = 0; i < 4; i++)
        {
            var c = Pix.Make("Cloud", Pix.Load("cloud", new Vector2(0.5f, 0.5f)), -8, world);
            c.color = new Color(0.55f, 0.55f, 0.75f, 0.45f);
            c.transform.localScale = new Vector3(2, 2, 1);
            c.transform.position = new Vector3(rng.Next(0, (int)W), rng.Next(0, (int)H), 0);
            clouds.Add((c, 18 + 6 * i));
        }
        string dir = "outfit" + Boot.Outfit + "/";
        var bodySpr = Pix.Load(dir + "front32", new Vector2(0.5f, 0.5f));
        if (bodySpr.texture == Texture2D.whiteTexture) bodySpr = Pix.Load("outfit0/front32", new Vector2(0.5f, 0.5f));
        var wtex = Resources.Load<Texture2D>("Pixel/wing32");
        float wh = wtex != null ? wtex.height : 18f;
        var wing = Pix.Load("wing32", new Vector2(0f, (wh - 11) / wh));
        wingL = Pix.Make("WingL", wing, 4, world);
        wingR = Pix.Make("WingR", wing, 4, world);
        body = Pix.Make("Her", bodySpr, 5, world);
        core = Pix.Make("Core", Pix.Circle(2, Color.white, Pix.C(255, 150, 190)), 8, world);
        ResetGame();
    }

    void ResetGame()
    {
        foreach (var b in shots) Destroy(b.sr.gameObject);
        foreach (var b in foes) Destroy(b.sr.gameObject);
        foreach (var e in enemies) Destroy(e.sr.gameObject);
        foreach (var i in items) Destroy(i.sr.gameObject);
        shots.Clear(); foes.Clear(); enemies.Clear(); items.Clear();
        px = W / 2; py = 50; t = 0; fireT = 0; spawnT = 1.5f; invuln = 1.5f; bossT = 60f;
        hearts = 7; score = 0; stars = 0; power = 1; grazes = 0; bosses = 0;
        over = false; bossAlive = false;
        lastMouse = Input.mousePosition;
    }

    float Level => 1f + t / 240f + bosses * 0.15f;   // 難度上升得慢一點

    void Update()
    {
        if (GameInput.Escape)
        {
            if (t > 3f) GameResult.Add("shooter", score, stars, bosses > 0);
            Application.Quit();
            return;
        }
        float dt = Mathf.Min(Time.deltaTime, 1f / 20f);
        ScrollSky(dt);
        UpdateFx(dt);
        if (over)
        {
            if (GameInput.ConsumeClick() || Input.GetKeyDown(KeyCode.R)) ResetGame();
            DrawHer();
            return;
        }
        GameInput.ConsumeClick();
        t += dt;
        Move(dt);
        Fire(dt);
        Spawn(dt);
        StepEnemies(dt);
        StepBullets(dt);
        StepItems(dt);
        DrawHer();
    }

    // ------------------------------------------------------------ 玩家
    void Move(float dt)
    {
        bool slow = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
        float sp = slow ? Slow : Speed;
        float dx = (Input.GetKey(KeyCode.RightArrow) || Input.GetKey(KeyCode.D) ? 1 : 0) - (Input.GetKey(KeyCode.LeftArrow) || Input.GetKey(KeyCode.A) ? 1 : 0);
        float dy = (Input.GetKey(KeyCode.UpArrow) || Input.GetKey(KeyCode.W) ? 1 : 0) - (Input.GetKey(KeyCode.DownArrow) || Input.GetKey(KeyCode.S) ? 1 : 0);
        var m = Input.mousePosition;
        bool inside = m.x >= 0 && m.y >= 0 && m.x <= Screen.width && m.y <= Screen.height;
        if (!inside) mouseMode = false;
        else if ((m - lastMouse).sqrMagnitude > 4) mouseMode = true;
        lastMouse = m;
        if (dx != 0 || dy != 0)
        {
            mouseMode = false;
            var v = new Vector2(dx, dy).normalized * sp;
            px += v.x * dt;
            py += v.y * dt;
        }
        else if (mouseMode && Screen.width > 0)
        {
            float tx = m.x / Screen.width * W, ty = m.y / Screen.height * H + 14;
            var d = new Vector2(tx - px, ty - py);
            float step = sp * 1.4f * dt;
            if (d.magnitude > step) d = d.normalized * step;
            px += d.x;
            py += d.y;
        }
        px = Mathf.Clamp(px, 8, W - 8);
        py = Mathf.Clamp(py, 12, H - 40);
        invuln = Mathf.Max(0, invuln - dt);
        core.enabled = slow;
    }

    void Fire(float dt)
    {
        fireT -= dt;
        if (fireT > 0) return;
        fireT = 0.11f;
        Shot(0);
        if (power >= 2) { Shot(-0.12f); Shot(0.12f); }
        if (power >= 3) { Shot(-0.3f); Shot(0.3f); }
    }

    void Shot(float ang)
    {
        var sr = Pix.Make("Bubble", bubbleSpr, 3, world);
        shots.Add(new Bullet { x = px, y = py + 10, vx = Mathf.Sin(ang) * 300, vy = Mathf.Cos(ang) * 300, r = 3, sr = sr });
    }

    void DrawHer()
    {
        wingT += Time.deltaTime;
        float flap = 1f - 0.45f * (0.5f + 0.5f * Mathf.Sin(wingT * 22));
        var pos = new Vector3(Mathf.Round(px), Mathf.Round(py), 0);
        body.transform.position = pos;
        wingR.transform.position = pos + new Vector3(1, 1, 0);
        wingR.transform.localScale = new Vector3(flap, 1, 1);
        wingL.transform.position = pos + new Vector3(-1, 1, 0);
        wingL.transform.localScale = new Vector3(-flap, 1, 1);
        core.transform.position = pos + new Vector3(0, 1, 0);
        bool blink = invuln > 0 && ((int)(invuln * 14)) % 2 == 1;
        body.enabled = wingL.enabled = wingR.enabled = !blink && !over;
    }

    // ------------------------------------------------------------ 敵人與波次
    void Spawn(float dt)
    {
        bossT -= dt;
        if (bossT <= 0 && !bossAlive)
        {
            SpawnBoss();
            return;
        }
        if (bossAlive) return;
        spawnT -= dt;
        if (spawnT > 0) return;
        spawnT = Mathf.Max(1.0f, 2.4f / Level) * Random.Range(0.8f, 1.2f);
        float r = Random.value;
        if (r < 0.55f)
        {
            int n = Random.Range(2, 4);
            float x0 = Random.Range(30f, W - 30), side = Random.value < 0.5f ? -1 : 1;
            for (int i = 0; i < n; i++)
                AddEnemy("wisp", x0 + side * i * 16, H + 10 + i * 14, 0, -Random.Range(40f, 55f) * Mathf.Sqrt(Level), 2, 1f);
        }
        else if (r < 0.8f)
        {
            float side = Random.value < 0.5f ? -1 : 1;
            AddEnemy("sweeper", side < 0 ? -10 : W + 10, Random.Range(H * 0.55f, H - 40), -side * 55, 0, 4, 1.2f);
        }
        else
        {
            AddEnemy("orb", Random.Range(40f, W - 40), H + 12, 0, -60, 10 + 2 * Level, 1.8f);
        }
    }

    Enemy AddEnemy(string kind, float x, float y, float vx, float vy, float hp, float size)
    {
        var sr = Pix.Make(kind, nightmare, 2, world);
        sr.transform.localScale = new Vector3(size, size, 1);
        var e = new Enemy { kind = kind, x = x, y = y, vx = vx, vy = vy, hp = hp, maxHp = hp, size = size, sr = sr,
                            ph = Random.Range(0f, 6f), fireT = Random.Range(0.6f, 1.6f) };
        enemies.Add(e);
        return e;
    }

    void SpawnBoss()
    {
        bossAlive = true;
        var e = AddEnemy("boss", W / 2, H + 30, 0, -40, 110 + 40 * bosses, 4f);
        e.boss = true;
        e.sr.color = Pix.C(220, 190, 255);
        Burst(W / 2, H - 30, Pix.C(150, 90, 180), 20);
    }

    void StepEnemies(float dt)
    {
        for (int i = enemies.Count - 1; i >= 0; i--)
        {
            var e = enemies[i];
            e.t += dt;
            switch (e.kind)
            {
                case "wisp":
                    e.x += Mathf.Sin(e.t * 2.4f + e.ph) * 40 * dt;
                    e.y += e.vy * dt;
                    if ((e.fireT -= dt) <= 0) { e.fireT = 4.6f / Mathf.Sqrt(Level); if (e.y < H - 20) Aimed(e.x, e.y, 60 + 8 * Level, 1, 0); }
                    break;
                case "sweeper":
                    e.x += e.vx * dt;
                    e.y += Mathf.Sin(e.t * 3 + e.ph) * 12 * dt;
                    if ((e.fireT -= dt) <= 0) { e.fireT = 3.0f / Mathf.Sqrt(Level); Fan(e.x, e.y, -90, 2, 30, 60 + 5 * Level); }
                    break;
                case "orb":
                    if (e.t < 1.6f) e.y += e.vy * dt;
                    else if (e.t > 9f) e.y += 50 * dt;
                    if (e.t > 1.6f && (e.fireT -= dt) <= 0) { e.fireT = 3.8f / Mathf.Sqrt(Level); Ring(e.x, e.y, 5 + (int)Level, 46 + 3 * Level, e.t * 20); }
                    break;
                case "boss":
                    StepBoss(e, dt);
                    break;
            }
            e.sr.transform.position = new Vector3(Mathf.Round(e.x + (e.boss ? 0 : Mathf.Sin(t * 8 + e.ph))), Mathf.Round(e.y), 0);
            e.sr.color = e.ph < -50 ? Color.white : (e.boss ? Pix.C(220, 190, 255) : Color.white);
            if (e.ph < -50) e.ph += 1;   // 被打到閃一下
            if (e.y < -30 || e.x < -40 || e.x > W + 40 || (e.kind == "orb" && e.y > H + 40 && e.t > 9))
            {
                Destroy(e.sr.gameObject);
                enemies.RemoveAt(i);
            }
        }
    }

    void StepBoss(Enemy e, float dt)
    {
        if (e.t < 2.2f) { e.y += e.vy * dt; return; }
        e.x = W / 2 + Mathf.Sin((e.t - 2.2f) * 0.7f) * 70;
        int pat = (int)((e.t - 2.2f) / 5f) % 3;
        e.fireT -= dt;
        if (e.fireT > 0) return;
        switch (pat)
        {
            case 0:   // 螺旋：四條旋轉的花瓣
                e.fireT = 0.32f;
                for (int k = 0; k < 2; k++) Dir(e.x, e.y - 10, e.t * 100 + k * 180, 55 + 4 * bosses, true);
                break;
            case 1:   // 交錯的環
                e.fireT = 1.7f;
                e.pattern++;
                Ring(e.x, e.y - 10, 8 + bosses, 50, e.pattern % 2 == 0 ? 0 : 22);
                break;
            default:   // 對準她的扇形
                e.fireT = 1.3f;
                Aimed(e.x, e.y - 10, 65 + 6 * bosses, 2, 24);
                break;
        }
    }

    // ------------------------------------------------------------ 彈幕
    void Dir(float x, float y, float deg, float sp, bool big = false)
    {
        float a = deg * Mathf.Deg2Rad;
        var sr = Pix.Make("Foe", big ? bulletSpr2 : bulletSpr, 6, world);
        foes.Add(new Bullet { x = x, y = y, vx = Mathf.Cos(a) * sp * BulletK, vy = Mathf.Sin(a) * sp * BulletK, r = big ? 3 : 2, sr = sr });
    }

    void Aimed(float x, float y, float sp, int n, float spread)
    {
        float baseDeg = Mathf.Atan2(py - y, px - x) * Mathf.Rad2Deg;
        for (int i = 0; i < n; i++) Dir(x, y, baseDeg + (i - (n - 1) / 2f) * spread, sp);
    }

    void Fan(float x, float y, float deg, int n, float spread, float sp)
    {
        for (int i = 0; i < n; i++) Dir(x, y, deg + (i - (n - 1) / 2f) * spread, sp);
    }

    void Ring(float x, float y, int n, float sp, float off)
    {
        for (int i = 0; i < n; i++) Dir(x, y, off + i * 360f / n, sp, true);
    }

    void StepBullets(float dt)
    {
        for (int i = shots.Count - 1; i >= 0; i--)
        {
            var b = shots[i];
            b.x += b.vx * dt;
            b.y += b.vy * dt;
            bool gone = b.y > H + 8;
            foreach (var e in enemies)
            {
                float rr = 6 * e.size;
                if (e.boss && e.t < 2.2f) continue;
                if ((b.x - e.x) * (b.x - e.x) + (b.y - e.y) * (b.y - e.y) < rr * rr)
                {
                    e.hp -= 1;
                    e.ph = -52;
                    gone = true;
                    if (e.hp <= 0) Kill(e);
                    break;
                }
            }
            if (gone) { Destroy(b.sr.gameObject); shots.RemoveAt(i); }
            else b.sr.transform.position = new Vector3(Mathf.Round(b.x), Mathf.Round(b.y), 0);
        }
        enemies.RemoveAll(e =>
        {
            if (e.hp > 0) return false;
            Destroy(e.sr.gameObject);
            return true;
        });
        float hy = py + 1;
        for (int i = foes.Count - 1; i >= 0; i--)
        {
            var b = foes[i];
            b.x += b.vx * dt;
            b.y += b.vy * dt;
            float d2 = (b.x - px) * (b.x - px) + (b.y - hy) * (b.y - hy);
            bool gone = b.x < -10 || b.x > W + 10 || b.y < -10 || b.y > H + 10;
            if (invuln <= 0 && d2 < (HitR + b.r) * (HitR + b.r))
            {
                Hit();
                gone = true;
            }
            else if (!b.grazed && d2 < Graze * Graze)
            {
                b.grazed = true;
                grazes++;
                score += 1;
                Spark(b.x, b.y);
            }
            if (gone) { Destroy(b.sr.gameObject); foes.RemoveAt(i); }
            else b.sr.transform.position = new Vector3(Mathf.Round(b.x), Mathf.Round(b.y), 0);
        }
    }

    void Kill(Enemy e)
    {
        if (e.boss)
        {
            bosses++;
            bossAlive = false;
            bossT = 60f;
            score += 100;
            Burst(e.x, e.y, Pix.C(255, 248, 206), 40);
            foreach (var b in foes) { Destroy(b.sr.gameObject); }
            foes.Clear();
            Drop("flower", e.x, e.y);
            for (int k = 0; k < 6; k++) Drop("star", e.x + Random.Range(-30f, 30f), e.y + Random.Range(-10f, 20f));
            return;
        }
        score += e.kind == "orb" ? 15 : e.kind == "sweeper" ? 8 : 4;
        Burst(e.x, e.y, Pix.C(150, 90, 180), 8);
        if (Random.value < (e.kind == "orb" ? 1f : 0.45f)) Drop("star", e.x, e.y);
    }

    void Hit()
    {
        hearts--;
        invuln = 4f;
        Burst(px, py, Pix.C(255, 150, 182), 14);
        foreach (var b in foes.ToArray())
            if ((b.x - px) * (b.x - px) + (b.y - py) * (b.y - py) < 70 * 70) { Destroy(b.sr.gameObject); foes.Remove(b); }
        if (hearts <= 0)
        {
            over = true;
            best = Mathf.Max(best, score);
            PlayerPrefs.SetInt("best_shooter", best);
            PlayerPrefs.Save();
            GameResult.Add("shooter", score, stars, bosses > 0);
        }
    }

    // ------------------------------------------------------------ 道具
    void Drop(string kind, float x, float y)
    {
        var sr = Pix.Make(kind, kind == "flower" ? flowerSpr : starSpr, 3, world);
        if (kind == "flower") sr.transform.localScale = new Vector3(0.6f, 0.6f, 1);
        items.Add(new Item { kind = kind, x = x, y = y, vy = 40, sr = sr });
    }

    void StepItems(float dt)
    {
        for (int i = items.Count - 1; i >= 0; i--)
        {
            var it = items[i];
            it.vy -= 70 * dt;
            it.y += Mathf.Max(it.vy, -55) * dt;
            float dx = it.x - px, dy = it.y - py;
            if (dx * dx + dy * dy < 40 * 40)   // 靠近會被吸過來
            {
                it.x -= dx * 4 * dt;
                it.y -= dy * 4 * dt;
            }
            if (dx * dx + dy * dy < 12 * 12)
            {
                if (it.kind == "flower") hearts = Mathf.Min(7, hearts + 1);
                else
                {
                    stars++;
                    score += 5;
                    power = Mathf.Min(3, 1 + stars / 10);
                }
                Spark(it.x, it.y);
                Destroy(it.sr.gameObject);
                items.RemoveAt(i);
                continue;
            }
            if (it.y < -10) { Destroy(it.sr.gameObject); items.RemoveAt(i); continue; }
            it.sr.transform.position = new Vector3(Mathf.Round(it.x), Mathf.Round(it.y), 0);
        }
    }

    // ------------------------------------------------------------ 背景與特效
    void ScrollSky(float dt)
    {
        foreach (var (sr, sp) in sky)
        {
            var p = sr.transform.position;
            p.y -= sp * dt;
            if (p.y < 0) { p.y += H; p.x = Random.Range(0, (int)W); }
            sr.transform.position = new Vector3(p.x, p.y, 0);
        }
        foreach (var (sr, sp) in clouds)
        {
            var p = sr.transform.position;
            p.y -= sp * dt;
            if (p.y < -20) { p.y += H + 40; p.x = Random.Range(0, (int)W); }
            sr.transform.position = new Vector3(p.x, Mathf.Round(p.y), 0);
        }
    }

    void Burst(float x, float y, Color c, int n)
    {
        for (int i = 0; i < n; i++)
        {
            float a = Random.Range(0f, Mathf.PI * 2), s = Random.Range(25f, 70f);
            var sr = Pix.Make("Fx", Pix.Dot, 7, world);
            sr.color = c;
            fxs.Add(new Fx { x = x, y = y, vx = Mathf.Cos(a) * s, vy = Mathf.Sin(a) * s, life = Random.Range(0.35f, 0.7f), sr = sr });
        }
    }

    void Spark(float x, float y)
    {
        var sr = Pix.Make("Fx", Pix.Load("spark", new Vector2(0.5f, 0.5f)), 7, world);
        fxs.Add(new Fx { x = x, y = y, vx = 0, vy = 20, life = 0.3f, sr = sr });
    }

    void UpdateFx(float dt)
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
    void OnGUI()
    {
        float z = Screen.height / H;
        int fs = Mathf.RoundToInt(11 * z);
        Pix.Box(new Rect(2 * z, 2 * z, 92 * z, 42 * z), Pix.C(8, 8, 16), Pix.C(60, 56, 92));
        GUI.Label(new Rect(5 * z, 3 * z, 200, 40), "分數 " + score, Pix.Label(fs, Pix.C(255, 248, 206)));
        GUI.Label(new Rect(5 * z, 16 * z, 200, 40), "最佳 " + Mathf.Max(best, score), Pix.Label(fs, Pix.C(206, 226, 168)));
        GUI.Label(new Rect(5 * z, 29 * z, 200, 40), new string('♥', Mathf.Max(0, hearts)) + "  火力" + power, Pix.Label(fs, Pix.C(255, 150, 182)));
        foreach (var e in enemies)
        {
            if (!e.boss) continue;
            GUI.Label(new Rect(100 * z, 3 * z, 200, 40), "惡夢之繭", Pix.Label(fs, Pix.C(220, 190, 255)));
            Pix.Box(new Rect(100 * z, 17 * z, 134 * z, 6 * z), Pix.C(30, 20, 40), Pix.C(120, 70, 150));
            var old = GUI.color;
            GUI.color = Pix.C(200, 120, 230);
            GUI.DrawTexture(new Rect(101 * z, 18 * z, 132 * z * Mathf.Clamp01(e.hp / e.maxHp), 4 * z), Texture2D.whiteTexture);
            GUI.color = old;
        }
        if (!bossAlive && bossT < 4 && !over)
            GUI.Label(new Rect(70 * z, H * 0.45f * z, 300, 40), "……惡夢靠近了。", Pix.Label(fs, Pix.C(220, 190, 255)));
        if (over)
        {
            Pix.Box(new Rect(30 * z, 130 * z, 180 * z, 92 * z), Pix.C(14, 14, 34), Pix.C(150, 140, 200));
            var c = Pix.Label(fs, Pix.C(236, 232, 255));
            GUI.Label(new Rect(42 * z, 138 * z, 300, 40), "……夢醒了。", Pix.Label(fs, Pix.C(255, 248, 206)));
            GUI.Label(new Rect(42 * z, 156 * z, 300, 40), $"分數 {score}　最佳 {best}", c);
            GUI.Label(new Rect(42 * z, 170 * z, 300, 40), $"星星糖 {stars}　擦彈 {grazes}　惡夢之繭 {bosses}", c);
            GUI.Label(new Rect(42 * z, 192 * z, 300, 40), "點擊／空白鍵 再做一次夢", Pix.Label(fs, Pix.C(206, 226, 168)));
            GUI.Label(new Rect(42 * z, 205 * z, 300, 40), "Esc 離開", Pix.Label(fs, Pix.C(170, 164, 210)));
        }
    }
}
