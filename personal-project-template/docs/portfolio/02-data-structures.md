# 02 · 자료구조 선정과 비용

제작자: 성은호 · Rune Defense V3 · C# 13 / .NET 9.0 / Windows Console

현재 저장소의 C#·JSON을 기준으로 작성했다. 정적 검토, 분리 빌드, 비대화형 로직 검사와 기존 녹화 관찰의 범위는 [검증 보고서](../../docs/verification-report.md)에 구분했다.

## 전투 객체: List<T>

웨이브마다 적이 생성되고 제거되므로 `List<Enemy>`를 사용했다. 타워와 파티클도 개수가 달라지는 목록이다. 객체 참조를 연속된 목록에 두어 전체 갱신과 조건 검색을 단순하게 구성했다.

![적 목록의 추가와 제거](../../docs/images/ds-1.png)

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

![화면 버퍼 비교](../../docs/images/ds-2.png)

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

- [DefenseGame.cs:106](../../RuneDefense_v1/RuneDefense/DefenseGame.cs#L106)
- [Engine.cs:74](../../RuneDefense_v1/RuneDefense/Engine.cs#L74)
- [Engine.cs:25](../../RuneDefense_v1/RuneDefense/Engine.cs#L25)
- [Engine.cs:93](../../RuneDefense_v1/RuneDefense/Engine.cs#L93)

## 한 판 상태와 영구 상태

`List<Enemy>`·`List<Tower>`와 `double[5] stageTimes`는 `Start()`에서 비우거나 초기화한다. 반면 `Progress` 객체의 네 강화 레벨과 재화는 다음 판에도 이어진다. 고정된 성장 항목은 이름 있는 int 속성으로 표현해 JSON 키와 대응시켰다. 별도 인벤토리나 시간 순위 자료구조는 없다. `stageTimes`는 3웨이브 묶음의 경과 시간이며 매 웨이브 진입 시각을 저장하는 배열이 아니다.
