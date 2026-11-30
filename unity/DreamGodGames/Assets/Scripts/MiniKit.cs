using UnityEngine;

/// <summary>
/// 新小遊戲共用的工具：在程式裡畫點陣圖（綿羊、柵欄、水晶、糖果、花仙……），以及點陣風的 OnGUI 按鈕與文字。
/// 座標：畫圖用「左上角為原點」比較直覺；遊戲世界則是 1 格 = 1 unit、y 向上。
/// </summary>
public class PixTex
{
    public readonly Texture2D T;
    public readonly int W, H;
    public static readonly Color Outline = Pix.C(58, 52, 66);

    public PixTex(int w, int h)
    {
        W = w;
        H = h;
        T = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        var clear = new Color[w * h];
        T.SetPixels(clear);
    }

    /// <summary>左上角為原點設定一個點。</summary>
    public void Set(int x, int y, Color c)
    {
        if (x < 0 || y < 0 || x >= W || y >= H) return;
        T.SetPixel(x, H - 1 - y, c);
    }

    public Color Get(int x, int y) => (x < 0 || y < 0 || x >= W || y >= H) ? Color.clear : T.GetPixel(x, H - 1 - y);

    public void Rect(int x0, int y0, int x1, int y1, Color c)
    {
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
                Set(x, y, c);
    }

    public void Ellipse(float cx, float cy, float rx, float ry, Color c)
    {
        for (int y = Mathf.FloorToInt(cy - ry); y <= Mathf.CeilToInt(cy + ry); y++)
            for (int x = Mathf.FloorToInt(cx - rx); x <= Mathf.CeilToInt(cx + rx); x++)
            {
                float dx = (x - cx) / rx, dy = (y - cy) / ry;
                if (dx * dx + dy * dy <= 1f) Set(x, y, c);
            }
    }

    public void Line(float x0, float y0, float x1, float y1, Color c, int thick = 1)
    {
        int n = Mathf.CeilToInt(Mathf.Max(Mathf.Abs(x1 - x0), Mathf.Abs(y1 - y0))) + 1;
        for (int i = 0; i <= n; i++)
        {
            float t = n == 0 ? 0 : i / (float)n;
            int x = Mathf.RoundToInt(Mathf.Lerp(x0, x1, t)), y = Mathf.RoundToInt(Mathf.Lerp(y0, y1, t));
            for (int dy = 0; dy < thick; dy++)
                for (int dx = 0; dx < thick; dx++)
                    Set(x + dx - thick / 2, y + dy - thick / 2, c);
        }
    }

    /// <summary>在所有不透明像素外圍描一圈外框。</summary>
    public void AddOutline(Color c)
    {
        var src = T.GetPixels();
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                if (src[y * W + x].a > 0.01f) continue;
                bool near = false;
                if (x > 0 && src[y * W + x - 1].a > 0.5f) near = true;
                if (x < W - 1 && src[y * W + x + 1].a > 0.5f) near = true;
                if (y > 0 && src[(y - 1) * W + x].a > 0.5f) near = true;
                if (y < H - 1 && src[(y + 1) * W + x].a > 0.5f) near = true;
                if (near) T.SetPixel(x, y, c);
            }
    }

    /// <summary>一朵小小的月光花（白色五瓣＋黃綠花心），中心在 (cx, cy)。</summary>
    public void Moonflower(int cx, int cy)
    {
        var w = Pix.C(250, 250, 255);
        Set(cx, cy - 1, w); Set(cx - 1, cy, w); Set(cx + 1, cy, w); Set(cx - 1, cy + 1, w); Set(cx + 1, cy + 1, w);
        Set(cx, cy, Pix.C(222, 228, 130));
    }

    public Sprite Sprite(Vector2 pivot)
    {
        T.Apply();
        return UnityEngine.Sprite.Create(T, new UnityEngine.Rect(0, 0, W, H), pivot, 1f);
    }
}

/// <summary>點陣風的 OnGUI：座標用「遊戲格」（左上為原點，寬 240、高 360），自動放大到視窗大小。</summary>
public static class UI
{
    public static float Z => Screen.height / (float)GameView.H;

    public static Rect R(float x, float y, float w, float h) => new Rect(x * Z, y * Z, w * Z, h * Z);

    public static void Text(float x, float y, string s, Color c, int px = 11, TextAnchor align = TextAnchor.UpperLeft, float w = 220)
    {
        var st = Pix.Label(Mathf.RoundToInt(px * Z), c);
        st.alignment = align;
        // 放不下就換行（字體大小不變），也不會超出畫面右邊
        float ww = Mathf.Min(w, GameView.W - x - 4);
        var r = R(x, y, ww, px + 6);
        var gc = new GUIContent(s);
        if (st.CalcSize(gc).x > r.width) st.wordWrap = true;
        r.height = Mathf.Max(r.height, st.CalcHeight(gc, r.width));
        GUI.Label(r, s, st);
    }

    public static void Panel(float x, float y, float w, float h, Color? fill = null)
    {
        Pix.Box(R(x, y, w, h), fill ?? Pix.C(14, 12, 32), Pix.C(150, 140, 200));
    }

    /// <summary>點陣按鈕：回傳這一幀有沒有被按下。</summary>
    public static bool Button(float x, float y, float w, float h, string label, bool selected = false, bool locked = false)
    {
        var fill = locked ? Pix.C(30, 28, 40) : selected ? Pix.C(70, 60, 120) : Pix.C(28, 24, 52);
        Pix.Box(R(x, y, w, h), fill, selected ? Pix.C(255, 248, 206) : Pix.C(150, 140, 200));
        Text(x, y + (h - 15) / 2f, locked ? "鎖" : label, locked ? Pix.C(110, 104, 140) : Pix.C(240, 236, 255), 11,
             TextAnchor.UpperCenter, w);
        bool hit = !locked && GUI.Button(R(x, y, w, h), GUIContent.none, GUIStyle.none);
        if (hit) GameInput.ConsumeClick();
        return hit;
    }

    /// <summary>朵莉姆的說話泡泡（遊戲格座標，泡泡下緣中央在 (x, y)）。</summary>
    public static void Say(float x, float y, string s)
    {
        if (string.IsNullOrEmpty(s)) return;
        float w = Mathf.Min(220, 12 + s.Length * 11);
        float left = Mathf.Clamp(x - w / 2, 4, GameView.W - w - 4);
        Pix.Box(R(left, y - 20, w, 18), Pix.C(250, 250, 252), PixTex.Outline);
        Text(left, y - 18, s, Pix.C(52, 46, 64), 11, TextAnchor.UpperCenter, w);
    }

    /// <summary>標準的結算面板。</summary>
    public static void Result(string title, string line1, string line2)
    {
        float y = GameView.H / 2f - 40;
        Panel(14, y, GameView.W - 28, 80);
        Text(26, y + 8, title, Pix.C(255, 248, 206));
        Text(26, y + 26, line1, Pix.C(206, 226, 168));
        Text(26, y + 42, line2, Pix.C(206, 226, 168));
        Text(26, y + 60, "空白鍵／點一下：再玩", Pix.C(176, 214, 244));
    }
}

/// <summary>新小遊戲共用的夜空背景：星星、月亮、地面。</summary>
public static class NightBg
{
    public static void Build(Transform world, float groundY, Color ground, bool moon = true)
    {
        var cam = Camera.main;
        if (cam != null) cam.backgroundColor = Pix.C(10, 10, 26);
        var rng = new System.Random(5);
        for (int i = 0; i < 60; i++)
        {
            var s = Pix.Make("Star", Pix.Dot, -10, world);
            float v = 0.55f + (float)rng.NextDouble() * 0.45f;
            s.color = new Color(v, v, Mathf.Min(1, v + 0.08f));
            s.transform.position = new Vector3(rng.Next(0, GameView.W), rng.Next((int)groundY + 10, GameView.H), 0);
        }
        if (moon)
        {
            var m = Pix.Make("Moon", Pix.Circle(14, Pix.C(226, 228, 214), Pix.C(204, 206, 194)), -9, world);
            m.transform.position = new Vector3(GameView.W - 36, GameView.H - 40, 0);
        }
        if (groundY > 0)
        {
            var g = Pix.Make("Ground", Pix.Dot, -5, world);
            g.color = ground;
            g.transform.position = new Vector3(GameView.W / 2f, groundY / 2f, 0);
            g.transform.localScale = new Vector3(GameView.W, groundY, 1);
        }
    }
}
