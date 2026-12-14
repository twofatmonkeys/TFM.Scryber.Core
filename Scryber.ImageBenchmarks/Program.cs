using System.Diagnostics;
using System.Globalization;
using Scryber.Components;
using Path = System.IO.Path;

// Renders one A4 document per corpus image and reports the median render time and the PDF size.
//
//   dotnet run -c Release --project Scryber.ImageBenchmarks -- <corpus out folder> <results.md> [iterations] [only]
//
// [only] limits the run to one image, by its path relative to the corpus folder (for example
// L/photo_rgb.png), so a comparison can alternate builds image by image in fresh processes.
//
// Scryber caches decoded images process-wide by path, so every render gets its own copy of the
// image under a unique name, made before timing starts; otherwise only the first render would
// decode anything.
if (args.Length < 2)
{
    Console.Error.WriteLine("Usage: <corpus out folder> <results.md> [iterations]");
    return 1;
}

string corpus = Path.GetFullPath(args[0]);
string results = Path.GetFullPath(args[1]);
int iterations = args.Length > 2 ? int.Parse(args[2], CultureInfo.InvariantCulture) : 10;
string? only = args.Length > 3 ? args[3].Replace('\\', '/') : null;
const int Warmup = 2;

string scratch = Path.Combine(Path.GetTempPath(), "scryber-image-bench-" + Environment.ProcessId);
Directory.CreateDirectory(scratch);

var rows = new List<string>();
try
{
    foreach (var file in Directory.EnumerateFiles(corpus, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
    {
        string name = Path.GetRelativePath(corpus, file).Replace('\\', '/');
        if (only is not null && !string.Equals(name, only, StringComparison.OrdinalIgnoreCase))
            continue;

        var copies = new List<string>();
        for (int i = 0; i < Warmup + iterations; i++)
        {
            // A name unique to this render: corpus folders hold files of the same name at
            // different sizes, and a repeated name would be served from Scryber's cache.
            string copy = Path.Combine(scratch, Guid.NewGuid().ToString("N") + Path.GetExtension(file));
            File.Copy(file, copy, overwrite: true);
            copies.Add(copy);
        }

        var times = new List<double>();
        long size = 0;
        string? error = null;
        for (int i = 0; i < copies.Count; i++)
        {
            try
            {
                var timer = Stopwatch.StartNew();
                size = Render(copies[i]);
                timer.Stop();
                if (i >= Warmup)
                    times.Add(timer.Elapsed.TotalMilliseconds);
            }
            catch (Exception e)
            {
                error = e.GetType().Name + ": " + e.Message.Split('\n')[0];
                break;
            }
        }

        foreach (var copy in copies)
            File.Delete(copy);

        string row = error is null
            ? $"| {name} | {Median(times):F1} | {times.Min():F1} | {size:N0} |"
            : $"| {name} | failed | | {error} |";
        rows.Add(row);
        Console.WriteLine(row);
    }
}
finally
{
    Directory.Delete(scratch, recursive: true);
}

var lines = new List<string>
{
    $"Scryber end-to-end image benchmark, {DateTime.Now:yyyy-MM-dd HH:mm}, {Environment.ProcessorCount} logical cores, .NET {Environment.Version}, {iterations} timed renders per file after {Warmup} warm-up renders.",
    "",
    "| Image | Median ms | Min ms | PDF bytes |",
    "|---|---:|---:|---:|",
};
lines.AddRange(rows);
File.WriteAllLines(results, lines);
return 0;

static long Render(string imagePath)
{
    string html = $$"""
        <!DOCTYPE html>
        <html xmlns="http://www.w3.org/1999/xhtml">
        <head><style>@page { size: A4; margin: 10mm; } img { width: 100%; }</style></head>
        <body><img src="{{imagePath.Replace('\\', '/')}}" /></body>
        </html>
        """;
    using var reader = new StringReader(html);
    using var doc = Document.ParseDocument(reader, Scryber.ParseSourceType.DynamicContent);
    using var output = new MemoryStream();
    doc.SaveAsPDF(output);

    // Scryber leaves out an image it cannot load rather than failing, which would look like a
    // very fast render. A document holding the image cannot be smaller than its smallest form.
    if (output.Length < 2048)
        throw new InvalidOperationException($"The PDF is only {output.Length} bytes, so the image was not embedded.");
    return output.Length;
}

static double Median(List<double> values)
{
    var sorted = values.Order().ToList();
    int mid = sorted.Count / 2;
    return sorted.Count % 2 == 1 ? sorted[mid] : (sorted[mid - 1] + sorted[mid]) / 2;
}
