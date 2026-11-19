namespace Etodo.Presentation;

public enum FormatKind { Video, Audio }

/// Kalite seçim düğmesi: değer (yükseklik ya da kbps), etiket ve altındaki tahmini boyut.
public sealed record QualityChip(int Value, string Label, string? SizeText, bool IsSelected);
