# 04 · JSON 데이터 분리와 검증

제작자: 성은호 · Rune Defense V3 · C# 13 / .NET 9.0 / Windows Console

현재 저장소의 C#·JSON을 기준으로 작성했다. 정적 검토, 분리 빌드, 비대화형 로직 검사와 기존 녹화 관찰의 범위는 [검증 보고서](../../docs/verification-report.md)에 구분했다.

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

- [DefenseGame.cs:21](../../RuneDefense_v1/RuneDefense/DefenseGame.cs#L21)
- [StageData.cs:21](../../RuneDefense_v1/RuneDefense/StageData.cs#L21)
- [RuneDefense.csproj:9](../../RuneDefense_v1/RuneDefense/RuneDefense.csproj#L9)

## 설계 입력·진행 저장·측정 출력

`balance.json`과 `data/stages.json`은 설계자가 지정한 입력, `%LOCALAPPDATA%/RuneDefense/progress.json`은 사용자의 누적 성장 저장, 같은 폴더의 `playlog-v3.csv`는 도전별 관측 결과다. `TargetMinutes=8`과 `TargetSeconds` 합계 480은 설계 기준이며 종료를 강제하는 타이머가 아니다.

`Progress.Load()`는 파일 읽기 또는 역직렬화 실패 시 새 Progress를 반환한다. `Save()`는 폴더를 만들고 WriteIndented JSON으로 현재 속성을 저장한다. 저장은 구매 성공과 `End()`에서 호출한다. 네 강화의 구매 상한은 10, 가격은 `5 + 3 × 현재 레벨`이다. 읽은 세이브의 임의 값까지 별도 검증·보정하는 로직은 없다. 실제 사용자 세이브를 변경하는 저장 테스트는 이번 문서 검증에서 실행하지 않았다.

`progression.json`은 추출 자료이며 런타임 `progress.json` 세이브와 다르다. `Best`는 완료 웨이브 지표다. 최고 클리어 시간이나 누적 플레이 시간 필드는 없다.
