# data — 게임이 읽는 데이터

코드에 박혀 있던 숫자 중 **구간(스테이지 · 층 · 웨이브)마다 달라지는 값**을 이 폴더의 JSON 파일로 옮깁니다.
과제 3에서 `v1` · `v2` 브랜치가 서로 다른 것은 **이 폴더뿐**이어야 합니다.

| 파일 | 하는 일 |
| --- | --- |
| `stages.json` | 게임이 읽는 파일. `targetMinutes`(한 판 목표)와 구간마다 `targetSeconds`(구간 목표)를 적고, 내 게임의 값을 더합니다. 이름은 바꿔도 됩니다 (예: `floors.json`, `waves.json`). |
| `stages-plan.csv` | 엑셀로 여는 계획표. 목표 시간과 값을 표로 맞춰 본 뒤 `stages.json`에 옮깁니다. |

## 규칙

- 구간마다 `targetSeconds`를 적고, **합이 `targetMinutes` × 60**이 되게 맞춥니다.
- 키 이름은 영어 camelCase로 씁니다 (`targetSeconds`, `enemyCount`). C# 속성은 첫 글자만 대문자로 같은 이름 (`TargetSeconds`).
- JSON에는 주석을 쓸 수 없습니다. 값의 뜻은 `docs/2-playtime-data.md` 3장 표에 적습니다.
- JSON에 키를 더하면 `StageDef`에도 같은 이름의 속성을 더합니다. 아래 읽는 코드는 클래스에 없는 키를 오류로 알려 줍니다 (오타를 잡기 위해).
- 값을 바꾼 뒤에는 **다시 빌드**해야 실행 폴더로 복사됩니다.

## 1. 프로젝트에 연결하기

솔루션 탐색기에서 내 프로젝트를 더블클릭해 `.csproj`를 열고, `</Project>` 바로 위에 붙여 넣습니다.
`data` 폴더가 `.sln` 옆(프로젝트 폴더의 한 칸 위)에 있다는 뜻입니다.

```xml
<ItemGroup>
  <None Include="..\data\*.json" Link="data\%(Filename)%(Extension)" CopyToOutputDirectory="PreserveNewest" />
</ItemGroup>
```

빌드하면 `bin\Debug\net9.0\data\stages.json`이 생깁니다. 솔루션 탐색기에는 `data` 폴더가 바로 가기 표시와 함께 보입니다.

## 2. 읽는 코드

새 파일 `GameData.cs`를 만들고 붙여 넣은 뒤, `StageDef`에 내 게임의 값을 더합니다.

```csharp
using System.Text.Json;

/// <summary>구간 하나: stages.json의 stages 한 줄.</summary>
class StageDef
{
    public int Stage { get; set; }
    public int TargetSeconds { get; set; }
    // 내 게임의 값을 여기에 더합니다. 예: public int EnemyCount { get; set; }
}

/// <summary>stages.json 파일 전체.</summary>
class StageTable
{
    public int TargetMinutes { get; set; }
    public List<StageDef> Stages { get; set; } = new List<StageDef>();
}

/// <summary>게임이 시작할 때 한 번 읽어 두는 데이터. 구간 번호는 1부터.</summary>
static class GameData
{
    public static StageTable Table { get; private set; } = new StageTable();

    public static StageDef Stage(int stage)
    {
        return Table.Stages[stage - 1];
    }

    public static void Load()
    {
        string path = Path.Combine(AppContext.BaseDirectory, "data", "stages.json");
        var options = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            // 클래스에 없는 키(오타)가 있으면 조용히 0이 되지 않고 오류로 알려 준다
            UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow,
        };
        StageTable? table = JsonSerializer.Deserialize<StageTable>(File.ReadAllText(path), options);
        if (table == null || table.Stages.Count == 0)
            throw new InvalidDataException(path + ": stages가 비어 있습니다");
        Table = table;
    }
}
```

`Program.cs`의 맨 처음에서 한 번 부릅니다. 파일이 없거나 JSON이 깨졌으면 이유를 보여 주고 끝냅니다.

```csharp
try
{
    GameData.Load();
}
catch (Exception e) when (e is IOException || e is System.Text.Json.JsonException || e is InvalidDataException)
{
    Console.WriteLine("데이터를 읽지 못했습니다: " + e.Message);
    if (!Console.IsInputRedirected) Console.ReadKey(true);   // 창이 바로 닫히지 않게
    return;
}
```

게임 코드에서는 박혀 있던 숫자 대신 `GameData.Stage(지금 구간).EnemyCount`처럼 읽습니다.
