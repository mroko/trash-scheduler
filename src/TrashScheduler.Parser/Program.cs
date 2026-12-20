using System.Text;
using TrashScheduler.Core;
using TrashScheduler.Parser;

const string usage = """
    trash-parser build [file or folder]   Dry run: writes artifacts/schedule.json. Default: data/sources
    trash-parser publish                  Builds data/sources, shows the changes, asks, then pushes to GitHub
    trash-parser teryt <ULIC csv file>    Refreshes data/teryt-reda.json with Reda's streets
    """;

Console.OutputEncoding = Encoding.UTF8;
try
{
    var repository = Repository.Find(Directory.GetCurrentDirectory());
    switch (args)
    {
        case ["build"]:
            return BuildDryRun(repository, repository.Sources);
        case ["build", var path]:
            return BuildDryRun(repository, path);
        case ["publish"]:
            return Publish(repository);
        case ["teryt", var path]:
            var names = StreetCatalog.ReadUlic(path);
            HandFiles.Write(repository.Teryt, names);
            Console.WriteLine($"{names.Count} streets written to {repository.Teryt}");
            return 0;
        default:
            Console.WriteLine(usage);
            return 2;
    }
}
catch (Exception e) when (e is ParserException or InvalidScheduleException or IOException)
{
    Console.Error.WriteLine("ERROR: " + e.Message);
    return 1;
}

static int BuildDryRun(Repository repository, string path)
{
    var data = Build(repository, path);
    Save(repository.DryRun, data);
    Console.WriteLine($"\nDry run written to {repository.DryRun}");
    return 0;
}

static int Publish(Repository repository)
{
    var data = Build(repository, repository.Sources);
    var old = File.Exists(repository.Published) ? ScheduleJson.Read(File.ReadAllText(repository.Published)) : null;
    if (old is not null && ScheduleDiff.SameContent(old, data))
    {
        Console.WriteLine("\nNothing changed since the last publication.");
        return 0;
    }

    Console.WriteLine("\nChanges:");
    foreach (var line in ScheduleDiff.Describe(old, data))
        Console.WriteLine("  " + line);

    Console.Write("\nPublish to GitHub? Type yes: ");
    if (Console.ReadLine()?.Trim() != "yes")
    {
        Console.WriteLine("Not published.");
        return 1;
    }

    Save(repository.Published, data);
    repository.PushData("Publish schedule data");
    Console.WriteLine("Published.");
    return 0;
}

static ScheduleData Build(Repository repository, string path)
{
    var warnings = new List<string>();
    var rules = HandFiles.Read<StreetRules>(repository.StreetRules);
    var catalog = new StreetCatalog(HandFiles.Read<IReadOnlyList<string>>(repository.Teryt), rules.Aliases);
    var overrides = HandFiles.Read<IReadOnlyList<Override>>(repository.Overrides);
    var data = new ScheduleBuilder(catalog, rules, overrides, warnings.Add).Build(SourceFiles.Read(path, warnings.Add), DateTimeOffset.UtcNow);

    foreach (var area in data.Areas)
    {
        var periods = data.Coverage[area.Id].Select(r => $"{r.From:yyyy-MM-dd}..{r.To:yyyy-MM-dd}: {data.Collections[area.Id].Keys.Count(r.Contains)} days");
        Console.WriteLine($"{area.Name,-24} {string.Join(", ", periods)}");
    }

    var without = data.Streets.Where(s => s.Assignments.Count == 0).Select(s => s.Name).ToList();
    Console.WriteLine($"Streets: {data.Streets.Count}, without an area: {without.Count}{(without.Count > 0 ? " (" + string.Join(", ", without) + ")" : "")}");
    Console.WriteLine($"Overrides: {overrides.Count}");
    if (warnings.Count > 0)
        Console.WriteLine($"\nWarnings:\n  {string.Join("\n  ", warnings)}");
    return data;
}

static void Save(string path, ScheduleData data)
{
    Directory.CreateDirectory(Path.GetDirectoryName(path)!);
    File.WriteAllText(path, ScheduleJson.Write(data) + "\n");
}
