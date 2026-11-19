using Etodo.Core;

namespace Etodo.Presentation;

public abstract record PreviewState
{
    public static readonly PreviewState Empty = new EmptyState();
    public static readonly PreviewState Loading = new LoadingState();
    public static readonly PreviewState Gallery = new GalleryState();

    public sealed record EmptyState : PreviewState;
    public sealed record LoadingState : PreviewState;
    public sealed record GalleryState : PreviewState;
    public sealed record Media(MediaInfo Info) : PreviewState;
}

public enum ToolsState { Checking, Preparing, Ready, Failed }

public sealed record ShownError(UserFacingError Error, string Details)
{
    /// Araç çıktısı varsa o, yoksa hatanın kendi ayrıntısı.
    public string DetailText => (Details.Length > 0 ? Details : Error.Details ?? "").Trim();
}
