# 콘솔 게임 개발 계약서 v1.0 (.NET 9 · C# 13 · Windows)

## 0. 이 문서의 요청 [BASE]
다음 기능이 들어간 .Net 9.0 환경 콘솔 C# 게임을 압축해서 다운로드 받을 수 있게 해줘.

## 1. 루프와 시간 [LOOP]
LOOP-1 MUST: 고정 틱 60Hz. 로직의 dt 는 항상 1/60 초, 이동은 "속도(타일/초) × dt".
LOOP-2 MUST: Stopwatch 로 다음 틱 시각까지 기다린다(남은 시간이 2ms 넘으면 Sleep, 그 이하는 SpinWait). 시작 시 timeBeginPeriod(1), 종료 시 timeEndPeriod(1). 5틱 이상 밀리면 따라잡지 말고 시각을 다시 맞춘다.
LOOP-3 MUST NOT: Thread.Sleep(고정값)만으로 속도 맞추기, 프레임마다 x += 1 처럼 틱 수에 묶인 이동.
LOOP-4 MUST: 일시정지와 히트스톱은 "월드 업데이트를 건너뛰는" 방식으로 한다. 연출(Juice)과 UI 는 계속 갱신한다.

## 2. 렌더링, 깜빡임 금지 [RENDER]
RENDER-1 MUST: 화면 크기의 Cell(문자, 전경색, 배경색) 백버퍼에 한 프레임을 모두 그린 뒤 Present() 에서 한 번에 출력한다.
RENDER-2 MUST NOT: 게임 루프 안에서 Console.Clear(), Console.SetCursorPosition(), Console.ForegroundColor / BackgroundColor, 칸이나 줄마다 Console.Write. 이유: 지운 화면이 노출되고, 호출마다 시스템 호출이라 그리는 도중이 보인다.
RENDER-3 MUST: Present 는 직전 프레임과 비교해 바뀐 줄만, 커서 이동과 색을 VT(ANSI) 시퀀스로 문자열에 담고 UTF-8 바이트로 바꿔 Stream.Write 1번 + Flush 1번으로 내보낸다. 색 시퀀스는 색이 바뀔 때만 넣는다.
RENDER-4 MUST: 시작 시 VT 처리(ENABLE_VIRTUAL_TERMINAL_PROCESSING) 켜기, 대체 화면 버퍼(\e[?1049h), 커서 숨김(\e[?25l), UTF-8 출력. 정상 종료, 예외, Ctrl+C 모두에서 원상 복구한다(Terminal 을 using 으로 감싼다).
RENDER-5 MUST: 콘솔 빠른 편집 모드(Quick Edit)를 끈다. 이유: 켜져 있으면 창을 클릭하는 순간 출력이 멈춘다.
RENDER-6 MUST: 렌더 폭 = Console.WindowWidth - 1(오른쪽 끝 칸에 쓰면 줄넘김·스크롤 위험). 창 크기를 매 틱 확인해 바뀌면 버퍼를 다시 만들고 전체를 다시 그린다. 최소 크기보다 작으면 게임을 멈추고 "창을 키워 주세요"를 표시한다.
RENDER-7 MUST: ESC 문자는 C# 13 의 "\e" 로 쓴다. 이유: "\x1b" 뒤에 0-9, a-f 가 오면 다른 문자로 해석된다.
RENDER-8 SHOULD: 출력 앞뒤에 동기화 출력 \e[?2026h / \e[?2026l 을 넣는다(지원하는 터미널은 찢김 방지, 나머지는 무시).

## 3. 화면 비율 1:2 [ASPECT]
ASPECT-1 MUST: 콘솔 글자 칸은 세로가 가로의 약 2배다. 월드 타일 1개 = 화면 가로 2칸 × 세로 1칸. 화면 x = (타일 x - 카메라 x) × 2.
ASPECT-2 MUST: 모든 타일 글리프는 정확히 2글자 문자열(예: "()", "<>", "><", "  "). 1글자 타일 금지.
ASPECT-3 MUST: 속도, 거리, 충돌, 시야 반경은 월드 좌표에서 계산한다(그래야 가로·세로 속도가 화면에서도 같다).
ASPECT-4 MUST: 게임 필드의 글리프는 ASCII(0x20~0x7E)만. 벽·바닥 같은 면은 "배경색을 칠한 공백 2칸"으로 그린다.
ASPECT-5 MUST NOT: 폭이 모호한 기호(■ □ ● ○ ★ ☆ ♥ ◆ █ ▓ ░ ─ │ ┌ · 등)와 이모지. 이유: 콘솔 종류, 글꼴, 코드 페이지에 따라 1칸 또는 2칸이 되어 줄이 밀린다.
ASPECT-6 MUST: 한글은 1글자 = 2칸. 정렬, 가운데 맞춤, 오른쪽 맞춤은 글자 수가 아니라 TextWidth.Of(문자열)로 계산한다.
ASPECT-7 SHOULD: 반 타일(글자 1칸) 정밀도는 파티클 같은 연출에만 쓴다(WorldToScreenFine).

## 4. 입력, InputState [INPUT]
INPUT-1 MUST: 입력은 InputState 하나로 받는다. 틱 시작에 Update(dt)를 정확히 1번 부르고, 그 틱 동안 게임은 이 스냅샷만 읽는다.
INPUT-2 MUST: 게임은 키가 아니라 GameAction(Left, Right, Up, Down, Confirm, Cancel, Action, Pause …)으로 묻는다. 키 배정은 InputState.Bind 한 곳에서 하고, 방향키와 WASD 를 모두 배정한다.
INPUT-3 MUST: 제공 API — IsDown(누르는 동안 true), WasPressed(누른 틱에만), WasReleased(뗀 틱에만), HeldTime(누른 시간), Repeat(delay, interval), MoveAxis()(대각선 정규화).
INPUT-4 MUST: 눌림은 ReadConsoleInput 키 눌림 이벤트(콘솔 창에 포커스가 있을 때만 옴)로, 뗌은 GetAsyncKeyState 의 실제 키 상태로 판정한다. 결과: OS 반복 지연 없는 지속 입력, 동시 입력, 다른 창 입력 무시, 눌린 채 고정 없음.
INPUT-5 MUST NOT: Console.ReadKey, Console.KeyAvailable, Console.In (반복 지연 약 0.5초, 뗌 감지 불가, 동시 입력 불가). GetAsyncKeyState 만으로 눌림 판정(다른 창에서 친 키까지 먹는다).
INPUT-6 MUST: 연속 이동은 MoveAxis() × 속도 × dt. 그리드 이동(뱀, 소코반, 퍼즐)은 Repeat(0.18f, 0.06f)처럼 게임이 정한 반복 간격을 쓴다.
INPUT-7 MUST: 단발 행동(점프, 발사, 메뉴 선택, 일시정지 토글)은 WasPressed 로 처리한다. IsDown 으로 처리해 한 번 누름에 여러 번 실행되게 하지 않는다.

## 5. 충돌 [COLLIDE]
COLLIDE-1 MUST: 맵은 TileMap. 맵 밖 좌표는 벽으로 취급해 어떤 엔티티도 맵 밖으로 나가지 않는다.
COLLIDE-2 MUST: 연속 이동은 Aabb + Physics.MoveAndCollide 로 X 이동→해결→Y 이동→해결(축 분리). 한 단계 이동량은 0.45타일 이하로 쪼갠다. 해결 후 벽과 0.001 간격(Skin)을 둔다.
COLLIDE-3 MUST: 그리드 이동은 다음 칸을 먼저 검사하고 비어 있을 때만 이동한다. "이동 후 되돌리기" 금지.
COLLIDE-4 MUST: 엔티티끼리는 Aabb.Overlaps(그리드 게임은 같은 칸 비교)로, 월드 좌표에서만 판정한다.
COLLIDE-5 MUST: 스폰 위치는 빈 칸. 움직이는 엔티티의 크기는 0.8타일(1칸 통로를 지나갈 수 있게).
COLLIDE-6 MUST: 충돌 결과(Hit 플래그)를 돌려받아 게임이 반응(멈춤, 튕김, 연출)할 수 있게 한다.

## 6. 카메라 [CAMERA]
CAMERA-1 MUST: 월드→화면 변환은 Camera.WorldToScreen / WorldToScreenFine / DrawTile 로만 한다. 다른 곳에서 "× 2" 변환을 직접 하지 않는다.
CAMERA-2 MUST: 맵이 뷰보다 크면 대상을 따라간다: X += (목표 - X) × (1 - e^(-sharpness × dt)), sharpness 8~12.
CAMERA-3 MUST: 카메라를 맵 경계 안으로 가둔다(맵 밖 빈 공간이 보이지 않게). 맵이 뷰보다 작으면 가운데 정렬.
CAMERA-4 MUST: 카메라의 정수 위치(내림)는 Camera 안에서만 만들고 타일과 엔티티가 같은 값을 쓴다(엔티티가 배경 위에서 떨리지 않게).
CAMERA-5 MUST: 화면 흔들림은 Camera.ShakeX/ShakeY 오프셋으로 그리기에만 적용한다. 로직 좌표는 흔들리지 않는다.
CAMERA-6 MUST: 장면 시작, 재시작, 창 크기 변경 때는 SnapTo 로 즉시 맞춘다.
CAMERA-7 MUST: 보이는 타일 범위(VisibleTiles)만 그린다. HUD 행은 뷰포트에서 뺀다.

## 7. 게임 주스 [JUICE]
JUICE-1 MUST: 플레이어의 모든 행동과 모든 획득·피격·사망에 피드백이 최소 1개(중요 사건은 2개 이상) 있다. 기본값:
  획득       파티클 버스트 + 떠오르는 텍스트("+10") + 흔들림 0.08
  피격       히트스톱 0.06~0.1초 + 흔들림 0.5 + 흰색 번쩍 0.1초 + 넉백 + 무적 깜빡임
  사망/패배  히트스톱 0.3초 + 흔들림 1.0 + 큰 버스트 + 0.6초 뒤 재시작 안내 깜빡임
  공격/대시  잔상 파티클 + 흔들림 0.15, 벽에 부딪히면 흔들림 0.3
  점수 UI    표시 점수가 실제 점수를 향해 굴러 올라감(Juice.Approach)
  위험 상태  HP 1 이하에서 HUD 깜빡임
  대기 연출  줍는 물건은 두 색을 번갈아 반짝임
JUICE-2 MUST: 흔들림은 트라우마 방식(0~1 누적, 초당 감소, 오프셋 = 최대값 × 트라우마²). 최대 가로 4칸, 세로 2칸.
JUICE-3 MUST: 히트스톱 중에는 월드만 멈추고 흔들림, 파티클, UI 는 계속 갱신한다(LOOP-4).
JUICE-4 MUST: 연출용 난수는 Juice 의 Random(시드) 하나로 만든다. 연출 수치는 이름 있는 상수로 쓴다.
JUICE-5 MUST NOT: Console.Beep(소리가 끝날 때까지 게임이 멈춘다). 소리가 필요하면 조항을 따로 협의한다.
JUICE-6 SHOULD: 파티클은 반 타일 정밀도로 그리고 수명의 마지막 35%에서 어둡게 한다.

