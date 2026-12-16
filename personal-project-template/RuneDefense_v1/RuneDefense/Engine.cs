using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;

static class Native
{
    [DllImport("kernel32")] public static extern IntPtr GetStdHandle(int n);
    [DllImport("kernel32")] public static extern bool GetConsoleMode(IntPtr h, out uint m);
    [DllImport("kernel32")] public static extern bool SetConsoleMode(IntPtr h, uint m);
    [DllImport("kernel32")] public static extern bool GetNumberOfConsoleInputEvents(IntPtr h, out uint n);
    [DllImport("kernel32", EntryPoint="ReadConsoleInputW")] public static extern bool ReadConsoleInput(IntPtr h, [Out] InputRecord[] r, uint n, out uint read);
    [DllImport("user32")] public static extern short GetAsyncKeyState(int key);
    [DllImport("winmm")] public static extern uint timeBeginPeriod(uint n);
    [DllImport("winmm")] public static extern uint timeEndPeriod(uint n);
    [StructLayout(LayoutKind.Explicit, Size=20)] public struct InputRecord
    {
        [FieldOffset(0)] public ushort Type;
        [FieldOffset(4)] public int Down;
        [FieldOffset(10)] public ushort Key;
    }
}
enum GameAction { Left, Right, Up, Down, Confirm, Cancel, Attack, Build, Upgrade, Sell, Dash, Pause, One, Two, Three, Four, Skill, Five, Six, Seven, Eight }
sealed class InputState
{
    readonly Dictionary<GameAction,int[]> bindings = new();
    readonly HashSet<int> keys = new();
    readonly HashSet<GameAction> down = new(), pressed = new(), released = new();
    readonly Dictionary<GameAction,float> held = new();
    readonly IntPtr handle = Native.GetStdHandle(-10);
    public InputState()
    {
        Bind(GameAction.Left, 65,37); Bind(GameAction.Right,68,39); Bind(GameAction.Up,87,38); Bind(GameAction.Down,83,40);
        Bind(GameAction.Confirm,13); Bind(GameAction.Cancel,27); Bind(GameAction.Attack,32); Bind(GameAction.Build,69);
        Bind(GameAction.Upgrade,82); Bind(GameAction.Sell,88); Bind(GameAction.Dash,16); Bind(GameAction.Pause,80);
        Bind(GameAction.One,49); Bind(GameAction.Two,50); Bind(GameAction.Three,51); Bind(GameAction.Four,52); Bind(GameAction.Skill,81);
        Bind(GameAction.Five, 53); Bind(GameAction.Six, 54);
        Bind(GameAction.Seven, 55); Bind(GameAction.Eight, 56);
    }
    public void Bind(GameAction a, params int[] k) => bindings[a]=k;
    public void Update(float dt)
    {
        pressed.Clear(); released.Clear();
        keys.RemoveWhere(k => (Native.GetAsyncKeyState(k)&0x8000)==0);
        var buffer = new Native.InputRecord[64];
        while (Native.GetNumberOfConsoleInputEvents(handle,out uint count) && count>0)
        {
            if (!Native.ReadConsoleInput(handle,buffer,Math.Min(count,64),out uint n) || n==0) break;
            for(int i=0;i<n;i++) if(buffer[i].Type==1 && buffer[i].Down!=0) keys.Add(buffer[i].Key);
        }
        foreach(var (action, list) in bindings)
        {
            bool was=down.Contains(action), now=list.Any(keys.Contains);
            if(now && !was) pressed.Add(action);
            if(now) { down.Add(action); held[action]=was?HeldTime(action)+dt:0; }
            else { down.Remove(action); held[action]=0; if(was) released.Add(action); }
        }
    }
    public bool IsDown(GameAction a)=>down.Contains(a);
    public bool WasPressed(GameAction a)=>pressed.Contains(a);
    public bool WasReleased(GameAction a)=>released.Contains(a);
    public float HeldTime(GameAction a)=>held.GetValueOrDefault(a);
    public bool Repeat(GameAction a,float delay=.18f,float interval=.06f) => WasPressed(a)||(IsDown(a)&&HeldTime(a)>=delay && (int)((HeldTime(a)-delay)/interval)!=(int)((HeldTime(a)-delay-1f/60)/interval));
    public Vector2 MoveAxis()
    {
        Vector2 v=new((IsDown(GameAction.Right)?1:0)-(IsDown(GameAction.Left)?1:0),(IsDown(GameAction.Down)?1:0)-(IsDown(GameAction.Up)?1:0));
        return v.LengthSquared()>1?Vector2.Normalize(v):v;
    }
}
readonly record struct Cell(char Ch,int Fg,int Bg);
sealed class Terminal : IDisposable
{
    readonly IntPtr output=Native.GetStdHandle(-11), input=Native.GetStdHandle(-10);
    readonly uint oldOut,oldIn;
    readonly Stream stream=Console.OpenStandardOutput();
    readonly Encoding oldEncoding=Console.OutputEncoding;
    Cell[] current=[], previous=[];
    public int Width {get;private set;} public int Height {get;private set;}
    public Terminal()
    {
        Native.GetConsoleMode(output,out oldOut); Native.GetConsoleMode(input,out oldIn);
        Native.SetConsoleMode(output,oldOut|4); Native.SetConsoleMode(input,(oldIn|0x80u)&~0x40u);
        Console.OutputEncoding=Encoding.UTF8; Send("\e[?1049h\e[?25l"); Resize();
    }
    void Send(string s) { byte[] b=Encoding.UTF8.GetBytes(s); stream.Write(b,0,b.Length); stream.Flush(); }
    public bool Resize()
    {
        int w=Math.Max(1,Console.WindowWidth-1),h=Math.Max(1,Console.WindowHeight);
        if(w==Width&&h==Height)return false;
        Width=w;Height=h;current=new Cell[w*h];previous=new Cell[w*h];return true;
    }
    public void Clear()=>Array.Fill(current,new Cell(' ',7,0));
    public void Put(int x,int y,char c,int fg=7,int bg=0)
    { if(x>=0&&x<Width&&y>=0&&y<Height) current[y*Width+x]=new(c,fg,bg); }
    public void Text(int x,int y,string s,int fg=7,int bg=0) { foreach(char c in s) Put(x++,y,c,fg,bg); }
    public void Present()
    {
        var s=new StringBuilder("\e[?2026h"); int fg=-1,bg=-1;
        for(int y=0;y<Height;y++)
        {
            int start=y*Width;
            if(current.AsSpan(start,Width).SequenceEqual(previous.AsSpan(start,Width)))continue;
            s.Append($"\e[{y+1};1H");
            for(int x=0;x<Width;x++)
            {
                Cell c=current[start+x];
                if(c.Fg!=fg||c.Bg!=bg) { fg=c.Fg;bg=c.Bg;s.Append($"\e[{(fg<8?30+fg:90+fg-8)};{(bg<8?40+bg:100+bg-8)}m"); }
                s.Append(c.Ch);
            }
        }
        s.Append("\e[?2026l"); Send(s.ToString()); Array.Copy(current,previous,current.Length);
    }
    public void Dispose() { Send("\e[0m\e[?25h\e[?1049l");Native.SetConsoleMode(output,oldOut);Native.SetConsoleMode(input,oldIn);Console.OutputEncoding=oldEncoding; }
}
static class TextWidth { public static int Of(string s)=>s.Sum(c=>c>=0xAC00&&c<=0xD7A3?2:1); }
sealed class TileMap(int width,int height)
{
    public int Width=>width; public int Height=>height;
    public bool Wall(int x,int y)=>x<=0||y<=0||x>=width-1||y>=height-1;
}
readonly record struct Aabb(Vector2 Position,float Half=.4f)
{
    public bool Overlaps(Aabb b)=>Math.Abs(Position.X-b.Position.X)<Half+b.Half&&Math.Abs(Position.Y-b.Position.Y)<Half+b.Half;
}
static class Physics
{
    public static bool MoveAndCollide(TileMap map,ref Vector2 p,Vector2 delta)
    {
        bool hit=false;int steps=Math.Max(1,(int)Math.Ceiling(delta.Length()/.45f));delta/=steps;
        for(int i=0;i<steps;i++)
        {
            Vector2 target=p+new Vector2(delta.X,0); if(Free(map,target))p=target;else hit=true;
            target=p+new Vector2(0,delta.Y);if(Free(map,target))p=target;else hit=true;
        }
        return hit;
    }
    static bool Free(TileMap m,Vector2 p)=>!m.Wall((int)MathF.Floor(p.X-.401f),(int)MathF.Floor(p.Y-.401f))&&!m.Wall((int)MathF.Floor(p.X+.401f),(int)MathF.Floor(p.Y+.401f))&&!m.Wall((int)MathF.Floor(p.X-.401f),(int)MathF.Floor(p.Y+.401f))&&!m.Wall((int)MathF.Floor(p.X+.401f),(int)MathF.Floor(p.Y-.401f));
}
sealed class Camera
{
    int ox,oy; public int ShakeX,ShakeY;
    public void SnapTo(TileMap m,Terminal t) { ox=(t.Width-m.Width*2)/2;oy=3+(t.Height-7-m.Height)/2; }
    public (int X,int Y) WorldToScreen(Vector2 p)=>(ox+(int)p.X*2+ShakeX,oy+(int)p.Y+ShakeY);
    public (int X,int Y) WorldToScreenFine(Vector2 p)=>(ox+(int)(p.X*2)+ShakeX,oy+(int)p.Y+ShakeY);
    public void DrawPoint(Terminal terminal, Vector2 position, string glyph, int color)
    {
        var (x, y) = WorldToScreenFine(position);
        if (y >= 3 && y < terminal.Height - 4)
            terminal.Text(x, y, glyph, color);
    }

    public void DrawTile(Terminal t,Vector2 p,string glyph,int fg,int bg=0) { var (x,y)=WorldToScreen(p);if(y>=3&&y<t.Height-4)t.Text(x,y,glyph,fg,bg); }
}
