using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Primitives;
using Avalonia.Media;
using Avalonia.Threading;
using VpsDesk.Application.Terminal;
using VpsDesk.Desktop.Themes;
using VpsDesk.Desktop.ViewModels;

namespace VpsDesk.Desktop.Views;

/// <summary>
/// Salida de la terminal con los colores que envía el servidor, traducidos a la paleta del tema.
/// El texto se puede seleccionar. Solo se dibujan las últimas líneas (el historial completo se copia
/// con «Copiar»): medir miles de líneas en cada paquete dejaba el teléfono sin respuesta.
/// </summary>
public sealed class TerminalOutputView : UserControl
{
    private const int VisibleLines = 500;

    private readonly SelectableTextBlock _text = new()
    {
        TextWrapping = TextWrapping.NoWrap,
        Margin = new Thickness(12)
    };

    private readonly ScrollViewer _scroll;
    private readonly DispatcherTimer _redraw;
    private TerminalViewModel? _viewModel;

    public TerminalOutputView()
    {
        _scroll = new ScrollViewer
        {
            Content = _text,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto
        };
        Content = _scroll;

        _text.Bind(TextBlock.FontFamilyProperty, this.GetResourceObservable("Font.Mono"));
        _text.Bind(TextBlock.ForegroundProperty, this.GetResourceObservable("Brush.Terminal.Text"));

        // La salida llega en muchos paquetes pequeños: se redibuja como mucho unas 12 veces por segundo.
        _redraw = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(80) };
        _redraw.Tick += (_, _) =>
        {
            _redraw.Stop();
            Redraw();
        };

        DataContextChanged += (_, _) => Wire();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        ThemeService.Changed += Schedule;
        Wire();
        Redraw();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        ThemeService.Changed -= Schedule;
        _redraw.Stop();
        Unwire();
    }

    private void Wire()
    {
        Unwire();
        _viewModel = DataContext as TerminalViewModel;
        if (_viewModel is null) return;
        _viewModel.OutputChanged += OnOutputChanged;
        _viewModel.PropertyChanged += OnViewModelChanged;
        _text.FontSize = _viewModel.FontSize;
        Schedule();
    }

    private void Unwire()
    {
        if (_viewModel is null) return;
        _viewModel.OutputChanged -= OnOutputChanged;
        _viewModel.PropertyChanged -= OnViewModelChanged;
        _viewModel = null;
    }

    private void OnViewModelChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(TerminalViewModel.FontSize) && _viewModel is not null)
            _text.FontSize = _viewModel.FontSize;
    }

    private void OnOutputChanged(object? sender, EventArgs e) => Schedule();

    private void Schedule()
    {
        if (!_redraw.IsEnabled) _redraw.Start();
    }

    private void Redraw()
    {
        // Si el usuario subió a revisar algo, no se le arrastra al final.
        var follow = _scroll.Offset.Y >= _scroll.Extent.Height - _scroll.Viewport.Height - 24;

        var inlines = new InlineCollection();
        var buffer = _viewModel?.Output;
        if (buffer is not null && !buffer.IsEmpty)
        {
            var first = Math.Max(0, buffer.LineCount - VisibleLines);
            for (var line = first; line < buffer.LineCount; line++)
            {
                foreach (var run in buffer.Runs(line)) inlines.Add(ToInline(run));
                if (line < buffer.LineCount - 1) inlines.Add(new LineBreak());
            }
        }

        _text.SelectionStart = 0;
        _text.SelectionEnd = 0;
        _text.Inlines = inlines;
        if (follow) Dispatcher.UIThread.Post(() => _scroll.Offset = new Vector(0, _scroll.Extent.Height), DispatcherPriority.Background);
    }

    private static Run ToInline(AnsiRun run)
    {
        var inline = new Run(run.Text);
        var style = run.Style;
        var foreground = Resolve(style.Foreground, style.Bold);
        var background = Resolve(style.Background, bright: false);
        if (style.Inverse)
        {
            (foreground, background) = (background ?? ThemeService.Brush("Terminal.Background"),
                foreground ?? ThemeService.Brush("Terminal.Text"));
        }

        if (style.Dim && foreground is null) foreground = ThemeService.Brush("Terminal.Muted");
        if (foreground is not null) inline.Foreground = foreground;
        if (background is not null) inline.Background = background;
        if (style.Bold) inline.FontWeight = FontWeight.Bold;
        if (style.Underline) inline.TextDecorations = TextDecorations.Underline;
        return inline;
    }

    private static IBrush? Resolve(AnsiColor color, bool bright)
        => color.Kind switch
        {
            // Como en la mayoría de terminales, negrita sobre uno de los 8 colores básicos usa su versión viva.
            AnsiColorKind.Index => ThemeService.AnsiBrush(bright && color.Value < 8 ? color.Value + 8 : color.Value),
            AnsiColorKind.Rgb => new SolidColorBrush(Color.FromUInt32(0xFF000000u | (uint)color.Value)),
            _ => null
        };
}
