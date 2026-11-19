using Etodo.Core.Tools;

namespace Etodo.Presentation;

public enum SetupRowState { Done, Active, Waiting, NotInstalled }

public sealed record SetupRow(ToolKind Kind, string Title, string Purpose, SetupRowState State, double Fraction, string StatusText);

public sealed partial class MainViewModel
{
    /// Kurulum sırası çekirdeğin sırasıdır (enum); ilk bitmemiş araç etkin sayılır. Gösterim Ayarlar'daki sırayla.
    public IReadOnlyList<SetupRow> SetupRows
    {
        get
        {
            var progress = SetupProgress;
            var active = ToolsState == ToolsState.Preparing
                ? Enum.GetValues<ToolKind>().Where(k => SetupKinds.Contains(k) && progress.GetValueOrDefault(k) < 1).Cast<ToolKind?>().FirstOrDefault()
                : null;
            return [.. ToolDisplay.Order.Where(SetupKinds.Contains).Select(k =>
            {
                var value = progress.GetValueOrDefault(k);
                var state = value >= 1 ? SetupRowState.Done
                    : k == active ? SetupRowState.Active
                    : ToolsState == ToolsState.Failed ? SetupRowState.NotInstalled : SetupRowState.Waiting;
                var text = state switch
                {
                    SetupRowState.Done => "Kuruldu",
                    SetupRowState.Active => $"%{(int)Math.Round(value * 100)}",
                    SetupRowState.NotInstalled => "Kurulmadı",
                    _ => "Sırada",
                };
                return new SetupRow(k, k.Title(), k.Purpose(), state, value, text);
            })];
        }
    }
}
