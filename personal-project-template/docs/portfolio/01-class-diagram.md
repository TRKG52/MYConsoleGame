# 01 · 클래스 설계와 책임 분리

제작자: 성은호 · Rune Defense V3 · C# 13 / .NET 9.0 / Windows Console

현재 저장소의 C#·JSON을 기준으로 작성했다. 정적 검토, 분리 빌드, 비대화형 로직 검사와 기존 녹화 관찰의 범위는 [검증 보고서](../../docs/verification-report.md)에 구분했다.

## 설계 목적

플레이어가 직접 공격하면서 타워를 배치하는 전투를 구현했다. 게임 진행과 전투 규칙은 `DefenseGame`, 입력·출력·좌표·충돌 계산은 엔진 클래스에 둔다. `Enemy`와 `Tower`는 개별 상태를 가진 객체이며 행동 규칙의 대부분은 `DefenseGame`에서 처리한다. 공통 부모를 가진 엔티티 행동 시스템으로 설명하지 않는다.

![주요 클래스 관계](../../docs/images/class-diagram.png)

그림은 대표 관계만 보이는 구성도다. 실선 화살표는 보유·포함 관계를 나타내며 엄밀한 UML 합성 마름모 표기는 아니다. 아래 표가 전체 타입과 책임의 기준이다.

## 타입과 대표 멤버

|타입|종류|대표 상태·필드·속성|대표 메서드 / 책임|
|---|---|---|---|
|DefenseGame|sealed class|enemies, towers, spawnPlan, stageTimes, runClock, player, scene, phase, CurrentStage|Start, Prepare, Fight, Reward, Pick, End, Tick, RecordStage, CanDamage, Hurt, Spawn, UpdateBoss, DrawBoss, Build, Sell, Upgrade, Center, Draw, Overlay, Say|
|Enemy|sealed class|Pos, Hp, MaxHp, Speed, Cooldown, Flash, Kind, SlowTime, Boss|주 생성자 / 적 상태 보관|
|Tower|sealed class|Pos, Type, Level, Cooldown|주 생성자 / 설치한 타워 상태|
|Particle|sealed class|Pos, Velocity, Life, MaxLife, Color, Glyph|주 생성자 / 연출 입자 상태|
|Balance|sealed class|Waves, CoreHp, PlayerHp, PlayerSpeed, StartingGold, TowerCost, EnemyHp, EnemySpeed, AttackDamage, MaxTowers, PrepareSeconds, TowerPower, TowerLevelStep, CoreHit, ContactHit|Load / 공통 밸런스 읽기|
|Progress|sealed class|Shards, Power, Vitality, Best, Fortification, Engineering, PathName|Load, Save / 영구 성장 저장|
|BossBrain|sealed class|Timer, Charging, CoreAttack, Target, InterruptDamage, Name, InterruptThreshold, Radius, Damage|Begin, Cancel / 공격 예고와 재정비 상태|
|StageSpec|sealed class|Stage, TargetSeconds, BaseCount, CountStep, SpawnInterval, HpMultiplier, SpecialEach, BossHpMultiplier|구간 설정 속성|
|StageData|sealed class|TargetMinutes, StageSpec[] Stages|Load / 구간 데이터 검증|
|PlayLog|static class|상태 필드 없음|Append / 결과와 구간 시간을 CSV에 추가|
|InputState|sealed class|bindings, keys, down, pressed, released, held, handle|Bind, Update, IsDown, WasPressed, WasReleased, HeldTime, Repeat, MoveAxis|
|Terminal|sealed class, IDisposable|current, previous, Width, Height, 입출력 핸들·기존 콘솔 상태|Resize, Clear, Put, Text, Present, Dispose, Send|
|Cell|readonly record struct|Ch, Fg, Bg|셀의 문자·전경색·배경색 값 비교|
|TileMap|sealed class|width, height, Width, Height|Wall / 외곽과 맵 밖을 벽으로 판단|
|Physics|static class|상태 필드 없음|MoveAndCollide, Free / 분할 이동과 네 모서리 검사|
|Aabb|readonly record struct|Position, Half|Overlaps / 일반 적과 플레이어의 접촉 판정|
|Camera|sealed class|ox, oy, ShakeX, ShakeY|SnapTo, WorldToScreen, WorldToScreenFine, DrawTile|
|Juice|sealed class|Decay, random, particles, Trauma, Stop|Burst, Float, Hit, Update, Draw, Reset, Approach|
|Native|static class|중첩 InputRecord 구조체(Type, Down, Key)|Win32 콘솔·키 상태·타이머 API 선언|
|TextWidth|static class|상태 필드 없음|Of / 한글 완성형 음절을 2칸으로 계산|
|Scene|enum|Title, Shop, Game, Result|장면 구분|
|Phase|enum|Prepare, Fight, Reward|게임 중 진행 단계|
|DamageSource|enum|Arrow, Bomb, Frost, Player|피해 상성 구분|
|GameAction|enum|Left, Right, Up, Down, Confirm, Cancel, Attack, Build, Upgrade, Sell, Dash, Pause, One, Two, Three, Four, Skill|키 입력과 행동 이름 분리|

## 관계와 선정 이유

- `DefenseGame`은 Enemy/Tower 목록, Balance/Progress/StageData, TileMap/Camera/Juice를 보유한다. 입력과 출력은 `Tick(InputState, dt)`, `Draw(Terminal, resized)`의 매개변수로 받는다.
- 보스인 Enemy에만 `BossBrain`을 연결한다. 보스 공격 상태를 일반 적 상태와 구분한다.
- `StageData`는 5개 `StageSpec` 배열을 보유한다. `PlayLog` 호출로 결과 저장을 전투 처리에서 분리한다.
- `Terminal`은 두 `Cell[]`을 보유하며 `IDisposable`을 구현한다. `Program.cs`의 `using`으로 콘솔 상태 복구를 관리한다.
- `Juice`는 `List<Particle>`을 보유한다. `Physics`는 `TileMap.Wall()`을 사용한다. `Camera`는 `Terminal`로 출력하며 `TileMap` 크기로 중앙 정렬한다.
- 입력 집계는 `InputState`, Windows API는 `Native`에 모았다. `TextWidth.Of()`는 한글 폭 계산을 제공하지만, `Terminal.Text()` 자체가 모든 유니코드 폭을 처리하는 렌더러는 아니다. 실제 게임 UI는 ASCII 중심이다.

## 주요 선언 근거

- [DefenseGame.cs:92](../../RuneDefense_v1/RuneDefense/DefenseGame.cs#L92)
- [Engine.cs:23](../../RuneDefense_v1/RuneDefense/Engine.cs#L23)
- [Engine.cs:68](../../RuneDefense_v1/RuneDefense/Engine.cs#L68)
- [BossBrain.cs:4](../../RuneDefense_v1/RuneDefense/BossBrain.cs#L4)
- [StageData.cs:16](../../RuneDefense_v1/RuneDefense/StageData.cs#L16)

## 영구 성장의 책임 경계

`Progress`는 Shards, Power, Vitality, Best, Fortification, Engineering을 보관하고 `Load()`와 `Save()`로 직렬화한다. `DefenseGame.Start()`가 이 값을 이번 도전의 능력치로 변환하고, `Tick()`의 상점 분기가 구매를 처리한다. `End()`는 실패에도 재화를 지급하고 저장한다. `Best`는 최고 완료 웨이브이며 최고 클리어 시간이 아니다. 시간 기록은 별도의 `PlayLog.Append()`가 담당한다. 이 분리로 도전마다 초기화되는 전투 상태와 반복 도전에서 유지되는 성장 상태를 구분했다.
