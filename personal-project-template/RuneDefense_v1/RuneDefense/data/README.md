# Rune Defense v3 — 데이터 분리

현재 저장소의 DefenseGame.cs, BossBrain.cs, StageData.cs 및 JSON과 대조한 데이터 목록입니다. 실제 로더는 balance.json과 data/stages.json만 읽습니다.

| 파일 | 원본 위치 | 내용 |
| --- | --- | --- |
| player.json | DefenseGame.Start/Tick | 체력, 이동 |
| skills.json | Start/Tick | 기본 공격, Q, 대시 |
| enemies.json | Spawn/CanDamage/Tick | 적 능력치, 상성, 보상 |
| towers.json | Tick/Build/Sell/Upgrade | 타워 능력치, 비용 |
| bosses.json | BossBrain, Hurt/UpdateBoss/DrawBoss | 패턴, 예고, 중단, 크기 |
| stages.json | StageData, 기존 stages.json | 기존 5구간 데이터 그대로 |
| waves.json | Prepare/Fight | 웨이브 구성 |
| rewards.json | Start/Reward/Pick | 골드 및 랜덤 강화 |
| progression.json | Start/End/Shop | 영구 성장 |
| arena.json | DefenseGame 필드/Spawn | 전투장 및 생성 위치 |

## 적용 주의
- 데이터 파일만 제공하며 C# 로더와 게임 코드 수정은 포함하지 않습니다. 기존 v3는 루트 balance.json과 data/stages.json만 실제로 읽습니다. balance.json은 삭제하지 마세요. 새 파일은 로더를 구현한 뒤에만 실제 게임에 반영됩니다.
- 엔진, 입력, 렌더링, 물리, 저장된 플레이어 진행 상태는 제외했습니다. 패턴 실행, 충돌, 목표 선택 등 알고리즘은 C#에 남겨야 합니다.
- 체력 = (BaseHp + wave × HpPerWave) × 구간 HpMultiplier × 적 HpMultiplier (보스는 구간 BossHpMultiplier 추가).
- 타워 피해 = BaseDamage × (1 + DamageMultiplierPerLevel × (level - 1)) × towerBoost × GlobalDamageMultiplier.
- 구간 적 수 = BaseCount + ((wave - 1) % 3) × CountStep; 보스는 추가 1마리.
- 룬 회복은 최대 룬 체력을 넘지 않으며, 타워 판매는 설치비와 누적 강화비 합계를 2로 정수 나눗셈합니다.
- 모든 JSON의 파싱과 현재 stages.json 로드·목표 합계 검사를 수행했습니다. 나머지 추출 파일은 로더에 연결되지 않았습니다.
- enemies.json의 Boss Glyph=BB는 분류용 표시이며 실제 V3 보스는 DrawBoss()가 네 글리프로 2×2 타일에 그립니다.
- 검증 범위와 미실시 항목은 [검증 보고서](../../../docs/verification-report.md)를 참조하세요.
