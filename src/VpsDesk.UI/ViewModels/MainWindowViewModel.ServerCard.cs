using System.Text;
using VpsDesk.Desktop.Converters;
using VpsDesk.Desktop.Localization;
using VpsDesk.Domain.Servers;

namespace VpsDesk.Desktop.ViewModels;

public partial class MainWindowViewModel
{
    /// <summary>
    /// Ficha que la terminal imprime al conectar. Se arma en la app con lo que el Panel ya leyó: no envía
    /// ningún comando al servidor ni ensucia su historial. Cabe en el ancho de un teléfono.
    /// </summary>
    internal string BuildServerCard(ServerProfile server)
    {
        const string reset = "\u001b[0m";
        const string bold = "\u001b[1m";
        const string accent = "\u001b[96m";
        const string second = "\u001b[95m";
        const string muted = "\u001b[90m";

        var card = new StringBuilder("\r\n");
        void Line(string text) => card.Append(' ').Append(text).Append(reset).Append("\r\n");
        void Field(string label, string value) => Line($"{second}{label,-10}{reset}{value}");
        void Meter(string label, double percent)
        {
            var filled = (int)Math.Clamp(Math.Round(percent / 10), 0, 10);
            var color = percent >= 90 ? "\u001b[91m" : percent >= 70 ? "\u001b[93m" : "\u001b[92m";
            Field(label, $"{color}{new string('█', filled)}{muted}{new string('░', 10 - filled)}{reset} {percent:F0}%");
        }

        Line($"{bold}{accent}{server.Username}{reset}{muted}@{reset}{bold}{accent}{server.Host}");
        Line($"{muted}{new string('─', 30)}");
        Field(LocalizationService.T("Boot_Server"), server.Name);
        Field(LocalizationService.T("Card_Environment"), DisplayNameConverter.Label(server.Environment));

        // Solo si el Panel ya tiene datos de ESTE servidor.
        if (ConnectionStatus == "SSH Online" && ActiveServerId == server.Id)
        {
            Field(LocalizationService.T("Card_Uptime"), Uptime);
            Meter("CPU", CpuUsage);
            Meter(LocalizationService.T("Card_Memory"), MemoryUsage);
            Meter(LocalizationService.T("Card_Disk"), DiskUsage);
            if (DockerStatus is not ("Unknown" or "Unavailable")) Field("Docker", DisplayNameConverter.Label(DockerStatus));
        }

        card.Append("\r\n ");
        for (var color = 0; color < 8; color++) card.Append("\u001b[").Append(100 + color).Append("m   ");
        return card.Append(reset).Append("\r\n\r\n").ToString();
    }
}
