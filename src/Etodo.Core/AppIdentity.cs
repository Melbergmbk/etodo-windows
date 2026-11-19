namespace Etodo.Core;

public static class AppIdentity
{
    public const string DisplayName = "Etodo";
    public const string FolderName = "Etodo";

    public static string SupportFolder { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), FolderName);
}
