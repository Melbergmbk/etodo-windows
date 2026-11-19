namespace Etodo.Core;

/// Araçların kendi argümanları; `ToolCommand.PrefixArguments` (ör. `-I -m yt_dlp`) başa Downloader'da eklenir.
public static class CommandBuilder
{
    public static IReadOnlyList<string> InfoArguments(DownloadRequest r, ToolPaths t)
    {
        List<string> args = [.. CookieArguments(r), "--ignore-config", "--no-playlist", "-J"];
        if (r.Site == Site.YouTube) args.AddRange(["--remote-components", "ejs:github", "--js-runtimes", $"deno:{t.Deno}"]);
        args.Add(r.Url.AbsoluteUri);
        return args;
    }

    public static IReadOnlyList<string> YtDlpArguments(DownloadRequest r, ToolPaths t)
    {
        List<string> args =
        [
            .. CookieArguments(r),
            "--ignore-config",
            "--no-playlist",
            "--ffmpeg-location", t.FfmpegDir,
            "--newline",
            "--progress",
            "--progress-template",
            "download:MI|%(progress.downloaded_bytes)s|%(progress.total_bytes)s|%(progress.total_bytes_estimate)s|%(progress.speed)s|%(progress.eta)s",
            "--print", "after_move:filepath",
            "-P", FolderLayout.Root(r.Destination),
            "-o", FolderLayout.YtDlpOutputTemplate(r),
            "--windows-filenames",
        ];
        if (r.Site == Site.YouTube) args.AddRange(["--remote-components", "ejs:github", "--js-runtimes", $"deno:{t.Deno}"]);
        switch (r.Format)
        {
            case MediaFormat.Video v:
                var selector = v.MaxHeight is { } h ? $"bv*[height<={h}]+ba/b[height<={h}]" : "bv*+ba/b";
                args.AddRange(["-f", selector, "--merge-output-format", "mp4", "-S", "res,vcodec:h264,acodec:m4a"]);
                // --write-subs verilmez: verilirse yt-dlp gömdükten sonra .vtt dosyalarını da bırakır.
                if (r.Subtitles && r.Site == Site.YouTube) args.AddRange(["--write-auto-subs", "--sub-langs", "tr,en", "--embed-subs"]);
                break;
            case MediaFormat.Audio a:
                args.AddRange(["-x", "--audio-format", "mp3", "--audio-quality", $"{a.Kbps}K"]);
                break;
            default:
                throw new InvalidOperationException("Görseller yalnızca gallery-dl ile indirilir");
        }
        args.Add(r.Url.AbsoluteUri);
        return args;
    }

    public static IReadOnlyList<string> GalleryDlArguments(DownloadRequest r) =>
    [
        .. CookieArguments(r),
        "--config-ignore",
        "-d", FolderLayout.Root(r.Destination),
        "-o", "directory=" + FolderLayout.GalleryDlDirectory(r),
        r.Url.AbsoluteUri,
    ];

    private static string[] CookieArguments(DownloadRequest r) =>
        r.UseCookies ? ["--cookies-from-browser", r.Browser.CookieArg()] : [];
}
