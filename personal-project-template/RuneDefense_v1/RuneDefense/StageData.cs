using System.Globalization;
using System.Text.Json;

sealed class StageSpec
{
    public int Stage { get; set; }
    public int TargetSeconds { get; set; }
    public int BaseCount { get; set; }
    public int CountStep { get; set; }
    public float SpawnInterval { get; set; }
    public float HpMultiplier { get; set; }
    public int SpecialEach { get; set; }
    public float BossHpMultiplier { get; set; } = 1;
}

sealed class StageData
{
    public int TargetMinutes { get; set; }
    public StageSpec[] Stages { get; set; } = [];

    public static StageData Load()
    {
        string path = Path.Combine(AppContext.BaseDirectory, "data", "stages.json");
        var data = JsonSerializer.Deserialize<StageData>(File.ReadAllText(path))
            ?? throw new InvalidDataException("Invalid stages.json");
        if (data.Stages.Length != 5 || data.Stages.Sum(s => s.TargetSeconds) != data.TargetMinutes * 60)
            throw new InvalidDataException("Expected five stages and matching time targets");
        for (int i = 0; i < data.Stages.Length; i++)
        {
            var s = data.Stages[i];
            if (s.Stage != i + 1 || s.TargetSeconds <= 0 || s.BaseCount <= 3 * s.SpecialEach ||
                s.SpecialEach < 1 || s.CountStep < 0 || s.SpawnInterval <= 0 || s.HpMultiplier <= 0 || s.BossHpMultiplier <= 0)
                throw new InvalidDataException("Invalid stage values");
        }
        return data;
    }
}

static class PlayLog
{
    public static void Append(double seconds, double[] stages, int wave, bool won, Progress progress)
    {
        string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RuneDefense");
        Directory.CreateDirectory(folder);
        string path = Path.Combine(folder, "playlog-v3.csv");
        if (!File.Exists(path))
            File.WriteAllText(path, "date,result,wave,totalSeconds,stage1,stage2,stage3,stage4,stage5,power,vitality,fortification,engineering\n");
        string F(double value) => value.ToString("0.00", CultureInfo.InvariantCulture);
        File.AppendAllText(path, $"{DateTimeOffset.Now:O},{(won ? "clear" : "fail")},{wave},{F(seconds)}," +
            string.Join(",", stages.Select(F)) + $",{progress.Power},{progress.Vitality},{progress.Fortification},{progress.Engineering}" + Environment.NewLine);
    }
}
