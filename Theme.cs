using System.Numerics;
using System.Text.Json;

namespace JolieJournal;

// Les couleurs de fenêtre choisies dans Jolie-Auras, si ce plugin a été utilisé : les deux fenêtres se ressemblent.
internal static class Theme
{
    private static Task<(Vector4 Strip, Vector4 Back, Vector4 Ink)?>? reading;

    // Relues à chaque ouverture, sans faire attendre l'image.
    public static void Refresh() => reading = Task.Run(Read);

    public static void Apply()
    {
        if (reading is not { IsCompletedSuccessfully: true } done) return;
        if (done.Result is { } found) (Ui.StripColor, Ui.BackColor, Ui.Cream) = found;
        reading = null;
    }

    private static (Vector4, Vector4, Vector4)? Read()
    {
        try
        {
            var file = Path.Combine(Path.GetDirectoryName(Plugin.PluginInterface.ConfigFile.FullName)!, "JolieAuras.json");
            if (!File.Exists(file)) return null;
            using var json = JsonDocument.Parse(File.ReadAllText(file));
            return (Color("StripColor", Ui.StripDefault), Color("WindowColor", Ui.BackDefault), Color("WindowTextColor", Ui.Ink));

            Vector4 Color(string name, Vector4 other)
            {
                if (!json.RootElement.TryGetProperty(name, out var c) || c.ValueKind != JsonValueKind.Object) return other;
                float Part(string part, float instead) => c.TryGetProperty(part, out var v) && v.TryGetSingle(out var n) ? n : instead;
                return new Vector4(Part("X", other.X), Part("Y", other.Y), Part("Z", other.Z), Part("W", other.W));
            }
        }
        catch (Exception e)
        {
            Plugin.Log.Warning(e, "Couleurs de Jolie-Auras illisibles");
            return null;
        }
    }
}
