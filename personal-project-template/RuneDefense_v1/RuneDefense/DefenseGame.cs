using System.Numerics;
using System.Text.Json;

sealed class Balance
{
    public int Waves {get;set;}=15;
    public int CoreHp {get;set;}=100;
    public int PlayerHp {get;set;}=80;
    public float PlayerSpeed {get;set;}=6.5f;
    public int StartingGold {get;set;}=40;
    public int TowerCost {get;set;}=25;
    public int EnemyHp {get;set;}=22;
    public float EnemySpeed {get;set;}=1.9f;
    public int AttackDamage {get;set;}=18;
    public int MaxTowers { get; set; } = 12;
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
sealed class Enemy(Vector2 p,float hp,float speed,int kind)
{
    public Vector2 Pos=p;
    public float Hp=hp, MaxHp=hp, Speed=speed, Cooldown, Flash;
    public int Kind=kind;
    public float SlowTime;
}
sealed class Tower(Vector2 p,int type)
{
    public Vector2 Pos=p;
    public int Type=type, Level=1;
    public float Cooldown;
}
sealed class Particle(Vector2 p,Vector2 velocity,float life,int color,string glyph)
{
    public Vector2 Pos=p, Velocity=velocity;
    public float Life=life, MaxLife=life;
    public int Color=color;
    public string Glyph=glyph;
}
sealed class Juice
{
    const float Decay=2.4f;
    readonly Random random=new(7345);
    readonly List<Particle> particles=[];
    public float Trauma, Stop;
    public void Burst(Vector2 p,int color,int count=8)
    {
        for(int i=0;i<count;i++) particles.Add(new(p,new((float)(random.NextDouble()-.5)*8,(float)(random.NextDouble()-.5)*5),.25f+(float)random.NextDouble()*.45f,color,"*"));
    }
    public void Float(Vector2 p,string text,int color)=>particles.Add(new(p,new(0,-1.5f),.8f,color,text));
    public void Hit(float trauma,float stop=0) { Trauma=Math.Min(1,Trauma+trauma);Stop=Math.Max(Stop,stop); }
    public void Update(float dt,Camera c)
    {
        Trauma=Math.Max(0,Trauma-Decay*dt);Stop=Math.Max(0,Stop-dt);
        c.ShakeX=(int)Math.Round((random.NextDouble()*2-1)*4*Trauma*Trauma);
        c.ShakeY=(int)Math.Round((random.NextDouble()*2-1)*2*Trauma*Trauma);
        foreach(var p in particles){p.Pos+=p.Velocity*dt;p.Life-=dt;}particles.RemoveAll(p=>p.Life<=0);
    }
    public void Draw(Terminal t,Camera c)
    {
        foreach(var p in particles){var (x,y)=c.WorldToScreenFine(p.Pos);if(y>=3&&y<t.Height-4)t.Text(x,y,p.Glyph,p.Life<p.MaxLife*.35f?8:p.Color);}
    }
    public void Reset(){particles.Clear();Trauma=Stop=0;}
    public static float Approach(float a,float b,float step)=>a<b?Math.Min(b,a+step):Math.Max(b,a-step);
}
sealed class Progress
{
    public int Shards {get;set;}
    public int Power {get;set;}
    public int Vitality {get;set;}
    public int Best {get;set;}
    static string PathName=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"RuneDefense","progress.json");
    public static Progress Load(){try{return JsonSerializer.Deserialize<Progress>(File.ReadAllText(PathName))??new();}catch{return new();}}
    public void Save(){Directory.CreateDirectory(Path.GetDirectoryName(PathName)!);File.WriteAllText(PathName,JsonSerializer.Serialize(this,new JsonSerializerOptions{WriteIndented=true}));}
}
sealed class DefenseGame
{
    readonly Balance b=Balance.Load();
    readonly StageData stages=StageData.Load();
    readonly List<int> spawnPlan=[];
    readonly double[] stageTimes=new double[5];
    System.Diagnostics.Stopwatch runClock=new();
    double stageStart;
    StageSpec CurrentStage => stages.Stages[(wave-1)/3];
    readonly Progress progress=Progress.Load();
    readonly TileMap map=new(38,19);
    readonly Camera camera=new();
    readonly Juice juice=new();
    readonly Random rng=new();
    readonly List<Enemy> enemies=[];
    readonly List<Tower> towers=[];
    readonly Vector2 core=new(19.5f,9.5f);
    Vector2 player;
    Scene scene=Scene.Title;
    Phase phase;
    int wave,gold,kills,level,xp,spawnLeft,selected,damage,maxHp,earned;
    float hp,coreHp,attackCd,dashCd,invuln,spawnCd,prepare,elapsed,shownGold,resultTime,attackRange,towerBoost,attackDelay;
    bool paused,won;
    string message="";
    float messageTime;
    int[] choices=[];
    static readonly string[] upgrades=["Blade +7 damage","Vitality +25 max HP","Haste: attack faster","Reach +1.0 range","Repair core +35","Tower power +15%","Gold +60","Heal +50 HP"];
    public bool Quit {get;private set;}
    void Say(string s){message=s;messageTime=2.5f;}
    void Start()
    {
        enemies.Clear();towers.Clear();juice.Reset();player=core+new Vector2(0,2);wave=1;gold=b.StartingGold;kills=0;level=1;xp=0;
        maxHp=b.PlayerHp+progress.Vitality*10;hp=maxHp;coreHp=b.CoreHp;damage=b.AttackDamage+progress.Power*3;
        attackCd=dashCd=invuln=elapsed=shownGold=resultTime=0;attackRange=3.5f;attackDelay=.45f;towerBoost=1;selected=0;paused=false;won=false;scene=Scene.Game;Array.Clear(stageTimes);runClock.Restart();stageStart=0;Prepare();
    }
    void Prepare(){phase=Phase.Prepare;prepare=12;hp=Math.Min(maxHp,hp+12);Say("Build towers, then ENTER to start wave!");}
    void Fight()
    {
        phase=Phase.Fight;
        spawnPlan.Clear();
        int count=CurrentStage.BaseCount+(wave-1)%3*CurrentStage.CountStep;
        int[] special=wave switch { 1=>[], 2=>[4], 3=>[5], 4=>[6], _=>[4,5,6] };
        // Reserve at least one ordinary enemy and introduce counters progressively.
        foreach(int kind in special)
            for(int i=0;i<CurrentStage.SpecialEach;i++) spawnPlan.Add(kind);
        while(spawnPlan.Count<count) spawnPlan.Add(rng.Next(3));
        if(wave%5==0) spawnPlan.Add(3);
        for(int i=spawnPlan.Count-1;i>0;i--)
        {
            int j=rng.Next(i+1);
            (spawnPlan[i],spawnPlan[j])=(spawnPlan[j],spawnPlan[i]);
        }
        spawnLeft=spawnPlan.Count;
        spawnCd=0;
        Say(wave%5==0?"BOSS WAVE!": "ee/>>/HH: any | AR: arrow | BM: bomb | SP: slash");
    }
    void Reward(){phase=Phase.Reward;choices=Enumerable.Range(0,upgrades.Length).OrderBy(_=>rng.Next()).Take(3).ToArray();gold+=12+wave*2;level++;juice.Burst(core,14,25);}
    void Pick(int i)
    {
        switch(choices[i])
        {
            case 0:damage+=7;break;case 1:maxHp+=25;hp+=25;break;case 2:attackDelay=Math.Max(.12f,attackDelay*.8f);break;
            case 3:attackRange+=1;break;case 4:coreHp=Math.Min(b.CoreHp,coreHp+35);break;case 5:towerBoost*=1.15f;break;
            case 6:gold+=60;break;case 7:hp=Math.Min(maxHp,hp+50);break;
        }
        Say(upgrades[choices[i]]);if(wave%3==0)RecordStage();wave++;Prepare();
    }
    void End(bool success)
    {
        RecordStage();
        runClock.Stop();
        try { PlayLog.Append(runClock.Elapsed.TotalSeconds,stageTimes,wave,success); }
        catch (Exception) { Say("Play log save failed"); }
        won=success;earned=Math.Max(1,kills/8+(wave-1)*2+(success?20:0));progress.Shards+=earned;progress.Best=Math.Max(progress.Best,success?b.Waves:wave-1);
        try{progress.Save();}catch(Exception){Say("Save failed");}scene=Scene.Result;resultTime=0;juice.Hit(1,.3f);juice.Burst(core,success?14:9,40);
    }
    public void Tick(InputState input,float dt)
    {
        juice.Update(dt,camera);messageTime=Math.Max(0,messageTime-dt);elapsed+=dt;
        if(scene==Scene.Title){if(input.WasPressed(GameAction.Confirm))Start();if(input.WasPressed(GameAction.One))scene=Scene.Shop;if(input.WasPressed(GameAction.Cancel))Quit=true;return;}
        if(scene==Scene.Shop)
        {
            if(input.WasPressed(GameAction.Cancel))scene=Scene.Title;
            int choice=input.WasPressed(GameAction.One)?1:input.WasPressed(GameAction.Two)?2:0;
            if(choice>0){int cost=5+3*(choice==1?progress.Power:progress.Vitality);if(progress.Shards>=cost){progress.Shards-=cost;if(choice==1)progress.Power++;else progress.Vitality++;try{progress.Save();}catch{Say("Save failed");}}else Say("Not enough shards");}return;
        }
        if(scene==Scene.Result){resultTime+=dt;if(resultTime>.6f&&input.WasPressed(GameAction.Confirm))Start();if(input.WasPressed(GameAction.Cancel))scene=Scene.Title;return;}
        shownGold=Juice.Approach(shownGold,gold,100*dt);
        if(input.WasPressed(GameAction.Cancel)){scene=Scene.Title;return;}
        if(input.WasPressed(GameAction.Pause))paused=!paused;
        if(paused||juice.Stop>0)return;
        if(phase==Phase.Reward){if(input.WasPressed(GameAction.One))Pick(0);else if(input.WasPressed(GameAction.Two))Pick(1);else if(input.WasPressed(GameAction.Three))Pick(2);return;}
        attackCd=Math.Max(0,attackCd-dt);dashCd=Math.Max(0,dashCd-dt);invuln=Math.Max(0,invuln-dt);
        Vector2 move=input.MoveAxis();
        if(Physics.MoveAndCollide(map,ref player,move*b.PlayerSpeed*dt)&&move!=Vector2.Zero)juice.Hit(.08f);
        if(input.WasPressed(GameAction.Dash)&&dashCd<=0&&move!=Vector2.Zero){Physics.MoveAndCollide(map,ref player,move*3);dashCd=2;invuln=.3f;juice.Burst(player,11);juice.Hit(.15f);}
        if(input.WasPressed(GameAction.One))selected=0;if(input.WasPressed(GameAction.Two))selected=1;if(input.WasPressed(GameAction.Three))selected=2;
        if(input.WasPressed(GameAction.Build))Build();
        if(input.WasPressed(GameAction.Upgrade))Upgrade();
        if(input.WasPressed(GameAction.Sell))Sell();
        if(input.WasPressed(GameAction.Attack)&&attackCd<=0)
        {
            attackCd=attackDelay;juice.Burst(player,15);juice.Hit(.15f);
            foreach(var e in enemies.Where(e=>Vector2.Distance(e.Pos,player)<=attackRange)) { if(!Hurt(e,damage,DamageSource.Player))continue;Vector2 d=e.Pos-player;if(d.LengthSquared()>.001f)Physics.MoveAndCollide(map,ref e.Pos,Vector2.Normalize(d)*.6f); }
        }
        if(phase==Phase.Prepare){prepare-=dt;if(prepare<=0||input.WasPressed(GameAction.Confirm))Fight();return;}
        spawnCd-=dt;
        if(spawnLeft>0&&spawnCd<=0){Spawn();spawnLeft--;spawnCd=CurrentStage.SpawnInterval;}
        foreach(var t in towers)
        {
            t.Cooldown-=dt;if(t.Cooldown>0)continue;
            float range=t.Type==0?7:t.Type==1?5:6;
            var target=enemies.Where(e=>e.Hp>0&&(t.Type==2||CanDamage(e,(DamageSource)t.Type))&&Vector2.Distance(e.Pos,t.Pos)<=range).OrderBy(e=>Vector2.Distance(e.Pos,core)-(t.Type==2&&e.Kind==1?3:0)).FirstOrDefault();
            if(target==null)continue;
            t.Cooldown=t.Type==0?.55f:t.Type==1?1.15f:.85f;
            float power=(t.Type==0?13:t.Type==1?21:8)*(1+.32f*(t.Level-1))*towerBoost;
            if(t.Type==1){foreach(var e in enemies.Where(e=>Vector2.Distance(e.Pos,target.Pos)<2.3f))Hurt(e,power,DamageSource.Bomb);}
            else {Hurt(target,power,(DamageSource)t.Type);if(t.Type==2)target.SlowTime=1.5f;}
            juice.Burst(target.Pos,t.Type==0?14:t.Type==1?9:11,4);
        }
        foreach(var e in enemies)
        {
            if(e.Hp<=0)continue;e.Flash=Math.Max(0,e.Flash-dt);e.Cooldown-=dt;e.SlowTime=Math.Max(0,e.SlowTime-dt);
            Vector2 target=e.Kind==1&&Vector2.Distance(e.Pos,player)<6?player:core;
            Vector2 d=target-e.Pos;float dist=d.Length();
            if(dist>1.1f)Physics.MoveAndCollide(map,ref e.Pos,d/dist*e.Speed*(e.SlowTime>0?.55f:1f)*dt);
            else if(e.Cooldown<=0&&target==core){coreHp-=e.Kind==3?13:4+wave/4;e.Cooldown=1.1f;juice.Hit(.5f,.065f);juice.Burst(core,9);}
            if(invuln<=0&&new Aabb(player).Overlaps(new Aabb(e.Pos))){hp-=e.Kind==3?20:8;invuln=.8f;juice.Hit(.5f,.08f);juice.Burst(player,15);Vector2 push=player-e.Pos;if(push.LengthSquared()>.001f)Physics.MoveAndCollide(map,ref player,Vector2.Normalize(push));}
        }
        foreach(var e in enemies.Where(e=>e.Hp<=0)){int loot=e.Kind==3?35:e.Kind>=4?4:2;gold+=loot;kills++;xp+=e.Kind==3?20:3;juice.Burst(e.Pos,14);juice.Float(e.Pos,$"+{loot}",14);juice.Hit(.08f);}
        enemies.RemoveAll(e=>e.Hp<=0);
        if(hp<=0||coreHp<=0){End(false);return;}
        if(spawnLeft==0&&enemies.Count==0){if(wave>=b.Waves)End(true);else Reward();}
    }
    void RecordStage()
    {
        double now=runClock.Elapsed.TotalSeconds;
        stageTimes[(wave-1)/3]+=now-stageStart;
        stageStart=now;
    }
    static bool CanDamage(Enemy e,DamageSource source) => e.Kind switch
    {
        4 => source==DamageSource.Arrow,
        5 => source==DamageSource.Bomb,
        6 => source==DamageSource.Player,
        _ => true
    };
    bool Hurt(Enemy e,float amount,DamageSource source)
    {
        if(e.Hp<=0 || !CanDamage(e,source))return false;
        e.Hp-=amount;
        e.Flash=.1f;
        return true;
    }
    void Spawn()
    {
        int side=rng.Next(4);Vector2 p=side switch{0=>new(1.5f,rng.Next(2,17)+.5f),1=>new(36.5f,rng.Next(2,17)+.5f),2=>new(rng.Next(2,36)+.5f,1.5f),_=>new(rng.Next(2,36)+.5f,17.5f)};
        int kind=spawnPlan[spawnPlan.Count-spawnLeft];
        float health=(b.EnemyHp+wave*5)*CurrentStage.HpMultiplier*(kind==2?2:kind==3?8:kind>=4?.8f:1);
        float speed=(b.EnemySpeed+wave*.045f)*(kind==1?1.55f:kind==2?.65f:kind==3?.55f:kind==6?.8f:1);
        // Frost is a control tower: fast enemies are vulnerable to temporary slow.
        enemies.Add(new(p,health,speed,kind));
    }
    void Build()
    {
        Vector2 pos=new(MathF.Floor(player.X)+.5f,MathF.Floor(player.Y)+.5f);int cost=b.TowerCost+selected*5;
        if(towers.Count>=b.MaxTowers){Say("Tower limit reached");return;}
        if(gold<cost){Say("Not enough gold");return;}if(Vector2.Distance(pos,core)<1.5f||towers.Any(t=>Vector2.Distance(t.Pos,pos)<1)||enemies.Any(e=>Vector2.Distance(e.Pos,pos)<1)){Say("Tile occupied");return;}
        gold-=cost;towers.Add(new(pos,selected));juice.Burst(pos,11);juice.Hit(.15f);Say("Tower built");
    }
    void Sell()
    {
        var tower=towers.OrderBy(t=>Vector2.Distance(t.Pos,player)).FirstOrDefault();
        if(tower==null||Vector2.Distance(tower.Pos,player)>2){Say("Move near a tower");return;}
        int refund=(b.TowerCost+tower.Type*5+30*(tower.Level-1)*tower.Level/2)/2;
        towers.Remove(tower);
        gold+=refund;
        juice.Burst(tower.Pos,14);
        Say($"Sold tower +{refund} gold");
    }
    void Upgrade()
    {
        var t=towers.OrderBy(t=>Vector2.Distance(t.Pos,player)).FirstOrDefault();if(t==null||Vector2.Distance(t.Pos,player)>2){Say("Move near a tower");return;}
        if(t.Level>=5){Say("Max level");return;}int cost=30*t.Level;if(gold<cost){Say("Need more gold");return;}gold-=cost;t.Level++;juice.Burst(t.Pos,14);Say($"Tower level {t.Level}");
    }
    void Center(Terminal t,int y,string s,int fg=7)=>t.Text(Math.Max(0,(t.Width-TextWidth.Of(s))/2),y,s,fg);
    public void Draw(Terminal t,bool resized)
    {
        t.Clear();
        if(scene==Scene.Title||scene==Scene.Shop)
        {
            Center(t,4,"R U N E   D E F E N S E",14);Center(t,6,"ROGUELIKE / DEFENSE / RPG",11);
            if(scene==Scene.Title){Center(t,10,"[ENTER] New expedition",15);Center(t,12,"[1] Permanent upgrades",14);Center(t,14,"[ESC] Quit");Center(t,18,$"Soul shards: {progress.Shards}   Best wave: {progress.Best}/{b.Waves}",11);}
            else{Center(t,9,$"Soul shards: {progress.Shards}",14);Center(t,12,$"[1] Power Lv.{progress.Power}  +3 damage   Cost {5+3*progress.Power}");Center(t,14,$"[2] Vitality Lv.{progress.Vitality}  +10 HP   Cost {5+3*progress.Vitality}");Center(t,17,"[ESC] Back");if(messageTime>0)Center(t,20,message,11);}return;
        }
        camera.SnapTo(map,t);
        for(int y=0;y<map.Height;y++)for(int x=0;x<map.Width;x++)camera.DrawTile(t,new(x,y),"  ",7,map.Wall(x,y)?8:(x+y)%2==0?0:0);
        camera.DrawTile(t,core,"[]",14,4);
        foreach(var tower in towers){camera.DrawTile(t,tower.Pos,tower.Type==0?"T>":tower.Type==1?"O*":"F*",tower.Type==0?14:tower.Type==1?9:11);}
        foreach(var e in enemies)camera.DrawTile(t,e.Pos,e.Kind switch{0=>"ee",1=>">>",2=>"HH",3=>"BB",4=>"AR",5=>"BM",_=>"SP"},e.Flash>0?15:e.Kind==3?13:e.Kind==4?14:e.Kind==5?12:e.Kind==6?11:e.Kind==2?12:9);
        if(invuln<=0||(int)(elapsed*15)%2==0)camera.DrawTile(t,player,"@@",15,2);
        juice.Draw(t,camera);
        t.Text(1,0,$"RUNE DEFENSE   WAVE {wave}/{b.Waves}   LV {level}   XP {xp}   GOLD {(int)shownGold}   KILLS {kills}",14);
        t.Text(1,1,$"HP {Math.Max(0,(int)hp)}/{maxHp}  CORE {Math.Max(0,(int)coreHp)}/{b.CoreHp}  ATK {damage}  DASH {dashCd:0.0}s",hp<maxHp*.25f&&(int)(elapsed*4)%2==0?9:15);
        t.Text(1,2,phase==Phase.Prepare?$"PREPARE {prepare:0}s  | ENTER: start":phase==Phase.Fight?$"FIGHT | remaining {spawnLeft+enemies.Count}":"WAVE CLEARED",11);
        t.Text(1,t.Height-4,$"[1] Arrow {b.TowerCost}  [2] Bomb {b.TowerCost+5}  [3] Frost {b.TowerCost+10}  SEL {selected+1}  T {towers.Count}/{b.MaxTowers}",14);
        t.Text(1,t.Height-3,"WASD move | SPACE slash | SHIFT dash | E build | R upgrade | X sell | P pause",7);
        t.Text(1,t.Height-2,messageTime>0?message:"AR arrow only | BM bomb only | SP slash only | >> frost slow",11);
        if(phase==Phase.Reward&&scene==Scene.Game)Overlay(t,"CHOOSE A RUNE",choices.Select((v,i)=>$"[{i+1}] {upgrades[v]}").ToArray());
        if(paused&&scene==Scene.Game)Overlay(t,"PAUSED",["P: resume"]);
        if(scene==Scene.Result)Overlay(t,won?"VICTORY":"DEFEAT",[$"Wave {wave} | Kills {kills} | Shards +{earned}",$"Time {TimeSpan.FromSeconds(runClock.Elapsed.TotalSeconds):mm\\:ss}",resultTime>.6f?"ENTER: retry | ESC: title":"..."]);
    }
    void Overlay(Terminal t,string title,string[] lines)
    {
        int y=t.Height/2-3;for(int j=0;j<lines.Length+4;j++)t.Text((t.Width-58)/2,y+j,new string(' ',58),15,4);
        Center(t,y+1,title,14); // overlay text uses default background for legibility
        for(int i=0;i<lines.Length;i++)Center(t,y+2+i,lines[i],15);
    }
}
