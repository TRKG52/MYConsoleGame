# Rune Defense V3 — 게임 설계 포트폴리오

성은호 · 로그라이크 디펜스 RPG · C# 13 / .NET 9.0 / Windows Console

타워를 설치하고 적을 직접 처치하며 랜덤 룬으로 성장해 중앙 룬을 15웨이브 동안 방어한다. 마지막 웨이브에서 적을 모두 처치하고 플레이어·룬이 살아 있으면 승리한다. 둘 중 하나의 체력이 0 이하가 되면 패배한다.

|조작|동작|
|---|---|
|WASD / 방향키|이동|
|SPACE / Q|범위 공격 / 룬 폭발|
|SHIFT|이동 방향 대시|
|1 / 2 / 3|타워 종류 또는 룬 선택|
|E / R / X|타워 설치 / 강화 / 판매|
|Enter / P / ESC|시작·준비 종료·재시작 / 일시정지 / 타이틀 복귀|
|상점 1 / 2 / 3 / 4|공격력 / 체력 / 룬 내구도 / 타워 피해 영구 강화|

초기 JSON은 골드 65, 플레이어 HP 80, 룬 HP 115, 공격력 23이다. 강화에 따라 달라진다. AR은 화살, BM은 폭탄, SP는 Player 계열 피해만 받는다. Q도 Player 피해이므로 SP에 적용된다. 타워 설치 비용은 25/30/35이며 최대 10개다. 가까운 2타일 내 타워를 최대 5레벨까지 강화하고, 판매 시 설치·강화 투자액의 절반을 정수 나눗셈으로 돌려받는다.

Q는 공격력 2.2배, 범위 5.5, 쿨타임 12초이며 일반 적에 1.5초 감속을 건다. 피해 면역 적도 감속은 적용될 수 있다. 영구 강화는 레벨당 공격력 +4, 체력 +12, 룬 HP +15, 타워 피해 기본 배율 +0.07이다. 각 최대 레벨은 10, 비용은 5+3×현재 레벨이다.

영구 진행은 progress.json에 저장하고 결과는 playlog-v3.csv에 남긴다. 별도 장비 인벤토리는 없으며 XP는 누적 표시, 레벨은 중간 웨이브 보상에서 증가한다.



## 반복 도전을 위한 영구 성장

학원 요구 5~10분, 초기 기준 8분이며 강제 종료 시간은 아니다. 패배 재화로 네 능력치를 올려 생존 구간을 넓히고, 성장·숙련 후 같은 지점까지의 시간을 줄일 수 있도록 설계했다. 클리어 후 자발적 기록 단축을 목표로 삼을 수 있지만 전용 타임어택 모드는 없다. 최신 결과와 시간 정의는 [플레이 타임 설계](2-playtime-data.md)에 정리했다.

# 01 · 클래스 설계와 책임 분리

제작자: 성은호 · Rune Defense V3 · C# 13 / .NET 9.0 / Windows Console

현재 저장소의 C#·JSON을 기준으로 작성했다. 정적 검토, 분리 빌드, 비대화형 로직 검사와 기존 녹화 관찰의 범위는 [검증 보고서](verification-report.md)에 구분했다.

## 설계 목적

플레이어가 직접 공격하면서 타워를 배치하는 전투를 구현했다. 게임 진행과 전투 규칙은 `DefenseGame`, 입력·출력·좌표·충돌 계산은 엔진 클래스에 둔다. `Enemy`와 `Tower`는 개별 상태를 가진 객체이며 행동 규칙의 대부분은 `DefenseGame`에서 처리한다. 공통 부모를 가진 엔티티 행동 시스템으로 설명하지 않는다.

![주요 클래스 관계](images/class-diagram.png)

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

- [DefenseGame.cs:92](../RuneDefense_v1/RuneDefense/DefenseGame.cs#L92)
- [Engine.cs:23](../RuneDefense_v1/RuneDefense/Engine.cs#L23)
- [Engine.cs:68](../RuneDefense_v1/RuneDefense/Engine.cs#L68)
- [BossBrain.cs:4](../RuneDefense_v1/RuneDefense/BossBrain.cs#L4)
- [StageData.cs:16](../RuneDefense_v1/RuneDefense/StageData.cs#L16)

## 영구 성장의 책임 경계

`Progress`는 Shards, Power, Vitality, Best, Fortification, Engineering을 보관하고 `Load()`와 `Save()`로 직렬화한다. `DefenseGame.Start()`가 이 값을 이번 도전의 능력치로 변환하고, `Tick()`의 상점 분기가 구매를 처리한다. `End()`는 실패에도 재화를 지급하고 저장한다. `Best`는 최고 완료 웨이브이며 최고 클리어 시간이 아니다. 시간 기록은 별도의 `PlayLog.Append()`가 담당한다. 이 분리로 도전마다 초기화되는 전투 상태와 반복 도전에서 유지되는 성장 상태를 구분했다.


---

# 02 · 자료구조 선정과 비용

제작자: 성은호 · Rune Defense V3 · C# 13 / .NET 9.0 / Windows Console

현재 저장소의 C#·JSON을 기준으로 작성했다. 정적 검토, 분리 빌드, 비대화형 로직 검사와 기존 녹화 관찰의 범위는 [검증 보고서](verification-report.md)에 구분했다.

## 전투 객체: List<T>

웨이브마다 적이 생성되고 제거되므로 `List<Enemy>`를 사용했다. 타워와 파티클도 개수가 달라지는 목록이다. 객체 참조를 연속된 목록에 두어 전체 갱신과 조건 검색을 단순하게 구성했다.

![적 목록의 추가와 제거](images/ds-1.png)

그림의 HP 22/0/30/40은 목록 변화를 설명하는 예시이며 실제 특정 웨이브의 측정값이 아니다.

```csharp
readonly List<Enemy> enemies=[];
readonly List<Tower> towers=[];
enemies.Add(enemy);
enemies.RemoveAll(e=>e.Hp<=0);
```

인덱스 접근 O(1), 끝 추가는 분할상환 O(1), 재할당 시 O(n), 전체 순회·RemoveAll·중간 Remove는 O(n)이다. 모든 List 연산이 O(1)인 것은 아니다. 적 목표 검색과 타워 타깃 선택에는 별도 순회 비용이 있으므로 게임의 전체 Tick을 단순히 O(n)이라고 하지 않는다.

## 화면: Cell[] 두 개

`Cell`은 문자·전경색·배경색을 가진 읽기 전용 레코드 구조체다. `Terminal`은 현재 화면과 이전 화면을 각각 1차원 배열에 저장한다.

```csharp
Cell[] current=[], previous=[];
current[y*Width+x]=new(c,fg,bg);
```

![화면 버퍼 비교](images/ds-2.png)

`Present()`는 행의 `Span`을 `SequenceEqual`로 비교한다. 같은 행은 출력하지 않고 다른 행은 ANSI 커서·색 명령과 함께 문자열에 넣는다. 마지막에 UTF-8로 한 번 Write/Flush하고 현재 배열을 이전 배열에 복사한다. 배열 참조를 서로 교환하는 구현은 아니다.

셀 접근 O(1), 전체 Clear/비교/복사의 최악 시간 O(W×H), 두 배열의 공간 O(W×H)이다. 출력되는 행 수를 줄이는 구조이며 FPS 개선률을 측정한 결과는 아니다.

## 실제 사용 자료구조 전체 요약

|자료구조|선언 위치|용도·연산|비용의 범위|
|---|---|---|---|
|List<Enemy>, List<Tower>|DefenseGame|전투 객체 추가·검색·삭제|추가 분할상환 O(1), 순회·삭제 O(n)|
|List<int> spawnPlan|DefenseGame|적 종류 계획·셔플·보스 앞 삽입|셔플 O(n), 앞 삽입 O(n)|
|List<Particle>|Juice|위치·수명 갱신, 만료 제거|파티클 p개에 O(p)|
|Cell[] current/previous|Terminal|화면 셀과 행 비교|O(W×H) 시간·공간|
|StageSpec[] Stages|StageData|구간 인덱스 조회|조회 O(1), 현재 길이 5|
|double[] stageTimes|DefenseGame|5구간 실제 시간 누적|인덱스 접근 O(1)|
|int[] choices, string[] upgrades|DefenseGame|룬 후보와 8개 효과 이름|인덱스 접근 O(1)|
|Dictionary<GameAction,int[]> bindings|InputState|행동별 키 배열|키 조회 평균 O(1), 전체 입력 갱신은 모든 바인딩 검사|
|Dictionary<GameAction,float> held|InputState|누른 시간 기록|조회·갱신 평균 O(1)|
|HashSet<int> keys|InputState|눌린 키 집합|포함·추가·삭제 평균 O(1)|
|HashSet<GameAction> down/pressed/released|InputState|현재·누름·뗌 행동 집합|포함·추가·삭제 평균 O(1)|
|Native.InputRecord[64]|InputState.Update|콘솔 이벤트를 묶음으로 읽기|읽은 이벤트 수에 비례|

Dictionary/HashSet의 평균 비용을 최악 O(1)로 일반화하지 않는다. Queue, Stack, 2차원 화면 배열은 현재 구현에 없다.

## 코드 근거

- [DefenseGame.cs:106](../RuneDefense_v1/RuneDefense/DefenseGame.cs#L106)
- [Engine.cs:74](../RuneDefense_v1/RuneDefense/Engine.cs#L74)
- [Engine.cs:25](../RuneDefense_v1/RuneDefense/Engine.cs#L25)
- [Engine.cs:93](../RuneDefense_v1/RuneDefense/Engine.cs#L93)

## 한 판 상태와 영구 상태

`List<Enemy>`·`List<Tower>`와 `double[5] stageTimes`는 `Start()`에서 비우거나 초기화한다. 반면 `Progress` 객체의 네 강화 레벨과 재화는 다음 판에도 이어진다. 고정된 성장 항목은 이름 있는 int 속성으로 표현해 JSON 키와 대응시켰다. 별도 인벤토리나 시간 순위 자료구조는 없다. `stageTimes`는 3웨이브 묶음의 경과 시간이며 매 웨이브 진입 시각을 저장하는 배열이 아니다.


---

# 03 · 이동·충돌·보스 알고리즘

제작자: 성은호 · Rune Defense V3 · C# 13 / .NET 9.0 / Windows Console

현재 저장소의 C#·JSON을 기준으로 작성했다. 정적 검토, 분리 빌드, 비대화형 로직 검사와 기존 녹화 관찰의 범위는 [검증 보고서](verification-report.md)에 구분했다.

## 거리 기반 일반 적 추적

일반 적은 중앙 룬을 목표로 이동한다. Kind 1(고속)과 Kind 6(SP)은 플레이어가 6타일 미만일 때 플레이어를 선택한다. 방향 벡터를 거리로 나누어 단위 방향을 얻고, 속도와 dt를 곱한다. 거리 1.1보다 클 때만 나누므로 이 분기의 영벡터 나눗셈을 피한다.

```csharp
Vector2 target=(e.Kind==1||e.Kind==6)&&Vector2.Distance(e.Pos,player)<6?player:core;
Vector2 d=target-e.Pos;float dist=d.Length();
if(dist>1.1f)Physics.MoveAndCollide(map,ref e.Pos,d/dist*e.Speed*(e.SlowTime>0?.55f:1f)*dt);
```

룬이 목표이고 거리 1.1 이내이며 쿨타임이 끝나면 룬을 공격한다. 감속 중 일반 적 속도 배율은 0.55다. A*나 장애물 우회 경로 탐색은 사용하지 않는다. 방향 계산은 적당 O(1), 분할 이동까지 포함한 n마리 추적은 O(n×s)이며 분할 횟수 s가 상수인 범위에서는 O(n)이다. 이는 추적 부분의 비용이며 전체 Tick의 비용이 아니다.

![추적 흐름](images/algo-1.png)

## 고정 시간 간격과 좌표

`Program.cs`는 `const float dt = 1f / 60`을 `Tick`에 전달한다. Stopwatch로 다음 틱 시각을 기다리며 5틱 이상 지연되면 기준 시각을 재설정한다. 지연된 모든 틱을 누적 실행하는 보정 방식은 아니다. 60Hz는 로직 스케줄링 목표이며 실제 FPS 측정값이 아니다. 포트폴리오 영상의 30fps와도 구분한다.

월드 위치는 `Vector2`로 계산한다. `Camera.WorldToScreen()`은 X를 정수 타일로 바꾼 뒤 2배하여 콘솔 가로 두 칸에 대응시키고 중앙 정렬 오프셋과 흔들림을 더한다. `WorldToScreenFine()`은 X를 2배한 뒤 정수화하여 파티클에 반 타일 정밀도를 제공한다. 고정 전투장(38×19)이므로 추적 카메라 보간은 없다.

## 이동 분할과 축 분리

```csharp
int steps=Math.Max(1,(int)Math.Ceiling(delta.Length()/.45f));
delta/=steps;
for(int i=0;i<steps;i++)
{
    Vector2 target=p+new Vector2(delta.X,0);
    if(Free(map,target))p=target;else hit=true;
    target=p+new Vector2(0,delta.Y);
    if(Free(map,target))p=target;else hit=true;
}
```

작은 이동마다 X 후보를 먼저 검사한 뒤 갱신된 위치에서 Y 후보를 검사한다. `Free()`는 중심에서 ±0.401 떨어진 네 모서리의 타일이 벽인지 확인한다. 막힌 축의 후보만 취소하므로 다른 축은 이동할 수 있다. 벽 경계로 정확히 스냅하거나 완전한 연속 충돌 검사를 수행하는 방식은 아니다. 시간 O(s), 추가 공간 O(1)이다.

![축 분리 흐름](images/algo-2.png)

분리된 검사 프로그램으로 자유 이동, 큰 왼쪽 이동, X가 막힌 대각선 이동, 영벡터 이동을 확인했다. 실제 키 입력을 통한 벽 대시 녹화와 모든 모서리 조건의 검증은 별도다.

## 보스 공격 상태

`BossBrain`은 enum 기반 전용 상태 타입 대신 `Charging`, `CoreAttack`, `Timer`, `Target`, `InterruptDamage`로 상태를 표현한다. `DefenseGame.UpdateBoss()`가 상태를 갱신하고 `Hurt()`가 플레이어 누적 피해로 중단한다.

|단계|조건과 처리|
|---|---|
|접근·재정비|초기 Timer 2초. 룬까지 거리 2.2보다 크면 정규화 이동 후 Vector2.Clamp로 위치 제한|
|공성 예고|Timer가 끝나고 룬까지 거리 ≤4.5이면 룬을 목표로 2.2초 예고|
|광역 예고|공성 조건이 아니고 플레이어 거리 ≤8이면 당시 플레이어 위치를 저장하고 1.1초 예고|
|공격|예고 종료 시 공성은 룬에 피해, 광역은 저장된 목표 반경과 플레이어 무적 여부를 검사|
|중단|예고 중 Player 계열 누적 피해가 5/10/15W 기준 45/75/110에 도달하면 Cancel|
|재정비 복귀|Cancel은 Charging=false, 누적 피해=0, Timer=3초(15W는 2.1초)로 설정|

![보스 상태 흐름](images/algo-3.png)

공성과 광역 예고 모두 SPACE와 Q의 Player 피해로 중단할 수 있다. 일반 타워 피해는 보스에게 0.65배 적용된다. 보스는 일반 적 루프에서 별도 분기 후 continue하므로 일반 적의 `Aabb` 몸체 접촉 피해 처리를 받지 않는다. 2×2 타일 표시는 시각 표현이며 몸체 충돌 영역 확대의 근거로 사용하지 않는다.

보스 한 마리의 상태 판단은 O(1)이다. 전체 공격 대상 검색 비용은 별도이며 이 수치에 포함하지 않는다. 녹화 05:57 부근 광역 예고, 06:00 부근 피격, 06:02 부근 중단 메시지를 확인했다.

## 코드 근거

- [DefenseGame.cs:248](../RuneDefense_v1/RuneDefense/DefenseGame.cs#L248)
- [Engine.cs:124](../RuneDefense_v1/RuneDefense/Engine.cs#L124)
- [DefenseGame.cs:307](../RuneDefense_v1/RuneDefense/DefenseGame.cs#L307)
- [BossBrain.cs:16](../RuneDefense_v1/RuneDefense/BossBrain.cs#L16)
- [Program.cs:9](../RuneDefense_v1/RuneDefense/Program.cs#L9)

## 영구 강화와 전투 효율 계산

`Start()`의 시작 공격력은 `b.AttackDamage + progress.Power * 4`, 타워 성장 배율은 `1 + progress.Engineering * .07f`다. 현재 JSON 기준 무강화 공격력 23은 Power 10에서 63이 된다. 이는 코드 계산값이며 처치 시간의 실측 개선률이 아니다.

타워 피해는 `(종류별 13/21/8) × (1 + b.TowerLevelStep × (Level−1)) × towerBoost × b.TowerPower`다. 현재 JSON은 TowerLevelStep=0.25, TowerPower=0.82이며 Engineer 10의 시작 towerBoost는 1.70이다. 전투 중 룬 선택은 이 배율에 추가로 1.15를 곱할 수 있다. 보스에는 타워 피해 0.65배가 적용된다. 높은 피해는 처치 효율을 높이는 방향이지만 실제 시간은 생성 간격·상성·보스 대응·조작에 함께 영향을 받는다. 초기 생존 시간의 증가와 성장 후 같은 지점까지의 시간 단축을 구분한다.


## AI 사용 기록 — 기존 기록 보존

| 단계 | AI에게 맡긴 일 | 직접 확인 · 고친 것 |
| --- | --- | --- |
| 기획 | 로그라이크 디펜스 RPG 규칙 및 성장 시스템 설계 | 장르와 콘솔 엔진 계약서를 제작자가 제공함 |
| 구현 | C# 프로젝트, 엔진, 전투, 밸런스 JSON 생성 | 기존 버전 플레이 6:45, 8:56 실측 보고. v3는 미검증 |
| 설계 문서 | 실제 소스 기반 클래스 설명, 자료구조, 알고리즘 및 그림 작성 | AI가 코드와 문서를 대조함. 제작자는 제출 전 실제 실행과 저장소 주소 확인 필요 |

위 표는 당시 작업 기록이다. 이번 소스 대조·분리 빌드·녹화 관찰 결과는 verification-report.md에 별도 기록했다.
