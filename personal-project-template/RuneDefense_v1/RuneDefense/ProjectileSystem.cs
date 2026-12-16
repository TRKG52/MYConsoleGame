using System.Numerics;

sealed class Projectile(Vector2 origin, Enemy target, DamageSource source, float damage, float speed)
{
    public Vector2 Origin { get; } = origin;
    public Vector2 Position = origin;
    public Vector2 Destination = target.Pos;
    public Enemy Target { get; } = target;
    public DamageSource Source { get; } = source;
    public float Damage { get; } = damage;
    public float Speed { get; } = speed;
    public float Age;
    public float DistanceTravelled;
}

// Movement and one-shot delivery only. Damage rules remain in DefenseGame.Hurt.
sealed class ProjectileSystem(CombatFeedbackData settings)
{
    readonly List<Projectile> active = [];
    public int Count => active.Count;

    public bool TryLaunch(Vector2 origin, Enemy target, DamageSource source, float damage)
    {
        if (active.Count >= settings.MaxProjectiles || target.Hp <= 0)
            return false;

        float speed = source switch
        {
            DamageSource.Arrow => settings.ArrowSpeed,
            DamageSource.Bomb => settings.BombSpeed,
            DamageSource.Frost => settings.FrostSpeed,
            _ => throw new ArgumentOutOfRangeException(nameof(source))
        };
        active.Add(new Projectile(origin, target, source, damage, speed));
        return true;
    }

    public void Update(float dt, Action<Projectile> impact)
    {
        for (int i = 0; i < active.Count;)
        {
            var projectile = active[i];
            projectile.Age += dt;
            // Track the selected enemy without changing tower target priorities. A bomb
            // whose target died still explodes at that enemy's final position.
            projectile.Destination = projectile.Target.Pos;
            Vector2 delta = projectile.Destination - projectile.Position;
            float distance = delta.Length();
            float step = projectile.Speed * dt;
            if (distance <= step)
            {
                projectile.Position = projectile.Destination;
                active.RemoveAt(i); // Remove before the callback: never deliver twice.
                impact(projectile);
                continue;
            }
            if (projectile.Age >= settings.ProjectileLifetime)
            {
                active.RemoveAt(i);
                continue;
            }

            projectile.Position += delta / distance * step;
            projectile.DistanceTravelled += step;
            i++;
        }
    }

    public void Draw(Terminal terminal, Camera camera)
    {
        foreach (var projectile in active)
        {
            int color = projectile.Source switch
            {
                DamageSource.Arrow => 14,
                DamageSource.Bomb => 9,
                _ => 11
            };
            Vector2 position = projectile.Position;
            if (projectile.Source == DamageSource.Bomb)
            {
                float total = projectile.DistanceTravelled + Vector2.Distance(position, projectile.Destination);
                float progress = total > 0 ? projectile.DistanceTravelled / total : 1;
                position.Y -= MathF.Sin(progress * MathF.PI) * settings.BombArcHeight;
                camera.DrawPoint(terminal, projectile.Destination, "+", 8);
            }
            for (int i = 0; i < settings.TrailSamples; i++)
            {
                float fraction = (float)i / settings.TrailSamples;
                camera.DrawPoint(terminal, Vector2.Lerp(projectile.Origin, position, fraction),
                    projectile.Source == DamageSource.Frost ? ":" : ".", i == 0 ? color : 8);
            }

            Vector2 direction = projectile.Destination - projectile.Position;
            string glyph = projectile.Source switch
            {
                DamageSource.Bomb => "o",
                DamageSource.Frost => "*",
                _ => Math.Abs(direction.X) >= Math.Abs(direction.Y)
                    ? direction.X >= 0 ? ">" : "<"
                    : direction.Y >= 0 ? "v" : "^"
            };
            camera.DrawPoint(terminal, position, glyph, color);
        }
    }

    public void Reset() => active.Clear();
}
