using System.Globalization;
using System.Numerics;

enum CombatEffectKind { Slash, Dash, Ring }

sealed class CombatEffect(CombatEffectKind kind, Vector2 origin, Vector2 destination, float radius, float duration, int color)
{
    public CombatEffectKind Kind { get; } = kind;
    public Vector2 Origin { get; } = origin;
    public Vector2 Destination { get; } = destination;
    public float Radius { get; } = radius;
    public float Duration { get; } = duration;
    public int Color { get; } = color;
    public float Age;
}

// Visual events only: these never apply damage, slow, knockback or rewards.
sealed class CombatEffects(CombatFeedbackData settings, Juice juice)
{
    readonly List<CombatEffect> active = [];
    float streakRemaining, messageRemaining;
    int streak;
    public int Count => active.Count;
    public string StreakMessage => messageRemaining > 0 ? $"CHAIN KILL x{streak}!" : "";

    void Add(CombatEffect effect)
    {
        if (active.Count >= settings.MaxEffects)
            active.RemoveAt(0);
        active.Add(effect);
    }

    public void Slash(Vector2 position, float radius) =>
        Add(new CombatEffect(CombatEffectKind.Slash, position, position, radius, settings.SlashSeconds, 15));

    public void Dash(Vector2 from, Vector2 to) =>
        Add(new CombatEffect(CombatEffectKind.Dash, from, to, 0, settings.DashSeconds, 11));

    public void Shockwave(Vector2 position, float radius) =>
        Ring(position, radius, settings.ShockwaveSeconds, 13);

    void Ring(Vector2 position, float radius, float seconds, int color) =>
        Add(new CombatEffect(CombatEffectKind.Ring, position, position, radius, seconds, color));

    public void Impact(Vector2 position, DamageSource source, float radius)
    {
        int color = source == DamageSource.Arrow ? 14 : source == DamageSource.Bomb ? 9 : 11;
        juice.Burst(position, color, settings.ImpactParticles);
        if (source != DamageSource.Arrow)
            Ring(position, radius, settings.ImpactSeconds, color);
    }

    public void Hit(Enemy enemy, float appliedDamage)
    {
        enemy.Flash = settings.HitFlashSeconds;
        juice.Burst(enemy.Pos, 15, settings.HitParticles);
        juice.Float(enemy.Pos + new Vector2(0, -1),
            appliedDamage.ToString("0.##", CultureInfo.InvariantCulture), 15,
            settings.DamageTextSeconds, settings.DamageTextRiseSpeed);
    }

    public void Death(Enemy enemy)
    {
        bool boss = enemy.Boss != null;
        juice.Burst(enemy.Pos, boss ? 13 : 14, boss ? settings.BossDeathParticles : settings.DeathParticles);
        juice.Hit(boss ? settings.BossDeathTrauma : settings.DeathTrauma,
            boss ? settings.BossDeathStopSeconds : 0);
        if (boss)
            Ring(enemy.Pos, settings.BossDeathRadius, settings.BossDeathSeconds, 13);

        if (streakRemaining <= 0)
        {
            streak = 0;
            messageRemaining = 0;
        }
        streak++;
        streakRemaining = settings.KillStreakWindow;
        if (streak >= settings.KillStreakMinimum)
            messageRemaining = settings.KillStreakMessageSeconds;
    }

    public void Update(float dt)
    {
        foreach (var effect in active)
            effect.Age += dt;
        active.RemoveAll(e => e.Age >= e.Duration);
        streakRemaining = Math.Max(0, streakRemaining - dt);
        messageRemaining = Math.Max(0, messageRemaining - dt);
    }

    public void Draw(Terminal terminal, Camera camera)
    {
        foreach (var effect in active)
        {
            float progress = Math.Clamp(effect.Age / effect.Duration, 0, 1);
            int color = progress > .7f ? 8 : effect.Color;
            if (effect.Kind == CombatEffectKind.Dash)
            {
                for (int i = 0; i < settings.DashGhosts; i++)
                {
                    float fraction = (float)i / settings.DashGhosts;
                    if (fraction + .4f >= progress)
                        camera.DrawPoint(terminal,
                            Vector2.Lerp(effect.Origin, effect.Destination, fraction), "@@", color);
                }
                continue;
            }

            // The existing slash hits in all directions, so sweep a full circle.
            float radius = effect.Kind == CombatEffectKind.Slash ? effect.Radius : effect.Radius * progress;
            int samples = Math.Clamp((int)MathF.Ceiling(radius * 12), 12, 96);
            float head = progress * MathF.Tau;
            for (int i = 0; i < samples; i++)
            {
                float angle = effect.Kind == CombatEffectKind.Slash
                    ? head - (float)i / samples * MathF.PI
                    : (float)i / samples * MathF.Tau;
                Vector2 offset = new(MathF.Cos(angle) * radius, MathF.Sin(angle) * radius);
                string glyph = effect.Kind == CombatEffectKind.Slash ? "/" : "*";
                camera.DrawPoint(terminal, effect.Origin + offset, glyph, color);
            }
        }
    }

    public void Reset()
    {
        active.Clear();
        streak = 0;
        streakRemaining = messageRemaining = 0;
    }
}
