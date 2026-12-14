using System.Numerics;

// State machine: approach/recovery -> telegraph -> attack or interrupted.
sealed class BossBrain(int wave)
{
    public string Name => wave switch { 5 => "BOSS GUARDIAN", 10 => "BOSS TITAN", _ => "BOSS OVERLORD" };
    public float Timer = 2f;
    public bool Charging { get; private set; }
    public bool CoreAttack { get; private set; }
    public Vector2 Target { get; private set; }
    public float InterruptDamage;
    public float InterruptThreshold => wave switch { 5 => 45, 10 => 75, _ => 110 };
    public float Radius => wave == 15 ? 3.5f : 2.5f;
    public int Damage => wave switch { 5 => 26, 10 => 38, _ => 52 };

    public void Begin(bool siege, Vector2 target)
    {
        Charging = true;
        CoreAttack = siege;
        Target = target;
        InterruptDamage = 0;
        Timer = siege ? 2.2f : 1.1f;
    }

    public void Cancel()
    {
        Charging = false;
        Timer = wave == 15 ? 2.1f : 3f;
        InterruptDamage = 0;
    }
}
