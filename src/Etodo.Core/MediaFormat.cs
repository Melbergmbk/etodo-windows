using System.Text.Json.Serialization;

namespace Etodo.Core;

[JsonPolymorphic(TypeDiscriminatorPropertyName = "$type")]
[JsonDerivedType(typeof(Video), "video")]
[JsonDerivedType(typeof(Audio), "audio")]
[JsonDerivedType(typeof(Images), "images")]
public abstract record MediaFormat
{
    public sealed record Video(int? MaxHeight) : MediaFormat;
    public sealed record Audio(int Kbps) : MediaFormat;
    public sealed record Images : MediaFormat;
}
