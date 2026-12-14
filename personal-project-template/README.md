# 개인 프로젝트 템플릿 (personal-project-template)

내 C# 콘솔 게임을 **과제 문서 · AI 명령 프롬프트 · 데이터** 세 가지로 정리하는 틀입니다.
게임 개념 라이브러리의 **개발 파이프라인 & 도구 › 개인 프로젝트 실습: C# 콘솔 게임** 네 페이지와 함께 씁니다.

## 들어 있는 것

```text
personal-project-template/
├─ README.md                 이 파일
├─ .gitignore                빌드 결과 · 영상 · 본인 프롬프트(prompts/my)를 저장소에서 뺍니다
├─ docs/                     과제 문서 (제출하는 문서)
│  ├─ 1-project-design.md    과제 1: 게임 화면 → 클래스 설계도 → 자료구조 → 알고리즘
│  ├─ 2-playtime-data.md     과제 2: 목표 플레이 타임 · 데이터 파일 · 수치 밸런스 · 측정 기록
│  ├─ 3-branch-compare.md    과제 3: 같은 사양, 다른 데이터 — v1 · v2 비교와 결론
│  └─ images/                그림 자리 (같은 이름의 PNG로 바꿔 넣습니다)
├─ prompts/                  AI 명령 프롬프트
│  ├─ README.md              쓰는 법과 규칙
│  ├─ 01 ~ 07 *.md           과제 단계별 프롬프트 틀
│  └─ my/                    본인이 실제로 쓴 프롬프트 (README.md 말고는 저장소에 올라가지 않음)
└─ data/                     게임이 읽는 데이터
   ├─ README.md              프로젝트에 연결하는 법
   ├─ stages.json            구간(스테이지 · 층 · 웨이브)마다 목표 시간을 적는 빈 틀
   └─ stages-plan.csv        엑셀로 여는 계획표
```

## 시작하는 법

1. 이 폴더 **안의 내용 전부**(숨김 파일 `.gitignore` 포함)를 내 게임 저장소의 맨 위 폴더, 즉 `.sln` 파일이 있는 폴더에 복사합니다.

   ```text
   MyGame/                ← 저장소 맨 위 (여기에 복사)
   ├─ MyGame.sln
   ├─ MyGame/             ← 프로젝트 폴더 (.csproj, .cs)
   ├─ docs/  prompts/  data/
   ├─ README.md
   └─ .gitignore
   ```

2. 이미 `.gitignore`가 있다면 덮어쓰지 말고, 이 템플릿의 `.gitignore` 내용을 아래에 붙여 넣습니다.
3. 이 README는 내 게임 소개(제목 · 한 줄 소개 · 조작법 · 실행 방법)로 바꿔 써도 됩니다.
4. GitHub Desktop에서 커밋합니다. `prompts/my/` 안의 파일이 **변경 목록에 보이지 않으면** 제대로 빠진 것입니다.

## 과제와 문서

| 과제 | 채울 문서 | 함께 고칠 것 |
| --- | --- | --- |
| 1. 설계 문서 · 실행 파일 · 포트폴리오 영상 | `docs/1-project-design.md` | `docs/images/` 그림 |
| 2. 플레이 타임 5 ~ 10분 이상 | `docs/2-playtime-data.md` | `data/` 파일, 게임이 데이터를 읽는 코드 |
| 3. 브랜치: 같은 사양, 다른 데이터 | `docs/3-branch-compare.md` | `v1` · `v2` 브랜치의 `data/` 파일 |

## 문서 쓰는 법

- VS Code에서 `.md` 파일을 열고 <kbd>Ctrl</kbd> + <kbd>Shift</kbd> + <kbd>V</kbd>를 누르면 미리보기(그림 포함)가 열립니다.
- `( )` 안의 안내 문장과 빈칸을 채우고, 다 쓰면 안내 문장은 지웁니다. `<!-- -->` 주석은 미리보기에 보이지 않습니다.
- 그림은 `docs/images`의 같은 이름 PNG를 덮어쓰면 문서에 바로 나타납니다. 더 넣으려면 파일을 추가하고 `![설명](images/파일이름.png)` 줄을 복사합니다.
- **코드는 내 프로젝트의 실제 코드**에서 옮깁니다. 파일 이름과 메서드 이름을 함께 적어 두면 발표 때 바로 찾아 보여 줄 수 있습니다.

## 제출 (발표 전)

`게임알고리즘 - 이름` 폴더를 만들어 아래처럼 담고, 폴더째 압축합니다. 자세한 내용은 과제 1 페이지를 봅니다.

```text
게임알고리즘 - 홍길동/
├─ 1_문서/        docs 폴더를 그대로 복사 (md + images)
├─ 2_실행파일/    bin\Release\net9.0 (또는 Debug) 폴더를 압축한 zip
└─ 3_영상/        편집을 마친 포트폴리오 영상 (mp4)
```

## 클래스 설계도 표기법 (UML)

| 그림 | 뜻 | 예 |
| --- | --- | --- |
| 실선 + 빈 삼각형 | 상속 (자식 → 부모) | `DungeonScene` → `Scene` |
| 점선 + 빈 삼각형 | 인터페이스 구현 | `ActCommand` → `ICommand` |
| 검은 마름모 + 실선 | 포함 (전체가 부분을 만들고 가진다) | `DungeonScene` ◆— `TileMap` |
| 실선 화살표 | 연관 (필드로 가리킨다) | `DungeonScene` → `GameState` |
| 점선 화살표 | 사용 · 생성 (잠깐 쓴다) | `DungeonScene` ⇢ `DungeonGenerator` |

상자 안: `+` public, `-` private, `#` protected · 추상 클래스는 이름을 기울여 쓰거나 «abstract», 인터페이스는 «interface»를 붙입니다.
