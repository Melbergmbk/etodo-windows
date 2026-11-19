using Etodo.Core;
using Etodo.Core.Tools;

namespace Etodo.Presentation.Tests;

/// Kurulum ekranındaki satırlar: Mac'teki gibi biten "Kuruldu", sıradaki ilk bitmemiş "%N", diğerleri "Sırada"/"Kurulmadı".
public class SetupRowsTests
{
    [Fact]
    public async Task RowsFollowProgressInDisplayOrder()
    {
        var gate = new TaskCompletionSource();
        var k = Samples.Make(tools: t =>
        {
            t.SetMissing(ToolKind.Python, ToolKind.YtDlp, ToolKind.Ffmpeg);
            t.Install = async (progress, ct) =>
            {
                progress(ToolKind.Python, 1);
                progress(ToolKind.YtDlp, 0.454);
                await gate.Task.WaitAsync(ct);
            };
        });
        _ = k.Model.PrepareToolsAsync();
        await Samples.WaitFor(() => k.Model.SetupProgress.Count == 2);

        var rows = k.Model.SetupRows;
        Assert.Equal([ToolKind.YtDlp, ToolKind.Python, ToolKind.Ffmpeg], rows.Select(r => r.Kind));
        Assert.Equal(["%45", "Kuruldu", "Sırada"], rows.Select(r => r.StatusText));
        Assert.Equal([SetupRowState.Active, SetupRowState.Done, SetupRowState.Waiting], rows.Select(r => r.State));
        Assert.Equal(0.454, rows[0].Fraction);
        Assert.Equal("yt-dlp", rows[0].Title);
        Assert.NotEmpty(rows[0].Purpose);
        k.Model.Shutdown();
    }

    [Fact]
    public async Task FailedRowsSayNotInstalled()
    {
        var changed = new List<string?>();
        var k = Samples.Make(tools: t =>
        {
            t.SetMissing(ToolKind.Python, ToolKind.Deno);
            t.Install = (progress, _) =>
            {
                progress(ToolKind.Python, 1);
                throw new UserFacingException(new UserFacingError(ErrorKind.NoInternet));
            };
        });
        k.Model.PropertyChanged += (_, e) => changed.Add(e.PropertyName);
        await k.Model.PrepareToolsAsync();

        Assert.Equal(ToolsState.Failed, k.Model.ToolsState);
        Assert.Equal(["Kuruldu", "Kurulmadı"], k.Model.SetupRows.Select(r => r.StatusText));
        Assert.Equal(SetupRowState.NotInstalled, k.Model.SetupRows[1].State);
        Assert.Contains(nameof(MainViewModel.SetupRows), changed);
    }
}
