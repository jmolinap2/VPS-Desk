using Avalonia.Controls;
using VpsDesk.Desktop.Localization;
using VpsDesk.Desktop.Services;
using VpsDesk.Desktop.ViewModels;

namespace VpsDesk.Desktop.Views;

/// <summary>Copiar y guardar la salida del terminal; la usan la vista de escritorio y la móvil.</summary>
internal static class TerminalActions
{
    /// <summary>Copia todo el historial de la sesión, también lo que ya no se dibuja.</summary>
    public static async Task CopyAllAsync(Control owner)
    {
        if (owner.DataContext is not TerminalViewModel vm) return;
        if (await DeploymentReportActions.CopyTextAsync(owner, vm.Output.ToPlainText(), LocalizationService.T("Terminal_Copied")))
        {
            vm.StatusMessage = LocalizationService.T("Terminal_Copied");
        }
    }

    /// <summary>Copia solo el último comando enviado y lo que respondió.</summary>
    public static async Task CopyLastAsync(Control owner)
    {
        if (owner.DataContext is not TerminalViewModel vm) return;
        var text = vm.GetLastCommandOutput();
        if (text.Length == 0)
        {
            Toast.Warning(LocalizationService.T("Terminal_NoLastOutput"), LocalizationService.T("Terminal_CopyLast"));
            return;
        }

        await DeploymentReportActions.CopyTextAsync(owner, text, LocalizationService.T("Terminal_CopiedLast"));
    }

    /// <summary>Guarda la salida completa como .txt con el selector del sistema (en Android permite Descargas, Drive, etc.).</summary>
    public static async Task SaveAsync(Control owner)
    {
        if (owner.DataContext is not TerminalViewModel vm) return;
        var text = vm.Output.ToPlainText();
        if (text.Length == 0) return;
        var server = new string(vm.ActiveServerLabel.Where(char.IsLetterOrDigit).ToArray());
        var name = $"terminal-{(server.Length == 0 ? "ssh" : server)}-{DateTime.Now:yyyyMMdd-HHmm}.txt";
        await DeploymentReportActions.SaveTextAsync(owner, text, name);
    }
}
