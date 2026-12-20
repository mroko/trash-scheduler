namespace TrashScheduler.Parser;

public static class SourceFiles
{
    private static readonly string[] Images = [".jpg", ".jpeg", ".png"];

    public static IReadOnlyList<SourceMonth> Read(string path, Action<string> warn)
    {
        if (Directory.Exists(path))
            return Directory.GetFiles(path).Order(StringComparer.Ordinal).SelectMany(f => ReadFile(f, warn, inFolder: true)).ToList();
        if (File.Exists(path))
            return ReadFile(path, warn, inFolder: false);
        throw new ParserException($"Not found: {path}");
    }

    private static IReadOnlyList<SourceMonth> ReadFile(string path, Action<string> warn, bool inFolder)
    {
        var extension = Path.GetExtension(path).ToLowerInvariant();
        if (extension == ".xlsx")
            return ExcelReader.Read(path, warn);
        if (extension == ".pdf")
            return PdfReader.Read(path);

        var problem = Images.Contains(extension)
            ? $"{Path.GetFileName(path)}: images can't be read. Enter the changes in data/overrides.json"
            : $"{Path.GetFileName(path)}: only xlsx and pdf files can be read";
        if (!inFolder)
            throw new ParserException(problem + ".");
        warn(problem + ", skipped");
        return [];
    }
}
