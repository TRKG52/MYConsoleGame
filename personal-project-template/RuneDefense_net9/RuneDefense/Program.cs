using System.Diagnostics;
using System.Runtime.InteropServices;

if (!OperatingSystem.IsWindows()) { Console.WriteLine("Windows required."); return; }
using var terminal = new Terminal();
var input = new InputState();
var game = new DefenseGame();
var clock = Stopwatch.StartNew();
const float dt = 1f / 60;
double next = clock.Elapsed.TotalSeconds;
bool quit = false;
Console.CancelKeyPress += (_, e) => { e.Cancel = true; quit = true; };
Native.timeBeginPeriod(1);
try
{
    while (!quit && !game.Quit)
    {
        input.Update(dt);
        bool resized = terminal.Resize();
        if (terminal.Width >= 80 && terminal.Height >= 28)
        {
            game.Tick(input, dt);
            game.Draw(terminal, resized);
        }
        else
        {
            terminal.Clear();
            terminal.Text(0, 0, "Resize window to 81 x 28 or larger", 15);
        }
        terminal.Present();
        next += 1.0 / 60;
        if (clock.Elapsed.TotalSeconds - next > 5.0 / 60) next = clock.Elapsed.TotalSeconds;
        while (!quit && clock.Elapsed.TotalSeconds < next)
        {
            if (next - clock.Elapsed.TotalSeconds > .002) Thread.Sleep(1);
            else Thread.SpinWait(30);
        }
    }
}
finally { Native.timeEndPeriod(1); }
