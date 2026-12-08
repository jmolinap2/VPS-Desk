using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Platform;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using VpsDesk.Desktop.ViewModels;

namespace VpsDesk.Desktop.Views;

public partial class MobileShell : UserControl
{
    private readonly ShellTelemetryController _telemetry = new(refreshOnActivation: true);
    private IInputPane? _inputPane;
    private TopLevel? _topLevel;
    private TopLevel? _focusTopLevel;

    public MobileShell()
    {
        InitializeComponent();
        ThemeRelayout.Attach(this);

        // Sin esto los medidores del Panel nunca se refrescaban en el móvil:
        // el refresco inicial y el temporizador solo existían en MainShell.
        Loaded += async (_, _) =>
        {
            AttachInputPane();
            AttachBackHandler();
            await _telemetry.StartAsync(DataContext);
        };
        Unloaded += async (_, _) =>
        {
            DetachInputPane();
            DetachBackHandler();
            await _telemetry.StopAsync();
        };
    }

    // El teclado virtual de Android se dibuja encima de la app. Para que lo que se escribe
    // siga visible, todo el contenido se acorta por la parte de abajo lo que mide el teclado:
    // las hojas y los formularios quedan por encima y las listas se vuelven desplazables.
    private void AttachInputPane()
    {
        DetachInputPane();
        _inputPane = TopLevel.GetTopLevel(this)?.InputPane;
        if (_inputPane is null) return;

        _inputPane.StateChanged += OnInputPaneStateChanged;
        ApplyKeyboardInset(_inputPane.State == InputPaneState.Open ? _inputPane.OccludedRect.Height : 0);

        // Red de seguridad: si el sistema cierra el teclado sin avisar (botón Atrás, cambio de foco),
        // el relleno quedaría puesto y la pantalla se vería recortada con un bloque negro debajo.
        _focusTopLevel = TopLevel.GetTopLevel(this);
        _focusTopLevel?.AddHandler(InputElement.GotFocusEvent, OnAnyFocusOrPress, RoutingStrategies.Tunnel);
        _focusTopLevel?.AddHandler(InputElement.PointerPressedEvent, OnAnyFocusOrPress, RoutingStrategies.Tunnel);
    }

    private void DetachInputPane()
    {
        if (_inputPane is not null) _inputPane.StateChanged -= OnInputPaneStateChanged;
        _inputPane = null;
        _focusTopLevel?.RemoveHandler(InputElement.GotFocusEvent, OnAnyFocusOrPress);
        _focusTopLevel?.RemoveHandler(InputElement.PointerPressedEvent, OnAnyFocusOrPress);
        _focusTopLevel = null;
    }

    private void OnInputPaneStateChanged(object? sender, InputPaneStateEventArgs e)
        => ApplyKeyboardInset(e.NewState == InputPaneState.Open ? e.EndRect.Height : 0);

    private void OnAnyFocusOrPress(object? sender, RoutedEventArgs e)
        => DispatcherTimer.RunOnce(ReconcileKeyboardInset, TimeSpan.FromMilliseconds(250));

    // Sin teclado visible no debe haber relleno: ni el estado del panel de entrada dice «abierto»
    // ni hay un campo de texto enfocado (Avalonia oculta el teclado al salir del campo).
    private void ReconcileKeyboardInset()
    {
        if (Padding.Bottom <= 0 || _inputPane is null) return;

        var textFocused = TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement() is TextBox;
        if (_inputPane.State != InputPaneState.Open || !textFocused) ApplyKeyboardInset(0);
    }

    private void ApplyKeyboardInset(double height)
    {
        // El teclado se mide en puntos de pantalla; el relleno va dentro del contenido escalado.
        var scale = this.TryFindResource("Ui.Scale", out var value) && value is ScaleTransform transform ? transform.ScaleY : 1;
        Padding = new Thickness(0, 0, 0, Math.Max(0, height) / scale);

        // Con el teclado abierto queda menos de media pantalla: los pies y adornos fijos marcados
        // con "kb-hide" ceden su sitio al campo que se edita (ver MobileStyles.axaml).
        Classes.Set("keyboard-open", height > 0);

        // Al encogerse la pantalla el campo enfocado puede quedar fuera de la vista; se espera
        // a que termine la transición del relleno antes de desplazarlo.
        if (height > 0) DispatcherTimer.RunOnce(BringFocusedFieldIntoView, TimeSpan.FromMilliseconds(260));
    }

    private void BringFocusedFieldIntoView()
    {
        // El margen superior deja ver también la etiqueta del campo.
        if (TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement() is TextBox box)
            box.BringIntoView(new Rect(0, -32, box.Bounds.Width, box.Bounds.Height + 44));
    }

    private void OnKeyboardDoneClick(object? sender, RoutedEventArgs e)
    {
        Focusable = true;
        Focus();   // quita el foco al campo de texto: se cierra el teclado
        ApplyKeyboardInset(0);
    }

    // Botón/gesto «atrás» de Android: cierra lo último que se abrió antes de salir de la app.
    // Orden: cajón → hoja o modal abierto → volver al Panel. Solo desde el Panel, sin nada
    // abierto, el sistema cierra la aplicación (comportamiento normal de Android).
    private void AttachBackHandler()
    {
        DetachBackHandler();
        _topLevel = TopLevel.GetTopLevel(this);
        if (_topLevel is not null) _topLevel.BackRequested += OnBackRequested;
    }

    private void DetachBackHandler()
    {
        if (_topLevel is not null) _topLevel.BackRequested -= OnBackRequested;
        _topLevel = null;
    }

    private void OnBackRequested(object? sender, RoutedEventArgs e)
    {
        if (Drawer.Classes.Contains("open"))
        {
            SetDrawerOpen(false);
            e.Handled = true;
            return;
        }

        if (DataContext is not MainWindowViewModel vm) return;

        // Capa abierta en el módulo de la pantalla activa, o una hoja con estado en code-behind.
        if (vm.TryDismissTopLayer() || MobileSheet.TryDismissTop())
        {
            e.Handled = true;
            return;
        }

        if (!vm.IsDashboardPage)
        {
            vm.NavigateCommand.Execute("Dashboard");
            e.Handled = true;
        }
    }

    private void OnMenuButtonClick(object? sender, RoutedEventArgs e) => SetDrawerOpen(!Drawer.Classes.Contains("open"));

    private void OnScrimPointerPressed(object? sender, PointerPressedEventArgs e) => SetDrawerOpen(false);

    private void OnUpdateScrimPressed(object? sender, PointerPressedEventArgs e)
        => (DataContext as MainWindowViewModel)?.SettingsModule.Updates.DismissPromptCommand.Execute(null);

    private void OnNavItemClick(object? sender, RoutedEventArgs e) => SetDrawerOpen(false);

    private void SetDrawerOpen(bool isOpen)
    {
        // Las clases "open" disparan las Transitions declaradas en
        // MobileShell.axaml (scrim que se desvanece, cajón que se desliza)
        // en vez de un IsVisible que aparece/desaparece de golpe.
        if (isOpen)
        {
            Drawer.Classes.Add("open");
            Scrim.Classes.Add("open");
        }
        else
        {
            Drawer.Classes.Remove("open");
            Scrim.Classes.Remove("open");
        }
    }
}
