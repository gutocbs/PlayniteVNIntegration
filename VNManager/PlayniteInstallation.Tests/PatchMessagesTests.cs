using VNInstallation.Protocol.Contracts;
using VnManager.PlayniteInstallation.Domain;

namespace VnManager.PlayniteInstallation.Tests;

public sealed class PatchMessagesTests
{
    [Theory]
    [InlineData(PatchFailureKind.PasswordProtected, "protegido por senha")]
    [InlineData(PatchFailureKind.Incomplete, "incompleto")]
    [InlineData(PatchFailureKind.Unreadable, "não pôde ser lido")]
    public void Reason_describes_why_the_patch_is_disabled(PatchFailureKind kind, string expected) =>
        Assert.Equal(expected, PatchMessages.Reason(kind));

    [Theory]
    [InlineData(PatchFailureKind.PasswordProtected, "Foo foi instalado, mas o patch patch_foo.rar não foi aplicado: o arquivo tem senha.")]
    [InlineData(PatchFailureKind.Incomplete, "Foo foi instalado, mas o patch patch_foo.rar não foi aplicado: faltam partes do arquivo.")]
    [InlineData(PatchFailureKind.Unreadable, "Foo foi instalado, mas o patch patch_foo.rar não foi aplicado: o arquivo está corrompido ou não pôde ser lido.")]
    [InlineData(PatchFailureKind.ApplyFailed, "Foo foi instalado, mas o patch patch_foo.rar não foi aplicado: a cópia falhou e o jogo ficou como estava antes dos patches.")]
    [InlineData(PatchFailureKind.RollbackIncomplete, @"Foo foi instalado, mas a cópia do patch patch_foo.rar falhou e o jogo pode ter ficado com arquivos misturados. Os originais estão em D:\Jogos\Foo\backup.")]
    [InlineData(PatchFailureKind.KeepFailed, "Foo foi instalado, mas o patch patch_foo.rar não pôde ser guardado em Patches.")]
    public void Failure_names_the_game_the_patch_and_the_reason(PatchFailureKind kind, string expected) =>
        Assert.Equal(expected, PatchMessages.Failure("Foo", new PatchFailure("patch_foo.rar", kind, @"D:\Jogos\Foo\backup")));
}
