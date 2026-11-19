namespace Etodo.Core.Tools;

/// `Verified`: son kurulumda SHA-256 doğrulandı (pip araçları için: sağlık kontrolü geçti).
/// `HasPrevious`: geri dönülebilecek saklanmış önceki sürüm var.
public sealed record ToolStatus(ToolKind Kind, string? InstalledVersion, bool IsReady, string Source, bool Verified, bool HasPrevious);
