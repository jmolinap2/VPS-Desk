using System.ComponentModel;
using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using VpsDesk.Desktop.ViewModels;

namespace VpsDesk.Desktop.Views;

public partial class DeploymentJet : UserControl
{
    // El vuelo se mueve desde código: en Android no se puede animar RenderTransform por estilo.
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(33) };
    private readonly Stopwatch _clock = new();
    private readonly RotateTransform _tilt = new();
    private readonly ScaleTransform _flicker = new();
    private DeploymentsViewModel? _model;
    private double _shownPercent;
    private double _lastTick;

    public DeploymentJet()
    {
        InitializeComponent();
        Jet.RenderTransform = _tilt;
        Flame.RenderTransform = _flicker;
        _timer.Tick += (_, _) => Fly();
        DataContextChanged += (_, _) => AttachModel();
        AttachedToVisualTree += (_, _) => AttachModel();
        DetachedFromVisualTree += (_, _) => { _timer.Stop(); DetachModel(); };
        SizeChanged += (_, _) => PlaceJet();
    }

    /// <summary>Centro del jet donde se ve ahora, que puede ir por detrás del porcentaje real.</summary>
    public Point JetCenter => new(Canvas.GetLeft(Jet) + Jet.Width / 2, Canvas.GetTop(Jet) + Jet.Height / 2);

    private void AttachModel()
    {
        DetachModel();
        _model = DataContext as DeploymentsViewModel;
        if (_model is not null) _model.PropertyChanged += OnProgressChanged;
        // Al abrir la pantalla con un pase en curso, el jet aparece ya en su sitio.
        _shownPercent = TargetPercent;
        PlaceJet();
        UpdateTimer();
    }

    private void DetachModel()
    {
        if (_model is not null) _model.PropertyChanged -= OnProgressChanged;
        _model = null;
    }

    private double TargetPercent => Math.Clamp(_model?.DeploymentProgressPercent ?? 0, 0, 100);

    private void OnProgressChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(DeploymentsViewModel.ShowProgressJet)) UpdateTimer();
        if (e.PropertyName != nameof(DeploymentsViewModel.DeploymentProgressPercent)) return;
        // Un porcentaje menor es un pase nuevo: no se vuela hacia atrás.
        if (TargetPercent < _shownPercent || !_timer.IsEnabled)
        {
            _shownPercent = TargetPercent;
            PlaceJet();
        }
    }

    private void UpdateTimer()
    {
        if (_model?.ShowProgressJet != true)
        {
            _timer.Stop();
            return;
        }
        if (_timer.IsEnabled) return;
        _clock.Restart();
        _lastTick = 0;
        _timer.Start();
    }

    private void Fly()
    {
        var now = _clock.Elapsed.TotalSeconds;
        var elapsed = now - _lastTick;
        _lastTick = now;
        // Se acerca al porcentaje real frenando al llegar, a la misma velocidad con cualquier tasa de refresco.
        _shownPercent += (TargetPercent - _shownPercent) * (1 - Math.Exp(-elapsed * 2.5));
        PlaceJet();
    }

    private void PlaceJet()
    {
        // Vaivén de dos ondas desfasadas para que no parezca un péndulo.
        var t = _timer.IsEnabled ? _clock.Elapsed.TotalSeconds : 0;
        var left = Math.Max(0, Bounds.Width - Jet.Width) * _shownPercent / 100;
        Canvas.SetLeft(Jet, left);
        Track.Width = Math.Max(0, Bounds.Width);
        // La estela llega hasta debajo de la llama.
        Trail.Width = Glow.Width = left + Jet.Width * .21;

        // La llama titila con ondas rápidas sin relación entre sí; se alarga cuando el jet acelera.
        var thrust = Math.Min(.5, Math.Abs(TargetPercent - _shownPercent) / 40);
        _flicker.ScaleX = .95 + thrust + .18 * Math.Sin(t * 31) + .1 * Math.Sin(t * 53);
        _flicker.ScaleY = 1 + .12 * Math.Sin(t * 43);
        Canvas.SetTop(Jet, (Height - Jet.Height) / 2 + 2.6 * Math.Sin(t * 2.6) + 1.1 * Math.Sin(t * 5.3));
        _tilt.Angle = 4 * Math.Cos(t * 2.6);

        FlightPath.Classes.Set("phase-start", _shownPercent < 30);
        FlightPath.Classes.Set("phase-progress", _shownPercent >= 30 && _shownPercent < 90);
        FlightPath.Classes.Set("phase-final", _shownPercent >= 90);
    }
}
