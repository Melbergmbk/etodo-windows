using Etodo.Core.Processes;
using Etodo.Core.Tests.Fakes;
using Etodo.Core.Tools;

namespace Etodo.Core.Tests.Tools;

public abstract class ManagerTestBase
{
    protected const string V1 = "3.12.1+20260101", V2 = "3.12.2+20260102";

    protected static string TempRoot()
    {
        var d = Path.Combine(Path.GetTempPath(), $"etodo-m-{Guid.NewGuid():N}");
        Directory.CreateDirectory(d);
        return d;
    }

    protected static string? Current(string root, string folder)
    {
        var f = Path.Combine(root, "tools", folder, "current");
        return File.Exists(f) ? File.ReadAllText(f).Trim() : null;
    }

    protected static List<string> Dirs(string root, string folder)
    {
        var d = Path.Combine(root, "tools", folder);
        return Directory.Exists(d) ? [.. Directory.GetDirectories(d).Select(x => Path.GetFileName(x)).Where(n => !n.StartsWith('.')).Order()] : [];
    }

    protected static ToolStatus StatusOf(ToolManager m, ToolKind k) => m.Status().Single(s => s.Kind == k);

    protected static async Task<ErrorKind> KindOf(Func<Task> act) =>
        (await Assert.ThrowsAsync<UserFacingException>(act)).Error.Kind;

    /// Sahte taşınabilir Python: `tools\python\<v>\python.exe` + `current`.
    protected static void FakePython(string root, string v = "3.12.1")
    {
        var dir = Path.Combine(root, "tools", "python", v);
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "python.exe"), "x");
        File.WriteAllText(Path.Combine(root, "tools", "python", "current"), v);
    }

    protected static void PublishPython(FakeFetcher f, string version) =>
        ReleaseFixtures.PublishPython(f, version, ReleaseFixtures.TarGz([("python/python.exe", "py")]));

    /// pip başarılı (yolunda `failPipIn` geçen Python'da başarısız); gallery_dl 1.0.0, diğerleri "ok" der.
    protected static HybridRunner PyRunner(string? failPipIn = null) => new((exe, a) =>
    {
        if (a.Contains("pip") && failPipIn is not null && exe.Contains(failPipIn)) return HybridRunner.Fail("pip fail");
        if (a.Contains("gallery_dl")) return HybridRunner.Ok("1.0.0\n");
        return HybridRunner.Ok("ok\n");
    });

    /// Yalnız deno sağlık kontrolü başarılı (yolunda `failingVersion` geçende başarısız); pip yok.
    protected static HybridRunner DenoRunner(string? failingVersion = null) => new((exe, a) =>
        Path.GetFileName(exe) == "deno.exe" && a is ["--version"]
        && (failingVersion is null || !exe.Contains(Path.DirectorySeparatorChar + failingVersion + Path.DirectorySeparatorChar))
            ? HybridRunner.Ok("ok\n") : HybridRunner.Fail("no script"));

    protected static ToolManager Manager(string root, FakeFetcher f, IProcessRunner r) => new(root, f, r);

    protected static async Task WaitFor(Func<bool> cond, int ms = 2000)
    {
        for (var w = 0; w < ms && !cond(); w += 10) await Task.Delay(10);
    }
}
