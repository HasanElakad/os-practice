using System.Text.Json;
using System.Text.Json.Serialization;

namespace OSPractice.Core;

/// <summary>Port of macos/PracticeLog.swift.</summary>
public enum Lecture { Scheduling, Deadlock, IoDevices }

public static class LectureInfo
{
    public static readonly Lecture[] All = [Lecture.Scheduling, Lecture.Deadlock, Lecture.IoDevices];

    public static string Name(this Lecture lecture) => lecture switch
    {
        Lecture.Scheduling => "CPU Scheduling",
        Lecture.Deadlock => "Deadlock",
        _ => "I/O Devices",
    };

    public static int Methods(this Lecture lecture) => lecture switch
    {
        Lecture.Scheduling => AlgorithmInfo.All.Length,
        Lecture.Deadlock => DeadlockModeInfo.All.Length,
        _ => DiskInfo.All.Length,
    };

    public static int Questions(this Lecture lecture) => lecture switch
    {
        Lecture.Scheduling => LectureQuestion.Scheduling.Count,
        Lecture.Deadlock => DeadlockProblem.LectureQuestions.Count,
        _ => DiskLectureQuestion.All.Count,
    };

    public static string Detail(this Lecture lecture) => lecture switch
    {
        Lecture.Scheduling => "Build Gantt charts and manage ready queues.",
        Lecture.Deadlock => "Trace resource graphs and find safe sequences.",
        _ => "Plot disk head paths and calculate movement.",
    };
}

public sealed record CpuPlacement(string Step, int? Previous);

public sealed record CpuAttempt(
    Algorithm Algorithm,
    Exercise Exercise,
    HashSet<InputColumn> Columns,
    QueuePolicy[] Policies,
    bool Example,
    Dictionary<string, int> Answers,
    Dictionary<string, int> Checked,
    List<CpuPlacement> Edits,
    bool Deferred)
{
    [JsonIgnore]
    public Job[] Jobs => ProblemTable.Inputs(Exercise.Jobs, Columns, Algorithm);

    [JsonIgnore]
    public Simulation Simulation =>
        Simulation.Run(Algorithm, Jobs, Columns.Contains(InputColumn.Priority), Policies);
}

public sealed record ResourceAttempt(
    DeadlockProblem Problem,
    List<int> Steps,
    string[][] Need,
    HashSet<int> CheckedRows,
    bool? Verdict,
    bool Deferred,
    bool Checked,
    string Message);

public sealed record DiskAttempt(
    DiskAlgorithm Algorithm,
    DiskProblem Problem,
    bool Lecture,
    List<int> Choices,
    List<List<int>> Edits,
    HashSet<int> Checked,
    bool Deferred);

public sealed record Attempt(
    CpuAttempt? Cpu = null,
    ResourceAttempt? Resources = null,
    DiskAttempt? Disk = null)
{
    public static Attempt ForCpu(CpuAttempt attempt) => new(Cpu: attempt);
    public static Attempt ForResources(ResourceAttempt attempt) => new(Resources: attempt);
    public static Attempt ForDisk(DiskAttempt attempt) => new(Disk: attempt);

    [JsonIgnore]
    public Lecture Lecture =>
        Cpu is not null ? Lecture.Scheduling
        : Resources is not null ? Lecture.Deadlock
        : Lecture.IoDevices;

    [JsonIgnore]
    public string Method =>
        Cpu is not null ? Cpu.Algorithm.Title() + (Cpu.Columns.Contains(InputColumn.Priority) ? " + Priority" : "")
        : Resources is not null ? Resources.Problem.Mode.Title()
        : Disk is not null ? Disk.Algorithm.Title()
        : "";

    [JsonIgnore]
    public string Title =>
        Cpu is not null ? Cpu.Exercise.Title
        : Resources is not null ? Resources.Problem.Title + (Resources.Problem.Slide is int s ? $" · Slide {s}" : "")
        : Disk is not null ? Disk.Problem.Title
        : "";
}

public sealed record PracticeRecord(
    Guid Id,
    DateTimeOffset Date,
    Attempt Attempt,
    bool Solved,
    string Progress,
    List<string> Mistakes,
    bool Assisted);

public sealed class PracticeLog
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = false,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    private readonly string path;
    private List<PracticeRecord> records = [];

    public IReadOnlyList<PracticeRecord> Records => records;
    public bool SaveFailed { get; private set; }
    public event Action? Changed;

    public static string DefaultPath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OS Practice", "history-v1.json");

    public PracticeLog(string? filePath = null)
    {
        path = filePath ?? DefaultPath;
        try
        {
            if (File.Exists(path))
            {
                var json = File.ReadAllText(path);
                records = JsonSerializer.Deserialize<List<PracticeRecord>>(json, JsonOptions) ?? [];
            }
        }
        catch
        {
            records = [];
            SaveFailed = File.Exists(path);
        }
    }

    public void Save(Guid id, Attempt attempt, bool solved, string progress, string? mistake = null, bool assisted = false)
    {
        var previous = records.FirstOrDefault(r => r.Id == id);
        var mistakes = previous is not null ? new List<string>(previous.Mistakes) : [];
        if (mistake is not null) mistakes.Add(mistake);
        var item = new PracticeRecord(
            id,
            DateTimeOffset.Now,
            attempt,
            solved,
            progress,
            mistakes,
            assisted || previous?.Assisted == true);
        records = [item, .. records.Where(r => r.Id != id).Take(99)];
        Persist();
        Changed?.Invoke();
    }

    public void Remove(Guid id)
    {
        records = records.Where(r => r.Id != id).ToList();
        Persist();
        Changed?.Invoke();
    }

    private void Persist()
    {
        try
        {
            var dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            var temp = path + ".tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(records, JsonOptions));
            File.Move(temp, path, overwrite: true);
            SaveFailed = false;
        }
        catch
        {
            SaveFailed = true;
        }
    }
}
