using VnManager.PlayniteInstallation.VirtualDrives;

namespace VnManager.PlayniteInstallation.Tests;

public sealed class VirtualDriveValidatorTests
{
    private const string Prefix = "Imagens de disco > Discos virtuais: ";

    [Theory]
    [InlineData("KK", "a letra K: foi escolhida para mais de um disco.")]
    [InlineData("KC", "a letra C: já está em uso.")]
    public void Invalid_letters_have_one_message(string desired, string expected) =>
        Assert.Equal([Prefix + expected], Validate(desired));

    [Theory]
    [InlineData("VK")]
    [InlineData("V")]
    [InlineData("")]
    [InlineData("KVX")]
    [InlineData("KV?")]
    public void Valid_changes_are_accepted(string desired) => Assert.Empty(Validate(desired));

    [Theory]
    [InlineData("K")]
    [InlineData("KX")]
    public void Drives_cannot_change_while_the_installer_runs(string desired) =>
        Assert.Equal([Prefix + "conclua a instalação em andamento antes de mudar os discos."], Validate(desired, installerRunning: true));

    [Theory]
    [InlineData("K")]
    [InlineData("KVX")]
    [InlineData("KX")]
    public void Drives_cannot_change_with_a_mounted_image(string desired) =>
        Assert.Equal([Prefix + "desmonte a imagem em K: antes de mudar os discos."], Validate(desired, mounted: 'K'));

    [Theory]
    [InlineData("KV")]
    [InlineData("??")]
    public void Unchanged_drives_never_block(string desired) =>
        Assert.Empty(Validate(desired, mounted: 'K', installerRunning: true));

    // The question mark stands for the automatic letter.
    private static IReadOnlyList<string> Validate(string desired, char? mounted = null, bool installerRunning = false) =>
        VirtualDriveValidator.Validate(
            [new VirtualDrive(0, 'K', mounted == 'K'), new VirtualDrive(1, 'V', mounted == 'V')],
            desired.Select(letter => letter == '?' ? (char?)null : letter).ToArray(),
            ['C', 'K', 'V'],
            installerRunning);
}
