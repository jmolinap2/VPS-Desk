using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using VpsDesk.Desktop.ViewModels;

namespace VpsDesk.Desktop.Views;

/// <summary>A short, non-interactive finale; it never changes the deployment state.</summary>
public partial class DeploymentFinale : UserControl
{
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(16) };
    private readonly Stopwatch _clock = new();
    private readonly RotateTransform _rotation = new();
    private readonly RotateTransform _armWave = new();
    private DeploymentsViewModel? _model;
    private DeploymentFinaleOutcome _outcome;
    private Point _origin;

    public DeploymentFinale()
    {
        InitializeComponent();
        Aircraft.RenderTransform = _rotation;
        PilotArm.RenderTransform = _armWave;
        _timer.Tick += (_, _) => Animate();
        DataContextChanged += (_, _) => AttachModel();
        AttachedToVisualTree += (_, _) => AttachModel();
        DetachedFromVisualTree += (_, _) => { Stop(); DetachModel(); };
    }

    private void AttachModel()
    {
        DetachModel();
        _model = DataContext as DeploymentsViewModel;
        if (_model is not null) _model.PropertyChanged += OnModelChanged;
    }

    private void DetachModel()
    {
        if (_model is not null) _model.PropertyChanged -= OnModelChanged;
        _model = null;
    }

    private void OnModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(DeploymentsViewModel.DeploymentFinale)) return;
        if (_model?.DeploymentFinale == DeploymentFinaleOutcome.None) { Stop(); return; }
        if (_model is null || !IsEffectivelyVisible || Bounds.Width <= 0 || Bounds.Height <= 0) return;
        Start(_model.DeploymentFinale);
    }

    private void Start(DeploymentFinaleOutcome outcome)
    {
        Stop();
        _outcome = outcome;
        var jet = this.GetVisualParent()?.GetVisualDescendants().OfType<DeploymentJet>()
            .FirstOrDefault();
        _origin = jet?.TranslatePoint(jet.JetCenter, this)
            ?? new Point(Bounds.Width * .5, Bounds.Height * .65);
        _origin = new Point(Math.Clamp(_origin.X, 38, Math.Max(38, Bounds.Width - 38)),
            Math.Clamp(_origin.Y, 36, Math.Max(36, Bounds.Height - 36)));
        _clock.Restart();
        Animate();
        _timer.Start();
    }

    private void Animate()
    {
        var seconds = _clock.Elapsed.TotalSeconds;
        if (_outcome == DeploymentFinaleOutcome.Success)
        {
            var t = Math.Clamp(seconds / 2.5, 0, 1);
            var eased = t * t * (3 - 2 * t);
            var x = Lerp(_origin.X, Bounds.Width * .55, eased);
            var y = Lerp(_origin.Y, -45, eased);
            PlaceAircraft(x, y, Lerp(0, -72, Math.Min(1, t * 3)));
            Aircraft.Opacity = t < .82 ? 1 : (1 - t) / .18;
            Canvas.SetLeft(Clouds, Math.Max(0, (Bounds.Width - 300) / 2));
            Canvas.SetTop(Clouds, 0);
            Clouds.Opacity = Math.Min(.85, t * 2);
            if (t >= 1) Stop();
        }
        else if (_outcome == DeploymentFinaleOutcome.Cancelled)
        {
            AnimateCancelled(seconds);
        }
        else if (_outcome == DeploymentFinaleOutcome.Failed)
        {
            var t = Math.Clamp(seconds / 2.1, 0, 1);
            var (x, y, angle) = Dive(t);
            PlaceAircraft(x, y, angle);
            Aircraft.Opacity = t < .98 ? 1 : 0;
            Alarm.Opacity = (int)(seconds / .12) % 2 == 0 ? 1 : 0;
            PuffSmoke(seconds);
            if (t >= 1)
            {
                var burst = Math.Clamp((seconds - 2.1) / .8, 0, 1);
                var size = 15 + 105 * burst;
                BlastRing.Width = BlastRing.Height = size;
                Canvas.SetLeft(BlastRing, x - size / 2);
                Canvas.SetTop(BlastRing, Bounds.Height - 28 - size / 2);
                BlastRing.Opacity = 1 - burst;
                Canvas.SetLeft(Blast, x - 40);
                Canvas.SetTop(Blast, Bounds.Height - 68);
                Blast.Opacity = 1 - burst;
                if (burst >= 1) Stop();
            }
        }
    }

    // Cancelación: el avión frena sin dramatismo, se apaga en ámbar y el piloto baja de la cabina,
    // salta delante del morro y saluda. Es una parada ordenada, no un accidente.
    private void AnimateCancelled(double seconds)
    {
        const double brake = 1.1, jumpAt = 1.25, landAt = 2.05, fadeAt = 4.3, end = 4.9;
        var b = Math.Clamp(seconds / brake, 0, 1);
        var slow = 1 - (1 - b) * (1 - b);
        var planeX = Math.Min(_origin.X + 16 * slow, Math.Max(38, Bounds.Width - 38));
        PlaceAircraft(planeX, _origin.Y, 3 * Math.Sin(b * Math.PI) * (1 - b));
        var fade = Math.Clamp((seconds - fadeAt) / (end - fadeAt), 0, 1);
        Aircraft.Opacity = 1 - fade;
        SpeedLines.Opacity = 1 - Math.Min(1, b * 1.6);
        Halt.Opacity = .85 * slow;

        // Si falta espacio delante del morro, el piloto baja por detrás del avión.
        var cockpit = new Point(planeX - 38 + 58, _origin.Y - 18 + 12);
        var landingX = planeX + 68 <= Bounds.Width ? planeX + 62 : Math.Max(12, planeX - 45);
        var ground = new Point(landingX, _origin.Y + 8);
        var u = Math.Clamp((seconds - jumpAt) / (landAt - jumpAt), 0, 1);
        var px = Lerp(cockpit.X, ground.X, u);
        var jumpHeight = Math.Clamp(cockpit.Y - Pilot.Height - 2, 0, 26);
        var py = Lerp(cockpit.Y, ground.Y, u) - jumpHeight * 4 * u * (1 - u);
        // Aterriza con un pequeño rebote de las piernas.
        if (seconds > landAt) py -= 2.5 * Math.Max(0, Math.Sin((seconds - landAt) * 16)) * Math.Exp(-(seconds - landAt) * 5);
        Canvas.SetLeft(Pilot, px - 6);
        Canvas.SetTop(Pilot, py - 22);
        Pilot.Opacity = Math.Clamp((seconds - jumpAt) / .15, 0, 1) * (1 - fade);
        _armWave.Angle = seconds > landAt ? 150 + 22 * Math.Sin((seconds - landAt) * 11) : 20;
        if (seconds >= end) Stop();
    }

    // Trayectoria de la caída (t de 0 a 1): un último tirón hacia arriba y en picado.
    private (double X, double Y, double Angle) Dive(double t)
    {
        var rise = Math.Min(1, t / .3);
        var fall = Math.Clamp((t - .3) / .7, 0, 1);
        var y = t > .3
            ? Lerp(_origin.Y - 65, Bounds.Height - 28, fall * fall)
            : _origin.Y - 65 * Math.Sin(rise * Math.PI / 2);
        var x = Math.Clamp(_origin.X + 80 * t, 38, Math.Max(38, Bounds.Width - 38));
        return (x, y, t < .3 ? -25 * rise : Lerp(-25, 75, fall));
    }

    // Cada bocanada nace donde estaba el avión en su momento; luego crece, sube y se disipa.
    private void PuffSmoke(double seconds)
    {
        for (var i = 0; i < Smoke.Children.Count; i++)
        {
            var puff = (Control)Smoke.Children[i];
            var born = i * .175;
            var age = seconds - born;
            if (age < 0) continue;
            var (x, y, _) = Dive(born / 2.1);
            var size = 10 + 26 * age;
            puff.Width = puff.Height = size;
            Canvas.SetLeft(puff, x - 24 - size / 2);
            Canvas.SetTop(puff, y - 14 * age - size / 2);
            puff.Opacity = Math.Max(0, .65 * (1 - age / 1.2));
        }
    }

    private void PlaceAircraft(double x, double y, double angle)
    {
        Canvas.SetLeft(Aircraft, x - 38);
        Canvas.SetTop(Aircraft, y - 18);
        _rotation.Angle = angle;
    }

    private void Stop()
    {
        _timer.Stop();
        _clock.Reset();
        _outcome = DeploymentFinaleOutcome.None;
        Aircraft.Opacity = Alarm.Opacity = Halt.Opacity = Clouds.Opacity = Blast.Opacity = BlastRing.Opacity = Pilot.Opacity = 0;
        SpeedLines.Opacity = 1;
        foreach (var puff in Smoke.Children) puff.Opacity = 0;
    }

    private static double Lerp(double a, double b, double t) => a + (b - a) * t;
}
