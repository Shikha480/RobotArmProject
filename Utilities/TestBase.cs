using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace RobotArmProject.Helpers;

public abstract class TestBase
{

    protected static string ResolveInput(string candidate)
        => Resolve(candidate, fileEnv: "ROBOT_INPUT",  dirEnv: "ROBOT_DATA_DIR",   defaultDirName: "Data");

    protected static string ResolveOutput(string candidate)
        => Resolve(candidate, fileEnv: "ROBOT_OUTPUT", dirEnv: "ROBOT_OUTPUT_DIR", defaultDirName: "Output");

    protected static string ResolveResults(string candidate)
        => Resolve(candidate, fileEnv: "ROBOT_RESULTS", dirEnv: "ROBOT_OUTPUT_DIR", defaultDirName: "Output");

    protected static string ProjectRoot()
    {
        var dir = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
        for (int i = 0; i < 6 && dir != null; i++)
        {
            if (File.Exists(Path.Combine(dir.FullName, "RobotArmProject.csproj")) ||
                Directory.Exists(Path.Combine(dir.FullName, "Features")))
                return dir.FullName;
            dir = dir.Parent!;
        }
        return Path.GetFullPath(Path.Combine(TestContext.CurrentContext.TestDirectory, "..", "..", ".."));
    }

    private static string Resolve(string candidate, string fileEnv, string dirEnv, string defaultDirName)
    {
        var fileOverride = Environment.GetEnvironmentVariable(fileEnv);
        if (!string.IsNullOrWhiteSpace(fileOverride))
            return Path.GetFullPath(fileOverride);

        if (Path.IsPathRooted(candidate))
            return candidate;

        var baseDir = Environment.GetEnvironmentVariable(dirEnv);
        if (string.IsNullOrWhiteSpace(baseDir))
            baseDir = Path.Combine(ProjectRoot(), defaultDirName);

        Directory.CreateDirectory(baseDir);
        return Path.Combine(baseDir, candidate);
    }


    protected static void WaitExists(string path, int timeoutMs = 5000, int pollMs = 100)
    {
        var deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
        while (DateTime.UtcNow < deadline)
        {
            if (File.Exists(path)) return;
            Thread.Sleep(pollMs);
        }
        throw new AssertionException($"Timed out waiting for file: {path}");
    }

    protected readonly record struct Pt(double X, double Y)
    {
        public override string ToString()
            => $"({X.ToString("0.###", CultureInfo.InvariantCulture)}, {Y.ToString("0.###", CultureInfo.InvariantCulture)})";
    }

    private static readonly Regex Pair = new(
        @"\(\s*([+-]?(?:\d+\.?\d*|\d*\.\d+))\s*,\s*([+-]?(?:\d+\.?\d*|\d*\.\d+))\s*\)",
        RegexOptions.Compiled);

    protected static IEnumerable<Pt> ParseAll(string text)
        => Pair.Matches(text).Select(m =>
           new Pt(double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture),
                  double.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture)));


    protected static IEnumerable<Pt> ParseSection(string text, string header)
    {
        var m = Regex.Match(text, header + @"\s*\n([^\n]+)", RegexOptions.Multiline);
        return m.Success ? ParseAll(m.Groups[1].Value) : Array.Empty<Pt>();
    }

    protected static (double minX, double maxX, double minY, double maxY) Bounds(IReadOnlyList<Pt> rect)
        => (rect.Min(p => p.X), rect.Max(p => p.X), rect.Min(p => p.Y), rect.Max(p => p.Y));

    protected static bool In((double minX, double maxX, double minY, double maxY) b, Pt p)
        => p.X >= b.minX && p.X <= b.maxX && p.Y >= b.minY && p.Y <= b.maxY;

    protected static bool Same(Pt a, Pt b, double tol = 1e-6)
        => Math.Abs(a.X - b.X) <= tol && Math.Abs(a.Y - b.Y) <= tol;


    protected static void WriteResults(string path, IEnumerable<Pt> expectedInside, IEnumerable<Pt> actualAll, bool pass)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        using var sw = new StreamWriter(path, false, Encoding.UTF8);
        sw.WriteLine("Expected visited points");
        sw.WriteLine(List(expectedInside));
        sw.WriteLine("Actual visited points");
        sw.WriteLine(List(actualAll));
        sw.WriteLine("Test result (PASS / FAIL)");
        sw.WriteLine(pass ? "PASS" : "FAIL");
    }

    protected static string List(IEnumerable<Pt> pts)
        => "[" + string.Join(", ", pts.Select(p => p.ToString())) + "]";


    protected static List<Pt> FindOutsidePoints(string inputPath, string outputPath)
    {
        var inputText  = File.ReadAllText(inputPath);
        var outputText = File.ReadAllText(outputPath);

        var rect   = ParseSection(inputText, "Rectangle").ToList();
        var bounds = Bounds(rect);
        var actual = ParseAll(outputText).ToList();

        return actual.Where(p => !In(bounds, p)).ToList();
    }

    protected static List<Pt> FindMissingExpectedPoints(string inputPath, string outputPath)
    {
        var inputText  = File.ReadAllText(inputPath);
        var outputText = File.ReadAllText(outputPath);

        var rect = ParseSection(inputText, "Rectangle").ToList();
        var bounds = Bounds(rect);

        var expectedInside = ParseSection(inputText, "Points").Where(p => In(bounds, p)).ToList();
        var actual         = ParseAll(outputText).ToList();

        return expectedInside.Where(e => !actual.Any(a => Same(a, e))).ToList();
    }

    protected static void AppendFailureDetails(string resultsPath, string title, IEnumerable<Pt> points)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(resultsPath))!);
        using var sw = new StreamWriter(resultsPath, append: true, Encoding.UTF8);
        sw.WriteLine();
        sw.WriteLine($"Failure details — {title}");
        sw.WriteLine(List(points));
    }


    protected static bool VerifyAndWrite(string inputPath, string outputPath, string resultsPath)
    {
        var inputText  = File.ReadAllText(inputPath);
        var outputText = File.ReadAllText(outputPath);

        var rect = ParseSection(inputText, "Rectangle").ToList();
        Assert.That(rect.Count == 4, "Rectangle must have 4 corner points");
        var bounds = Bounds(rect);

        var expectedInside = ParseSection(inputText, "Points").Where(p => In(bounds, p)).ToList();
        var actualAll      = ParseAll(outputText).ToList();

        bool allActualInside    = actualAll.All(p => In(bounds, p));
        bool allExpectedVisited = expectedInside.All(e => actualAll.Any(a => Same(a, e)));
        bool pass = allActualInside && allExpectedVisited;


        WriteResults(resultsPath, expectedInside, actualAll, pass);

        if (!pass)
        {
            var outside = actualAll.Where(p => !In(bounds, p)).ToList();
            var missing = expectedInside.Where(e => !actualAll.Any(a => Same(a, e))).ToList();

            if (outside.Count > 0)
            {
                Console.Error.WriteLine("[Rule A] Outside rectangle: " + List(outside));
                AppendFailureDetails(resultsPath, "Outside points (in Actual, outside Rectangle)", outside);
            }
            if (missing.Count > 0)
            {
                Console.Error.WriteLine("[Rule B] Missing expected in-bounds: " + List(missing));
                AppendFailureDetails(resultsPath, "Missing expected in-bounds points", missing);
            }
        }

        return pass;
    }

    protected static string RunTag() => DateTime.UtcNow.ToString("yyyyMMdd_HHmmssfff");

    protected static string VersionPath(string path, string suffix)
    {
        var dir  = Path.GetDirectoryName(path)!;
        var name = Path.GetFileNameWithoutExtension(path);
        var ext  = Path.GetExtension(path);
        Directory.CreateDirectory(dir);
        return Path.Combine(dir, $"{name}{suffix}{ext}");
    }

    protected static string EnsureUniquePath(string path)
    {
        if (!File.Exists(path)) return path;
        var dir  = Path.GetDirectoryName(path)!;
        var name = Path.GetFileNameWithoutExtension(path);
        var ext  = Path.GetExtension(path);
        int i = 1;
        string candidate;
        do
        {
            candidate = Path.Combine(dir, $"{name}_{i}{ext}");
            i++;
        } while (File.Exists(candidate));
        return candidate;
    }

    protected static string MakeVersionedCopy(string sourcePath, string suffix)
    {
        var dest = EnsureUniquePath(VersionPath(sourcePath, suffix));
        File.Copy(sourcePath, dest, overwrite: false);
        return dest;
    }

    protected static (bool pass, string outputPath, string resultsPath)
        VerifyRun(string inputPath, string baseOutputPath, string baseResultsPath, int waitMs = 5000)
    {
        
        WaitExists(baseOutputPath, timeoutMs: waitMs);
        var tag = "_" + RunTag();
        var versionedOutput  = MakeVersionedCopy(baseOutputPath, tag);
        var versionedResults = EnsureUniquePath(VersionPath(baseResultsPath, tag));
        var pass = VerifyAndWrite(inputPath, versionedOutput, versionedResults);

        return (pass, versionedOutput, versionedResults);
    }
}
