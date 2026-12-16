using System.Numerics;

sealed class Particle(Vector2 position, Vector2 velocity, float life, int color, string glyph)
{
    public Vector2 Pos = position;
    public Vector2 Velocity = velocity;
    public float Life = life;
    public float MaxLife = life;
    public int Color = color;
    public string Glyph = glyph;
}

// Shared, bounded particles, floating text and camera feedback.
sealed class Juice(CombatFeedbackData settings)
{
    const float Decay = 2.4f;
    readonly Random random = new(7345);
    readonly List<Particle> particles = [];
    public float Trauma, Stop;
    public int ParticleCount => particles.Count;

    public void Burst(Vector2 position, int color, int count = 8)
    {
        int available = Math.Min(count, settings.MaxParticles - particles.Count);
        for (int i = 0; i < available; i++)
        {
            particles.Add(new Particle(position,
                new Vector2((float)(random.NextDouble() - .5) * 8, (float)(random.NextDouble() - .5) * 5),
                .25f + (float)random.NextDouble() * .45f, color, "*"));
        }
    }

    public void Float(Vector2 position, string text, int color, float life = .8f, float riseSpeed = 1.5f)
    {
        // Make room for readable feedback even when decorative particles fill the budget.
        if (particles.Count >= settings.MaxParticles)
        {
            int decorative = particles.FindIndex(p => p.Glyph == "*");
            particles.RemoveAt(decorative >= 0 ? decorative : 0);
        }
        particles.Add(new Particle(position, new Vector2(0, -riseSpeed), life, color, text));
    }

    public void Hit(float trauma, float stop = 0)
    {
        Trauma = Math.Min(1, Trauma + trauma);
        Stop = Math.Max(Stop, stop);
    }

    public void Update(float dt, Camera camera)
    {
        Trauma = Math.Max(0, Trauma - Decay * dt);
        Stop = Math.Max(0, Stop - dt);
        camera.ShakeX = (int)Math.Round((random.NextDouble() * 2 - 1) * 4 * Trauma * Trauma);
        camera.ShakeY = (int)Math.Round((random.NextDouble() * 2 - 1) * 2 * Trauma * Trauma);
        foreach (var particle in particles)
        {
            particle.Pos += particle.Velocity * dt;
            particle.Life -= dt;
        }
        particles.RemoveAll(p => p.Life <= 0);
    }

    public void Draw(Terminal terminal, Camera camera)
    {
        // Draw text last so that sparks do not overwrite damage numbers.
        foreach (var particle in particles.Where(p => p.Glyph == "*"))
            DrawParticle(terminal, camera, particle);
        foreach (var particle in particles.Where(p => p.Glyph != "*"))
            DrawParticle(terminal, camera, particle);
    }

    static void DrawParticle(Terminal terminal, Camera camera, Particle particle)
    {
        camera.DrawPoint(terminal, particle.Pos, particle.Glyph,
            particle.Life < particle.MaxLife * .35f ? 8 : particle.Color);
    }

    public void Reset()
    {
        particles.Clear();
        Trauma = Stop = 0;
    }

    public static float Approach(float a, float b, float step) =>
        a < b ? Math.Min(b, a + step) : Math.Max(b, a - step);
}
