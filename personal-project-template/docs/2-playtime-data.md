# 05 · 플레이 타임 설계와 관찰 결과

제작자: 성은호 · Rune Defense V3 · C# 13 / .NET 9.0 / Windows Console

현재 저장소의 C#·JSON을 기준으로 작성했다. 정적 검토, 분리 빌드, 비대화형 로직 검사와 기존 녹화 관찰의 범위는 [검증 보고서](verification-report.md)에 구분했다.

## 목표와 시간의 정의

학원 요구는 한 판 5~10분이다. 개발 초기 기준은 8분(480초)이며 모든 사용자의 플레이를 8분으로 강제하지 않는다. 기존 문서의 480~539초 고정 허용 범위는 현재 설계 의도를 설명하지 못하므로 사용하지 않는다. 숙련도, 영구 강화, 타워 조합, 전투 효율과 보상 선택에 따라 시간과 도달 지점이 달라진다.

|구분|정의|현재 기록 방식|
|---|---|---|
|단일 플레이 타임|시작부터 승리 또는 패배까지|Start→End의 Stopwatch / CSV totalSeconds|
|최종 스테이지 도달 시간|시작부터 15웨이브 진입까지|별도 이벤트 시각 로깅 없음; 제작자 테스트 보고와 구분|
|누적 플레이 타임|반복 도전·재화 획득·강화·클리어·기록 단축에 쓴 전체 시간|전용 누적값 미구현·실측 없음|

이 문서에서 최종 스테이지는 15웨이브를 뜻한다. JSON의 5번째 구간(13~15웨이브) 진입과는 다른 시점이다.

## 최신 테스트 결과와 근거

|버전·성장 상태|시간|결과|근거와 한계|
|---|---|---|---|
|V1.0|6분 45초 / 405초|클리어 1회|제작자 보고, 원본 CSV 없음|
|V1.1|8분 56초 / 536초|클리어 1회|제작자 보고, 강화 조건 미기록|
|V3 초기|1~2분대|조기 패배|최신 제작자 보고; 초 단위 표본 없음|
|V3 영구 강화 진행 후|5~6분대|생존 연장·상위 웨이브 도달|최신 제작자 보고; 대응 강화별 표본 없음|
|V3 고강화|5분 48초 / 348초|최종 웨이브 도달 보고, 클리어 실패|제작자는 최종 스테이지 조작 실수로 실패했다고 설명함|
|V3 현재 녹화·CSV|화면 05:48 / CSV 348.23초|15W에서 패배, 489킬|단일 판 종료 시간 실측; 강화 10/3/3/10|
|V3 별도 경험|6분대|플레이 기록 존재 보고|정확한 초·결과·강화 조건 미확인|

**5분 48초는 V3 클리어 시간이 아니다.** 제공된 최신 테스트 설명에서는 최종 웨이브 도달 시간이다. 그러나 현재 CSV의 348.23초는 `End(false)`에서 저장한 종료 시간이고, 녹화의 결과 화면도 이 종료 시간을 표시한다. 두 값의 이름을 바꾸거나 같은 사건의 독립된 실측 근거로 합치지 않는다. 15웨이브 진입까지 정확히 348초였는지는 현재 로그로 확인할 수 없다. 조작 실수라는 실패 원인은 제작자의 평가이며 통제 실험으로 입증한 원인이 아니다.

이전 문서의 335초/12W 실패는 별도 과거 기록으로 보존하되 최신 대표 결과는 위 표로 갱신했다. V3 실제 클리어 시간·평균 클리어 시간·클리어율은 여전히 미측정이다. 실패 판을 과거 버전의 클리어 시간과 연결해 개선률을 계산하지 않는다.

## 영구 성장의 설계 의도

도전 → 패배 및 재화 획득 → 영구 강화 → 더 높은 웨이브 도달 → 재도전 → 클리어 및 기록 단축 목표.

초기에는 낮은 능력치와 익숙하지 않은 조작으로 일찍 패배할 수 있다. 패배 후에도 영혼 조각을 얻고 공격력·체력·룬 내구도·타워 공격력을 높여 다음 시도에서 더 오래 생존하도록 설계했다. 이는 제작자의 초기 1~2분대와 성장 후 5~6분대 관찰과 방향이 일치한다. 다만 표본과 강화 조건이 통제되지 않아 강화만의 효과 크기를 산출하지 않는다.

충분히 성장하면 같은 적을 더 빨리 처치하여 같은 웨이브에 더 빠르게 도달할 수 있다. 생존 구간이 늘어나는 단계와 동일 구간 처리 시간이 짧아지는 단계를 구분한다. 성장 후 단일 플레이 시간이 줄어드는 현상은 곧바로 밸런스 실패를 뜻하지 않으며, 성장 체감과 자발적인 타임어택을 고려한 설계 의도다. 생성 간격, 준비·선택 시간, 보스 패턴 때문에 항상 시간이 줄어든다고 보장하지 않는다.

클리어 이후 기록 단축은 플레이어가 자발적으로 추구할 수 있는 목표다. 타임어택 전용 모드와 최고 클리어 시간 저장 기능은 현재 코드에 없다. V3 클리어 달성을 이미 확인한 것처럼 쓰지 않는다.

반복 도전으로 누적 콘텐츠 소비 시간이 한 판보다 길어질 수 있다. 1시간 이상이 될 가능성은 예상 효과이며 측정 결과나 보장 시간이 아니다. 누적 시간 그래프나 가상의 중간 기록을 만들지 않는다.

## 구현: 영구 성장과 시간 변화의 연결

`Progress`는 Shards, Power, Vitality, Best, Fortification, Engineering을 관리한다. `PathName`은 `%LOCALAPPDATA%/RuneDefense/progress.json`이며 `Load()`·`Save()`가 System.Text.Json으로 읽고 쓴다. 구매 상한은 항목별 10레벨, 가격은 `5 + 3 × 현재 레벨`이다. 저장 실패는 메시지로 처리하고, 불러오기 실패는 기본 Progress로 시작한다.

`End(bool success)`의 보상은 `Math.Max(1, kills/8 + (wave-1)*2 + (success?20:0))`이다. kills/8은 정수 나눗셈이며 실패도 최소 1개를 지급한다. 재화는 `progress.Shards`에 누적되고 저장된다. ESC 중도 포기는 End를 거치지 않아 이 보상·로그가 없다.

|Start() 계산|현재 balance.json 기준|현재 녹화 강화 10/3/3/10의 시작값|
|---|---|---|
|damage = b.AttackDamage + progress.Power*4|23 + Power×4|63|
|maxHp = b.PlayerHp + progress.Vitality*12|80 + Vitality×12|116|
|maxCoreHp = b.CoreHp + progress.Fortification*15|115 + Fortification×15|160|
|towerBoost = 1 + progress.Engineering*.07f|1 + Engineering×0.07|1.70|

표의 수치는 소스와 JSON을 대입한 계산값이다. 전투 중 룬 강화로 값이 더 달라질 수 있다. 타워 피해는 `(13/21/8 중 종류값) × (1 + 0.25×(Level−1)) × towerBoost × 0.82`이고, 보스에게는 0.65배다. Q는 현재 damage×2.2다. 동일 전투 상황의 처치 시간을 단축할 수 있지만 측정하지 않은 시간 절감률은 제시하지 않는다.

`StageData.Load()`는 `data/stages.json`의 5구간을 읽고 범위를 검증한다. `Fight()`의 기본 적 수는 `BaseCount + (wave−1)%3 × CountStep`이며 5/10/15웨이브에 보스가 추가된다. 생성 간격·체력 배율은 성장한 공격력과 함께 처리 속도·생존에 영향을 준다. `TargetSeconds`는 강제 대기가 아니다.

## Stopwatch와 CSV 측정 경계

`Start()`에서 `runClock.Restart()`와 stageTimes 초기화를 수행한다. `Pick()`에서 3/6/9/12웨이브의 룬 선택을 확정할 때 구간을 기록하고 `End()`에서 마지막 구간을 기록한 뒤 Stopwatch를 멈춘다. 준비·보상 선택·일시정지·히트스톱을 포함한 실제 경과 시간이다.

`PlayLog.Append()`는 `%LOCALAPPDATA%/RuneDefense/playlog-v3.csv`에 날짜, clear/fail, wave, totalSeconds, 구간 5개, 강화 레벨 4개를 추가한다. `wave`는 종료 시 웨이브이며 진입 시각이 아니다. `Progress.Best`는 성공 시 15, 실패 시 wave−1과 기존값 중 큰 값이다. 최고 클리어 시간도 누적 플레이 타임도 아니다.

|구간|웨이브|목표 초 (설계값)|현재 녹화 CSV 초 (실측)|
|---|---|---:|---:|
|1|1~3|70|72.18|
|2|4~6|95|73.40|
|3|7~9|80|63.32|
|4|10~12|105|74.97|
|5|13~15|130|64.37 (실패까지 부분 시간)|
|총합|15웨이브|480|348.23 (총 시간 별도 측정)|

소수 둘째 자리 반올림 때문에 구간 합과 전체가 0.01초 차이 난다. 마지막 구간은 완주 시간이 아니다. 각 구간의 시간이 짧다는 이유만으로 목표 실패 또는 성장 효과를 확정하지 않는다.

## 검증 근거

- [Progress·Start·End·상점 계산](../RuneDefense_v1/RuneDefense/DefenseGame.cs#L80)
- [타워 피해 계산](../RuneDefense_v1/RuneDefense/DefenseGame.cs#L235)
- [StageData·PlayLog](../RuneDefense_v1/RuneDefense/StageData.cs#L21)
- [미실시 검사와 출처 구분](verification-report.md)


---

# 04 · JSON 데이터 분리와 검증

제작자: 성은호 · Rune Defense V3 · C# 13 / .NET 9.0 / Windows Console

현재 저장소의 C#·JSON을 기준으로 작성했다. 정적 검토, 분리 빌드, 비대화형 로직 검사와 기존 녹화 관찰의 범위는 [검증 보고서](verification-report.md)에 구분했다.

## 실제 실행에 연결된 데이터

|파일|읽는 코드|분리한 값|
|---|---|---|
|프로젝트 루트 balance.json|Balance.Load|15웨이브, 기본 체력·속도·골드, 타워 수, 준비 시간, 피해 배율|
|프로젝트 data/stages.json|StageData.Load|5구간 적 수·증가량·생성 간격·체력 배율·목표 시간|
|%LOCALAPPDATA%/RuneDefense/progress.json|Progress.Load / Save|영혼 조각, 최고 완료 웨이브, 영구 강화 4종|

`.csproj`는 `balance.json`과 `data/stages.json`만 `CopyToOutputDirectory="PreserveNewest"`로 지정한다. `personal-project-template/data/stages.json`은 학원 양식용 별도 파일이며 이 프로젝트의 실제 로더 경로가 아니다.

## V3 공통 수치

|설정|값|설정|값|
|---|---:|---|---:|
|Waves|15|CoreHp|115|
|PlayerHp|80|PlayerSpeed|6.5|
|StartingGold|65|TowerCost|25|
|EnemyHp|26|EnemySpeed|1.9|
|AttackDamage|23|MaxTowers|10|
|PrepareSeconds|8|TowerPower|0.82|
|TowerLevelStep|0.25|CoreHit / ContactHit|6 / 12|

영구 강화에 따라 시작 체력·룬 체력·공격력이 달라진다. C# 속성의 기본값과 파일에 기록된 실행 설정값을 구분한다. 예를 들어 `Balance.MaxTowers` 선언 기본값은 12이지만 현재 JSON은 10이다.

## 구간 데이터와 선정 이유

|구간|웨이브|목표 초|BaseCount|CountStep|SpawnInterval|HpMultiplier|SpecialEach|BossHpMultiplier|
|---|---|---:|---:|---:|---:|---:|---:|---:|
|1|1~3|70|16|3|0.48|1.10|2|1.00|
|2|4~6|95|26|3|0.38|1.25|3|1.45|
|3|7~9|80|30|3|0.32|1.18|3|1.00|
|4|10~12|105|40|3|0.28|1.45|4|1.65|
|5|13~15|130|48|3|0.25|1.60|5|1.90|

적 수는 `BaseCount + ((wave - 1) % 3) × CountStep`이며 보스 웨이브 5/10/15에 각각 1마리를 더한다. 총 528마리다. 3구간의 체력 배율을 잠시 낮추고 후반에 높이는 구성을 데이터로 표현했다.

`TargetSeconds`는 목표·검증 기준이며 그 시간만큼 강제로 대기시키지 않는다. 적 수·생성 간격·체력은 서로 처치 시간과 동시 전투량에 영향을 준다. 데이터 분리는 이 수치를 조정할 때 전투 알고리즘을 함께 수정하지 않기 위한 선택이다.

## 읽기와 오류 처리

```csharp
string path = Path.Combine(AppContext.BaseDirectory, "data", "stages.json");
var data = JsonSerializer.Deserialize<StageData>(File.ReadAllText(path))
    ?? throw new InvalidDataException("Invalid stages.json");
```

StageData는 5구간인지, 목표 시간 합계가 TargetMinutes×60인지, 순번·양수 범위·특수 적 수 조건이 맞는지 검사한다. 기본 JsonSerializer 옵션을 사용하므로 PascalCase 키를 기준으로 한다. 학원 예시의 대소문자 무시 및 알 수 없는 키 거부 옵션은 현재 코드에 없다. 파일 누락·파싱·검증 오류는 시작 단계에서 예외가 발생하며, 전용 복구 UI를 구현한 것은 아니다.

## 추출 자료와 실제 로더의 경계

`data/player.json`, `skills.json`, `enemies.json`, `towers.json`, `bosses.json`, `waves.json`, `rewards.json`, `progression.json`, `arena.json`은 기존 값을 정리한 추출 자료다. 현재 C#에서 읽지 않으므로 파일 수정만으로 게임이 바뀌지 않는다. 보스 패턴·타워별 피해·룬 효과 등 일부 상수는 코드에 남아 있다. 이 문서 정리에서는 로더나 신규 기능을 추가하지 않았다.

## 코드 근거

- [DefenseGame.cs:21](../RuneDefense_v1/RuneDefense/DefenseGame.cs#L21)
- [StageData.cs:21](../RuneDefense_v1/RuneDefense/StageData.cs#L21)
- [RuneDefense.csproj:9](../RuneDefense_v1/RuneDefense/RuneDefense.csproj#L9)

## 설계 입력·진행 저장·측정 출력

`balance.json`과 `data/stages.json`은 설계자가 지정한 입력, `%LOCALAPPDATA%/RuneDefense/progress.json`은 사용자의 누적 성장 저장, 같은 폴더의 `playlog-v3.csv`는 도전별 관측 결과다. `TargetMinutes=8`과 `TargetSeconds` 합계 480은 설계 기준이며 종료를 강제하는 타이머가 아니다.

`Progress.Load()`는 파일 읽기 또는 역직렬화 실패 시 새 Progress를 반환한다. `Save()`는 폴더를 만들고 WriteIndented JSON으로 현재 속성을 저장한다. 저장은 구매 성공과 `End()`에서 호출한다. 네 강화의 구매 상한은 10, 가격은 `5 + 3 × 현재 레벨`이다. 읽은 세이브의 임의 값까지 별도 검증·보정하는 로직은 없다. 실제 사용자 세이브를 변경하는 저장 테스트는 이번 문서 검증에서 실행하지 않았다.

`progression.json`은 추출 자료이며 런타임 `progress.json` 세이브와 다르다. `Best`는 완료 웨이브 지표다. 최고 클리어 시간이나 누적 플레이 시간 필드는 없다.
