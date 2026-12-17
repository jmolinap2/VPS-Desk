namespace VpsDesk.Desktop.ViewModels;

public enum DeploymentFinaleOutcome
{
    None,
    Success,
    Failed,
    /// <summary>La persona detuvo el pase: el avión frena y el piloto baja.</summary>
    Cancelled
}
