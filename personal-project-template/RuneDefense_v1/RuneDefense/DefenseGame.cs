using System.Numerics;
using System.Text.Json;

sealed class Balance
{
    public int Waves { get; set; } = 15;
    public int CoreHp { get; set; } = 100;
    public int PlayerHp { get; set; } = 80;
    public float PlayerSpeed { get; set; } = 6.5f;
    public int StartingGold { get; set; } = 40;
    public int TowerCost { get; set; } = 25;
    public int EnemyHp { get; set; } = 22;
    public float EnemySpeed { get; set; } = 1.9f;
    public int AttackDamage { get; set; } = 18;
    public int MaxTowers { get; set; } = 12;
    public int PrepareSeconds { get; set; } = 8;
    public float TowerPower { get; set; } = .82f;
    public float TowerLevelStep { get; set; } = .25f;
    public int CoreHit { get; set; } = 6;
    public int ContactHit { get; set; } = 12;
    public static Balance Load()
    {
        var value = JsonSerializer.Deserialize<Balance>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "balance.json")))
            ?? throw new InvalidDataException("Invalid balance.json");
        if (value.Waves != 15 || value.MaxTowers < 3 || value.EnemyHp <= 0 || value.EnemySpeed <= 0)
            throw new InvalidDataException("Invalid balance values");
        return value;
    }
}
enum DamageSource { Arrow, Bomb, Frost, Player }
enum Scene { Title, Shop, Game, Result }
enum Phase { Prepare, Fight, Reward }
sealed class Enemy(Vector2 p, float hp, float speed, int kind)
{
    public Vector2 Pos = p;
    public float Hp = hp, MaxHp = hp, Speed = speed, Cooldown, Flash;
    public int Kind = kind;
    public bool Additional;
    public bool Elite;
    public float SlowTime;
    public float BurnTime, BurnDamagePerSecond, BurnTickTime, BurnPendingDamage, FreezeTime;
    public BossBrain? Boss;
}
sealed class Tower(Vector2 p, int type)
{
    public Vector2 Pos = p;
    public int Type = type, Level = 1;
    public float Cooldown;
    public int BuildCostPaid = -1;
}
sealed class Progress
{
    public int Shards { get; set; }
    public int Power { get; set; }
    public int Vitality { get; set; }
    public int Best { get; set; }
    public int Fortification { get; set; }
    public int Engineering { get; set; }
    public int StartingCapital { get; set; }
    public int BuildingPermits { get; set; }
    public int GoldGain { get; set; }
    public int ConstructionDiscount { get; set; }
    static string PathName => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RuneDefense", "progress.json");
    public static Progress Load() { try { return JsonSerializer.Deserialize<Progress>(File.ReadAllText(PathName)) ?? new(); } catch { return new(); } }
    public void Save() { Directory.CreateDirectory(Path.GetDirectoryName(PathName)!); File.WriteAllText(PathName, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true })); }
}
sealed class DefenseGame
{
    readonly Balance b = Balance.Load();
    readonly StageData stages = StageData.Load();
    readonly CombatFeedbackData feedback = CombatFeedbackData.Load();
    readonly List<int> spawnPlan = [];
    readonly List<bool> additionalSpawnPlan = [];
    readonly float[] ordinaryCountMultipliers;
    readonly float additionalEnemyHpMultiplier;
    readonly int additionalEnemyGold;
    readonly int eliteFromWave, eliteLimit, eliteGoldMultiplier;
    readonly double eliteChance;
    readonly float eliteHpMultiplier, eliteAttackMultiplier;
    readonly int upgradeCostBase, upgradeCostPerRank, capitalPerRank, permitsPerRank, maxTowerLimit;
    readonly double goldPerRank, discountPerRank, maxBuildDiscount;
    const float StatLimit = 1_000_000_000;
    int bonusTowerLimit;
    double goldGainMultiplier = 1, buildCostMultiplier = 1;
    int MaxTowers => (int)Math.Min(maxTowerLimit, b.MaxTowers + (long)Math.Max(0, progress.BuildingPermits) * permitsPerRank + bonusTowerLimit);
    long UpgradeCost(int rank) => upgradeCostBase + (long)upgradeCostPerRank * Math.Max(0, rank);
    static int SafeInt(double value) => (int)Math.Clamp(value, 0, int.MaxValue);
    static float SafeStat(double value) => (float)Math.Clamp(value, 0, StatLimit);
    int PermanentRankLimit(int choice) => choice switch
    {
        6 => Math.Max(0, (maxTowerLimit - b.MaxTowers + permitsPerRank - 1) / permitsPerRank),
        8 => (int)Math.Ceiling(maxBuildDiscount / discountPerRank),
        _ => int.MaxValue
    };
    string UpgradePrice(int choice, int rank) => rank >= PermanentRankLimit(choice) ? "MAX" : $"Cost {UpgradeCost(rank)}";
    int BuildCost(int type) => SafeInt(Math.Ceiling((b.TowerCost + type * 5.0) * buildCostMultiplier *
        (1 - Math.Min(maxBuildDiscount, Math.Max(0, progress.ConstructionDiscount) * discountPerRank))));
    int GainGold(double amount)
    {
        int gained = SafeInt(Math.Floor(amount * goldGainMultiplier));
        gold = SafeInt((double)gold + gained);
        return gained;
    }
    float spawnInterval;
    readonly double[] stageTimes = new double[5];
    System.Diagnostics.Stopwatch runClock = new();
    double stageStart;
    StageSpec CurrentStage => stages.Stages[(wave - 1) / 3];
    readonly Progress progress = Progress.Load();
    readonly TileMap map;
    readonly Camera camera = new();
    readonly Juice juice;
    readonly ProjectileSystem projectiles;
    readonly CombatEffects effects;
    readonly Random rng = new();
    readonly List<Enemy> enemies = [];
    readonly List<Tower> towers = [];
    readonly Vector2 core;
    public int RequiredWidth => Math.Max(80, map.Width * 2);
    public int RequiredHeight => Math.Max(28, map.Height + 7);
    Vector2 player;
    Scene scene = Scene.Title;
    Phase phase;
    int wave, gold, kills, level, xp, spawnLeft, selected, damage, maxHp, earned;
    int maxCoreHp;
    float skillCd;
    float hp, coreHp, attackCd, dashCd, invuln, spawnCd, prepare, elapsed, shownGold, resultTime, attackRange, towerBoost, attackDelay;
    bool paused, won;
    string message = "";
    float messageTime;
    int[] choices = [];
    readonly int[] towerRewardCounts = new int[3];
    readonly float[] towerDamageBoost = new float[3];
    readonly float[] towerRewardMultipliers;
    readonly int arrowEvolutionSelections, arrowEvolutionTargets;
    readonly float additionalArrowDamage;
    bool ArrowEvolved => towerRewardCounts[0] >= arrowEvolutionSelections;
    readonly int bombEvolutionSelections, frostEvolutionSelections;
    readonly float burnSeconds, burnDamageMultiplier, burnTickSeconds, freezeSeconds;
    readonly double freezeChance;
    bool BombEvolved => towerRewardCounts[1] >= bombEvolutionSelections;
    bool FrostEvolved => towerRewardCounts[2] >= frostEvolutionSelections;
    readonly float combinationDamageBonus;
    bool ArrowStormActive => ArrowEvolved && FrostEvolved;
    bool InfernoActive => ArrowEvolved && BombEvolved;
    bool ThermalShockActive => BombEvolved && FrostEvolved;
    string ActiveCombinations => string.Join(" | ", new[]
    {
        ArrowStormActive ? "Arrow Storm" : "",
        InfernoActive ? "Inferno" : "",
        ThermalShockActive ? "Thermal Shock" : ""
    }.Where(name => name.Length > 0));
    float arrowSpeedBoost, bombRadiusBoost, frostSlowBoost;
    private object capitalMaxRank;
    private object permitsMaxRank;
    private object permanentMaxRank;
    readonly string[] upgrades = ["Blade +7 damage", "Vitality +25 max HP", "Haste: attack faster", "Reach +1.0 range", "Repair core +35", "Tower power +15%", "Gold +60", "Heal +50 HP"];
    public bool Quit { get; private set; }
    public DefenseGame(int consoleWidth = 0, int consoleHeight = 0)
    {
        using var arena = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "arena.json")));
        int width = arena.RootElement.GetProperty("WidthTiles").GetInt32();
        int height = arena.RootElement.GetProperty("HeightTiles").GetInt32();
        if (width < 38 || height < 19)
            throw new InvalidDataException("Arena cannot be smaller than the original map");
        // Use the existing fixed camera; fit the map to the available console at launch.
        map = new TileMap(Math.Min(width, consoleWidth >= 80 ? consoleWidth / 2 : width),
            Math.Min(height, consoleHeight >= 28 ? consoleHeight - 7 : height));
        core = new Vector2(map.Width / 2 + .5f, map.Height / 2 + .5f);
        using var waves = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "waves.json")));
        ordinaryCountMultipliers = waves.RootElement.GetProperty("OrdinaryCountMultipliers").EnumerateArray().Select(v => v.GetSingle()).ToArray();
        additionalEnemyHpMultiplier = waves.RootElement.GetProperty("AdditionalEnemyHpMultiplier").GetSingle();
        additionalEnemyGold = waves.RootElement.GetProperty("AdditionalEnemyGold").GetInt32();
        if (ordinaryCountMultipliers.Length != b.Waves || ordinaryCountMultipliers.Any(v => !float.IsFinite(v) || v is < 1 or > 4) ||
            !float.IsFinite(additionalEnemyHpMultiplier) || additionalEnemyHpMultiplier is <= 0 or >= 1 || additionalEnemyGold is < 0 or >= 2)
            throw new InvalidDataException("Invalid additional enemy settings");
        var elite = waves.RootElement.GetProperty("EliteEnemies");
        eliteFromWave = elite.GetProperty("FromWave").GetInt32();
        eliteChance = elite.GetProperty("Chance").GetDouble();
        eliteLimit = elite.GetProperty("MaxAlive").GetInt32();
        eliteHpMultiplier = elite.GetProperty("HpMultiplier").GetSingle();
        eliteAttackMultiplier = elite.GetProperty("AttackMultiplier").GetSingle();
        eliteGoldMultiplier = elite.GetProperty("GoldMultiplier").GetInt32();
        if (eliteFromWave < 1 || eliteFromWave > b.Waves || eliteLimit < 1 || eliteGoldMultiplier < 1 ||
            !double.IsFinite(eliteChance) || eliteChance is < 0 or > 1 ||
            !float.IsFinite(eliteHpMultiplier) || eliteHpMultiplier <= 0 ||
            !float.IsFinite(eliteAttackMultiplier) || eliteAttackMultiplier <= 0)
            throw new InvalidDataException("Invalid elite settings");
        using var progression = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "progression.json")));
        upgradeCostBase = progression.RootElement.GetProperty("CostBase").GetInt32();
        upgradeCostPerRank = progression.RootElement.GetProperty("CostPerCurrentRank").GetInt32();
        maxTowerLimit = progression.RootElement.GetProperty("MaxTowers").GetInt32();
        maxBuildDiscount = progression.RootElement.GetProperty("MaxBuildDiscount").GetDouble();
        var permanentUpgrades = progression.RootElement.GetProperty("Upgrades").EnumerateArray().ToArray();
        var capital = permanentUpgrades.Single(u => u.GetProperty("Id").GetString() == "StartingCapital");
        var permits = permanentUpgrades.Single(u => u.GetProperty("Id").GetString() == "BuildingPermits");
        capitalPerRank = capital.GetProperty("PerRank").GetInt32();
        permitsPerRank = permits.GetProperty("PerRank").GetInt32();
        goldPerRank = permanentUpgrades.Single(u => u.GetProperty("Id").GetString() == "GoldGain").GetProperty("PerRank").GetDouble();
        discountPerRank = permanentUpgrades.Single(u => u.GetProperty("Id").GetString() == "ConstructionDiscount").GetProperty("PerRank").GetDouble();
        if (upgradeCostBase < 0 || upgradeCostPerRank < 0 || maxTowerLimit < b.MaxTowers || maxTowerLimit > 30 ||
            capitalPerRank < 0 || permitsPerRank < 1 || !double.IsFinite(goldPerRank) || goldPerRank < 0 ||
            !double.IsFinite(discountPerRank) || discountPerRank <= 0 ||
            !double.IsFinite(maxBuildDiscount) || maxBuildDiscount is < 0 or > .5)
            throw new InvalidDataException("Invalid permanent upgrade settings");
        juice = new Juice(feedback);
        projectiles = new ProjectileSystem(feedback);
        effects = new CombatEffects(feedback, juice);
        using var rewards = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "rewards.json")));
        combinationDamageBonus = rewards.RootElement.GetProperty("CombinationDamageBonus").GetSingle();
        if (!float.IsFinite(combinationDamageBonus) || combinationDamageBonus < 0)
            throw new InvalidDataException("Invalid combination damage bonus");
        var arrowEvolution = rewards.RootElement.GetProperty("ArrowEvolution");
        arrowEvolutionSelections = arrowEvolution.GetProperty("RequiredSelections").GetInt32();
        arrowEvolutionTargets = arrowEvolution.GetProperty("MaxTargets").GetInt32();
        additionalArrowDamage = arrowEvolution.GetProperty("AdditionalDamageMultiplier").GetSingle();
        if (arrowEvolutionSelections < 1 || arrowEvolutionTargets is < 1 or > 3 ||
            !float.IsFinite(additionalArrowDamage) || additionalArrowDamage is <= 0 or > 1)
            throw new InvalidDataException("Invalid arrow evolution settings");
        var bombEvolution = rewards.RootElement.GetProperty("BombEvolution");
        bombEvolutionSelections = bombEvolution.GetProperty("RequiredSelections").GetInt32();
        burnSeconds = bombEvolution.GetProperty("BurnSeconds").GetSingle();
        burnDamageMultiplier = bombEvolution.GetProperty("DamagePerSecondMultiplier").GetSingle();
        burnTickSeconds = bombEvolution.GetProperty("TickSeconds").GetSingle();
        var frostEvolution = rewards.RootElement.GetProperty("FrostEvolution");
        frostEvolutionSelections = frostEvolution.GetProperty("RequiredSelections").GetInt32();
        freezeChance = frostEvolution.GetProperty("FreezeChance").GetDouble();
        freezeSeconds = frostEvolution.GetProperty("FreezeSeconds").GetSingle();
        if (bombEvolutionSelections < 1 || frostEvolutionSelections < 1 ||
            new[] { burnSeconds, burnDamageMultiplier, burnTickSeconds, freezeSeconds }.Any(v => !float.IsFinite(v) || v <= 0) ||
            !double.IsFinite(freezeChance) || freezeChance is < 0 or > 1)
            throw new InvalidDataException("Invalid bomb or frost evolution settings");
        var towerRewards = rewards.RootElement.GetProperty("Runes").EnumerateArray()
            .Where(r => r.GetProperty("Id").GetInt32() >= 8)
            .OrderBy(r => r.GetProperty("Id").GetInt32()).ToArray();
        if (!towerRewards.Select(r => r.GetProperty("Id").GetInt32()).SequenceEqual(Enumerable.Range(8, 6)))
            throw new InvalidDataException("Expected tower reward IDs 8 through 13");
        towerRewardMultipliers = towerRewards.Select(r => r.GetProperty("Value").GetSingle()).ToArray();
        if (towerRewardMultipliers.Any(value => !float.IsFinite(value) || value <= 0))
            throw new InvalidDataException("Invalid tower reward multiplier");
        upgrades = upgrades.Concat(towerRewards.Select(r => r.GetProperty("Name").GetString()!)).ToArray();
    }

    void Say(string s) { message = s; messageTime = 2.5f; }
    void Start()
    {
        projectiles.Reset();
        effects.Reset();
        Array.Clear(towerRewardCounts);
        Array.Fill(towerDamageBoost, 1);
        arrowSpeedBoost = bombRadiusBoost = frostSlowBoost = 1;
        bonusTowerLimit = 0;
        goldGainMultiplier = 1 + Math.Max(0, progress.GoldGain) * goldPerRank;
        buildCostMultiplier = 1;
        enemies.Clear(); towers.Clear(); juice.Reset(); player = core + new Vector2(0, 2); wave = 1; gold = b.StartingGold; kills = 0; level = 1; xp = 0;
        gold = SafeInt((double)gold + Math.Max(0, progress.StartingCapital) * (double)capitalPerRank);
        maxHp = (int)SafeStat(b.PlayerHp + Math.Max(0, progress.Vitality) * 12.0); hp = maxHp;
        maxCoreHp = (int)SafeStat(b.CoreHp + Math.Max(0, progress.Fortification) * 15.0); coreHp = maxCoreHp;
        damage = (int)SafeStat(b.AttackDamage + Math.Max(0, progress.Power) * 4.0); skillCd = 0;
        attackCd = dashCd = invuln = elapsed = shownGold = resultTime = 0; attackRange = 3.5f; attackDelay = .45f; towerBoost = SafeStat(1 + Math.Max(0, progress.Engineering) * .07); selected = 0; paused = false; won = false; scene = Scene.Game; Array.Clear(stageTimes); runClock.Restart(); stageStart = 0; Prepare();
    }
    void Prepare() { phase = Phase.Prepare; prepare = b.PrepareSeconds; hp = Math.Min(maxHp, hp + 8); Say("Build towers, then ENTER to start wave!"); }
    void Fight()
    {
        phase = Phase.Fight;
        spawnPlan.Clear();
        additionalSpawnPlan.Clear();
        int count = CurrentStage.BaseCount + (wave - 1) % 3 * CurrentStage.CountStep;
        int[] special = wave switch { 1 => [], 2 => [4], 3 => [5], 4 => [6], _ => [4, 5, 6] };
        // Reserve at least one ordinary enemy and introduce counters progressively.
        foreach (int kind in special)
            for (int i = 0; i < CurrentStage.SpecialEach; i++) spawnPlan.Add(kind);
        while (spawnPlan.Count < count) spawnPlan.Add(rng.Next(3));
        additionalSpawnPlan.AddRange(Enumerable.Repeat(false, spawnPlan.Count));
        int ordinaryCount = count - special.Length * CurrentStage.SpecialEach;
        int additionalCount = (int)MathF.Ceiling(ordinaryCount * ordinaryCountMultipliers[wave - 1]) - ordinaryCount;
        for (int i = 0; i < additionalCount; i++)
        {
            spawnPlan.Add(rng.Next(3));
            additionalSpawnPlan.Add(true);
        }
        // Boss enters first; ordinary enemies continue spawning during its fight.
        for (int i = spawnPlan.Count - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            (spawnPlan[i], spawnPlan[j]) = (spawnPlan[j], spawnPlan[i]);
            (additionalSpawnPlan[i], additionalSpawnPlan[j]) = (additionalSpawnPlan[j], additionalSpawnPlan[i]);
        }
        if (wave % 5 == 0)
        {
            spawnPlan.Insert(0, 3);
            additionalSpawnPlan.Insert(0, false);
        }
        int originalCount = count + (wave % 5 == 0 ? 1 : 0);
        spawnInterval = CurrentStage.SpawnInterval * (originalCount - 1) / (spawnPlan.Count - 1);
        spawnLeft = spawnPlan.Count;
        spawnCd = 0;
        Say(wave % 5 == 0 ? "BOSS WAVE!" : "ee/>>/HH: any | AR: arrow | BM: bomb | SP: slash");
    }
    void Reward() { projectiles.Reset(); phase = Phase.Reward; choices = Enumerable.Range(0, upgrades.Length).OrderBy(_ => rng.Next()).Take(3).ToArray(); gold += 12 + wave * 2; level++; juice.Burst(core, 14, 25); }
    void Pick(int i)
    {
        bool wasArrowEvolved = ArrowEvolved;
        bool wasBombEvolved = BombEvolved, wasFrostEvolved = FrostEvolved;
        float multiplier = choices[i] >= 8 ? towerRewardMultipliers[choices[i] - 8] : 1;
        switch (choices[i])
        {
            case 0: damage += 7; break;
            case 1: maxHp += 25; hp += 25; break;
            case 2: attackDelay = Math.Max(.12f, attackDelay * .8f); break;
            case 3: attackRange += 1; break;
            case 4: coreHp = Math.Min(maxCoreHp, coreHp + 35); break;
            case 5: towerBoost *= 1.15f; break;
            case 6: gold += 60; break;
            case 7: hp = Math.Min(maxHp, hp + 50); break;
            case 8: towerDamageBoost[0] *= multiplier; break;
            case 9: arrowSpeedBoost *= multiplier; break;
            case 10: towerDamageBoost[1] *= multiplier; break;
            case 11: bombRadiusBoost *= multiplier; break;
            case 12: towerDamageBoost[2] *= multiplier; break;
            case 13: frostSlowBoost *= multiplier; break;
        }
        if (choices[i] >= 8)
            towerRewardCounts[(choices[i] - 8) / 2]++;
        Say(upgrades[choices[i]]); if (wave % 3 == 0) RecordStage(); wave++; Prepare();
        if (!wasArrowEvolved && ArrowEvolved)
            Say("ARROW EVOLVED: MULTI-SHOT!");
        if (!wasBombEvolved && BombEvolved)
            Say("BOMB EVOLVED: FLAME BOMB!");
        if (!wasFrostEvolved && FrostEvolved)
            Say("FROST EVOLVED: FREEZE TOWER!");
    }
    void End(bool success)
    {
        projectiles.Reset();
        RecordStage();
        runClock.Stop();
        try { PlayLog.Append(runClock.Elapsed.TotalSeconds, stageTimes, wave, success, progress); }
        catch (Exception) { Say("Play log save failed"); }
        won = success; earned = Math.Max(1, kills / 8 + (wave - 1) * 2 + (success ? 20 : 0)); progress.Shards += earned; progress.Best = Math.Max(progress.Best, success ? b.Waves : wave - 1);
        try { progress.Save(); } catch (Exception) { Say("Save failed"); }
        scene = Scene.Result; resultTime = 0; juice.Hit(1, .3f); juice.Burst(core, success ? 14 : 9, 40);
    }
    public void Tick(InputState input, float dt)
    {
        if (scene != Scene.Game || !paused)
        {
            juice.Update(dt, camera);
            effects.Update(dt);
        }
        messageTime = Math.Max(0, messageTime - dt); elapsed += dt;
        if (scene == Scene.Title) { if (input.WasPressed(GameAction.Confirm)) Start(); if (input.WasPressed(GameAction.One)) scene = Scene.Shop; if (input.WasPressed(GameAction.Cancel)) Quit = true; return; }
        if (scene == Scene.Shop)
        {
            if (input.WasPressed(GameAction.Cancel)) scene = Scene.Title;
            int choice = input.WasPressed(GameAction.One) ? 1 : input.WasPressed(GameAction.Two) ? 2 : input.WasPressed(GameAction.Three) ? 3 : input.WasPressed(GameAction.Four) ? 4 : input.WasPressed(GameAction.Five) ? 5 : input.WasPressed(GameAction.Six) ? 6 : 0;
            if (choice > 0 && BuyPermanentUpgrade(choice))
            {
                try { progress.Save(); Say("Permanent upgrade purchased"); } catch { Say("Save failed"); }
            }
            return;
        }
        if (scene == Scene.Result) { resultTime += dt; if (resultTime > .6f && input.WasPressed(GameAction.Confirm)) Start(); if (input.WasPressed(GameAction.Cancel)) scene = Scene.Title; return; }
        shownGold = Juice.Approach(shownGold, gold, 100 * dt);
        if (input.WasPressed(GameAction.Cancel)) { projectiles.Reset(); effects.Reset(); scene = Scene.Title; return; }
        if (input.WasPressed(GameAction.Pause)) paused = !paused;
        if (paused || juice.Stop > 0) return;
        if (phase == Phase.Reward) { if (input.WasPressed(GameAction.One)) Pick(0); else if (input.WasPressed(GameAction.Two)) Pick(1); else if (input.WasPressed(GameAction.Three)) Pick(2); return; }
        skillCd = Math.Max(0, skillCd - dt);
        attackCd = Math.Max(0, attackCd - dt); dashCd = Math.Max(0, dashCd - dt); invuln = Math.Max(0, invuln - dt);
        Vector2 move = input.MoveAxis();
        if (Physics.MoveAndCollide(map, ref player, move * b.PlayerSpeed * dt) && move != Vector2.Zero) juice.Hit(.08f);
        if (input.WasPressed(GameAction.Dash) && dashCd <= 0 && move != Vector2.Zero)
        {
            Vector2 origin = player;
            Physics.MoveAndCollide(map, ref player, move * 3);
            effects.Dash(origin, player);
            dashCd = 2;
            invuln = .3f;
            juice.Burst(player, 11);
            juice.Hit(.15f);
        }
        if (input.WasPressed(GameAction.One)) selected = 0; if (input.WasPressed(GameAction.Two)) selected = 1; if (input.WasPressed(GameAction.Three)) selected = 2;
        if (input.WasPressed(GameAction.Build)) Build();
        if (input.WasPressed(GameAction.Upgrade)) Upgrade();
        if (input.WasPressed(GameAction.Sell)) Sell();
        if (input.WasPressed(GameAction.Attack) && attackCd <= 0)
        {
            attackCd = attackDelay; juice.Burst(player, 15); juice.Hit(.15f);
            effects.Slash(player, attackRange);
            foreach (var e in enemies.Where(e => Vector2.Distance(e.Pos, player) <= attackRange + (e.Boss != null ? .7f : 0))) { if (!Hurt(e, damage, DamageSource.Player)) continue; Vector2 d = e.Pos - player; if (e.Boss == null && d.LengthSquared() > .001f) Physics.MoveAndCollide(map, ref e.Pos, Vector2.Normalize(d) * .6f); }
        }
        if (phase == Phase.Fight && input.WasPressed(GameAction.Skill) && skillCd <= 0)
        {
            skillCd = 12;
            juice.Burst(player, 13, 28); juice.Hit(.35f);
            const float skillRadius = 5.5f;
            effects.Shockwave(player, skillRadius);
            foreach (var e in enemies.Where(e => Vector2.Distance(e.Pos, player) <= skillRadius))
            {
                Hurt(e, damage * 2.2f, DamageSource.Player);
                if (e.Kind != 3) e.SlowTime = Math.Max(e.SlowTime, 1.5f);
            }
            Say("Rune burst! Player damage + slow");
        }
        if (phase == Phase.Prepare) { prepare -= dt; if (prepare <= 0 || input.WasPressed(GameAction.Confirm)) Fight(); return; }
        projectiles.Update(dt, Impact);
        spawnCd -= dt;
        while (spawnLeft > 0 && spawnCd <= 0) { Spawn(); spawnLeft--; spawnCd += spawnInterval; }
        foreach (var t in towers)
        {
            t.Cooldown -= dt; if (t.Cooldown > 0) continue;
            float range = t.Type == 0 ? 7 : t.Type == 1 ? 5 : 6;
            var targets = enemies.Where(e => e.Hp > 0 && (t.Type == 2 || CanDamage(e, (DamageSource)t.Type)) && Vector2.Distance(e.Pos, t.Pos) <= range)
                .OrderBy(e => Vector2.Distance(e.Pos, core) - (t.Type == 2 && e.Kind == 1 ? 3 : 0))
                .Take(t.Type == 0 && ArrowEvolved ? arrowEvolutionTargets : 1).ToArray();
            if (targets.Length == 0) continue;
            float power = (t.Type == 0 ? 13 : t.Type == 1 ? 21 : 8) * (1 + b.TowerLevelStep * (t.Level - 1)) * towerBoost * b.TowerPower * towerDamageBoost[t.Type];
            // A full projectile budget delays firing; it never drops damage or
            // silently falls back to an invisible instant hit.
            if (projectiles.TryLaunch(t.Pos, targets[0], (DamageSource)t.Type, power))
            {
                t.Cooldown = t.Type == 0 ? .55f / arrowSpeedBoost : t.Type == 1 ? 1.15f : .85f;
                for (int i = 1; i < targets.Length; i++)
                {
                    if (!projectiles.TryLaunch(t.Pos, targets[i], DamageSource.Arrow, power * additionalArrowDamage))
                        break;
                }
            }
        }
        foreach (var e in enemies)
        {
            if (e.Hp <= 0) continue; e.Flash = Math.Max(0, e.Flash - dt); e.Cooldown -= dt; e.SlowTime = Math.Max(0, e.SlowTime - dt);
            UpdateBurn(e, dt);
            if (e.Hp <= 0) continue;
            bool frozen = e.FreezeTime > 0;
            e.FreezeTime = Math.Max(0, e.FreezeTime - dt);
            if (frozen && e.Boss == null && e.Kind != 3) continue;
            if (e.Boss != null)
            {
                UpdateBoss(e, dt);
                continue;
            }
            Vector2 target = (e.Kind == 1 || e.Kind == 6) && Vector2.Distance(e.Pos, player) < 6 ? player : core;
            float attackMultiplier = e.Elite ? eliteAttackMultiplier : 1;
            Vector2 d = target - e.Pos; float dist = d.Length();
            if (dist > 1.1f) Physics.MoveAndCollide(map, ref e.Pos, d / dist * e.Speed * (e.SlowTime > 0 ? .55f : 1f) * dt);
            else if (e.Cooldown <= 0 && target == core) { coreHp -= (b.CoreHit + wave / 3) * attackMultiplier; e.Cooldown = 1.1f; juice.Hit(.5f, .065f); juice.Burst(core, 9); }
            if (invuln <= 0 && new Aabb(player).Overlaps(new Aabb(e.Pos))) { hp -= (b.ContactHit + wave / 5) * attackMultiplier; invuln = .8f; juice.Hit(.5f, .08f); juice.Burst(player, 15); Vector2 push = player - e.Pos; if (push.LengthSquared() > .001f) Physics.MoveAndCollide(map, ref player, Vector2.Normalize(push)); }
        }
        foreach (var e in enemies.Where(e => e.Hp <= 0))
        {
            int loot = e.Additional ? additionalEnemyGold : e.Kind == 3 ? 35 : e.Kind >= 4 ? 4 : 2;
            if (e.Elite) loot *= eliteGoldMultiplier;
            loot = GainGold(loot);
            kills++;
            xp += e.Kind == 3 ? 20 : 3;
            effects.Death(e);
            juice.Float(e.Pos + new Vector2(0, 1), $"+{loot}", 14);
        }
        enemies.RemoveAll(e => e.Hp <= 0);
        if (hp <= 0 || coreHp <= 0) { End(false); return; }
        if (spawnLeft == 0 && enemies.Count == 0) { if (wave >= b.Waves) End(true); else Reward(); }
    }
    void RecordStage()
    {
        double now = runClock.Elapsed.TotalSeconds;
        stageTimes[(wave - 1) / 3] += now - stageStart;
        stageStart = now;
    }
    static bool CanDamage(Enemy e, DamageSource source) => e.Kind switch
    {
        4 => source == DamageSource.Arrow,
        5 => source == DamageSource.Bomb,
        6 => source == DamageSource.Player,
        _ => true
    };
    void Impact(Projectile projectile)
    {
        float bombRadius = 2.3f * bombRadiusBoost;
        effects.Impact(projectile.Position, projectile.Source,
            projectile.Source == DamageSource.Bomb ? bombRadius : .8f);
        if (projectile.Source == DamageSource.Bomb)
        {
            foreach (var enemy in enemies)
            {
                if (Vector2.Distance(enemy.Pos, projectile.Position) < bombRadius &&
                    Hurt(enemy, CombinationDamage(enemy, projectile.Damage, DamageSource.Bomb), DamageSource.Bomb) && BombEvolved && enemy.Hp > 0)
                {
                    enemy.BurnTime = burnSeconds;
                    enemy.BurnDamagePerSecond = projectile.Damage * burnDamageMultiplier;
                }
            }
        }
        else if (projectile.Target.Hp > 0 && enemies.Contains(projectile.Target))
        {
            Hurt(projectile.Target, CombinationDamage(projectile.Target, projectile.Damage, projectile.Source), projectile.Source);
            // Frost has always slowed immune targets too; retain that control role.
            if (projectile.Source == DamageSource.Frost)
            {
                projectile.Target.SlowTime = (projectile.Target.Boss != null ? .5f : 1.5f) * frostSlowBoost;
                if (FrostEvolved && projectile.Target.Hp > 0 && projectile.Target.Boss == null &&
                    projectile.Target.Kind != 3 && rng.NextDouble() < freezeChance)
                    projectile.Target.FreezeTime = freezeSeconds;
            }
        }
    }

    float CombinationDamage(Enemy enemy, float damage, DamageSource source)
    {
        bool chilled = enemy.SlowTime > 0 || enemy.FreezeTime > 0;
        float bonus = 0;
        if (source == DamageSource.Arrow)
        {
            if (ArrowStormActive && chilled) bonus += combinationDamageBonus;
            if (InfernoActive && enemy.BurnTime > 0) bonus += combinationDamageBonus;
        }
        else if (source == DamageSource.Bomb && ThermalShockActive && chilled)
            bonus += combinationDamageBonus;
        // Apply once per impact, before Hurt handles immunity and boss resistance.
        // Burn ticks retain their existing damage and never reapply this hit bonus.
        return damage * (1 + bonus);
    }

    void UpdateBurn(Enemy enemy, float dt)
    {
        if (enemy.BurnTime <= 0) return;
        float activeTime = Math.Min(dt, enemy.BurnTime);
        enemy.BurnTime = Math.Max(0, enemy.BurnTime - activeTime);
        enemy.BurnTickTime += activeTime;
        enemy.BurnPendingDamage += enemy.BurnDamagePerSecond * activeTime;
        // Refreshing a burn does not postpone its next damage tick or add a second stack.
        if (enemy.BurnTickTime >= burnTickSeconds || enemy.BurnTime <= 0)
        {
            Hurt(enemy, enemy.BurnPendingDamage, DamageSource.Bomb);
            enemy.BurnTickTime = enemy.BurnPendingDamage = 0;
        }
    }

    bool Hurt(Enemy e, float amount, DamageSource source)
    {
        if (e.Hp <= 0 || !CanDamage(e, source)) return false;
        if (e.Boss != null)
        {
            amount *= source == DamageSource.Player ? 1f : .65f;
            if (source == DamageSource.Player && e.Boss.Charging)
            {
                e.Boss.InterruptDamage += amount;
                if (e.Boss.InterruptDamage >= e.Boss.InterruptThreshold)
                {
                    e.Boss.Cancel(); juice.Burst(e.Pos, 11, 20); Say("BOSS INTERRUPTED!");
                }
            }
        }
        float appliedDamage = Math.Min(e.Hp, amount);
        e.Hp -= amount;
        effects.Hit(e, appliedDamage);
        return true;
    }
    void Spawn()
    {
        int side = rng.Next(4); Vector2 p = side switch
        {
            0 => new(1.5f, rng.Next(2, map.Height - 2) + .5f),
            1 => new(map.Width - 1.5f, rng.Next(2, map.Height - 2) + .5f),
            2 => new(rng.Next(2, map.Width - 2) + .5f, 1.5f),
            _ => new(rng.Next(2, map.Width - 2) + .5f, map.Height - 1.5f)
        };
        int spawnIndex = spawnPlan.Count - spawnLeft;
        int kind = spawnPlan[spawnIndex];
        bool additional = additionalSpawnPlan[spawnIndex];
        bool elite = kind < 3 && wave >= eliteFromWave && enemies.Count(e => e.Elite && e.Hp > 0) < eliteLimit && rng.NextDouble() < eliteChance;
        float health = (b.EnemyHp + wave * 5) * CurrentStage.HpMultiplier * (kind == 2 ? 2 : kind == 3 ? 8 : kind >= 4 ? .8f : 1);
        if (additional) health *= additionalEnemyHpMultiplier;
        if (elite) health *= eliteHpMultiplier;
        float speed = (b.EnemySpeed + wave * .045f) * (kind == 1 ? 1.55f : kind == 2 ? .65f : kind == 3 ? .55f : kind == 6 ? .8f : 1);
        // Frost is a control tower: fast enemies are vulnerable to temporary slow.
        var enemy = new Enemy(p, health, speed, kind) { Additional = additional, Elite = elite };
        if (kind == 3)
        {
            enemy.Boss = new BossBrain(wave);
            enemy.Hp = enemy.MaxHp = health * CurrentStage.BossHpMultiplier;
            enemy.Pos = Vector2.Clamp(p, new(2.5f, 2.5f), new(map.Width - 2.5f, map.Height - 2.5f));
        }
        enemies.Add(enemy);
    }
    void UpdateBoss(Enemy e, float dt)
    {
        var brain = e.Boss!;
        if (brain.Charging)
        {
            brain.Timer -= dt;
            if (brain.Timer > 0) return;
            if (brain.CoreAttack)
            {
                coreHp -= brain.Damage;
                juice.Burst(core, 9, 25);
                Say("Boss siege hit the core!");
            }
            else if (Vector2.Distance(player, brain.Target) <= brain.Radius && invuln <= 0)
            {
                hp -= brain.Damage; invuln = .8f; juice.Burst(player, 9, 20); Say("Boss slam hit!");
            }
            juice.Hit(.65f, .08f); brain.Cancel(); return;
        }
        brain.Timer -= dt;
        Vector2 d = core - e.Pos;
        float dist = d.Length();
        if (dist > 2.2f)
        {
            Vector2 next = e.Pos + d / dist * e.Speed * (e.SlowTime > 0 ? .8f : 1f) * dt;
            e.Pos = Vector2.Clamp(next, new(2.5f, 2.5f), new(map.Width - 2.5f, map.Height - 2.5f));
        }
        if (brain.Timer <= 0)
        {
            bool siege = dist <= 4.5f;
            if (!siege && Vector2.Distance(e.Pos, player) > 8) return;
            brain.Begin(siege, siege ? core : player);
            Say(siege ? "BOSS SIEGE: interrupt with SPACE / Q!" : "BOSS SLAM: dodge the marked area!");
        }
    }
    void DrawBoss(Terminal t, Enemy e)
    {
        var brain = e.Boss!;
        if (brain.Charging)
        {
            for (int y = -4; y <= 4; y++) for (int x = -4; x <= 4; x++)
            {
                Vector2 offset = new(x, y);
                if (offset.Length() <= brain.Radius && offset.Length() >= brain.Radius - 1)
                    camera.DrawTile(t, brain.Target + offset, "..", 9);
            }
        }
        int color = e.Flash > 0 ? 15 : brain.Charging ? 9 : 13;
        camera.DrawTile(t, e.Pos + new Vector2(-1, -1), "/B", color, 5);
        camera.DrawTile(t, e.Pos + new Vector2(0, -1), "B\\", color, 5);
        camera.DrawTile(t, e.Pos + new Vector2(-1, 0), "[B", color, 5);
        camera.DrawTile(t, e.Pos, "]!", color, 5);
    }
    bool BuyPermanentUpgrade(int choice)
    {
        int rank = choice switch
        {
            1 => progress.Power, 2 => progress.Vitality, 3 => progress.Fortification,
            4 => progress.Engineering, 5 => progress.StartingCapital, 6 => progress.BuildingPermits,
            7 => progress.GoldGain, 8 => progress.ConstructionDiscount,
            _ => throw new ArgumentOutOfRangeException(nameof(choice))
        };
        int maxRank = PermanentRankLimit(choice);
        if (rank >= maxRank) { Say("Max permanent rank"); return false; }
        long cost = UpgradeCost(rank);
        if (progress.Shards < cost) { Say("Not enough shards"); return false; }
        progress.Shards -= (int)cost;
        switch (choice)
        {
            case 1: progress.Power++; break;
            case 2: progress.Vitality++; break;
            case 3: progress.Fortification++; break;
            case 4: progress.Engineering++; break;
            case 5: progress.StartingCapital++; break;
            case 6: progress.BuildingPermits++; break;
            case 7: progress.GoldGain++; break;
            case 8: progress.ConstructionDiscount++; break;
        }
        return true;
    }

    void Build()
    {
        Vector2 pos = new(MathF.Floor(player.X) + .5f, MathF.Floor(player.Y) + .5f); int cost = BuildCost(selected);
        if (towers.Count >= MaxTowers) { Say("Tower limit reached"); return; }
        if (gold < cost) { Say("Not enough gold"); return; }
        if (Vector2.Distance(pos, core) < 1.5f || towers.Any(t => Vector2.Distance(t.Pos, pos) < 1) || enemies.Any(e => Vector2.Distance(e.Pos, pos) < 1)) { Say("Tile occupied"); return; }
        gold -= cost; towers.Add(new(pos, selected) { BuildCostPaid = cost }); juice.Burst(pos, 11); juice.Hit(.15f); Say("Tower built");
    }
    void Sell()
    {
        var tower = towers.OrderBy(t => Vector2.Distance(t.Pos, player)).FirstOrDefault();
        if (tower == null || Vector2.Distance(tower.Pos, player) > 2) { Say("Move near a tower"); return; }
        int refund = ((tower.BuildCostPaid >= 0 ? tower.BuildCostPaid : b.TowerCost + tower.Type * 5) + 30 * (tower.Level - 1) * tower.Level / 2) / 2;
        towers.Remove(tower);
        gold = SafeInt((double)gold + refund);
        juice.Burst(tower.Pos, 14);
        Say($"Sold tower +{refund} gold");
    }
    void Upgrade()
    {
        var t = towers.OrderBy(t => Vector2.Distance(t.Pos, player)).FirstOrDefault(); if (t == null || Vector2.Distance(t.Pos, player) > 2) { Say("Move near a tower"); return; }
        if (t.Level >= 5) { Say("Max level"); return; }
        int cost = 30 * t.Level; if (gold < cost) { Say("Need more gold"); return; }
        gold -= cost; t.Level++; juice.Burst(t.Pos, 14); Say($"Tower level {t.Level}");
    }
    void Center(Terminal t, int y, string s, int fg = 7) => t.Text(Math.Max(0, (t.Width - TextWidth.Of(s)) / 2), y, s, fg);
    public void Draw(Terminal t, bool resized)
    {
        t.Clear();
        if (scene == Scene.Title || scene == Scene.Shop)
        {
            Center(t, 4, "R U N E   D E F E N S E   v3.1", 14); Center(t, 6, "ROGUELIKE / DEFENSE / RPG", 11);
            if (scene == Scene.Title) { Center(t, 10, "[ENTER] New expedition", 15); Center(t, 12, "[1] Permanent upgrades", 14); Center(t, 14, "[ESC] Quit"); Center(t, 18, $"Soul shards: {progress.Shards}   Best wave: {progress.Best}/{b.Waves}", 11); }
            else
            {
                Center(t, 9, $"Soul shards: {progress.Shards}", 14);
                Center(t, 11, $"[1] Power Lv.{progress.Power} +4 ATK | Cost {UpgradeCost(progress.Power)}");
                Center(t, 13, $"[2] Vitality Lv.{progress.Vitality} +12 HP | Cost {UpgradeCost(progress.Vitality)}");
                Center(t, 15, $"[3] Fortify Lv.{progress.Fortification} +15 core HP | Cost {UpgradeCost(progress.Fortification)}");
                Center(t, 17, $"[4] Engineer Lv.{progress.Engineering} +7% tower ATK | Cost {UpgradeCost(progress.Engineering)}");
                Center(t, 19, $"[5] Capital Lv.{progress.StartingCapital}/{capitalMaxRank} +{capitalPerRank} start gold | Cost {UpgradeCost(progress.StartingCapital)}");
                Center(t, 21, $"[6] Permit Lv.{progress.BuildingPermits}/{permitsMaxRank} +{permitsPerRank} tower limit | Cost {UpgradeCost(progress.BuildingPermits)}");
                Center(t, 23, $"[ESC] Back | other upgrades: maximum rank {permanentMaxRank}"); if (messageTime > 0) Center(t, 25, message, 11);
            }
            return;
        }
        camera.SnapTo(map, t);
        for (int y = 0; y < map.Height; y++) for (int x = 0; x < map.Width; x++) camera.DrawTile(t, new(x, y), "  ", 7, map.Wall(x, y) ? 8 : (x + y) % 2 == 0 ? 0 : 0);
        camera.DrawTile(t, core, "[]", 14, 4);
        foreach (var tower in towers) { camera.DrawTile(t, tower.Pos, tower.Type == 0 ? "T>" : tower.Type == 1 ? "O*" : "F*", tower.Type == 0 ? ArrowEvolved ? 10 : 14 : tower.Type == 1 ? BombEvolved ? 11 : 9 : FrostEvolved ? 15 : 11); }
        foreach (var e in enemies.Where(e => e.Boss == null)) camera.DrawTile(t, e.Pos, e.Kind switch { 0 => "ee", 1 => ">>", 2 => "HH", 3 => "BB", 4 => "AR", 5 => "BM", _ => "SP" }, e.Flash > 0 ? 15 : e.Elite ? 13 : e.Kind == 3 ? 13 : e.Kind == 4 ? 14 : e.Kind == 5 ? 12 : e.Kind == 6 ? 11 : e.Kind == 2 ? 12 : 9);
        foreach (var e in enemies.Where(e => e.Boss != null)) DrawBoss(t, e);
        effects.Draw(t, camera);
        projectiles.Draw(t, camera);
        if (invuln <= 0 || (int)(elapsed * 15) % 2 == 0) camera.DrawTile(t, player, "@@", 15, 2);
        juice.Draw(t, camera);
        if (effects.StreakMessage.Length > 0)
            Center(t, 3, effects.StreakMessage, 14);
        t.Text(1, 0, $"RUNE DEFENSE   WAVE {wave}/{b.Waves}   LV {level}   XP {xp}   GOLD {(int)shownGold}   KILLS {kills}", 14);
        t.Text(1, 1, $"HP {Math.Max(0, (int)hp)}/{maxHp}  CORE {Math.Max(0, (int)coreHp)}/{maxCoreHp} ATK {damage} Q {skillCd:0.0}s", hp < maxHp * .25f && (int)(elapsed * 4) % 2 == 0 ? 9 : 15);
        t.Text(1, 2, phase == Phase.Prepare ? $"PREPARE {prepare:0}s  | ENTER: start" : phase == Phase.Fight ? $"FIGHT | remaining {spawnLeft + enemies.Count}" : "WAVE CLEARED", 11);
        var boss = enemies.FirstOrDefault(e => e.Boss != null);
        if (boss != null)
        {
            var brain = boss.Boss!;
            int fill = Math.Clamp((int)Math.Ceiling(20 * boss.Hp / boss.MaxHp), 0, 20);
            string bar = new string('#', fill) + new string('-', 20 - fill);
            t.Text(1, 2, $"{brain.Name} [{bar}] {(int)Math.Max(0, boss.Hp)}/{(int)boss.MaxHp} {(brain.Charging ? (brain.CoreAttack ? "SIEGE" : "SLAM") : "READY")}", brain.Charging ? 9 : 13);
        }
        t.Text(1, t.Height - 4, $"[1] Arrow {b.TowerCost}  [2] Bomb {b.TowerCost + 5}  [3] Frost {b.TowerCost + 10}  SEL {selected + 1}  T {towers.Count}/{MaxTowers}", 14);
        t.Text(1, t.Height - 3, "WASD move | SPACE slash | Q burst | SHIFT dash | E build | R up | X sell | P", 7);
        t.Text(1, t.Height - 2, messageTime > 0 ? message : "AR arrow only | BM bomb only | SP player only | Q burst", 11);
        string combinations = ActiveCombinations;
        if (combinations.Length > 0)
            t.Text(1, t.Height - 1, $"COMBO: {combinations}", 13);
        if (phase == Phase.Reward && scene == Scene.Game)
            Overlay(t, "CHOOSE A RUNE", choices.Select((v, i) => $"[{i + 1}] {upgrades[v]}")
                .Append($"Picks: Arrow {towerRewardCounts[0]} | Bomb {towerRewardCounts[1]} | Frost {towerRewardCounts[2]}").ToArray());
        if (paused && scene == Scene.Game) Overlay(t, "PAUSED", ["P: resume"]);
        if (scene == Scene.Result)
        {
            string evolutions = string.Join(" | ", new[]
            {
                ArrowEvolved ? "Multi-Arrow" : "", BombEvolved ? "Flame Bomb" : "", FrostEvolved ? "Freeze Tower" : ""
            }.Where(name => name.Length > 0));
            Overlay(t, won ? "VICTORY" : "DEFEAT",
            [
                $"Wave {wave} | Kills {kills} | Shards +{earned}",
                $"Time {TimeSpan.FromSeconds(runClock.Elapsed.TotalSeconds):mm\\:ss}",
                $"Picks: Arrow {towerRewardCounts[0]} | Bomb {towerRewardCounts[1]} | Frost {towerRewardCounts[2]}",
                $"Evolutions: {(evolutions.Length > 0 ? evolutions : "None")}",
                $"Synergies: {(combinations.Length > 0 ? combinations : "None")}",
                $"Final towers: {towers.Count}/{MaxTowers}",
                resultTime > .6f ? "ENTER: retry | ESC: title" : "..."
            ]);
        }
    }
    void Overlay(Terminal t, string title, string[] lines)
    {
        int y = t.Height / 2 - 3; for (int j = 0; j < lines.Length + 4; j++) t.Text((t.Width - 58) / 2, y + j, new string(' ', 58), 15, 4);
        Center(t, y + 1, title, 14); // overlay text uses default background for legibility
        for (int i = 0; i < lines.Length; i++) Center(t, y + 2 + i, lines[i], 15);
    }
}
