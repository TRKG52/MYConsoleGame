# Rune Defense — 개인 프로젝트 설계 문서

| 항목 | 내용 |
| --- | --- |
| 게임 제목 | Rune Defense |
| 제작자 | 성은호 |
| 장르 | 로그라이크 디펜스 RPG |
| 개발 환경 | Visual Studio 2026 · .NET 9.0 · C# 13 콘솔 앱 (Windows) |
| 저장소 주소 | https://github.com/TRKG52 (프로젝트 저장소 주소 미확인) |
| 작성 날짜 | 2026-12-14 |

> **한 줄 소개:** 타워를 설치하고 몬스터를 직접 처치하며 랜덤 강화로 성장하여 중앙 룬을 15웨이브 동안 방어하는 게임이다.

### 조작법

| 키 | 하는 일 |
| --- | --- |
| WASD / 방향키 | 이동 |
| SPACE | 주변 적 범위 공격 |
| SHIFT | 이동 방향으로 대시 |
| 1 / 2 / 3 | 타워 종류 선택 또는 웨이브 보상 선택 |
| E | 현재 위치에 타워 설치 |
| R | 가까운 타워 강화 |
| Enter | 게임 시작, 준비 단계 종료, 결과 화면에서 재시작 |
| P | 일시 정지 / 재개 |
| ESC | 타이틀 복귀 또는 타이틀에서 종료 |

---

## 1. 게임 화면

### 1-1. 화면

![게임 화면](images/game-screen.png)

*그림 1. 웨이브 전투 화면 구성 예시 · 소스코드의 글리프와 HUD를 바탕으로 재구성한 이미지이며 직접 실행 캡처는 아님. 제출 전 실제 캡처로 교체 예정.*

### 1-2. 화면 요소

| 화면 요소 (글자 · 색) | 하는 일 | 바뀌는 값 (상태) | 맡는 클래스 |
| --- | --- | --- | --- |
| `@@` 흰색 / 초록 배경 | 플레이어 이동 및 공격 | player, hp, maxHp, attackCd, dashCd | DefenseGame |
| `[]` 노란색 / 파란 배경 | 방어해야 할 중앙 룬 | coreHp | DefenseGame |
| `ee`, `>>`, `HH`, `BB` 빨강·자홍 계열 | 일반·고속·탱커·보스 몬스터 | Pos, Hp, Speed, Kind, Cooldown | Enemy |
| `T>` 노란색 | 화살 타워의 단일 공격 | Pos, Type, Level, Cooldown | Tower |
| `O*` 밝은 빨강 | 폭탄 타워의 범위 공격 | Pos, Type, Level, Cooldown | Tower |
| `F*` 청록색 | 냉기 타워의 공격 및 감속 | Pos, Type, Level, Cooldown | Tower |
| 회색 배경의 외곽 벽 | 전투장 경계 | Width, Height | TileMap |
| WAVE / LV / XP / GOLD / KILLS | 웨이브 및 성장 정보 표시 | wave, level, xp, gold, shownGold, kills | DefenseGame |
| HP / CORE / ATK / DASH | 체력, 공격력 및 대시 재사용 시간 | hp, coreHp, damage, dashCd | DefenseGame |
| PREPARE / FIGHT / WAVE CLEARED | 현재 진행 단계와 남은 시간·적 표시 | phase, prepare, spawnLeft | DefenseGame |
| CHOOSE A RUNE | 무작위 보상 세 개 표시 | choices | DefenseGame |
| 파티클 및 획득 골드 텍스트 | 공격·피격·처치 피드백 | Pos, Life, Glyph, Trauma, Stop | Particle, Juice |
| Soul shards / Best wave | 영구 성장 재화 및 최고 기록 | Shards, Best, Power, Vitality | Progress |

### 1-3. 게임 규칙

- **이기는 조건:** 마지막 15웨이브에서 모든 몬스터를 처치하고 플레이어와 룬이 생존하면 승리한다.
- **지는 조건:** 플레이어 체력 또는 중앙 룬 체력이 0 이하가 되면 패배한다.
- 게임 시작 시 기본 골드 40, 플레이어 체력 80, 룬 체력 100을 부여한다. 영구 강화에 따라 플레이어 초기 능력치가 달라진다.
- 준비 단계는 12초이며 Enter를 누르면 즉시 전투로 전환한다. 준비 시작 시 체력을 최대 12 회복한다.
- 웨이브마다 `7 + wave * 3`마리의 적을 순차적으로 생성하며 5의 배수 웨이브에서는 첫 적이 보스이다.
- 몬스터 처치 시 일반 적은 4골드, 보스는 35골드를 얻는다. XP도 누적되지만 현재 버전의 레벨 상승은 XP가 아니라 웨이브 보상 진입 시 발생한다.
- 타워는 화살 25골드, 폭탄 30골드, 냉기 35골드로 설치한다. 기본 설정 기준이며 룬이나 다른 타워, 적과 가까운 칸에는 설치할 수 없다.
- R을 누르면 2타일 이내의 가장 가까운 타워를 `20 × 현재 레벨` 골드로 강화한다. 최대 레벨은 5이다.
- 마지막 웨이브 이전에는 웨이브를 완료할 때마다 골드와 레벨을 얻고, 공격력·최대 체력·공격 속도·사거리·룬 회복·타워 공격력·골드·체력 회복 중 무작위 세 가지에서 하나를 선택한다.
- 게임 종료 시 영혼 조각을 획득한다. 타이틀의 영구 강화 메뉴에서 공격력 또는 최대 체력을 강화할 수 있으며 기록은 progress.json에 저장된다.

### 1-4. 장면 흐름

```text
Title --Enter--> Game
Title --1--> Shop --ESC--> Title
Game: Prepare --Enter 또는 12초 경과--> Fight
Fight --중간 웨이브 전멸--> Reward --1/2/3--> Prepare
Fight --최종 웨이브 전멸 또는 HP 고갈--> Result
Result --Enter (0.6초 이후)--> Game
Game / Result --ESC--> Title
Title --ESC--> 종료
```

---

## 2. 클래스 설계도

### 2-1. 클래스 다이어그램

![클래스 설계도](images/class-diagram.png)

*그림 2. Rune Defense 주요 클래스 설계도 · Graphviz로 작성. 핵심 클래스와 대표 멤버를 표시함.*

### 2-2. 클래스 설명

| 클래스 | 종류 | 가진 것 (필드) | 하는 것 (메서드) | 이렇게 나눈 이유 |
| --- | --- | --- | --- | --- |
| DefenseGame | 클래스 | enemies, towers, player, scene, phase, wave, hp, coreHp | Tick(), Draw(), Start(), Spawn(), Build(), Upgrade(), Reward(), Pick(), End() | 게임 규칙과 진행 상태를 관리하기 위해 |
| Enemy | 클래스 | Pos, Hp, MaxHp, Speed, Kind, Cooldown, Flash | 생성자 | 적마다 독립적인 상태를 유지하기 위해 |
| Tower | 클래스 | Pos, Type, Level, Cooldown | 생성자 | 타워별 종류와 강화 상태를 관리하기 위해 |
| Balance | 클래스 | Waves, CoreHp, PlayerHp, PlayerSpeed, StartingGold, TowerCost, EnemyHp, EnemySpeed, AttackDamage (속성) | Load() | 초기 밸런스를 JSON에서 불러오기 위해 |
| Progress | 클래스 | Shards, Power, Vitality, Best (속성) | Load(), Save() | 영구 성장 데이터를 전투 상태와 분리하기 위해 |
| InputState | 클래스 | bindings, keys, down, pressed, released, held | Bind(), Update(), IsDown(), WasPressed(), WasReleased(), HeldTime(), Repeat(), MoveAxis() | 키 입력을 행동 단위로 통합하기 위해 |
| Terminal | 클래스 (IDisposable 구현) | current, previous, Width, Height | Resize(), Clear(), Put(), Text(), Present(), Dispose() | 콘솔 출력과 버퍼 관리를 분리하기 위해 |
| Cell | 읽기 전용 레코드 구조체 | Ch, Fg, Bg | 생성자 및 자동 생성 동등성 비교 | 화면의 문자와 색을 한 단위로 관리하기 위해 |
| TileMap | 클래스 | width, height (주 생성자 매개변수) | Wall() | 전투장 경계 판정을 통일하기 위해 |
| Physics | 정적 클래스 | 없음 | MoveAndCollide(), Free() | 이동과 벽 충돌 처리를 재사용하기 위해 |
| Aabb | 읽기 전용 레코드 구조체 | Position, Half | Overlaps() | 사각형 충돌 영역을 월드 좌표로 표현하기 위해 |
| Camera | 클래스 | ox, oy, ShakeX, ShakeY | SnapTo(), WorldToScreen(), WorldToScreenFine(), DrawTile() | 월드 좌표와 콘솔 화면 좌표를 분리하기 위해 |
| Juice | 클래스 | particles, random, Trauma, Stop | Burst(), Float(), Hit(), Update(), Draw(), Reset(), Approach() | 시각 효과와 히트스톱을 분리하기 위해 |
| Particle | 클래스 | Pos, Velocity, Life, MaxLife, Color, Glyph | 생성자 | 개별 파티클 수명 및 위치를 관리하기 위해 |
| Scene / Phase / GameAction | 열거형 | 장면 / 전투 단계 / 입력 행동의 상수 | 없음 | 상태를 문자열이나 임의 숫자 대신 명확한 이름으로 구분하기 위해 |
| Native | 정적 클래스 | InputRecord 구조체 | ReadConsoleInput(), GetAsyncKeyState(), SetConsoleMode(), timeBeginPeriod() 등 | Windows API 호출을 모으기 위해 |
| TextWidth | 정적 클래스 | 없음 | Of() | 한글을 두 칸으로 계산하는 문자열 폭 함수 제공 |

### 2-3. 관계 설명

| 관계 | 종류 | 설명 |
| --- | --- | --- |
| DefenseGame → Enemy / Tower | 포함 | List로 전투 중 생성한 적과 타워를 보관한다. |
| DefenseGame → Balance / Progress | 포함 | 밸런스와 영구 성장 객체를 보유한다. |
| DefenseGame → TileMap / Camera / Juice | 포함 | 맵, 좌표 변환, 연출 객체를 보유한다. |
| DefenseGame → InputState / Terminal | 사용 | Tick에서 입력을 받고 Draw에서 화면을 그린다. |
| DefenseGame → Physics / Aabb | 사용 | 이동과 피격 판정에 사용한다. |
| DefenseGame → Scene / Phase | 사용 | 게임 장면과 웨이브 단계를 구분한다. |
| Juice → Particle | 포함 | 파티클 목록을 생성하고 수명이 끝나면 제거한다. |
| Terminal → Cell | 포함 | 현재·이전 프레임의 화면 셀 배열을 유지한다. |
| Terminal → IDisposable | 구현 | 종료 시 콘솔 모드 및 인코딩을 복구한다. |
| Physics → TileMap | 사용 | 이동할 위치의 벽 여부를 확인한다. |
| Camera → Terminal / TileMap | 사용 | 전투장을 화면 중앙에 배치하고 타일을 출력한다. |
| InputState / Terminal → Native | 사용 | Windows 콘솔 입력 및 출력 설정 기능을 호출한다. |

### 2-4. 설계 판단

- **상속(또는 인터페이스)으로 묶은 것과 이유:** Terminal은 IDisposable을 구현하여 using으로 콘솔 상태를 복구하도록 했다. Enemy와 Tower는 공통 부모 클래스를 두지 않고 독립된 상태 객체로 구성했다. 적과 타워의 행동 규칙은 현재 DefenseGame에서 처리한다.
- **값을 한곳에 모은 것과 이유:** 기본 체력, 이동 속도, 초기 골드, 웨이브 수 등은 Balance와 balance.json에 모아 코드 수정 없이 조절하도록 했다. 다만 타워별 공격력, 보상 수치 등 일부 값은 아직 DefenseGame에 직접 작성되어 있다.
- **처음 설계에서 바꾼 것과 이유:** 초기 기획의 별도 장비 인벤토리는 현재 버전에서 제외하고 랜덤 룬 선택, 타워 강화, 영구 스탯 성장에 집중했다. 추가 장비 및 클래스 분리는 향후 개선 사항이다.

---

## 3. 자료구조

### ① List<T> — 적 및 타워 목록

![자료구조 1](images/ds-1.png)

*그림 3. 적 목록에 신규 적을 추가하고 체력이 0 이하인 적을 제거하는 과정.*

- **담는 것:** Enemy 및 Tower 객체의 참조. 적마다 위치, 체력, 이동 속도를 보관한다.
- **쓰는 클래스 · 메서드:** DefenseGame.Spawn(), Build(), Tick(), Start().
- **고른 이유:** 웨이브마다 적의 수가 변하기 때문에 고정 배열보다 추가 및 제거가 편하다. 전체 적을 순회해야 하므로 List가 적합하다.
- **주요 연산과 시간 복잡도:** 인덱스 접근 O(1), 끝에 추가 분할상환 O(1), 용량 확장 시 O(n), 전체 순회 및 RemoveAll O(n). n은 적 또는 타워 수이다.

```csharp
// DefenseGame.cs — 실제 코드 발췌
readonly List<Enemy> enemies=[];
readonly List<Tower> towers=[];

// Tick()에서 사망한 적 제거
enemies.RemoveAll(e=>e.Hp<=0);
```

### ② Cell[] — 화면 더블 버퍼

![자료구조 2](images/ds-2.png)

*그림 4. 현재 프레임과 이전 프레임을 각각 1차원 배열에 저장하고 바뀐 행을 비교한다.*

- **담는 것:** 각 콘솔 칸의 문자(Ch), 전경색(Fg), 배경색(Bg).
- **쓰는 클래스 · 메서드:** Terminal.Resize(), Put(), Clear(), Present().
- **고른 이유:** 화면 크기가 정해지면 모든 칸을 연속된 배열로 관리할 수 있다. 좌표를 인덱스로 변환해 직접 접근하며, 2차원 배열 대신 1차원 배열을 사용하여 행 단위 Span 비교가 편하다.
- **주요 연산과 시간 복잡도:** 셀 접근 O(1), 전체 초기화·비교·복사 O(W×H), 두 버퍼의 공간 복잡도 O(W×H). W와 H는 화면의 열과 행 수이다.

```csharp
// Engine.cs — 실제 코드 발췌
Cell[] current=[], previous=[];

public void Put(int x,int y,char c,int fg=7,int bg=0)
{
    if(x>=0&&x<Width&&y>=0&&y<Height)
        current[y*Width+x]=new(c,fg,bg);
}
```

---

## 4. 알고리즘

### ① 거리 기반 적 추적 — 중앙 룬으로 접근

![알고리즘 1](images/algo-1.png)

*그림 5. 적 위치에서 목표 위치를 빼서 방향 벡터를 구하고 정규화하여 이동한다.*

- **문제:** 적이 목표를 향해 일정한 속도로 움직이고 가까워지면 룬을 공격하도록 한다.
- **단계:**
  1. 기본 목표를 중앙 룬으로 설정한다. 고속 적(Kind 1)은 플레이어가 6타일 이내일 때 플레이어를 목표로 선택한다.
  2. 목표 위치에서 적 위치를 빼서 방향 벡터와 거리를 구한다.
  3. 거리가 1.1타일보다 크면 방향 벡터를 정규화한 뒤 이동 속도와 dt를 곱한다.
  4. Physics.MoveAndCollide()로 벽 충돌을 처리하며 이동한다.
  5. 룬이 목표이고 1.1타일 이내이며 공격 쿨타임이 끝났다면 룬 체력을 감소시킨다.
- **쓰는 곳 (클래스 · 메서드):** DefenseGame.Tick(), Physics.MoveAndCollide().
- **시간 복잡도:** 적 한 마리의 방향 계산 O(1), 이동 분할 횟수를 s라 하면 전체 적 n마리의 추적 및 벽 검사 O(n×s). 일반적인 고정 틱 이동에서는 s가 상수이므로 O(n).
- **확인한 방법:** 소스에서 목표 선택과 정규화, 공격 거리 조건을 확인했다. 실제 실행에서는 일반 적의 룬 접근과 고속 적의 6타일 감지 전환을 확인할 예정이다. 장애물을 우회하는 길 찾기 알고리즘은 사용하지 않는다.

```csharp
// DefenseGame.cs — Tick() 실제 코드 발췌
Vector2 target=e.Kind==1&&Vector2.Distance(e.Pos,player)<6?player:core;
Vector2 d=target-e.Pos;
float dist=d.Length();
if(dist>1.1f)
    Physics.MoveAndCollide(map,ref e.Pos,d/dist*e.Speed*dt);
```

### ② 축 분리 충돌 처리 — 벽 통과 방지

![알고리즘 2](images/algo-2.png)

*그림 6. 이동을 작은 단계로 분할한 뒤 X축과 Y축을 각각 검사하여 벽과 충돌하는 방향의 이동만 막는다.*

- **문제:** 빠르게 이동하거나 대시하더라도 전투장 경계 밖으로 나가지 않도록 한다.
- **단계:**
  1. 이동 벡터의 길이를 0.45타일로 나눈 뒤 올림하여 이동 횟수를 구한다(최소 1회).
  2. 이동량을 횟수로 나누어 작은 이동 벡터를 만든다.
  3. X축으로 이동할 후보 위치의 네 모서리가 벽과 겹치는지 검사한다. 비어 있으면 이동한다.
  4. 같은 방법으로 Y축 이동을 검사한다. 막힌 방향은 이동하지 않고 충돌 여부를 기록한다.
  5. 모든 단계를 마치면 충돌 여부를 반환한다.
- **쓰는 곳 (클래스 · 메서드):** Physics.MoveAndCollide(), Physics.Free(), TileMap.Wall(), DefenseGame.Tick().
- **시간 복잡도:** O(s), s는 `max(1, ceil(이동 거리 / 0.45))`이다. 각 단계의 네 모서리 검사는 O(1)이다.
- **확인한 방법:** 소스에서 X/Y축 검사와 네 모서리 벽 검사를 확인했다. 실제 게임에서는 벽 방향 이동, 대각선 이동 및 대시를 시험할 예정이다. 현재 코드는 충돌 시 후보 이동을 취소하며 벽 경계로 정확히 스냅하는 방식은 아니다.

```csharp
// Engine.cs — MoveAndCollide() 실제 코드 발췌
bool hit=false;
int steps=Math.Max(1,(int)Math.Ceiling(delta.Length()/.45f));
delta/=steps;
for(int i=0;i<steps;i++)
{
    Vector2 target=p+new Vector2(delta.X,0);
    if(Free(map,target))p=target;else hit=true;
    target=p+new Vector2(0,delta.Y);
    if(Free(map,target))p=target;else hit=true;
}
return hit;
```

### 한눈에 정리

| 이름 | 구분 | 쓰는 곳 | 시간 복잡도 | 한 줄 이유 |
| --- | --- | --- | --- | --- |
| List<T> | 자료구조 | DefenseGame | 추가 분할상환 O(1), 제거·순회 O(n) | 적과 타워 수가 계속 변함 |
| Cell[] | 자료구조 | Terminal | 접근 O(1), 전체 비교 O(W×H) | 화면을 버퍼로 관리 |
| 거리 기반 적 추적 | 알고리즘 | DefenseGame.Tick() | O(n×s), 일반 이동 O(n) | 적이 목표를 향해 일정 속도로 이동 |
| 축 분리 충돌 처리 | 알고리즘 | Physics.MoveAndCollide() | O(s) | 빠른 이동에서도 벽 통과 방지 |

---

## 5. AI 사용 기록

| 단계 | AI에게 맡긴 일 | 직접 확인 · 고친 것 |
| --- | --- | --- |
| 기획 | 로그라이크 디펜스 RPG 규칙 및 성장 시스템 설계 | 장르와 콘솔 엔진 계약서를 제작자가 제공함 |
| 구현 | C# 프로젝트, 엔진, 전투, 밸런스 JSON 생성 | 제작자의 직접 컴파일·플레이 확인 여부는 아직 기록되지 않음 |
| 설계 문서 | 실제 소스 기반 클래스 설명, 자료구조, 알고리즘 및 그림 작성 | AI가 코드와 문서를 대조함. 제작자는 제출 전 실제 실행과 저장소 주소 확인 필요 |

## 6. 참고 자료

- ConsoleEngine.md — 제작자가 제공한 콘솔 게임 개발 계약서 v1.0.
- RuneDefense_net9.zip — AI가 생성한 프로젝트의 DefenseGame.cs, Engine.cs, Program.cs, balance.json 및 README.md.
- 1-project-design.md — 개인 프로젝트 설계 문서 과제 양식.
- 그림 1~6은 위 소스코드를 기준으로 재구성한 자체 제작 설명 이미지이며 외부 이미지를 사용하지 않았다.
