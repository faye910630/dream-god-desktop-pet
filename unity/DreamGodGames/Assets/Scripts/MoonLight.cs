using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 月光導流（解謎）：點方塊把水晶藤蔓轉 90 度，讓月光從月亮一路流到每一朵花苞；接通的花苞會開成月光花。
/// 關卡由小到大（4×4 → 6×6），花苞越來越多；六關全亮，整片山谷就亮起來了。
/// 方塊的連接用 4 個位元表示：1 上、2 右、4 下、8 左。
/// </summary>
public class MoonLight : MonoBehaviour
{
    const float W = GameView.W, H = GameView.H;
    const int Cell = 32, MaxLevel = 6;

    int n, level = 1, moves, score, best, srcCol;
    int[,] mask;
    bool[,] bud, lit;
    SpriteRenderer[,] tiles, buds;
    Sprite[] dimPipe = new Sprite[16], litPipe = new Sprite[16];
    Sprite budSprite, flowerSprite, stone;
    Transform world, boardRoot;
    Character her;
    SpriteRenderer beam, moon;
    string state = "play", line = "";
    float lineT, stateT, bounceT;
    Vector2Int bounceCell = new Vector2Int(-1, -1);
    float ox, oy;

    void Start()
    {
        world = new GameObject("World").transform;
        NightBg.Build(world, 0, Color.clear, false);
        for (int m = 0; m < 16; m++)
        {
            dimPipe[m] = MakePipe(m, false);
            litPipe[m] = MakePipe(m, true);
        }
        stone = MakeStone();
        budSprite = MakeBud();
        flowerSprite = Pix.Load("moonflower_glow", new Vector2(0.5f, 0.5f));
        moon = Pix.Make("Moon", Pix.Circle(11, Pix.C(236, 236, 222), Pix.C(210, 212, 198)), 2, world);
        beam = Pix.Make("Beam", Pix.Dot, 1, world);
        beam.color = new Color(0.86f, 0.93f, 1f, 0.9f);
        her = Character.Create(Boot.Outfit, world);
        her.FlapSpeed = 4f;
        her.FlapAmp = 0.2f;
        her.transform.position = new Vector3(34, 6, 0);
        best = PlayerPrefs.GetInt("best_light", 0);
        StartLevel();
    }

    // ---------------------------------------------------------------- 點陣圖
    static Sprite MakePipe(int m, bool on)
    {
        var p = new PixTex(Cell, Cell);
        var core = on ? Pix.C(232, 244, 255) : Pix.C(96, 88, 150);
        var rim = on ? Pix.C(150, 186, 255) : Pix.C(56, 50, 96);
        int c = Cell / 2;
        void Arm(int dx, int dy)
        {
            for (int k = 0; k <= c; k++)
            {
                int x = c + dx * k, y = c + dy * k;
                for (int w = -3; w <= 3; w++)
                {
                    int px = dx == 0 ? x + w : x, py = dy == 0 ? y + w : y;
                    p.Set(px, py, Mathf.Abs(w) >= 2 ? rim : core);
                }
            }
        }
        if ((m & 1) != 0) Arm(0, -1);
        if ((m & 2) != 0) Arm(1, 0);
        if ((m & 4) != 0) Arm(0, 1);
        if ((m & 8) != 0) Arm(-1, 0);
        p.Ellipse(c, c, 4.5f, 4.5f, rim);
        p.Ellipse(c, c, 2.5f, 2.5f, on ? Pix.C(255, 255, 255) : Pix.C(130, 120, 190));
        // 藤蔓上的小葉子
        if (m != 0) { p.Set(c + 5, c - 5, Pix.C(98, 150, 84)); p.Set(c - 5, c + 5, Pix.C(98, 150, 84)); }
        return p.Sprite(new Vector2(0.5f, 0.5f));
    }

    static Sprite MakeStone()
    {
        var p = new PixTex(Cell, Cell);
        p.Rect(1, 1, Cell - 2, Cell - 2, Pix.C(22, 20, 40));
        p.Rect(1, 1, Cell - 2, 1, Pix.C(40, 36, 70));
        p.Rect(1, 1, 1, Cell - 2, Pix.C(40, 36, 70));
        p.Rect(1, Cell - 2, Cell - 2, Cell - 2, Pix.C(14, 12, 28));
        p.Rect(Cell - 2, 1, Cell - 2, Cell - 2, Pix.C(14, 12, 28));
        return p.Sprite(new Vector2(0.5f, 0.5f));
    }

    static Sprite MakeBud()
    {
        var p = new PixTex(12, 16);
        var g = Pix.C(98, 150, 84);
        p.Rect(5, 9, 6, 15, g);
        p.Ellipse(5.5f, 6, 3.2f, 5, Pix.C(226, 232, 214));
        p.Line(5, 2, 6, 9, Pix.C(196, 222, 160));
        p.Set(3, 12, g); p.Set(8, 11, g);
        p.AddOutline(PixTex.Outline);
        return p.Sprite(new Vector2(0.5f, 0.5f));
    }

    // ---------------------------------------------------------------- 關卡生成
    static int Rot(int m) => ((m << 1) | (m >> 3)) & 15;

    void StartLevel()
    {
        if (boardRoot) Destroy(boardRoot.gameObject);
        boardRoot = new GameObject("Board").transform;
        boardRoot.SetParent(world, false);
        n = Mathf.Min(6, 3 + level);
        mask = new int[n, n];
        bud = new bool[n, n];
        lit = new bool[n, n];
        tiles = new SpriteRenderer[n, n];
        buds = new SpriteRenderer[n, n];
        srcCol = Random.Range(0, n);
        // 隨機生成樹：從月光入口（最上排）開始的深度優先走訪
        var seen = new bool[n, n];
        var stack = new Stack<Vector2Int>();
        var start = new Vector2Int(srcCol, 0);
        seen[srcCol, 0] = true;
        stack.Push(start);
        int[] dx = { 0, 1, 0, -1 }, dy = { -1, 0, 1, 0 };
        while (stack.Count > 0)
        {
            var cur = stack.Peek();
            var opts = new List<int>();
            for (int d = 0; d < 4; d++)
            {
                int nx = cur.x + dx[d], ny = cur.y + dy[d];
                if (nx >= 0 && ny >= 0 && nx < n && ny < n && !seen[nx, ny]) opts.Add(d);
            }
            if (opts.Count == 0) { stack.Pop(); continue; }
            int dd = opts[Random.Range(0, opts.Count)];
            int ax = cur.x + dx[dd], ay = cur.y + dy[dd];
            mask[cur.x, cur.y] |= 1 << dd;
            mask[ax, ay] |= 1 << ((dd + 2) % 4);
            seen[ax, ay] = true;
            stack.Push(new Vector2Int(ax, ay));
        }
        mask[srcCol, 0] |= 1;   // 接到月亮
        // 花苞放在末端（只有一個開口的格子）
        var leaves = new List<Vector2Int>();
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
                if (!(x == srcCol && y == 0) && Bits(mask[x, y]) == 1) leaves.Add(new Vector2Int(x, y));
        int want = Mathf.Min(leaves.Count, 2 + level);
        for (int i = 0; i < want; i++)
        {
            int k = Random.Range(i, leaves.Count);
            (leaves[i], leaves[k]) = (leaves[k], leaves[i]);
            bud[leaves[i].x, leaves[i].y] = true;
        }
        // 打亂方向
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                int r = Random.Range(0, 4);
                for (int k = 0; k < r; k++) mask[x, y] = Rot(mask[x, y]);
            }
        ox = (W - n * Cell) / 2f + Cell / 2f;
        oy = 96 + (n - 1) * Cell;   // 第 0 排（最上面）的中心 y
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                var bg = Pix.Make("Stone", stone, 0, boardRoot);
                bg.transform.position = CellPos(x, y);
                tiles[x, y] = Pix.Make("Vine", dimPipe[mask[x, y]], 1, boardRoot);
                tiles[x, y].transform.position = CellPos(x, y);
                if (bud[x, y])
                {
                    buds[x, y] = Pix.Make("Bud", budSprite, 2, boardRoot);
                    buds[x, y].transform.position = CellPos(x, y);
                }
            }
        moves = 0;
        state = "play";
        stateT = 0;
        Flow();
        Say(level == 1 ? "……把月光，帶到花那裡。" : "……第" + level + "片花田。", 2.5f);
    }

    static int Bits(int m) { int c = 0; for (int i = 0; i < 4; i++) if ((m & (1 << i)) != 0) c++; return c; }

    Vector3 CellPos(int x, int y) => new Vector3(ox + x * Cell, oy - y * Cell, 0);

    void Flow()
    {
        lit = new bool[n, n];
        var q = new Queue<Vector2Int>();
        if ((mask[srcCol, 0] & 1) != 0)
        {
            lit[srcCol, 0] = true;
            q.Enqueue(new Vector2Int(srcCol, 0));
        }
        int[] dx = { 0, 1, 0, -1 }, dy = { -1, 0, 1, 0 };
        while (q.Count > 0)
        {
            var c = q.Dequeue();
            for (int d = 0; d < 4; d++)
            {
                if ((mask[c.x, c.y] & (1 << d)) == 0) continue;
                int nx = c.x + dx[d], ny = c.y + dy[d];
                if (nx < 0 || ny < 0 || nx >= n || ny >= n || lit[nx, ny]) continue;
                if ((mask[nx, ny] & (1 << ((d + 2) % 4))) == 0) continue;
                lit[nx, ny] = true;
                q.Enqueue(new Vector2Int(nx, ny));
            }
        }
        bool all = true;
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                tiles[x, y].sprite = (lit[x, y] ? litPipe : dimPipe)[mask[x, y]];
                if (bud[x, y])
                {
                    buds[x, y].sprite = lit[x, y] ? flowerSprite : budSprite;
                    buds[x, y].transform.localScale = lit[x, y] ? new Vector3(0.62f, 0.62f, 1) : Vector3.one;
                    if (!lit[x, y]) all = false;
                }
            }
        if (all && state == "play")
        {
            state = "clear";
            stateT = 0;
            int gain = Mathf.Max(20, 100 * level - moves * 3);
            score += gain;
            her.Squash = 0.8f;
            Say(level >= MaxLevel ? "……山谷，全部亮了。" : "……亮了。", 2.5f);
            if (level >= MaxLevel) Finish(true);
        }
    }

    void Say(string s, float dur) { line = s; lineT = dur; }

    void Update()
    {
        if (GameInput.Escape) Application.Quit();
        float dt = Mathf.Min(Time.deltaTime, 1f / 20f);
        stateT += dt;
        lineT -= dt;
        bounceT = Mathf.Max(0, bounceT - dt * 5);
        her.Squash = Mathf.Max(0, her.Squash - dt * 3);
        // 月亮與光束
        var top = CellPos(srcCol, 0);
        moon.transform.position = new Vector3(top.x, Mathf.Min(H - 16, top.y + 38), 0);
        float bl = moon.transform.position.y - 11 - (top.y + Cell / 2f);
        beam.transform.position = new Vector3(top.x, top.y + Cell / 2f + bl / 2f, 0);
        beam.transform.localScale = new Vector3(3, Mathf.Max(0, bl), 1);
        beam.enabled = (mask[srcCol, 0] & 1) != 0;
        if (bounceCell.x >= 0 && bounceCell.x < n && bounceCell.y < n)
        {
            float s = 1 + 0.12f * bounceT;
            tiles[bounceCell.x, bounceCell.y].transform.localScale = new Vector3(s, s, 1);
        }
        bool click = GameInput.ConsumeClick();
        if (state == "play" && click)
        {
            var p = GameInput.ClickPos;
            int cx = Mathf.RoundToInt((p.x - ox) / Cell), cy = Mathf.RoundToInt((oy - p.y) / Cell);
            if (cx >= 0 && cy >= 0 && cx < n && cy < n)
            {
                mask[cx, cy] = Rot(mask[cx, cy]);
                moves++;
                bounceCell = new Vector2Int(cx, cy);
                bounceT = 1;
                Flow();
            }
        }
        else if (state == "clear" && stateT > 2.2f && level < MaxLevel)
        {
            level++;
            StartLevel();
        }
        else if (state == "clear" && level >= MaxLevel && stateT > 1f && click)
        {
            level = 1;
            score = 0;
            StartLevel();
        }
    }

    void Finish(bool won)
    {
        best = Mathf.Max(best, score);
        PlayerPrefs.SetInt("best_light", best);
        PlayerPrefs.Save();
        GameResult.Add("light", score, level, won);
    }

    void OnApplicationQuit()
    {
        if (level > 1 && !(state == "clear" && level >= MaxLevel)) GameResult.Add("light", score, level - 1, false);
    }

    void OnGUI()
    {
        UI.Panel(4, 4, 104, 32);
        UI.Text(8, 6, "第 " + level + "/" + MaxLevel + " 片  步數 " + moves, Pix.C(255, 248, 206));
        UI.Text(8, 19, "分數 " + score + "  最佳 " + best, Pix.C(206, 200, 236));
        int total = 0, on = 0;
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
                if (bud[x, y]) { total++; if (lit[x, y]) on++; }
        UI.Text(W - 96, 8, "花苞 " + on + "/" + total, Pix.C(206, 226, 168), 11, TextAnchor.UpperRight, 90);
        if (stateT < 4f && level == 1 && state == "play")
            UI.Text(10, 42, "點方塊轉動藤蔓，讓月光流到每一個花苞", Pix.C(236, 232, 255), 11, TextAnchor.UpperLeft, 230);
        if (lineT > 0) UI.Say(70, H - 62, line);
        if (state == "clear" && level >= MaxLevel)
            UI.Result("……整片山谷都亮了。", "分數 " + score, "最佳 " + best);
    }
}
