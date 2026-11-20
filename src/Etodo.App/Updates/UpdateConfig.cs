namespace Etodo.App.Updates;

/// Uygulama güncellemesinin adresi ve imza doğrulama anahtarı.
/// Özel anahtar yalnız geliştiricinin Mac'inde (Anahtar Zinciri: "Etodo Windows güncelleme anahtarı").
public static class UpdateConfig
{
    /// Sabit `windows` etiketi; Mac'in "latest" adresinden ayrı.
    public const string AppcastUrl = "https://github.com/Melbergmbk/etodo-windows/releases/latest/download/appcast.xml";

    /// Ed25519 açık anahtar (base64).
    public const string PublicKey = "0OKrzNFsfazrSWN/URMtRBiBOIVPMhXVv/QlohEUIZ8=";
}
