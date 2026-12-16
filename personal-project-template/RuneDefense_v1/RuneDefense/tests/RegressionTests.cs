using System.Numerics;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json;

static class RegressionTests
{
    const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    static int passed;

    static void Main()
    {
        Run("JSON configuration and limits", Configuration);
        Run("Travel, moving targets, exactly one impact and expiry", ProjectileDelivery);
        Run("Existing immunity matrix and applied damage feedback", DamageRules);
        Run("Bomb impact, area boundary and dead target", BombImpact);
        Run("Frost immunity, slow and boss resistance", FrostImpact);
        Run("Tower firing through the game tick", TowerIntegration);
        Run("Tower rewards, stacking, counts and restart", TowerRewards);
        Run("Arrow evolution, existing/new towers and reset", ArrowEvolution);
        Run("Flame evolution, burn refresh, immunity and kills", FlameEvolution);
        Run("Freeze evolution, chance, refresh, bosses and reset", FreezeEvolution);
        Run("Hidden combinations, status conditions, damage and HUD", HiddenCombinations);
        Run("Slash, dash and Q through input actions", PlayerIntegration);
        Run("Death rewards once, boss effects and kill streak", DeathFeedback);
        Run("Bounded particles, effects and projectile saturation", Capacity);
        Run("Pause, reward, title and restart cleanup", Lifecycle);
        Run("15 waves, stage values and legacy save round trip", Compatibility);
        Run("Expanded arena, additional enemies and spawn timing", LargeBattles);
        Run("Capital and permits, costs, limits and save compatibility", PermanentUpgrades);
        Run("Elite probability, cap, stats, gold and color", EliteEnemies);
        Run("Result session summary and empty state", ResultSummary);
        Run("Headless rendering of trajectories, effects and HUD", Rendering);
        Run("Dense combat over 3600 simulation frames", DenseCombat);
        Console.WriteLine($"PASS: {passed} regression groups (no save files written)");
    }

    static void Run(string name, Action test)
    {
        test();
        passed++;
        Console.WriteLine($"PASS: {name}");
    }

    static void Check(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }

    static void Near(float expected, float actual, string message) =>
        Check(Math.Abs(expected - actual) < .001f, $"{message}: expected {expected}, got {actual}");

    static T Get<T>(object owner, string name) =>
        (T)owner.GetType().GetField(name, Fields)!.GetValue(owner)!;

    static void Set(object owner, string name, object value) =>
        owner.GetType().GetField(name, Fields)!.SetValue(owner, value);

    static object? Call(object owner, string name, params object[] args) =>
        owner.GetType().GetMethod(name, Fields)!.Invoke(owner, args);

    static DefenseGame Game()
    {
        var game = new DefenseGame();
        var progress = Get<Progress>(game, "progress");
        progress.Shards = progress.Power = progress.Vitality = progress.Fortification = progress.Engineering = progress.Best = 0;
        progress.StartingCapital = progress.BuildingPermits = 0;
        Call(game, "Start");
        Call(game, "Fight");
        Set(game, "spawnLeft", 1);
        Set(game, "spawnCd", 1000f);
        return game;
    }

    static Enemy AddEnemy(DefenseGame game, Vector2 position, int kind = 0, float hp = 100)
    {
        var enemy = new Enemy(position, hp, 0, kind);
        Get<List<Enemy>>(game, "enemies").Add(enemy);
        return enemy;
    }

    static void Impact(DefenseGame game, Projectile projectile) => Call(game, "Impact", projectile);

    static InputState Input(params GameAction[] pressed)
    {
        var input = new InputState();
        Get<HashSet<GameAction>>(input, "pressed").UnionWith(pressed);
        return input;
    }

    static void Configuration()
    {
        var settings = CombatFeedbackData.Load();
        Check(settings.MaxProjectiles == 96 && settings.MaxParticles == 384, "Output JSON was not loaded");
        settings.MaxProjectiles = 0;
        try
        {
            settings.Validate();
            throw new Exception("Zero capacity accepted");
        }
        catch (InvalidDataException) { }
        settings.MaxProjectiles = 1;
        settings.ArrowSpeed = float.NaN;
        try
        {
            settings.Validate();
            throw new Exception("Nonfinite speed accepted");
        }
        catch (InvalidDataException) { }
    }

    static void ProjectileDelivery()
    {
        var settings = new CombatFeedbackData { ArrowSpeed = 10 };
        var projectiles = new ProjectileSystem(settings);
        var enemy = new Enemy(new Vector2(5, 0), 100, 0, 0);
        int impacts = 0;
        Check(projectiles.TryLaunch(Vector2.Zero, enemy, DamageSource.Arrow, 10), "Launch failed");
        projectiles.Update(.1f, _ => impacts++);
        Near(1, Get<List<Projectile>>(projectiles, "active")[0].Position.X, "JSON speed not used");
        Check(impacts == 0, "Damage delivered at launch");
        enemy.Pos = new Vector2(6, 0);
        projectiles.Update(.6f, p => { impacts++; Near(6, p.Position.X, "Did not track moving target"); });
        projectiles.Update(1, _ => impacts++);
        Check(impacts == 1 && projectiles.Count == 0, "Projectile delivered more than once");
        projectiles.TryLaunch(enemy.Pos, enemy, DamageSource.Arrow, 10);
        projectiles.Update(.01f, _ => impacts++);
        projectiles.Update(.01f, _ => impacts++);
        Check(impacts == 2, "Zero distance impact duplicated");
        settings.ProjectileLifetime = .01f;
        projectiles.TryLaunch(new Vector2(-100, 0), enemy, DamageSource.Arrow, 10);
        projectiles.Update(.02f, _ => impacts++);
        Check(projectiles.Count == 0 && impacts == 2, "Expired projectile caused damage");
    }

    static void DamageRules()
    {
        for (int kind = 0; kind <= 6; kind++)
        {
            foreach (DamageSource source in Enum.GetValues<DamageSource>())
            {
                var game = Game();
                var enemy = AddEnemy(game, Vector2.Zero, kind);
                bool allowed = kind switch
                {
                    4 => source == DamageSource.Arrow,
                    5 => source == DamageSource.Bomb,
                    6 => source == DamageSource.Player,
                    _ => true
                };
                bool hit = (bool)Call(game, "Hurt", enemy, 10f, source)!;
                Check(hit == allowed, $"Immunity changed: kind {kind}, {source}");
                Near(allowed ? 90 : 100, enemy.Hp, "Immunity damage");
                Check((enemy.Flash > 0) == allowed, "Immune target flashed as damaged");
                Check((Get<Juice>(game, "juice").ParticleCount > 0) == allowed, "Immune target has damage feedback");
            }
        }
        var bossGame = Game();
        var boss = AddEnemy(bossGame, Vector2.Zero, 3);
        boss.Boss = new BossBrain(5);
        Call(bossGame, "Hurt", boss, 20f, DamageSource.Arrow);
        Near(87, boss.Hp, "Boss tower resistance changed");
        var particles = Get<List<Particle>>(Get<Juice>(bossGame, "juice"), "particles");
        Check(particles.Any(p => p.Glyph == "13"), "Damage label ignored boss resistance");
        boss.Hp = 3;
        Call(bossGame, "Hurt", boss, 50f, DamageSource.Player);
        Check(particles.Any(p => p.Glyph == "3"), "Damage label includes overkill");
        Check(!(bool)Call(bossGame, "Hurt", boss, 50f, DamageSource.Player)!, "Dead target hit again");

        boss.Hp = 100;
        boss.Boss.Begin(true, Vector2.Zero);
        Call(bossGame, "Hurt", boss, 45f, DamageSource.Player);
        Check(!boss.Boss.Charging, "Existing player boss interruption changed");
    }

    static void BombImpact()
    {
        var game = Game();
        var target = AddEnemy(game, Vector2.Zero);
        var inside = AddEnemy(game, new Vector2(2.2f, 0), 5);
        var boundary = AddEnemy(game, new Vector2(2.3f, 0));
        var immune = AddEnemy(game, new Vector2(1, 0), 4);
        var projectiles = Get<ProjectileSystem>(game, "projectiles");
        projectiles.TryLaunch(new Vector2(-5, 0), target, DamageSource.Bomb, 21);
        projectiles.Update(.01f, p => Impact(game, p));
        Near(100, inside.Hp, "Bomb damaged before arrival");
        target.Hp = 0; // Target dies during flight; blast still reaches its final position.
        Get<List<Enemy>>(game, "enemies").Remove(target);
        projectiles.Update(.5f, p => Impact(game, p));
        Near(79, inside.Hp, "Bomb did not explode after target died");
        Near(100, boundary.Hp, "Exclusive blast boundary changed");
        Near(100, immune.Hp, "Bomb bypassed arrow-only immunity");
        projectiles.Update(1, p => Impact(game, p));
        Near(79, inside.Hp, "Blast applied damage twice");

        var dead = AddEnemy(game, new Vector2(4, 0));
        projectiles.TryLaunch(Vector2.Zero, dead, DamageSource.Arrow, 20);
        dead.Hp = 0;
        projectiles.Update(1, p => Impact(game, p));
        Near(0, dead.Hp, "Arrow damaged a dead target");
    }

    static void FrostImpact()
    {
        for (int kind = 0; kind <= 6; kind++)
        {
            var game = Game();
            var enemy = AddEnemy(game, new Vector2(5, 0), kind);
            if (kind == 3)
                enemy.Boss = new BossBrain(5);
            var projectiles = Get<ProjectileSystem>(game, "projectiles");
            projectiles.TryLaunch(Vector2.Zero, enemy, DamageSource.Frost, 8);
            Near(0, enemy.SlowTime, "Frost slowed before arrival");
            projectiles.Update(.5f, p => Impact(game, p));
            Near(kind == 3 ? .5f : 1.5f, enemy.SlowTime, "Frost slow duration changed");
            Near(kind >= 4 ? 100 : kind == 3 ? 94.8f : 92, enemy.Hp, "Frost resistance changed");
        }
    }

    static void TowerIntegration()
    {
        for (int type = 0; type < 3; type++)
        {
            var game = Game();
            var enemy = AddEnemy(game, new Vector2(14, 10));
            var tower = new Tower(new Vector2(10, 10), type);
            Get<List<Tower>>(game, "towers").Add(tower);
            game.Tick(Input(), 1f / 60);
            Near(100, enemy.Hp, "Tower still deals instant damage");
            Check(Get<ProjectileSystem>(game, "projectiles").Count == 1, "Tower did not launch");
            Near(type == 0 ? .55f : type == 1 ? 1.15f : .85f, tower.Cooldown, "Cooldown changed");
            for (int i = 0; i < 20; i++)
                game.Tick(Input(), 1f / 60);
            Near(100 - (type == 0 ? 13 : type == 1 ? 21 : 8) * .82f, enemy.Hp, "Tower damage formula changed");
        }
    }

    static void TowerRewards()
    {
        for (int id = 8; id <= 13; id++)
        {
            var game = Game();
            int type = (id - 8) / 2;
            Set(game, "choices", new[] { id });
            Call(game, "Pick", 0);
            Call(game, "Pick", 0);
            float boost = 1.15f * 1.15f;
            var counts = Get<int[]>(game, "towerRewardCounts");
            Check(counts[type] == 2 && counts.Sum() == 2, "Reward family count incorrect");
            Check(Get<int>(game, "xp") == 0 && Get<int>(game, "wave") == 3, "XP or wave progression changed");
            Set(game, "phase", Phase.Fight);
            var enemy = AddEnemy(game, new Vector2(14, 10));
            var tower = new Tower(new Vector2(10, 10), type);
            Get<List<Tower>>(game, "towers").Add(tower);
            game.Tick(Input(), 1f / 60);
            var shot = Get<List<Projectile>>(Get<ProjectileSystem>(game, "projectiles"), "active").Single();
            Near((type == 0 ? 13 : type == 1 ? 21 : 8) * .82f * (id % 2 == 0 ? boost : 1),
                shot.Damage, "Selected reward not applied to tower damage");
            Near(type == 0 ? .55f / (id == 9 ? boost : 1) : type == 1 ? 1.15f : .85f,
                tower.Cooldown, "Attack speed reward incorrect");
            shot.Position = enemy.Pos;
            var splash = AddEnemy(game, enemy.Pos + new Vector2(2.8f, 0));
            Impact(game, shot);
            if (id == 11)
                Check(splash.Hp < 100, "Blast radius reward not applied to collision");
            if (type == 2)
                Near(1.5f * (id == 13 ? boost : 1), enemy.SlowTime, "Slow duration reward not applied");
            if (id == 13)
            {
                enemy.Boss = new BossBrain(5);
                Impact(game, shot);
                Near(.5f * boost, enemy.SlowTime, "Boss slow duration reward incorrect");
            }
            Call(game, "Reward");
            var choices = Get<int[]>(game, "choices");
            Check(choices.Length == 3 && choices.Distinct().Count() == 3, "Reward choice count changed");
            Check(Get<string[]>(game, "upgrades").Length == 14, "Original or new rewards missing");
            var terminal = Surface(100, 32);
            game.Draw(terminal, true);
            string screen = new(Get<Cell[]>(terminal, "current").Select(c => c.Ch).ToArray());
            Check(screen.Contains($"Picks: Arrow {counts[0]} | Bomb {counts[1]} | Frost {counts[2]}"),
                "Family counts missing from choice screen");
            Call(game, "Start");
            Check(counts.Sum() == 0 && Get<float[]>(game, "towerDamageBoost").All(v => v == 1),
                "Restart retained family rewards");
            Near(1, Get<float>(game, "arrowSpeedBoost"), "Restart retained arrow speed");
            Near(1, Get<float>(game, "bombRadiusBoost"), "Restart retained bomb radius");
            Near(1, Get<float>(game, "frostSlowBoost"), "Restart retained frost duration");
        }
    }

    static void ArrowEvolution()
    {
        var game = Game();
        var tower = new Tower(new Vector2(10, 10), 0);
        Get<List<Tower>>(game, "towers").Add(tower);
        for (int i = 0; i < 4; i++)
            AddEnemy(game, new Vector2(13 + i * .4f, 10), i == 3 ? 4 : 0);
        AddEnemy(game, new Vector2(15, 10), 5);
        AddEnemy(game, new Vector2(15, 11), 6);
        AddEnemy(game, new Vector2(25, 10));
        AddEnemy(game, new Vector2(14, 10), 0, 0);
        var projectiles = Get<ProjectileSystem>(game, "projectiles");
        foreach (int id in new[] { 8, 9 })
        {
            Set(game, "choices", new[] { id });
            Call(game, "Pick", 0);
        }
        Set(game, "phase", Phase.Fight);
        game.Tick(Input(), 1f / 60);
        Check(projectiles.Count == 1, "Evolution activated before three arrow selections");
        projectiles.Reset();
        Set(game, "choices", new[] { 8 });
        Call(game, "Pick", 0);
        Check(Get<string>(game, "message").Contains("ARROW EVOLVED"), "Evolution message overwritten by preparation");
        Set(game, "phase", Phase.Fight);
        tower.Cooldown = 0;
        game.Tick(Input(), 1f / 60);
        var shots = Get<List<Projectile>>(projectiles, "active");
        Check(shots.Count == 3 && shots.Select(p => p.Target).Distinct().Count() == 3, "Evolution did not select three distinct enemies");
        Check(shots.All(p => p.Target.Hp > 0 && p.Target.Kind is not (5 or 6) && Vector2.Distance(p.Origin, p.Target.Pos) <= 7),
            "Evolution targeted dead, immune or out-of-range enemy");
        Near(13 * .82f * 1.15f * 1.15f, shots[0].Damage, "Primary arrow damage changed");
        Near(shots[0].Damage * .6f, shots[1].Damage, "Second arrow damage incorrect");
        Near(shots[0].Damage * .6f, shots[2].Damage, "Third arrow damage incorrect");
        var terminal = Surface(100, 32);
        game.Draw(terminal, true);
        var camera = Get<Camera>(game, "camera");
        var (x, y) = camera.WorldToScreen(tower.Pos);
        Check(Get<Cell[]>(terminal, "current")[y * terminal.Width + x + 1].Fg == 10, "Evolved tower color missing");

        projectiles.Reset();
        tower.Cooldown = 100;
        Set(game, "player", new Vector2(12.5f, 8.5f));
        Call(game, "Build");
        Check(Get<List<Tower>>(game, "towers").Count == 2, "Test tower was not built");
        game.Tick(Input(), 1f / 60);
        Check(projectiles.Count == 3, "Newly built arrow tower did not inherit evolution");
        projectiles.Reset();
        var newTower = Get<List<Tower>>(game, "towers")[1];
        newTower.Cooldown = 0;
        Get<CombatFeedbackData>(game, "feedback").MaxProjectiles = 2;
        game.Tick(Input(), 1f / 60);
        Check(projectiles.Count == 2, "Evolution exceeded projectile capacity");
        projectiles.Reset();
        var survivor = Get<List<Enemy>>(game, "enemies").First(e => e.Hp > 0 && e.Kind == 0);
        Get<List<Enemy>>(game, "enemies").RemoveAll(e => e != survivor);
        newTower.Cooldown = 0;
        game.Tick(Input(), 1f / 60);
        Check(projectiles.Count == 1, "Evolution duplicated arrows onto the only available enemy");
        Set(game, "choices", new[] { 9 });
        Call(game, "Pick", 0);
        Check(!Get<string>(game, "message").Contains("ARROW EVOLVED"), "Evolution message repeated after activation");
        // Start resets both the selection counter and derived evolution state.
        Call(game, "Start");
        Set(game, "phase", Phase.Fight);
        Set(game, "spawnLeft", 1);
        Set(game, "spawnCd", 1000f);
        Get<int[]>(game, "towerRewardCounts")[1] = 3;
        Get<int[]>(game, "towerRewardCounts")[2] = 3;
        for (int i = 0; i < 3; i++)
            AddEnemy(game, new Vector2(13, 9 + i));
        Get<List<Tower>>(game, "towers").Add(new Tower(new Vector2(10, 10), 0));
        game.Tick(Input(), 1f / 60);
        Check(projectiles.Count == 1, "Evolution survived a new game");
    }

    static void Evolve(DefenseGame game, int type)
    {
        foreach (int id in new[] { 8 + type * 2, 9 + type * 2, 8 + type * 2 })
        {
            Set(game, "choices", new[] { id });
            Call(game, "Pick", 0);
            Check(Get<string>(game, "message").Contains("EVOLVED") == (Get<int[]>(game, "towerRewardCounts")[type] == 3),
                "Evolution message did not activate on exactly the third selection");
        }
        Set(game, "phase", Phase.Fight);
    }

    static void FlameEvolution()
    {
        var game = Game();
        var tower = new Tower(new Vector2(10, 10), 1);
        var towers = Get<List<Tower>>(game, "towers");
        towers.Add(tower);
        Evolve(game, 1);
        var target = AddEnemy(game, new Vector2(14, 10), 0, 1000);
        var immune = AddEnemy(game, new Vector2(14, 11), 4, 1000);
        var boss = AddEnemy(game, new Vector2(14, 9), 3, 1000);
        boss.Boss = new BossBrain(5);
        game.Tick(Input(), 1f / 60);
        var projectiles = Get<ProjectileSystem>(game, "projectiles");
        var shot = Get<List<Projectile>>(projectiles, "active").Single();
        float damage = shot.Damage;
        projectiles.Update(1, p => Impact(game, p));
        towers.Clear();
        Near(3, target.BurnTime, "Existing bomb tower did not apply a three-second burn");
        Near(3, boss.BurnTime, "Boss did not receive burn");
        Near(0, immune.BurnTime, "Burn bypassed bomb immunity");
        Near(1000, immune.Hp, "Bomb immunity regressed");
        game.Tick(Input(), .25f);
        Near(1000 - damage, target.Hp, "Burn dealt damage before its tick");
        Impact(game, shot);
        Near(3, target.BurnTime, "Reapplication did not refresh burn duration");
        float beforeBurn = target.Hp, beforeBossBurn = boss.Hp;
        game.Tick(Input(), .25f);
        Near(beforeBurn - damage * .2f * .5f, target.Hp, "Refresh stacked burn or postponed its tick");
        for (int i = 0; i < 5; i++) game.Tick(Input(), .5f);
        game.Tick(Input(), .25f);
        Near(0, target.BurnTime, "Burn did not expire");
        Near(beforeBurn - damage * .2f * 3.25f, target.Hp, "Burn duration or total damage incorrect");
        Near(beforeBossBurn - damage * .2f * 3.25f * .65f, boss.Hp, "Boss burn resistance applied incorrectly");
        float afterBurn = target.Hp;
        game.Tick(Input(), .5f);
        Near(afterBurn, target.Hp, "Expired burn still deals damage");

        var dying = AddEnemy(game, new Vector2(5, 5), 0, .5f);
        dying.BurnTime = .5f;
        dying.BurnDamagePerSecond = 2;
        Set(game, "paused", true);
        game.Tick(Input(), .5f);
        Near(.5f, dying.BurnTime, "Burn advanced during pause");
        Set(game, "paused", false);
        int gold = Get<int>(game, "gold");
        game.Tick(Input(), .5f);
        Check(Get<int>(game, "kills") == 1 && Get<int>(game, "gold") == gold + 2, "Burn kill did not use existing rewards");
        game.Tick(Input(), .5f);
        Check(Get<int>(game, "kills") == 1, "Burn rewarded a kill twice");
        Set(game, "player", new Vector2(10.5f, 10.5f));
        Set(game, "selected", 1);
        Call(game, "Build");
        game.Tick(Input(), 1f / 60);
        projectiles.Update(1, p => Impact(game, p));
        Near(3, target.BurnTime, "New bomb tower did not inherit flame evolution");
        Set(game, "player", new Vector2(30, 15));
        Get<Juice>(game, "juice").Reset();
        Get<CombatEffects>(game, "effects").Reset();
        var terminal = Surface(100, 32);
        game.Draw(terminal, true);
        var (x, y) = Get<Camera>(game, "camera").WorldToScreen(towers.Single().Pos);
        Check(Get<Cell[]>(terminal, "current")[y * terminal.Width + x].Fg == 11, "Flame tower color missing");
        Call(game, "Start");
        target = AddEnemy(game, new Vector2(14, 10));
        Impact(game, new Projectile(target.Pos, target, DamageSource.Bomb, 10, 20));
        Near(0, target.BurnTime, "Flame evolution survived restart");
    }

    sealed class FixedRandom(double value) : Random
    {
        public override double NextDouble() => value;
    }

    static void FreezeEvolution()
    {
        var game = Game();
        var tower = new Tower(new Vector2(10, 10), 2);
        var towers = Get<List<Tower>>(game, "towers");
        towers.Add(tower);
        Evolve(game, 2);
        var target = AddEnemy(game, new Vector2(14, 10), 0, 1000);
        target.Speed = 2;
        Set(game, "rng", new FixedRandom(.19));
        game.Tick(Input(), 1f / 60);
        var projectiles = Get<ProjectileSystem>(game, "projectiles");
        var shot = Get<List<Projectile>>(projectiles, "active").Single();
        projectiles.Update(1, p => Impact(game, p));
        Near(1, target.FreezeTime, "Existing frost tower did not freeze at a roll below 20%");
        towers.Clear();
        Vector2 frozenPosition = target.Pos;
        game.Tick(Input(), .5f);
        Check(target.Pos == frozenPosition, "Frozen enemy moved");
        Near(.5f, target.FreezeTime, "Freeze timer incorrect");
        Impact(game, shot);
        Near(1, target.FreezeTime, "Freeze stacked instead of refreshing");
        Set(game, "paused", true);
        game.Tick(Input(), .5f);
        Near(1, target.FreezeTime, "Freeze advanced during pause");
        Set(game, "paused", false);
        game.Tick(Input(), .5f);
        game.Tick(Input(), .5f);
        Near(0, target.FreezeTime, "Freeze did not expire");
        Check(target.Pos == frozenPosition, "Enemy moved before the freeze expired");
        game.Tick(Input(), .1f);
        Check(target.Pos != frozenPosition, "Enemy failed to resume movement");
        Set(game, "rng", new FixedRandom(.2));
        Impact(game, shot);
        Near(0, target.FreezeTime, "Freeze proc occurred at or above the 20% boundary");
        Set(game, "rng", new FixedRandom(0));
        var boss = AddEnemy(game, new Vector2(6, 6), 3);
        boss.Boss = new BossBrain(5);
        Impact(game, new Projectile(boss.Pos, boss, DamageSource.Frost, 8, 32));
        Near(0, boss.FreezeTime, "Boss was frozen");
        Near(.5f * 1.15f, boss.SlowTime, "Boss existing slow duration changed");
        var immune = AddEnemy(game, new Vector2(6, 7), 4);
        Impact(game, new Projectile(immune.Pos, immune, DamageSource.Frost, 8, 32));
        Near(100, immune.Hp, "Frost damage immunity changed");
        Check(immune.SlowTime > 0, "Frost lost control of immune targets");
        var contact = AddEnemy(game, Get<Vector2>(game, "player"));
        contact.FreezeTime = 1;
        var siege = AddEnemy(game, Get<Vector2>(game, "core"));
        siege.FreezeTime = 1;
        float playerHp = Get<float>(game, "hp"), coreHp = Get<float>(game, "coreHp");
        game.Tick(Input(), .1f);
        Near(playerHp, Get<float>(game, "hp"), "Frozen enemy dealt contact damage");
        Near(coreHp, Get<float>(game, "coreHp"), "Frozen enemy attacked the core");
        Get<List<Enemy>>(game, "enemies").RemoveAll(e => e != target);
        Set(game, "player", new Vector2(10.5f, 10.5f));
        Set(game, "selected", 2);
        Call(game, "Build");
        game.Tick(Input(), 1f / 60);
        projectiles.Update(1, p => Impact(game, p));
        Near(1, target.FreezeTime, "New frost tower did not inherit evolution");
        Set(game, "player", new Vector2(30, 15));
        Get<Juice>(game, "juice").Reset();
        Get<CombatEffects>(game, "effects").Reset();
        var terminal = Surface(100, 32);
        game.Draw(terminal, true);
        var (x, y) = Get<Camera>(game, "camera").WorldToScreen(towers.Single().Pos);
        Check(Get<Cell[]>(terminal, "current")[y * terminal.Width + x].Fg == 15, "Freeze tower color missing");
        Call(game, "Start");
        target = AddEnemy(game, new Vector2(14, 10));
        Impact(game, new Projectile(target.Pos, target, DamageSource.Frost, 8, 32));
        Near(0, target.FreezeTime, "Freeze evolution survived restart");
    }

    static void HiddenCombinations()
    {
        for (int evolutionMask = 0; evolutionMask < 8; evolutionMask++)
        {
            var game = Game();
            var counts = Get<int[]>(game, "towerRewardCounts");
            for (int type = 0; type < 3; type++)
                counts[type] = (evolutionMask & (1 << type)) != 0 ? 3 : 2;
            for (int status = 0; status < 8; status++)
            {
                foreach (DamageSource source in Enum.GetValues<DamageSource>())
                {
                    Get<List<Enemy>>(game, "enemies").Clear();
                    var enemy = AddEnemy(game, new Vector2(5, 5));
                    enemy.SlowTime = (status & 1) != 0 ? 1 : 0;
                    enemy.FreezeTime = (status & 2) != 0 ? 1 : 0;
                    enemy.BurnTime = (status & 4) != 0 ? 1 : 0;
                    float bonus = 0;
                    if (source == DamageSource.Arrow)
                    {
                        if ((evolutionMask & 5) == 5 && (status & 3) != 0) bonus += .5f;
                        if ((evolutionMask & 3) == 3 && (status & 4) != 0) bonus += .5f;
                    }
                    if (source == DamageSource.Bomb && (evolutionMask & 6) == 6 && (status & 3) != 0)
                        bonus += .5f;
                    Impact(game, new Projectile(enemy.Pos, enemy, source, 10, 30));
                    Near(100 - 10 * (1 + bonus), enemy.Hp, "Combination evolution/status/source condition incorrect");
                }
            }
            var terminal = Surface(100, 32);
            game.Draw(terminal, true);
            string hud = new(Get<Cell[]>(terminal, "current").TakeLast(100).Select(c => c.Ch).ToArray());
            Check(hud.Contains("Arrow Storm") == ((evolutionMask & 5) == 5), "Arrow Storm HUD condition incorrect");
            Check(hud.Contains("Inferno") == ((evolutionMask & 3) == 3), "Inferno HUD condition incorrect");
            Check(hud.Contains("Thermal Shock") == ((evolutionMask & 6) == 6), "Thermal Shock HUD condition incorrect");
        }
        var combined = Game();
        Array.Fill(Get<int[]>(combined, "towerRewardCounts"), 3);
        var boss = AddEnemy(combined, new Vector2(10, 10), 3);
        boss.Boss = new BossBrain(5);
        boss.SlowTime = boss.BurnTime = 1;
        Impact(combined, new Projectile(boss.Pos, boss, DamageSource.Arrow, 6, 30));
        Near(100 - 6 * 2 * .65f, boss.Hp, "Additional arrow ratio or boss resistance changed");
        var immune = AddEnemy(combined, new Vector2(10, 11), 5);
        immune.SlowTime = immune.BurnTime = 1;
        Impact(combined, new Projectile(immune.Pos, immune, DamageSource.Arrow, 10, 30));
        Near(100, immune.Hp, "Combination bypassed damage immunity");
        var chilled = AddEnemy(combined, new Vector2(5, 5));
        var normal = AddEnemy(combined, new Vector2(5, 6));
        chilled.SlowTime = 2;
        Impact(combined, new Projectile(chilled.Pos, chilled, DamageSource.Bomb, 10, 20));
        Near(85, chilled.Hp, "Thermal Shock missing on chilled splash target");
        Near(90, normal.Hp, "Thermal Shock leaked to unchilled splash target");
        Call(combined, "UpdateBurn", chilled, .5f);
        Near(84, chilled.Hp, "Impact bonus was incorrectly applied to burn ticks");
        Call(combined, "Start");
        var surface = Surface(100, 32);
        combined.Draw(surface, true);
        Check(!new string(Get<Cell[]>(surface, "current").TakeLast(100).Select(c => c.Ch).ToArray()).Contains("COMBO:"),
            "Combination state survived restart");
    }

    static void PlayerIntegration()
    {
        var game = Game();
        Vector2 player = Get<Vector2>(game, "player");
        var enemy = AddEnemy(game, player + new Vector2(2, 0));
        game.Tick(Input(GameAction.Attack), 1f / 60);
        Near(77, enemy.Hp, "Slash damage changed");
        Check(Get<CombatEffects>(game, "effects").Count == 1, "Slash trail missing");

        var dash = Input(GameAction.Dash);
        Get<HashSet<GameAction>>(dash, "down").Add(GameAction.Left);
        game.Tick(dash, 1f / 60);
        Near(player.X - 3 - 6.5f / 60, Get<Vector2>(game, "player").X, "Dash distance changed");
        Check(Get<CombatEffects>(game, "effects").Count == 2, "Dash afterimages missing");

        game = Game();
        player = Get<Vector2>(game, "player");
        enemy = AddEnemy(game, player + new Vector2(3, 0));
        var immune = AddEnemy(game, player + new Vector2(-3, 0), 4);
        game.Tick(Input(GameAction.Skill), 1f / 60);
        Near(49.4f, enemy.Hp, "Q damage changed");
        Near(100, immune.Hp, "Q bypassed immunity");
        Check(enemy.SlowTime > 1.4f && immune.SlowTime > 1.4f, "Q slow behavior changed");
        Check(Get<CombatEffects>(game, "effects").Count == 1, "Q shockwave missing");
        Near(12, Get<float>(game, "skillCd"), "Q cooldown changed");
    }

    static void DeathFeedback()
    {
        var game = Game();
        int gold = Get<int>(game, "gold");
        for (int i = 0; i < 3; i++)
            AddEnemy(game, new Vector2(5 + i, 5), 0, 0);
        game.Tick(Input(), 1f / 60);
        Check(Get<int>(game, "gold") == gold + 6 && Get<int>(game, "kills") == 3 && Get<int>(game, "xp") == 9,
            "Death rewards changed");
        Check(Get<CombatEffects>(game, "effects").StreakMessage == "CHAIN KILL x3!", "Chain message missing");
        game.Tick(Input(), 1f / 60);
        Check(Get<int>(game, "gold") == gold + 6, "Duplicate death reward");

        var settings = new CombatFeedbackData();
        var juice = new Juice(settings);
        var effects = new CombatEffects(settings, juice);
        var normal = new Enemy(Vector2.Zero, 0, 0, 0);
        effects.Death(normal);
        int normalCount = juice.ParticleCount;
        float normalTrauma = juice.Trauma;
        juice.Reset();
        effects.Death(new Enemy(Vector2.Zero, 0, 0, 3) { Boss = new BossBrain(5) });
        Check(juice.ParticleCount > normalCount && juice.Trauma > normalTrauma && juice.Stop > 0,
            "Boss death is not stronger");
        effects.Update(settings.KillStreakWindow + .1f);
        effects.Death(normal);
        Check(effects.StreakMessage == "", "Expired chain was reused");
        effects.Death(normal);
        effects.Death(normal);
        Check(effects.StreakMessage == "CHAIN KILL x3!", "Chain did not restart");
    }

    static void Capacity()
    {
        var settings = new CombatFeedbackData { MaxParticles = 5, MaxEffects = 2, MaxProjectiles = 1 };
        var juice = new Juice(settings);
        var effects = new CombatEffects(settings, juice);
        var projectiles = new ProjectileSystem(settings);
        var enemy = new Enemy(new Vector2(5, 0), 100, 0, 0);
        for (int i = 0; i < 1000; i++)
        {
            juice.Burst(Vector2.Zero, 14, 100);
            juice.Float(Vector2.Zero, "12", 15);
            effects.Shockwave(Vector2.Zero, 5);
            projectiles.TryLaunch(Vector2.Zero, enemy, DamageSource.Arrow, 1);
        }
        Check(juice.ParticleCount == 5 && effects.Count == 2 && projectiles.Count == 1, "Capacity overflow");
        Check(!projectiles.TryLaunch(Vector2.Zero, enemy, DamageSource.Arrow, 1), "Saturated launch accepted");
        juice.Update(2, new Camera());
        effects.Update(2);
        Check(juice.ParticleCount == 0 && effects.Count == 0, "Expired effects leaked");

        var game = Game();
        Get<CombatFeedbackData>(game, "feedback").MaxProjectiles = 1;
        var target = AddEnemy(game, new Vector2(14, 10));
        Get<ProjectileSystem>(game, "projectiles").TryLaunch(new Vector2(1, 1), target, DamageSource.Arrow, 1);
        var tower = new Tower(new Vector2(10, 10), 0);
        Get<List<Tower>>(game, "towers").Add(tower);
        game.Tick(Input(), .01f);
        Check(tower.Cooldown <= 0, "Saturation consumed attack cooldown");
        Get<ProjectileSystem>(game, "projectiles").Reset();
        game.Tick(Input(), .01f);
        Near(.55f, tower.Cooldown, "Tower did not retry after capacity became available");
    }

    static void Lifecycle()
    {
        var game = Game();
        var enemy = AddEnemy(game, new Vector2(14, 10));
        var projectiles = Get<ProjectileSystem>(game, "projectiles");
        var effects = Get<CombatEffects>(game, "effects");
        projectiles.TryLaunch(Vector2.Zero, enemy, DamageSource.Arrow, 10);
        effects.Shockwave(Vector2.Zero, 5);
        Set(game, "paused", true);
        game.Tick(Input(), .2f);
        Near(0, Get<List<Projectile>>(projectiles, "active")[0].Age, "Projectile advanced while paused");
        Near(0, Get<List<CombatEffect>>(effects, "active")[0].Age, "Effect advanced while paused");
        Set(game, "paused", false);
        Call(game, "Reward");
        Check(projectiles.Count == 0, "Projectile survived wave reward");
        projectiles.TryLaunch(Vector2.Zero, enemy, DamageSource.Arrow, 10);
        Call(game, "Start");
        Check(projectiles.Count == 0 && effects.Count == 0 && effects.StreakMessage == "", "Restart retained combat state");
        projectiles.TryLaunch(Vector2.Zero, enemy, DamageSource.Arrow, 10);
        effects.Shockwave(Vector2.Zero, 5);
        game.Tick(Input(GameAction.Cancel), .01f);
        Check(projectiles.Count == 0 && effects.Count == 0 && Get<Scene>(game, "scene") == Scene.Title,
            "Return to title retained combat state");
    }

    static void Compatibility()
    {
        var balance = Balance.Load();
        var stages = StageData.Load();
        Check(balance.Waves == 15 && stages.Stages.Length == 5 && stages.TargetMinutes == 8, "Wave/time targets changed");
        var game = Game();
        for (int wave = 1; wave <= 15; wave++)
        {
            Set(game, "wave", wave);
            Call(game, "Fight");
            var plan = Get<List<int>>(game, "spawnPlan");
            var stage = stages.Stages[(wave - 1) / 3];
            int baseCount = stage.BaseCount + (wave - 1) % 3 * stage.CountStep;
            int specialCount = (wave == 1 ? 0 : wave < 5 ? 1 : 3) * stage.SpecialEach;
            int ordinaryCount = baseCount - specialCount;
            int expectedOrdinary = (int)MathF.Ceiling(ordinaryCount * (wave < 5 ? 1 : wave < 10 ? 1.5f : 2));
            Check(plan.Count(k => k < 3) == expectedOrdinary && plan.Count(k => k >= 4) == specialCount,
                $"Wave {wave} ordinary or special count incorrect");
            var flags = Get<List<bool>>(game, "additionalSpawnPlan");
            Check(flags.Count == plan.Count && flags.Count(v => v) == expectedOrdinary - ordinaryCount,
                "Additional enemy flags incorrect");
            Check(plan.Where((kind, index) => flags[index]).All(kind => kind < 3), "Special enemy or boss marked additional");
            int originalCount = baseCount + (wave % 5 == 0 ? 1 : 0);
            Near(stage.SpawnInterval * (originalCount - 1), Get<float>(game, "spawnInterval") * (plan.Count - 1),
                "Spawn completion time increased");
            Check(plan.Count(k => k == 3) == (wave % 5 == 0 ? 1 : 0), "Boss wave changed");
            if (wave % 5 == 0)
                Check(plan[0] == 3, "Boss no longer spawns first");
        }
        var legacy = JsonSerializer.Deserialize<Progress>("{\"Shards\":19,\"Power\":2,\"Vitality\":3,\"Best\":8}")!;
        var roundTrip = JsonSerializer.Deserialize<Progress>(JsonSerializer.Serialize(legacy))!;
        Check(roundTrip.Shards == 19 && roundTrip.Power == 2 && roundTrip.Vitality == 3 && roundTrip.Best == 8 &&
            roundTrip.Fortification == 0 && roundTrip.Engineering == 0 && roundTrip.StartingCapital == 0 &&
            roundTrip.BuildingPermits == 0, "Legacy save compatibility changed");
    }

    static void LargeBattles()
    {
        var smallGame = new DefenseGame(80, 28);
        Check(Get<TileMap>(smallGame, "map").Width == 40 && Get<TileMap>(smallGame, "map").Height == 21,
            "Map did not fit the minimum supported console");
        var game = Game();
        var map = Get<TileMap>(game, "map");
        Check(map.Width is >= 38 and <= 44 && map.Height is >= 19 and <= 22, "Arena dimensions outside configured limits");
        var terminal = Surface(game.RequiredWidth, game.RequiredHeight);
        var camera = Get<Camera>(game, "camera");
        camera.SnapTo(map, terminal);
        var (left, top) = camera.WorldToScreen(Vector2.Zero);
        var (right, bottom) = camera.WorldToScreen(new Vector2(map.Width - 1, map.Height - 1));
        Check(left >= 0 && right + 1 < terminal.Width && top >= 3 && bottom < terminal.Height - 4,
            "Expanded map does not fit the existing camera viewport");
        Near(map.Width / 2 + .5f, Get<Vector2>(game, "core").X, "Core was not centered");
        var stages = StageData.Load();
        var balance = Balance.Load();
        var enemies = Get<List<Enemy>>(game, "enemies");
        for (int wave = 1; wave <= 15; wave++)
        {
            enemies.Clear();
            Set(game, "wave", wave);
            Call(game, "Fight");
            int count = Get<int>(game, "spawnLeft");
            for (int i = 0; i < count; i++)
            {
                Call(game, "Spawn");
                Set(game, "spawnLeft", count - i - 1);
            }
            foreach (var enemy in enemies)
            {
                float expectedHp = (balance.EnemyHp + wave * 5) * stages.Stages[(wave - 1) / 3].HpMultiplier *
                    (enemy.Kind == 2 ? 2 : enemy.Kind == 3 ? 8 : enemy.Kind >= 4 ? .8f : 1);
                if (enemy.Kind == 3) expectedHp *= stages.Stages[(wave - 1) / 3].BossHpMultiplier;
                if (enemy.Additional) expectedHp *= .35f;
                if (enemy.Elite) expectedHp *= 2.5f;
                Near(expectedHp, enemy.Hp, "Additional health scaling changed original enemy health");
                Check(enemy.Pos.X > 0 && enemy.Pos.X < map.Width - 1 && enemy.Pos.Y > 0 && enemy.Pos.Y < map.Height - 1,
                    "Enemy spawned outside expanded map");
            }
        }
        game = Game();
        int startingGold = Get<int>(game, "gold");
        AddEnemy(game, new Vector2(5, 5), 0, 0).Additional = true;
        AddEnemy(game, new Vector2(6, 5), 0, 0);
        game.Tick(Input(), 1f / 60);
        Check(Get<int>(game, "gold") == startingGold + 1 + 2, "Additional or original gold reward incorrect");
        Set(game, "wave", 15);
        Call(game, "Fight");
        int before = Get<int>(game, "spawnLeft");
        game.Tick(Input(), .5f);
        Check(before - Get<int>(game, "spawnLeft") > 1, "Spawn timer failed to catch up with increased density");
    }

    static void PermanentUpgrades()
    {
        var game = Game();
        var progress = Get<Progress>(game, "progress");
        Check(!(bool)Call(game, "BuyPermanentUpgrade", 5)! && progress.StartingCapital == 0, "Capital purchase ignored insufficient shards");
        Check(!(bool)Call(game, "BuyPermanentUpgrade", 6)! && progress.BuildingPermits == 0, "Permit purchase ignored insufficient shards");
        progress.Shards = 10000;
        foreach (int choice in new[] { 5, 6 })
        {
            int limit = choice == 5 ? 5 : 10;
            for (int rank = 0; rank < limit; rank++)
            {
                int before = progress.Shards;
                Check((bool)Call(game, "BuyPermanentUpgrade", choice)!, "Permanent upgrade purchase failed");
                Check(progress.Shards == before - (5 + 3 * rank), "Permanent upgrade cost formula changed");
            }
            int remaining = progress.Shards;
            Check(!(bool)Call(game, "BuyPermanentUpgrade", choice)! && progress.Shards == remaining, "Maximum rank exceeded or charged");
        }
        var restored = JsonSerializer.Deserialize<Progress>(JsonSerializer.Serialize(progress))!;
        Check(restored.StartingCapital == 5 && restored.BuildingPermits == 10, "New upgrade ranks lost during save round trip");
        Set(game, "progress", restored);
        Call(game, "Start");
        Check(Get<int>(game, "gold") == Balance.Load().StartingGold + 100, "Capital not applied at run start");
        Set(game, "gold", 10000);
        var towers = Get<List<Tower>>(game, "towers");
        for (int i = 0; i < 21; i++)
        {
            Set(game, "player", new Vector2(2.5f + i % 10 * 2, 2.5f + i / 10 * 2));
            Call(game, "Build");
        }
        Check(towers.Count == 20, "Permit limit not enforced at twenty towers");
        var terminal = Surface(100, 32);
        game.Draw(terminal, true);
        Check(new string(Get<Cell[]>(terminal, "current").Select(c => c.Ch).ToArray()).Contains("T 20/20"), "HUD did not reflect permit limit");
        Set(game, "scene", Scene.Shop);
        game.Draw(terminal, true);
        string shop = new(Get<Cell[]>(terminal, "current").Select(c => c.Ch).ToArray());
        Check(shop.Contains("[5] Capital Lv.5/5") && shop.Contains("[6] Permit Lv.10/10"), "New shop entries missing");
        game.Tick(Input(GameAction.Five), .01f);
        Check(Get<string>(game, "message") == "Max permanent rank", "Key 5 not connected to capital purchase");
        game.Tick(Input(GameAction.Six), .01f);
        Check(Get<string>(game, "message") == "Max permanent rank", "Key 6 not connected to permit purchase");
        var bindings = Get<Dictionary<GameAction, int[]>>(Input(), "bindings");
        Check(bindings[GameAction.Five].Contains(53) && bindings[GameAction.Six].Contains(54), "New shop key bindings missing");
    }

    static Enemy SpawnKind(DefenseGame game, int kind, bool additional = false)
    {
        var plan = Get<List<int>>(game, "spawnPlan");
        plan.Clear(); plan.Add(kind);
        var flags = Get<List<bool>>(game, "additionalSpawnPlan");
        flags.Clear(); flags.Add(additional);
        Set(game, "spawnLeft", 1);
        Call(game, "Spawn");
        return Get<List<Enemy>>(game, "enemies")[^1];
    }

    static void EliteEnemies()
    {
        var game = Game();
        Set(game, "rng", new FixedRandom(0));
        Set(game, "wave", 5);
        Check(!SpawnKind(game, 0).Elite, "Elite appeared before wave six");
        Set(game, "wave", 6);
        var elites = new List<Enemy>();
        for (int i = 0; i < 3; i++) elites.Add(SpawnKind(game, i));
        Check(elites.All(e => e.Elite), "Eligible ordinary monsters did not become elites");
        Check(!SpawnKind(game, 0).Elite, "More than three live elites spawned");
        foreach (int kind in new[] { 3, 4, 5, 6 })
            Check(!SpawnKind(game, kind).Elite, "Boss or special monster became elite");
        elites[0].Hp = 0;
        var additional = SpawnKind(game, 0, true);
        Check(additional.Elite, "Dead elite did not free a slot");
        float baseHp = (Balance.Load().EnemyHp + 6 * 5) * StageData.Load().Stages[1].HpMultiplier;
        Near(baseHp * 2.5f, elites[1].MaxHp, "Elite HP multiplier incorrect");
        Near(baseHp * .35f * 2.5f, additional.MaxHp, "Additional enemy elite scaling incorrect");
        game = Game();
        Set(game, "wave", 6);
        Set(game, "rng", new FixedRandom(.05));
        Check(!SpawnKind(game, 0).Elite, "Elite probability includes the 5% upper boundary");
        Set(game, "rng", new FixedRandom(.049));
        Check(SpawnKind(game, 0).Elite, "Elite probability excludes a roll below 5%");

        game = Game();
        Set(game, "wave", 6);
        var siege = AddEnemy(game, Get<Vector2>(game, "core")); siege.Elite = true;
        var contact = AddEnemy(game, Get<Vector2>(game, "player")); contact.Elite = true;
        float coreHp = Get<float>(game, "coreHp"), hp = Get<float>(game, "hp");
        game.Tick(Input(), 1f / 60);
        Near(coreHp - (Balance.Load().CoreHit + 2) * 1.3f, Get<float>(game, "coreHp"), "Elite core damage multiplier incorrect");
        Near(hp - (Balance.Load().ContactHit + 1) * 1.3f, Get<float>(game, "hp"), "Elite contact damage multiplier incorrect");
        additional = AddEnemy(game, new Vector2(5, 5)); additional.Additional = additional.Elite = true;
        Get<Juice>(game, "juice").Reset();
        var terminal = Surface(100, 32);
        game.Draw(terminal, true);
        var (x, y) = Get<Camera>(game, "camera").WorldToScreen(additional.Pos);
        Check(Get<Cell[]>(terminal, "current")[y * terminal.Width + x].Fg == 13, "Elite color missing");
        siege.Hp = contact.Hp = additional.Hp = 0;
        int gold = Get<int>(game, "gold");
        game.Tick(Input(), 1f / 60);
        Check(Get<int>(game, "gold") == gold + 6 + 6 + 3, "Elite gold did not scale each enemy's base reward");
    }

    static void ResultSummary()
    {
        var game = Game();
        var counts = Get<int[]>(game, "towerRewardCounts");
        counts[0] = 3; counts[1] = 4; counts[2] = 5;
        Get<List<Tower>>(game, "towers").Add(new Tower(new Vector2(5, 5), 0));
        Get<List<Tower>>(game, "towers").Add(new Tower(new Vector2(7, 5), 1));
        Set(game, "kills", 42);
        Set(game, "scene", Scene.Result);
        Set(game, "resultTime", 1f);
        var terminal = Surface(80, 28);
        game.Draw(terminal, true);
        string screen = new(Get<Cell[]>(terminal, "current").Select(c => c.Ch).ToArray());
        foreach (string expected in new[] { "Kills 42", "Arrow 3 | Bomb 4 | Frost 5", "Multi-Arrow | Flame Bomb | Freeze Tower",
            "Synergies: Arrow Storm | Inferno | Thermal Shock", "Final towers: 2/10", "ENTER: retry | ESC: title" })
            Check(screen.Contains(expected), $"Result summary missing: {expected}");
        Call(game, "Start");
        Set(game, "scene", Scene.Result);
        game.Draw(terminal, true);
        screen = new string(Get<Cell[]>(terminal, "current").Select(c => c.Ch).ToArray());
        Check(screen.Contains("Evolutions: None") && screen.Contains("Synergies: None") && screen.Contains("Final towers: 0/10"),
            "Result summary retained previous run statistics");
    }

    static Terminal Surface(int width, int height)
    {
        // Exercise the existing renderer without opening a terminal or reading live keys.
        var terminal = (Terminal)RuntimeHelpers.GetUninitializedObject(typeof(Terminal));
        Set(terminal, "<Width>k__BackingField", width);
        Set(terminal, "<Height>k__BackingField", height);
        Set(terminal, "current", new Cell[width * height]);
        terminal.Clear();
        return terminal;
    }

    static void Rendering()
    {
        var terminal = Surface(100, 32);
        var camera = new Camera();
        camera.SnapTo(new TileMap(38, 19), terminal);
        var settings = new CombatFeedbackData();
        var projectiles = new ProjectileSystem(settings);
        foreach (DamageSource source in new[] { DamageSource.Arrow, DamageSource.Bomb, DamageSource.Frost })
        {
            terminal.Clear();
            projectiles.Reset();
            projectiles.TryLaunch(new Vector2(5, 5), new Enemy(new Vector2(10, 5), 100, 0, 0), source, 10);
            projectiles.Update(.05f, _ => throw new Exception("Impact before visible flight"));
            projectiles.Draw(terminal, camera);
            var cells = Get<Cell[]>(terminal, "current");
            Check(cells.Any(c => c.Ch == (source == DamageSource.Arrow ? '>' : source == DamageSource.Bomb ? 'o' : '*')),
                "Projectile head not rendered");
            Check(cells.Count(c => c.Ch != ' ') >= 3, "Trajectory missing");
            Check(cells.Take(300).All(c => c.Ch == ' '), "Projectile overwrote HUD");
        }
        var game = Game();
        var effects = Get<CombatEffects>(game, "effects");
        effects.Slash(new Vector2(12, 10), 3.5f);
        effects.Dash(new Vector2(5, 5), new Vector2(8, 5));
        effects.Shockwave(new Vector2(20, 10), 5.5f);
        effects.Update(.1f);
        effects.Draw(terminal, camera);
        Check(Get<Cell[]>(terminal, "current").Any(c => c.Ch == '/'), "Slash not rendered");
        Check(Get<Cell[]>(terminal, "current").Any(c => c.Ch == '@'), "Dash not rendered");
        game.Draw(terminal, true);
        Check(new string(Get<Cell[]>(terminal, "current").Take(100).Select(c => c.Ch).ToArray()).Contains("WAVE 1/15"),
            "HUD rendering regressed");
    }

    static void DenseCombat()
    {
        var game = Game();
        var settings = Get<CombatFeedbackData>(game, "feedback");
        var towers = Get<List<Tower>>(game, "towers");
        var enemies = Get<List<Enemy>>(game, "enemies");
        for (int i = 0; i < 10; i++)
            towers.Add(new Tower(new Vector2(5 + i % 3, 6 + i / 3), i % 3));
        for (int i = 0; i < 120; i++)
            AddEnemy(game, new Vector2(8 + i % 3 * .4f, 7 + i / 3 % 3 * .4f), i % 7, 100000);

        var input = Input();
        var terminal = Surface(100, 32);
        var projectiles = Get<ProjectileSystem>(game, "projectiles");
        var juice = Get<Juice>(game, "juice");
        var effects = Get<CombatEffects>(game, "effects");
        for (int frame = 0; frame < 3600; frame++)
        {
            game.Tick(input, 1f / 60);
            if (frame % 60 == 0)
                game.Draw(terminal, false);
            Check(projectiles.Count <= settings.MaxProjectiles, "Projectile limit exceeded in dense combat");
            Check(juice.ParticleCount <= settings.MaxParticles, "Particle limit exceeded in dense combat");
            Check(effects.Count <= settings.MaxEffects, "Effect limit exceeded in dense combat");
        }
        Check(enemies.Any(e => e.Hp < 100000), "Dense simulation dealt no damage");
        Check(Get<int>(game, "kills") == 0 && Get<Scene>(game, "scene") == Scene.Game,
            "Stress fixture unexpectedly ended the run");
    }
}
