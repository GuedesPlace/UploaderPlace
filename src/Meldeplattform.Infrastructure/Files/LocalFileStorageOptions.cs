namespace Meldeplattform.Infrastructure.Files;

public sealed class LocalFileStorageOptions
{
    public const string SectionName = "Meldeplattform:FileStorage";

    public string RootPath { get; init; } = "/var/lib/meldeplattform/uploads";
}
