# 03 · 이동·충돌·보스 알고리즘

제작자: 성은호 · Rune Defense V3 · C# 13 / .NET 9.0 / Windows Console

현재 저장소의 C#·JSON을 기준으로 작성했다. 정적 검토, 분리 빌드, 비대화형 로직 검사와 기존 녹화 관찰의 범위는 [검증 보고서](../../docs/verification-report.md)에 구분했다.

## 거리 기반 일반 적 추적

일반 적은 중앙 룬을 목표로 이동한다. Kind 1(고속)과 Kind 6(SP)은 플레이어가 6타일 미만일 때 플레이어를 선택한다. 방향 벡터를 거리로 나누어 단위 방향을 얻고, 속도와 dt를 곱한다. 거리 1.1보다 클 때만 나누므로 이 분기의 영벡터 나눗셈을 피한다.

```csharp
Vector2 target=(e.Kind==1||e.Kind==6)&&Vector2.Distance(e.Pos,player)<6?player:core;
Vector2 d=target-e.Pos;float dist=d.Length();
if(dist>1.1f)Physics.MoveAndCollide(map,ref e.Pos,d/dist*e.Speed*(e.SlowTime>0?.55f:1f)*dt);
```

룬이 목표이고 거리 1.1 이내이며 쿨타임이 끝나면 룬을 공격한다. 감속 중 일반 적 속도 배율은 0.55다. A*나 장애물 우회 경로 탐색은 사용하지 않는다. 방향 계산은 적당 O(1), 분할 이동까지 포함한 n마리 추적은 O(n×s)이며 분할 횟수 s가 상수인 범위에서는 O(n)이다. 이는 추적 부분의 비용이며 전체 Tick의 비용이 아니다.

![추적 흐름](../../docs/images/algo-1.png)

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

![축 분리 흐름](../../docs/images/algo-2.png)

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

![보스 상태 흐름](../../docs/images/algo-3.png)

공성과 광역 예고 모두 SPACE와 Q의 Player 피해로 중단할 수 있다. 일반 타워 피해는 보스에게 0.65배 적용된다. 보스는 일반 적 루프에서 별도 분기 후 continue하므로 일반 적의 `Aabb` 몸체 접촉 피해 처리를 받지 않는다. 2×2 타일 표시는 시각 표현이며 몸체 충돌 영역 확대의 근거로 사용하지 않는다.

보스 한 마리의 상태 판단은 O(1)이다. 전체 공격 대상 검색 비용은 별도이며 이 수치에 포함하지 않는다. 녹화 05:57 부근 광역 예고, 06:00 부근 피격, 06:02 부근 중단 메시지를 확인했다.

## 코드 근거

- [DefenseGame.cs:248](../../RuneDefense_v1/RuneDefense/DefenseGame.cs#L248)
- [Engine.cs:124](../../RuneDefense_v1/RuneDefense/Engine.cs#L124)
- [DefenseGame.cs:307](../../RuneDefense_v1/RuneDefense/DefenseGame.cs#L307)
- [BossBrain.cs:16](../../RuneDefense_v1/RuneDefense/BossBrain.cs#L16)
- [Program.cs:9](../../RuneDefense_v1/RuneDefense/Program.cs#L9)

## 영구 강화와 전투 효율 계산

`Start()`의 시작 공격력은 `b.AttackDamage + progress.Power * 4`, 타워 성장 배율은 `1 + progress.Engineering * .07f`다. 현재 JSON 기준 무강화 공격력 23은 Power 10에서 63이 된다. 이는 코드 계산값이며 처치 시간의 실측 개선률이 아니다.

타워 피해는 `(종류별 13/21/8) × (1 + b.TowerLevelStep × (Level−1)) × towerBoost × b.TowerPower`다. 현재 JSON은 TowerLevelStep=0.25, TowerPower=0.82이며 Engineer 10의 시작 towerBoost는 1.70이다. 전투 중 룬 선택은 이 배율에 추가로 1.15를 곱할 수 있다. 보스에는 타워 피해 0.65배가 적용된다. 높은 피해는 처치 효율을 높이는 방향이지만 실제 시간은 생성 간격·상성·보스 대응·조작에 함께 영향을 받는다. 초기 생존 시간의 증가와 성장 후 같은 지점까지의 시간 단축을 구분한다.
