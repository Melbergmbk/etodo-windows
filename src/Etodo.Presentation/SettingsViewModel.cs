using System.ComponentModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using Etodo.Core;
using Etodo.Core.Tools;
using Etodo.Presentation.Platform;

namespace Etodo.Presentation;

/// Ayarlar penceresi: Genel, Araçlar, Gizlilik, Hakkında.
public sealed class SettingsViewModel : ObservableObject
{
    private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");
    private readonly MainViewModel _main;
    private readonly IToolManager _tools;
    private readonly IPlatform _platform;
    private IReadOnlyList<ToolStatus> _statuses = [];
    private IReadOnlyList<ActivityEntry> _activity = [];
    private DateTimeOffset? _lastCheck;

    public SettingsViewModel(MainViewModel main, IToolManager tools, IPlatform platform, string root)
    {
        _main = main;
        _tools = tools;
        _platform = platform;
        Root = root;
        main.PropertyChanged += OnMainChanged;
    }

    /// Pencere kapanınca çağrılır; ana modele bağlı kalıp her açılışta birikmesin.
    public void Detach() => _main.PropertyChanged -= OnMainChanged;

    /// Hata şeridinin sorun bildirimi (tanı bilgisi) için.
    public MainViewModel Main => _main;

    /// `%LOCALAPPDATA%\Etodo` (araçlar `tools` altında).
    public string Root { get; }
    public Func<DateTimeOffset> Now { get; init; } = () => DateTimeOffset.Now;

    // Genel

    public IReadOnlyList<Browser> Browsers { get; } = [Browser.Firefox, Browser.Chrome, Browser.Edge, Browser.Brave];

    public Browser Browser
    {
        get => _main.Browser;
        set => _main.Browser = value;
    }

    public string? BrowserNote => Browser.IsChromium()
        ? "Windows'ta Chrome, Edge ve Brave giriş bilgilerini kilitliyor; Instagram gibi giriş isteyen bağlantılar çalışmayabilir. Instagram için Firefox'ta giriş yapıp burada Firefox'u seç."
        : null;

    public string DestinationName => _main.FolderName(_main.Destination);

    public void ChooseOtherFolder() => _main.ChooseOtherFolder();

    public string Version => $"Sürüm {_platform.AppVersion}";

    // Araçlar

    public IReadOnlyList<ToolRow> Tools => [.. ToolDisplay.Order.Select(k => _statuses.FirstOrDefault(s => s.Kind == k)).OfType<ToolStatus>().Select(Row)];

    public ToolKind? RollingBack { get; private set { if (SetProperty(ref field, value)) RaiseTools(); } }

    public bool IsBusy => _main.IsUpdatingTools || RollingBack is not null;

    public ShownError? ToolsError { get; private set => SetProperty(ref field, value); }

    public void DismissToolsError() => ToolsError = null;

    public ToolSummary Summary
    {
        get
        {
            if (_main.IsUpdatingTools) return new(SummaryTone.Busy, "Güncellemeler denetleniyor…", null);
            if (RollingBack is { } kind) return new(SummaryTone.Busy, $"{kind.Title()} önceki sürüme dönülüyor…", "Süren bir indirme varsa bitmesi bekleniyor.");
            if (_statuses.Count == 0) return new(SummaryTone.Busy, "Araçlar denetleniyor…", null);
            if (_statuses.Any(s => !s.IsReady)) return new(SummaryTone.Warning, "Bazı araçlar kurulu değil.", "\"Şimdi güncelle\" ile kurulabilir.");
            if (_statuses.Any(s => !s.Verified))
                return new(SummaryTone.Warning, "Bazı araçların doğrulama kaydı yok.", "Araç bir sonraki sürümüne güncellendiğinde doğrulanır.");
            return new(SummaryTone.Good, _lastCheck is null ? "Her şey hazır ve doğrulanmış." : "Her şey güncel ve doğrulanmış.",
                _lastCheck is { } last ? $"Son kontrol: {RelativeTime(last, Now())}" : null);
        }
    }

    /// En yenisi başta; bugünküler yalnız saatle.
    public IReadOnlyList<string> ActivityLines =>
        [.. _activity.Reverse().Select(e => $"{ShortTime(e.Date)}  {e.Message}")];

    public void Refresh()
    {
        _statuses = _tools.Status();
        _activity = _tools.Log.Entries();
        _lastCheck = _tools.LastCheck();
        RaiseTools();
    }

    public async Task UpdateNowAsync()
    {
        if (IsBusy) return;
        ToolsError = null;
        await _main.UpdateToolsAsync(announce: false);
        Refresh();
    }

    public async Task RollbackAsync(ToolKind kind)
    {
        if (IsBusy) return;
        RollingBack = kind;
        ToolsError = null;
        try { await Task.Run(() => _tools.RollbackAsync(kind, CancellationToken.None)); }
        catch (UserFacingException e) { ToolsError = new ShownError(e.Error, ""); }
        RollingBack = null;
        Refresh();
    }

    public static string RollbackQuestion(ToolKind kind) => $"{kind.Title()} önceki sürüme dönülsün mü?";

    public static string RollbackMessage(ToolKind kind)
    {
        const string common = "Şu anki sürüm, daha yenisi çıkana kadar tekrar kurulmaz. Süren bir indirme varsa bitmesi beklenir.";
        return kind.IsPip() ? "Önceki sürüm yeniden indirilir (internet gerekir). " + common : common;
    }

    public void CopyActivity() =>
        _platform.CopyText(string.Join("\n", _activity.Select(e => $"{e.Date.ToLocalTime().ToString("yyyy-MM-dd HH:mm", Tr)}  {e.Message}")));

    public void RevealToolsFolder()
    {
        var tools = Path.Combine(Root, "tools");
        _platform.OpenFolder(Directory.Exists(tools) ? tools : Root);
    }

    /// "bugün 14:20", "dün 09:05", "16 Kasım 14:20"
    public static string RelativeTime(DateTimeOffset date, DateTimeOffset now)
    {
        var d = date.ToOffset(now.Offset);
        if (d.Date == now.Date) return "bugün " + d.ToString("HH:mm", Tr);
        if (d.Date == now.Date.AddDays(-1)) return "dün " + d.ToString("HH:mm", Tr);
        return d.ToString("d MMMM HH:mm", Tr);
    }

    private string ShortTime(DateTimeOffset date)
    {
        var d = date.ToLocalTime();
        return d.ToString(d.Date == Now().ToLocalTime().Date ? "HH:mm" : "dd.MM HH:mm", Tr);
    }

    private static ToolRow Row(ToolStatus s)
    {
        IReadOnlyList<ToolCheck> checks = s.InstalledVersion is null ? [new("Kurulu değil", false)]
            : s.Kind.IsPip() ? [new("Sağlık kontrolü", s.Verified)]
            : [new(s.Verified ? "SHA-256 doğrulandı" : "Doğrulama kaydı yok", s.Verified),
               new(s.IsReady ? "Dosyalar yerinde" : "Dosyalar eksik", s.IsReady)];
        return new ToolRow(s.Kind, s.Kind.Title(), s.Kind.Purpose(),
            s.InstalledVersion is { } v ? s.Kind.ReadableVersion(v) : "—", $"Kaynak: {s.Source}", checks, s.HasPrevious);
    }

    private void OnMainChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(MainViewModel.Browser):
                OnPropertyChanged(nameof(Browser));
                OnPropertyChanged(nameof(BrowserNote));
                break;
            case nameof(MainViewModel.Destination):
                OnPropertyChanged(nameof(DestinationName));
                break;
            case nameof(MainViewModel.IsUpdatingTools):
                RaiseTools();
                break;
        }
    }

    private void RaiseTools()
    {
        OnPropertyChanged(nameof(Tools));
        OnPropertyChanged(nameof(IsBusy));
        OnPropertyChanged(nameof(Summary));
        OnPropertyChanged(nameof(ActivityLines));
    }
}
