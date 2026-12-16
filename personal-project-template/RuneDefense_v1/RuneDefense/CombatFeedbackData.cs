using System.Text.Json;

sealed class CombatFeedbackData
{
    public int MaxProjectiles { get; set; } = 96;
    public int MaxParticles { get; set; } = 384;
    public int MaxEffects { get; set; } = 64;
    public float ArrowSpeed { get; set; } = 30;
    public float BombSpeed { get; set; } = 20;
    public float FrostSpeed { get; set; } = 32;
    public float ProjectileLifetime { get; set; } = 2;
    public float BombArcHeight { get; set; } = 1.2f;
    public int TrailSamples { get; set; } = 6;
    public float SlashSeconds { get; set; } = .22f;
    public float DashSeconds { get; set; } = .28f;
    public int DashGhosts { get; set; } = 5;
    public float ShockwaveSeconds { get; set; } = .4f;
    public float ImpactSeconds { get; set; } = .2f;
    public float HitFlashSeconds { get; set; } = .1f;
    public float DamageTextSeconds { get; set; } = .65f;
    public float DamageTextRiseSpeed { get; set; } = 1.5f;
    public int HitParticles { get; set; } = 3;
    public int ImpactParticles { get; set; } = 4;
    public int DeathParticles { get; set; } = 8;
    public int BossDeathParticles { get; set; } = 48;
    public float DeathTrauma { get; set; } = .08f;
    public float BossDeathTrauma { get; set; } = .45f;
    public float BossDeathStopSeconds { get; set; } = .06f;
    public float BossDeathRadius { get; set; } = 4;
    public float BossDeathSeconds { get; set; } = .65f;
    public float KillStreakWindow { get; set; } = 1.5f;
    public int KillStreakMinimum { get; set; } = 3;
    public float KillStreakMessageSeconds { get; set; } = 1.5f;

    public static CombatFeedbackData Load()
    {
        string path = Path.Combine(AppContext.BaseDirectory, "data", "combat-feedback.json");
        var data = JsonSerializer.Deserialize<CombatFeedbackData>(File.ReadAllText(path))
            ?? throw new InvalidDataException("Invalid combat-feedback.json");
        data.Validate();
        return data;
    }

    public void Validate()
    {
        float[] positive =
        [
            ArrowSpeed, BombSpeed, FrostSpeed, ProjectileLifetime, SlashSeconds,
            DashSeconds, ShockwaveSeconds, ImpactSeconds, HitFlashSeconds,
            DamageTextSeconds, DamageTextRiseSpeed, BossDeathRadius, BossDeathSeconds,
            KillStreakWindow, KillStreakMessageSeconds
        ];
        if (positive.Any(v => !float.IsFinite(v) || v <= 0) ||
            MaxProjectiles is < 1 or > 1024 || MaxParticles is < 1 or > 4096 ||
            MaxEffects is < 1 or > 256 || TrailSamples is < 1 or > 16 ||
            DashGhosts is < 1 or > 16 || KillStreakMinimum < 2 ||
            !float.IsFinite(BombArcHeight) || BombArcHeight is < 0 or > 4 ||
            !float.IsFinite(DeathTrauma) || DeathTrauma is < 0 or > 1 ||
            !float.IsFinite(BossDeathTrauma) || BossDeathTrauma < DeathTrauma || BossDeathTrauma > 1 ||
            !float.IsFinite(BossDeathStopSeconds) || BossDeathStopSeconds is < 0 or > .2f ||
            new[] { HitParticles, ImpactParticles, DeathParticles, BossDeathParticles }.Any(v => v is < 0 or > 4096) ||
            BossDeathParticles < DeathParticles)
        {
            throw new InvalidDataException("Invalid combat feedback values or capacity limits");
        }
    }
}
