using VNInstallation.Protocol.Contracts;

namespace VnManager.PlayniteInstallation.Domain;

public static class PatchMessages
{
    /// <summary>Short reason shown beside a patch that cannot be selected.</summary>
    public static string Reason(PatchFailureKind kind) => kind switch
    {
        PatchFailureKind.PasswordProtected => "protegido por senha",
        PatchFailureKind.Incomplete => "incompleto",
        _ => "não pôde ser lido"
    };

    /// <summary>Notification for a patch that failed in an installation that was completed.</summary>
    public static string Failure(string gameName, PatchFailure failure)
    {
        if (failure is null) throw new ArgumentNullException(nameof(failure));

        var patch = failure.DisplayName;
        return failure.Kind switch
        {
            PatchFailureKind.RollbackIncomplete => $"{gameName} foi instalado, mas a cópia do patch {patch} falhou e o jogo pode ter ficado com arquivos misturados. Os originais estão em {failure.BackupDirectory}.",
            PatchFailureKind.KeepFailed => $"{gameName} foi instalado, mas o patch {patch} não pôde ser guardado em Patches.",
            _ => $"{gameName} foi instalado, mas o patch {patch} não foi aplicado: {Cause(failure.Kind)}."
        };
    }

    private static string Cause(PatchFailureKind kind) => kind switch
    {
        PatchFailureKind.PasswordProtected => "o arquivo tem senha",
        PatchFailureKind.Incomplete => "faltam partes do arquivo",
        PatchFailureKind.ApplyFailed => "a cópia falhou e o jogo ficou como estava antes dos patches",
        _ => "o arquivo está corrompido ou não pôde ser lido"
    };
}
