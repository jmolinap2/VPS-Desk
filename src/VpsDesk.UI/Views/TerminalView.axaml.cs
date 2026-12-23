using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using VpsDesk.Desktop.Localization;
using VpsDesk.Desktop.ViewModels;

namespace VpsDesk.Desktop.Views;

public partial class TerminalView : UserControl
{
    public TerminalView()
    {
        InitializeComponent();
    }

    // Copia todo el historial de la sesión, también lo que ya no se dibuja.
    private async void OnCopyClick(object? sender, RoutedEventArgs e) => await TerminalActions.CopyAllAsync(this);

    private async void OnCopyLastClick(object? sender, RoutedEventArgs e) => await TerminalActions.CopyLastAsync(this);

    private async void OnSaveClick(object? sender, RoutedEventArgs e) => await TerminalActions.SaveAsync(this);

    private async void CommandInput_OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (DataContext is not TerminalViewModel vm) return;

        if (e.Key == Key.Enter && !e.KeyModifiers.HasFlag(KeyModifiers.Shift))
        {
            e.Handled = true;
            if (vm.SendCommand.CanExecute(null))
            {
                await vm.SendCommand.ExecuteAsync(null);
            }
            return;
        }

        if (e.Key == Key.Up)
        {
            e.Handled = true;
            vm.NavigateHistory(-1);
            CommandInput.CaretIndex = CommandInput.Text?.Length ?? 0;
            return;
        }

        if (e.Key == Key.Down)
        {
            e.Handled = true;
            vm.NavigateHistory(1);
            CommandInput.CaretIndex = CommandInput.Text?.Length ?? 0;
            return;
        }

        if (e.Key == Key.C && e.KeyModifiers.HasFlag(KeyModifiers.Control))
        {
            e.Handled = true;
            await vm.SendInterruptCommand.ExecuteAsync(null);
        }
    }
}
