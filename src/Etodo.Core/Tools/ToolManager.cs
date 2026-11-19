using System.Globalization;
using Etodo.Core.Processes;

namespace Etodo.Core.Tools;

/// Araçların kurulumu, güncellenmesi ve geri dönmesi. İndirme sürerken araç takası yapılmaz;
/// aynı anda tek iş (kurulum, güncelleme ya da geri dönme) çalışır.
public sealed class ToolManager : IToolManager
{
    private readonly ToolInstaller _installer;
    private readonly IProcessRunner _runner;
    private readonly IHttpFetcher _fetcher;
    private readonly string _lastCheckFile;

    private readonly object _gate = new();
    private TaskCompletionSource _changed = NewSignal();
    private int _downloads;
    private bool _swapping, _working;
    private Task<IReadOnlyList<ToolKind>>? _updateTask;

    /// Kurulum, güncelleme ve geri dönme kaydı; uygulama indirme bitişlerini de buraya yazar.
    public ActivityLog Log { get; }

    public ToolManager(string root, IHttpFetcher fetcher, IProcessRunner runner)
    {
        _installer = new ToolInstaller(root, fetcher, runner);
        _runner = runner;
        _fetcher = fetcher;
        Log = new ActivityLog(Path.Combine(root, "activity.json"));
        _lastCheckFile = Path.Combine(root, "last-check");
    }

    private string Tools => _installer.ToolsDir;
    private string CurrentDir(ToolKind k) => Path.Combine(_installer.KindDir(k), _installer.CurrentVersion(k) ?? "current");
    private string PythonExe => Path.Combine(CurrentDir(ToolKind.Python), "python.exe");
    private string StateFile(ToolKind k) => Path.Combine(_installer.KindDir(k), "state");

    /// yt-dlp ve gallery-dl doğrudan Python modülü olarak çalışır (sarmalayıcı .cmd konsol penceresi açardı).
    public ToolPaths Paths => new(
        new ToolCommand(PythonExe, ["-I", "-X", "utf8", "-m", ToolKind.YtDlp.PythonModule()]),
        new ToolCommand(PythonExe, ["-I", "-X", "utf8", "-m", ToolKind.GalleryDl.PythonModule()]),
        CurrentDir(ToolKind.Ffmpeg),
        Path.Combine(CurrentDir(ToolKind.Deno), "deno.exe"));

    // Durum

    private sealed record PipState(string Python, string Version, string? Previous);

    private PipState? ReadPipState(ToolKind k)
    {
        try
        {
            var lines = File.ReadAllLines(StateFile(k)).Where(l => l.Length > 0).ToList();
            return lines.Count >= 2 ? new(lines[0], lines[1], lines.Count >= 3 ? lines[2] : null) : null;
        }
        catch (IOException) { return null; }
        catch (UnauthorizedAccessException) { return null; }
    }

    /// Önceki sürüm verilmezse: sürüm değiştiyse eskisi, değişmediyse kayıtlı önceki saklanır.
    private void WritePipState(ToolKind k, string python, string version, string? previous = null)
    {
        var old = ReadPipState(k);
        var keep = previous ?? (old is null ? null : old.Version != version ? old.Version : old.Previous);
        WriteAtomic(StateFile(k), $"{python}\n{version}\n" + (keep is null ? "" : $"{keep}\n"));
    }

    private static void WriteAtomic(string file, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        var tmp = file + $".{Guid.NewGuid():N}.tmp";
        File.WriteAllText(tmp, text);
        File.Move(tmp, file, overwrite: true);
    }

    /// Son başarılı (internete ulaşılan) güncelleme kontrolü.
    public DateTimeOffset? LastCheck()
    {
        try
        {
            return DateTimeOffset.TryParse(File.ReadAllText(_lastCheckFile).Trim(), CultureInfo.InvariantCulture,
                DateTimeStyles.RoundtripKind, out var d) ? d : null;
        }
        catch (IOException) { return null; }
    }

    public IReadOnlyList<ToolStatus> Status() => [.. Enum.GetValues<ToolKind>().Select(StatusOf)];

    private ToolStatus StatusOf(ToolKind kind)
    {
        if (kind.IsPip())
        {
            var state = ReadPipState(kind);
            var python = _installer.CurrentVersion(ToolKind.Python);
            // Durum dosyası yalnız sağlık kontrolü geçince yazılır.
            var ready = python is not null && File.Exists(PythonExe) && state is not null && state.Python == python;
            return new(kind, state?.Version, ready, kind.Source(), ready, ready && state!.Previous is not null);
        }
        var v = _installer.CurrentVersion(kind);
        var present = v is not null && kind.Executables().All(e => File.Exists(Path.Combine(_installer.KindDir(kind), v, e)));
        return new(kind, v, present, kind.Source(), present && _installer.IsVerified(kind, v!),
            v is not null && _installer.KeptVersion(kind) is not null);
    }

    // Eşzamanlılık: indirme sayacı, takas bayrağı, tek iş

    private static TaskCompletionSource NewSignal() => new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// Koşul sağlanınca (kilit altında, arada bekleme olmadan) `take` uygulanır.
    private async Task WaitUntil(Func<bool> condition, Action take)
    {
        while (true)
        {
            Task wait;
            lock (_gate)
            {
                if (condition()) { take(); return; }
                wait = _changed.Task;
            }
            await wait;
        }
    }

    private void NotifyLocked()
    {
        var old = _changed;
        _changed = NewSignal();
        old.TrySetResult();
    }

    private void Notify() { lock (_gate) NotifyLocked(); }

    /// İndirme sürerken araç takası bekletilir; takas sürerken yeni indirme başlamaz.
    public Task BeginDownloadAsync() => WaitUntil(() => !_swapping, () => _downloads++);

    public void EndDownload()
    {
        lock (_gate)
        {
            _downloads = Math.Max(0, _downloads - 1);
            NotifyLocked();
        }
    }

    /// Yalnız testler için: sayaç 0'a inip bekleyenler uyanmadan hemen yeniden artar.
    internal void EndDownloadThenBeginForTest()
    {
        lock (_gate)
        {
            _downloads = Math.Max(0, _downloads - 1);
            NotifyLocked();
            _downloads++;
        }
    }

    private Task AcquireSwap() => WaitUntil(() => _downloads == 0 && !_swapping, () => _swapping = true);
    private void ReleaseSwap() { lock (_gate) { _swapping = false; NotifyLocked(); } }
    private Task AcquireWork() => WaitUntil(() => !_working, () => _working = true);
    private void ReleaseWork() { lock (_gate) { _working = false; NotifyLocked(); } }

    // Kurulum ve güncelleme

    /// Yarıda kalmış kurulumların geçici dosyaları. Yalnız açılışta, başka iş yokken çağrılır.
    public void RemoveLeftovers()
    {
        var dirs = new[] { Tools }.Concat(Enum.GetValues<ToolKind>().Select(_installer.KindDir));
        foreach (var dir in dirs.Where(Directory.Exists))
            foreach (var path in Directory.EnumerateFileSystemEntries(dir).ToList())
            {
                var name = Path.GetFileName(path);
                if (!name.StartsWith(".staging-") && !name.StartsWith(".current-")) continue;
                try
                {
                    if (Directory.Exists(path)) Directory.Delete(path, recursive: true); else File.Delete(path);
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
    }

    public async Task InstallMissingAsync(Action<ToolKind, double> progress, CancellationToken ct)
    {
        await AcquireWork();
        try
        {
            var missing = Status().Where(s => !s.IsReady).Select(s => s.Kind).ToHashSet();
            foreach (var kind in Enum.GetValues<ToolKind>().Where(missing.Contains))
            {
                try { await UpdateAsync(kind, p => progress(kind, p), ct); }
                catch (Exception e) { throw new UserFacingException(UserError(e, ct)); }
                progress(kind, 1);
            }
        }
        finally { ReleaseWork(); }
    }

    /// Güncellenen araçlar; aynı anda gelen çağrılar tek işi paylaşır.
    /// Tek tek hata veren araç atlanır (eski sürüm çalışmaya devam eder).
    public async Task<IReadOnlyList<ToolKind>> UpdateAllAsync(CancellationToken ct)
    {
        Task<IReadOnlyList<ToolKind>> task;
        lock (_gate) task = _updateTask ??= Task.Run(RunSharedUpdateAsync);
        return await task.WaitAsync(ct);
    }

    /// Paylaşılan iş kendini bitince temizler; bekleyenler vazgeçse bile sonraki çağrı yeni kontrol başlatır.
    private async Task<IReadOnlyList<ToolKind>> RunSharedUpdateAsync()
    {
        try { return await RunUpdateAllAsync(); }
        finally { lock (_gate) _updateTask = null; }
    }

    private async Task<IReadOnlyList<ToolKind>> RunUpdateAllAsync()
    {
        await AcquireWork();
        try
        {
            List<ToolKind> updated = [], failed = [];
            var offline = false;
            foreach (var kind in Enum.GetValues<ToolKind>())
            {
                try
                {
                    if (await UpdateAsync(kind, _ => { }, CancellationToken.None)) updated.Add(kind);
                }
                catch (Exception e)
                {
                    failed.Add(kind);
                    if (UserError(e, CancellationToken.None).Kind == ErrorKind.NoInternet) offline = true;
                }
            }
            if (!offline)
                try { WriteAtomic(_lastCheckFile, DateTimeOffset.Now.ToString("O", CultureInfo.InvariantCulture)); } catch (IOException) { }
            if (CheckSummary(updated, failed, offline) is { } summary) await Log.AppendAsync(summary);
            return updated;
        }
        finally { ReleaseWork(); }
    }

    private async Task<bool> UpdateAsync(ToolKind kind, Action<double> progress, CancellationToken ct)
    {
        if (kind.IsPip()) return await UpdatePipAsync(kind, ct);
        var spec = await kind.ResolveAsync(_fetcher, ct);
        if (spec.Version == SkippedVersion(kind) && _installer.CurrentVersion(kind) is not null) return false;
        Dictionary<ToolKind, string>? carried = null;
        Func<string, Task>? extra = kind == ToolKind.Python
            ? async dir => carried = await InstallPipToolsAsync(dir, keepExisting: false, ct)
            : null;
        if (!await _installer.PrepareAsync(kind, spec, progress, extra, ct)) return false;

        await AcquireSwap();
        string? previous;
        try
        {
            previous = _installer.CurrentVersion(kind);
            _installer.Commit(kind, spec.Version);
            SetSkipped(kind, null);
            if (carried is not null) WritePipTools(carried, spec.Version);
        }
        finally { ReleaseSwap(); }
        var verified = _installer.IsVerified(kind, spec.Version) ? "doğrulandı" : "doğrulama kaydı yok";
        await Log.AppendAsync(previous is not null
            ? $"{kind.DisplayName()} {previous} → {spec.Version} ({verified}, eski sürüm saklandı)"
            : $"{kind.DisplayName()} {spec.Version} kuruldu ({verified})");
        return true;
    }

    /// Güncelleme kontrolünün kayda geçecek özeti; sessiz (değişiklik ve hata yok) kontrolde `null`.
    public static string? CheckSummary(IReadOnlyList<ToolKind> updated, IReadOnlyList<ToolKind> failed, bool offline)
    {
        if (offline) return "Güncelleme kontrolü yapılamadı (internet yok)";
        if (failed.Count > 0)
            return $"Güncelleme kontrolü — {string.Join(", ", failed.Select(k => k.DisplayName()))} güncellenemedi, eski sürüm kullanılıyor";
        return updated.Count == 0 ? null : $"Güncelleme kontrolü — {updated.Count} araç güncellendi";
    }

    // Atlanan sürüm (geri dönülen sürüm, daha yenisi çıkana kadar yeniden kurulmaz).
    // Sürüm klasörlerinin budanmasından etkilenmesin diye araç klasörlerinin dışında tutulur.

    private string SkipFile(ToolKind k) => Path.Combine(Tools, "skipped", k.FolderName());

    private string? SkippedVersion(ToolKind k)
    {
        try { return File.ReadAllText(SkipFile(k)).Trim(); }
        catch (IOException) { return null; }
    }

    private void SetSkipped(ToolKind k, string? version)
    {
        if (version is null) { try { File.Delete(SkipFile(k)); } catch (IOException) { } return; }
        WriteAtomic(SkipFile(k), version);
    }

    // Geri dönme

    /// Saklanan önceki sürüme döner (indirme sürüyorsa bitmesini bekler). Önceki sürüm yoksa `NoPreviousVersion`.
    public async Task RollbackAsync(ToolKind kind, CancellationToken ct)
    {
        await AcquireWork();
        try
        {
            if (kind.IsPip()) await RollbackPipAsync(kind, ct); else await RollbackToolAsync(kind, ct);
        }
        catch (Exception e) { throw new UserFacingException(UserError(e, ct)); }
        finally { ReleaseWork(); }
    }

    private static UserFacingException NoPrevious() => new(new UserFacingError(ErrorKind.NoPreviousVersion));

    private async Task RollbackToolAsync(ToolKind kind, CancellationToken ct)
    {
        if (_installer.CurrentVersion(kind) is not { } from || _installer.KeptVersion(kind) is not { } to) throw NoPrevious();
        Dictionary<ToolKind, string>? carried = null;
        // Eski Python klasöründe o zamanki araçlar kurulu durur; olmayan kurulur.
        Func<string, Task>? extra = kind == ToolKind.Python
            ? async dir => carried = await InstallPipToolsAsync(dir, keepExisting: true, ct)
            : null;
        await _installer.CheckAsync(kind, Path.Combine(_installer.KindDir(kind), to), extra, ct);

        await AcquireSwap();
        try
        {
            _installer.Commit(kind, to);
            SetSkipped(kind, from);
            if (carried is not null) WritePipTools(carried, to);
        }
        finally { ReleaseSwap(); }
        await Log.AppendAsync($"{kind.DisplayName()} önceki sürüme döndü: {from} → {to}");
    }

    private async Task RollbackPipAsync(ToolKind kind, CancellationToken ct)
    {
        if (ReadPipState(kind) is not { Previous: { } target } state || state.Python != _installer.CurrentVersion(ToolKind.Python))
            throw NoPrevious();
        await AcquireSwap();
        try
        {
            var req = kind.PipRequirement();
            if (!await PipAsync([$"{req}=={target}"], null, ct) || await PipVersionAsync(kind, null, ct) != target)
            {
                try { await PipAsync([$"{req}=={state.Version}"], null, ct); } catch (Exception) { }
                throw new ToolException(ToolError.HealthCheckFailed, kind.PipPackage());
            }
            WritePipState(kind, state.Python, target, previous: state.Version);
            SetSkipped(kind, state.Version);
        }
        finally { ReleaseSwap(); }
        await Log.AppendAsync($"{kind.DisplayName()} önceki sürüme döndü: {state.Version} → {target}");
    }

    // pip araçları (taşınabilir Python'un site-packages'ine; her çağrı yalıtılmış)

    private static readonly Dictionary<string, string> PythonEnv = new()
    {
        ["PYTHONPATH"] = "", ["PYTHONHOME"] = "", ["PIP_DISABLE_PIP_VERSION_CHECK"] = "1",
    };

    private async Task<string?> PipVersionAsync(ToolKind kind, string? python, CancellationToken ct)
    {
        try
        {
            var r = await _runner.RunAsync(python ?? PythonExe, ["-I", "-X", "utf8", "-m", kind.PythonModule(), "--version"], PythonEnv, _ => { }, ct);
            var v = r.Stdout.Trim();
            return r.ExitCode == 0 && v.Length > 0 ? v : null;
        }
        catch (Exception e) when (e is not OperationCanceledException) { return null; }
    }

    /// Başarısızlık ağdan kaynaklanıyorsa `NoInternet` fırlatır.
    /// Zaman sınırı: kötü bağlantıda pip'in varsayılanı (15 sn × 6 deneme) yeni indirmeleri bekletiyordu.
    private async Task<bool> PipAsync(IReadOnlyList<string> args, string? python, CancellationToken ct)
    {
        var r = await _runner.RunAsync(python ?? PythonExe,
            ["-I", "-m", "pip", "install", "--no-user", "--timeout", "10", "--retries", "1", .. args], PythonEnv, _ => { }, ct);
        if (r.ExitCode != 0 && PipLooksOffline(r.Stderr)) throw new UserFacingException(new UserFacingError(ErrorKind.NoInternet));
        return r.ExitCode == 0;
    }

    public static bool PipLooksOffline(string stderr)
    {
        var text = stderr.ToLowerInvariant();
        return new[]
        {
            "failed to establish a new connection", "newconnectionerror", "temporary failure in name resolution",
            "nodename nor servname", "network is unreachable", "no route to host", "connection refused",
            "readtimeouterror", "connecttimeouterror", "read timed out", "max retries exceeded",
            "getaddrinfo failed", "winerror 10060", "winerror 10061",
        }.Any(text.Contains);
    }

    /// Verilen Python klasörüne pip araçlarını, şu an kullanılan sürümleriyle (yoksa en yenisiyle) kurar ve doğrular.
    /// `keepExisting`: klasörde zaten çalışan sürüm varsa ona dokunmaz (geri dönmede o zamanki sürüm korunur).
    private async Task<Dictionary<ToolKind, string>> InstallPipToolsAsync(string dir, bool keepExisting, CancellationToken ct)
    {
        var py = Path.Combine(dir, "python.exe");
        var installed = new Dictionary<ToolKind, string>();
        foreach (var kind in Enum.GetValues<ToolKind>().Where(k => k.IsPip()))
        {
            if (keepExisting && await PipVersionAsync(kind, py, ct) is { } existing) { installed[kind] = existing; continue; }
            var spec = await PipVersionAsync(kind, null, ct) is { } current ? $"{kind.PipRequirement()}=={current}" : kind.PipRequirement();
            if (!await PipAsync([spec], py, ct) || await PipVersionAsync(kind, py, ct) is not { } v)
                throw new ToolException(ToolError.HealthCheckFailed, kind.PipPackage());
            installed[kind] = v;
        }
        return installed;
    }

    private void WritePipTools(Dictionary<ToolKind, string> installed, string python)
    {
        foreach (var (kind, version) in installed) WritePipState(kind, python, version);
    }

    private async Task<bool> UpdatePipAsync(ToolKind kind, CancellationToken ct)
    {
        if (_installer.CurrentVersion(ToolKind.Python) is not { } python || !File.Exists(PythonExe))
            throw new ToolException(ToolError.HealthCheckFailed, "python");
        await AcquireSwap();
        string? previous, now;
        bool changed, wasReady;
        try
        {
            previous = await PipVersionAsync(kind, null, ct);
            var req = kind.PipRequirement();
            // Geri dönülen sürüm, daha yenisi çıkana kadar yeniden kurulmaz.
            var installed = await PipAsync(["--upgrade", SkippedVersion(kind) is { } skip ? $"{req}!={skip}" : req], null, ct);
            now = installed ? await PipVersionAsync(kind, null, ct) : null;
            if (now is null)
            {
                if (previous is not null) try { await PipAsync([$"{req}=={previous}"], null, ct); } catch (Exception) { }
                throw new ToolException(ToolError.HealthCheckFailed, kind.PipPackage());
            }
            wasReady = ReadPipState(kind) is not null;
            changed = now != previous;
            WritePipState(kind, python, now, changed ? previous : null);
        }
        finally { ReleaseSwap(); }
        if (!changed && wasReady) return false;
        SetSkipped(kind, null);
        var name = kind.DisplayName();
        await Log.AppendAsync(previous is null || previous == now
            ? $"{name} {now} kuruldu (sağlık kontrolü geçti)"
            : $"{name} {previous} → {now} (sağlık kontrolü geçti)");
        return true;
    }

    private static UserFacingError UserError(Exception error, CancellationToken ct) => error switch
    {
        UserFacingException e => e.Error,
        OperationCanceledException when ct.IsCancellationRequested => new(ErrorKind.Cancelled),
        // HttpClient zaman aşımı da iptal olarak gelir.
        OperationCanceledException => new(ErrorKind.NoInternet),
        HttpRequestException { StatusCode: null } => new(ErrorKind.NoInternet),
        ToolException { Error: ToolError.UnsafeRelease } => new(ErrorKind.NeedsToolUpdate),
        // GitHub'ın kayıtsız sorgu sınırı (403/429) ya da sunucu arızası (5xx).
        FetchException { Status: 403 or 429 or >= 500 } => new(ErrorKind.ServerBusy),
        _ => new(ErrorKind.Unknown, Details: error.Message),
    };
}
