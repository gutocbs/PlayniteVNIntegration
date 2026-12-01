using System;
using System.Windows;
using Playnite.SDK;
using VNInstallation.Protocol.Contracts;
using VnManager.PlayniteInstallation.Domain;

namespace VnManager.PlaynitePlugin.Installation;

internal sealed class NestedArchiveSelectionDialog(IPlayniteAPI api)
{
    internal const string FileFilter = "Todos os arquivos|*.*";

    public InteractionDialogResult Show(PlayniteInteractionRequest request)
    {
        if (request.NestedArchiveSelection == null)
        {
            throw new ArgumentException("The nested archive selection prompt is required.", nameof(request));
        }

        var form = NestedArchiveSelectionForm.Create(request.NestedArchiveSelection, request.InitialDirectory);
        var view = new NestedArchiveSelectionView { Purpose = request.Purpose };
        var window = api.Dialogs.CreateWindow(new WindowCreationOptions
        {
            ShowCloseButton = true,
            ShowMaximizeButton = false,
            ShowMinimizeButton = false
        });
        window.Title = request.Caption;
        window.Content = view;
        window.Owner = api.Dialogs.GetCurrentAppWindow();
        window.SizeToContent = SizeToContent.WidthAndHeight;
        window.WindowStartupLocation = WindowStartupLocation.CenterOwner;

        InteractionDialogResult result = null;
        view.SelectExtractionRequested += (_, _) =>
        {
            var selected = api.Dialogs.SelectFile(FileFilter, request.InitialDirectory);
            if (string.IsNullOrWhiteSpace(selected)) return;

            if (!form.TrySelect(selected, out _, out var validationError))
            {
                view.ValidationError = validationError ?? "Revise o arquivo selecionado.";
                return;
            }

            view.SelectedCandidateName = form.SelectedCandidateName;
            view.ValidationError = null;
            view.CanContinue = form.CanContinue;
        };
        view.ContinueRequested += (_, _) =>
        {
            if (!form.CanContinue) return;
            result = new InteractionDialogResult(InteractionOutcome.Selected, form.SelectedPath, null);
            window.DialogResult = true;
        };
        view.CancelRequested += (_, _) =>
        {
            result = Cancelled();
            window.DialogResult = false;
        };

        window.ShowDialog();
        return result ?? Cancelled();
    }

    private static InteractionDialogResult Cancelled() => new(InteractionOutcome.Cancelled, null, null);
}
