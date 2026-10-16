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
        _ => kind.ToString(),
    };

    public static string ActivityDetail(AppSettings settings, ActivityEntry entry)
    {
        if (!IsSpanish(settings)) return entry.Detail;
        return entry.Kind switch
        {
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
}
