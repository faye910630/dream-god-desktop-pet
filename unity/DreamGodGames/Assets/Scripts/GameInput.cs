using UnityEngine;

/// <summary>
/// 用 OnGUI 的事件讀鍵盤與滑鼠，不依賴新舊輸入系統的專案設定。
/// </summary>
public class GameInput : MonoBehaviour
{
    static bool left, right;
    static bool clicked;
    public static float? MouseX;   // 遊戲座標（點陣格）；滑鼠離開視窗時為 null
    public static bool Escape;

    public static int Dx => (right ? 1 : 0) - (left ? 1 : 0);
    public static Vector2? Mouse;      // 遊戲座標（y 向上）；滑鼠離開視窗時為 null
    public static Vector2 ClickPos;    // 最近一次點擊的位置（遊戲座標）
    public static bool Held;           // 滑鼠左鍵／空白鍵正按著
    static int vkey;                   // 方向鍵上下（+1 上、-1 下），給選數字用

    public static int Dy
    {
        get { int v = vkey; vkey = 0; return v; }
    }

    static int numKey;   // 數字鍵 1～9（按下一次讀一次），0 = 沒按

    public static int ConsumeNumber()
    {
        int v = numKey;
        numKey = 0;
        return v;
    }

    public static bool ConsumeClick()
    {
        bool c = clicked;
        clicked = false;
        return c;
    }

    static Vector2 ToGame(Vector2 gui) =>
        new Vector2(gui.x / Screen.width * GameView.W, GameView.H - gui.y / Screen.height * GameView.H);

    void OnGUI()
    {
        var e = Event.current;
        if (e == null) return;
        if (e.type == EventType.KeyDown && e.keyCode >= KeyCode.Alpha1 && e.keyCode <= KeyCode.Alpha9)
            numKey = e.keyCode - KeyCode.Alpha0;
        if (e.type == EventType.KeyDown && e.keyCode >= KeyCode.Keypad1 && e.keyCode <= KeyCode.Keypad9)
            numKey = e.keyCode - KeyCode.Keypad0;
        if (e.type == EventType.KeyDown || e.type == EventType.KeyUp)
        {
            bool down = e.type == EventType.KeyDown;
            switch (e.keyCode)
            {
                case KeyCode.LeftArrow:
                case KeyCode.A:
                    left = down;
                    if (down) MouseX = null;
                    break;
                case KeyCode.RightArrow:
                case KeyCode.D:
                    right = down;
                    if (down) MouseX = null;
                    break;
                case KeyCode.Space:
                case KeyCode.Return:
                    if (down) clicked = true;
                    Held = down;
                    break;
                case KeyCode.UpArrow:
                case KeyCode.W:
                    if (down) vkey = 1;
                    break;
                case KeyCode.DownArrow:
                case KeyCode.S:
                    if (down) vkey = -1;
                    break;
                case KeyCode.Escape:
                    if (down) Escape = true;
                    break;
            }
        }
        if (e.type == EventType.MouseDown)
        {
            clicked = true;
            Held = true;
            ClickPos = ToGame(e.mousePosition);
        }
        if (e.type == EventType.MouseUp) Held = false;
        if (e.type == EventType.MouseMove || e.type == EventType.MouseDrag || e.type == EventType.MouseDown)
            Mouse = ToGame(e.mousePosition);
        if (e.type == EventType.MouseMove || e.type == EventType.MouseDrag)
        {
            if (!left && !right)
                MouseX = e.mousePosition.x / Screen.width * GameView.W;
        }
    }

    void OnApplicationFocus(bool focus)
    {
        if (!focus) { left = right = Held = false; }
    }
}
