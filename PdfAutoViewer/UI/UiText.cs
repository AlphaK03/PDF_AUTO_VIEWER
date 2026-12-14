using PdfAutoViewer.Core;

namespace PdfAutoViewer.UI;

internal static class UiText
{
    public const string AppName = "Philips Document Flow (PDF)";

    public static bool IsSpanish(AppSettings settings) =>
        settings.InterfaceLanguage == InterfaceLanguage.Spanish;

    public static string Get(AppSettings settings, string spanish, string english) =>
        IsSpanish(settings) ? spanish : english;

    // Each viewer has its own STA thread. Refresh on the owning UI thread and
    // detach on disposal so settings never keep closed windows alive.
    public static void Bind(AppSettings settings, Control control, Action refresh)
    {
        void Changed(object? sender, EventArgs args)
        {
            if (control.IsDisposed || !control.IsHandleCreated) return;
            try
            {
                if (control.InvokeRequired) control.BeginInvoke(refresh);
                else refresh();
            }
            catch (InvalidOperationException) { }
        }
        settings.InterfaceLanguageChanged += Changed;
        control.Disposed += (_, _) => settings.InterfaceLanguageChanged -= Changed;
        control.HandleCreated += (_, _) => refresh();
        refresh();
    }

    public static string ActivityLabel(AppSettings settings, ActivityKind kind) => kind switch
    {
        ActivityKind.Downloaded => Get(settings, "Descargado", "Downloaded"),
        ActivityKind.Opened => Get(settings, "Abierto", "Opened"),
        ActivityKind.NotOpened => Get(settings, "No abierto", "Not opened"),
        ActivityKind.Replaced => Get(settings, "Reemplazado", "Replaced"),
        ActivityKind.ClosedByUser => Get(settings, "Cerrado por usuario", "Closed by user"),
        ActivityKind.TimeLimit => Get(settings, "Cerrado (límite)", "Closed (time limit)"),
        ActivityKind.Deleted => Get(settings, "Eliminado", "Deleted"),
        ActivityKind.DeletePending => Get(settings, "Eliminación pendiente", "Delete pending"),
        ActivityKind.Error => Get(settings, "Error", "Error"),
        ActivityKind.Configuration => Get(settings, "Configuración", "Configuration"),
        ActivityKind.ConfigurationError => Get(settings, "Error de configuración", "Configuration error"),
        _ => kind.ToString(),
    };

    public static string ActivityDetail(AppSettings settings, ActivityEntry entry)
    {
        if (!IsSpanish(settings)) return entry.Detail;
        return entry.Kind switch
        {
            ActivityKind.Configuration or ActivityKind.ConfigurationError => TranslateEdgeDetail(entry.Detail),
            ActivityKind.NotOpened when entry.Detail.StartsWith("kept instead: ") =>
                "se conservó: " + entry.Detail[14..],
            ActivityKind.Replaced when entry.Detail.StartsWith("replaced by: ") =>
                "reemplazado por: " + entry.Detail[13..],
            ActivityKind.TimeLimit => "Límite de visualización de 20 minutos",
            ActivityKind.DeletePending => "Bloqueado por otro programa; reintentos cada 20 s",
            ActivityKind.Deleted when entry.Detail == "after retry" => "tras reintento",
            _ => entry.Detail, // Preserve technical exception details verbatim.
        };
    }

    private static string TranslateEdgeDetail(string detail)
    {
        if (detail == "Edge test pop-up permission waiting for Edge to close completely.") return "Pop-ups de prueba: esperando a que Edge se cierre por completo para guardar el permiso.";
        if (detail.StartsWith("Edge test pop-up permission allowed in profile ")) return "Pop-ups permitidos solo para googlechrome.github.io en el perfil de Edge.";
        if (detail == "Edge test pop-up permission reverted; reapplies on app restart.") return "Permiso de pop-ups de prueba restaurado; se reaplicará al reiniciar la app.";
        if (detail == "Edge pop-up permission unchanged; no app-owned change.") return "No había un permiso de pop-ups creado por la app que deshacer.";
        if (detail == "Edge test pop-up permission changed manually; preserved.") return "El permiso de pop-ups cambió manualmente; se conserva sin sobrescribirlo.";
        const string permissionError = "Edge test pop-up permission error: ";
        if (detail.StartsWith(permissionError)) return "No se pudo guardar el permiso de pop-ups de prueba: " + detail[permissionError.Length..];
        if (detail == "Edge downloads configured") return "Ruta de descargas de Edge fijada a la carpeta vigilada. Verificar en edge://policy.";
        if (detail == "Edge test pop-ups configured") return "Permiso de pop-ups guardado para googlechrome.github.io. Verificar en edge://policy.";
        if (detail == "Edge downloads disabled") return "Se deshicieron los cambios propios de descargas; se reaplicarán al reiniciar la app.";
        if (detail == "Edge test pop-ups disabled") return "Se deshizo el permiso propio de pop-ups; se reaplicará al reiniciar la app.";
        if (detail.StartsWith("Edge downloads error: ")) return "No se pudo fijar la carpeta de Edge: " + detail[22..];
        if (detail.StartsWith("Edge test pop-ups error: ")) return "No se pudo permitir pop-ups de prueba: " + detail[24..];
        if (detail.StartsWith("Edge undo error: ")) return "No se pudieron deshacer los cambios de Edge: " + detail[17..];
        return detail;
    }
}
