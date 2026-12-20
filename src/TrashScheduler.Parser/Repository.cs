using System.Diagnostics;

namespace TrashScheduler.Parser;

/// <summary>The local copy of the GitHub repository with the data files.</summary>
public sealed class Repository(string root)
{
    public string Sources => Path.Combine(root, "data", "sources");
    public string Overrides => Path.Combine(root, "data", "overrides.json");
    public string StreetRules => Path.Combine(root, "data", "street-rules.json");
    public string Teryt => Path.Combine(root, "data", "teryt-reda.json");
    public string Published => Path.Combine(root, "data", "published", "schedule.json");
    public string DryRun => Path.Combine(root, "artifacts", "schedule.json");

    public static Repository Find(string start)
    {
        for (var folder = new DirectoryInfo(start); folder is not null; folder = folder.Parent)
        {
            if (File.Exists(Path.Combine(folder.FullName, "TrashScheduler.slnx")))
                return new Repository(folder.FullName);
        }

        throw new ParserException("Run this inside the trash-scheduler folder.");
    }

    /// <summary>Commits and pushes the data folder only; other changes are left alone.</summary>
    public void PushData(string message)
    {
        Git("add", "--", "data");
        Git("commit", "-m", message, "--", "data");
        Git("push");
    }

    private void Git(params string[] arguments)
    {
        var start = new ProcessStartInfo("git", arguments) { WorkingDirectory = root };
        using var process = Process.Start(start) ?? throw new ParserException("git could not be started.");
        process.WaitForExit();
        if (process.ExitCode != 0)
            throw new ParserException($"\"git {arguments[0]}\" failed, see the message above. Nothing after this step was done.");
    }
}
