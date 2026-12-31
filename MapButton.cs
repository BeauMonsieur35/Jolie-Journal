using System.Numerics;
using System.Text.Json;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Interface.Utility;
using FFXIVClientStructs.FFXIV.Component.GUI;

namespace JolieJournal;

// Bouton carré fixé à la mini-carte, le même que ceux de Jolie-Auras et de Jolie-Miroir.
internal static unsafe class MapButton
{
    private sealed record Spot(int Size, int X, int Y);

    private static volatile Spot spot = new(28, 0, 0);

    // À la suite des boutons de Jolie-Auras et de Jolie-Miroir s'ils sont là, sinon dans le coin de la carte.
    // Relu au lancement et à chaque ouverture de la fenêtre : il suit donc les autres quand ils changent de place.
    public static void Refresh()
    {
        var here = Plugin.PluginInterface.InstalledPlugins.Select(p => p.InternalName).ToHashSet();
        var folder = Path.GetDirectoryName(Plugin.PluginInterface.ConfigFile.FullName)!;
        Task.Run(() =>
        {
            try
            {
                // Le dernier de la file d'abord.
                spot = (here.Contains("JolieMiroir") ? After("JolieMiroir", "ButtonSize", "ButtonX", "ButtonY", "SkinButtonSide", "ShowSkinButton") : null)
                    ?? (here.Contains("JolieAuras") ? After("JolieAuras", "MapButtonSize", "MapButtonX", "MapButtonY", "JobButtonSide", "ShowJobButton") : null)
                    ?? new Spot(28, 0, 0);
            }
            catch (Exception e) { Plugin.Log.Warning(e, "Place des autres boutons illisible"); }
        });

        // La place libre après les deux boutons de ce plugin ; rien s'il n'en montre aucun.
        Spot? After(string plugin, string sizeName, string xName, string yName, string sideName, string secondName)
        {
            var file = Path.Combine(folder, plugin + ".json");
            if (!File.Exists(file)) return null;
            using var json = JsonDocument.Parse(File.ReadAllText(file));
            var root = json.RootElement;
            int Number(string name, int other) => root.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out var n) ? n : other;
            bool Yes(string name) => !root.TryGetProperty(name, out var v) || v.ValueKind != JsonValueKind.False;
            var (first, second) = (Yes("ShowButton"), Yes(secondName));
            if (!first && !second) return null;
            var size = Math.Clamp(Number(sizeName, 28), 16, 64);
            // Jolie-Auras garde la place de son premier bouton même caché ; Jolie-Miroir, non.
            var step = ((first || plugin == "JolieAuras" ? 1 : 0) + (second ? 1 : 0)) * (size + 2);
            var (dx, dy) = Number(sideName, 0) switch { 1 => (step, 0), 2 => (0, -step), 3 => (0, step), _ => (-step, 0) };
            return new Spot(size, Number(xName, 0) + dx, Number(yName, 0) + dy);
        }
    }

    // Rien à l'écran, comme Jolie-Auras : chargement, changement de zone, cinématique, intermission.
    public static bool Hidden()
    {
        var c = Plugin.Condition;
        if (!Plugin.ClientState.IsLoggedIn || c[ConditionFlag.BetweenAreas] || c[ConditionFlag.BetweenAreas51]
            || c[ConditionFlag.WatchingCutscene] || c[ConditionFlag.OccupiedInCutSceneEvent] || c[ConditionFlag.WatchingCutscene78]) return true;
        // Intermission en défi ou raid : le jeu cache son interface de combat sans lancer de cinématique.
        return c[ConditionFlag.BoundByDuty] && Gone("_ActionBar") && Gone("_ParameterWidget");
    }

    private static bool Gone(string name)
    {
        var addon = Find(name);
        return addon != null && !addon->IsVisible;
    }

    // Vrai au clic.
    public static bool Draw(Config config)
    {
        if (!config.ShowButton || Hidden()) return false;
        // Le bouton suit la mini-carte (place et taille) ; carte cachée, bouton caché.
        var map = Find("_NaviMap");
        if (map == null || map->RootNode == null || !map->IsVisible) return false;
        if (Plugin.Textures.GetFromManifestResource(typeof(MapButton).Assembly, "JolieJournal.images.spriggan.png").GetWrapOrDefault() is not { } image) return false;
        var scale = map->Scale;
        var place = spot;
        var size = new Vector2(MathF.Round(place.Size * scale));
        var corner = new Vector2(map->X, map->Y) + new Vector2(map->RootNode->Width, map->RootNode->Height) * scale;
        var at = ImGui.GetMainViewport().Pos + corner - size + new Vector2(place.X, place.Y) * scale;
        return MapSquare("##joliejournalbouton", at, size, scale, "Jolie-Journal : clic pour ouvrir ou fermer le guide",
            (draw, min, max, tint) => draw.AddImage(image.Handle, min - (max - min) * 0.12f, max + (max - min) * 0.12f, Vector2.Zero, Vector2.One, tint));
    }

    public static AtkUnitBase* Find(string name) => (AtkUnitBase*)Plugin.GameGui.GetAddonByName(name).Address;

    // Un bouton de la mini-carte : fond, liserés, image et info-bulle. Vrai au clic.
    private static bool MapSquare(string id, Vector2 rectMin, Vector2 size, float scale, string tip,
        Action<ImDrawListPtr, Vector2, Vector2, uint> paint)
    {
        var result = false;
        rectMin = new Vector2(MathF.Round(rectMin.X), MathF.Round(rectMin.Y));

        // Toujours là tant que la mini-carte est affichée, même par-dessus une fenêtre du jeu (la grande carte, surtout).
        ImGuiHelpers.ForceNextWindowMainViewport();
        ImGui.SetNextWindowPos(rectMin);
        ImGui.SetNextWindowSize(size);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, Vector2.Zero);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowBorderSize, 0f);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowMinSize, Vector2.One);
        if (ImGui.Begin(id, ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoBackground | ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoSavedSettings | ImGuiWindowFlags.NoMove | ImGuiWindowFlags.NoResize | ImGuiWindowFlags.NoFocusOnAppearing | ImGuiWindowFlags.NoNav | ImGuiWindowFlags.NoBringToFrontOnFocus))
        {
            var pos = ImGui.GetCursorScreenPos();
            result = ImGui.InvisibleButton("##jabtn", size);
            var hovered = ImGui.IsItemHovered();
            var draw = ImGui.GetWindowDrawList();
            var rounding = Math.Max(2f, size.X * 0.1f);
            var line = Math.Max(1f, scale);
            // Fond gris foncé, liseré clair à l'intérieur et contour noir.
            var shade = hovered ? 0.24f : 0.15f;
            draw.AddRectFilled(pos, pos + size, ImGui.GetColorU32(new Vector4(shade, shade, shade, 1)), rounding);
            draw.AddRect(pos + new Vector2(line), pos + size - new Vector2(line), ImGui.GetColorU32(new Vector4(1, 1, 1, 0.14f)), rounding, ImDrawFlags.None, line);
            draw.AddRect(pos, pos + size, ImGui.GetColorU32(new Vector4(0, 0, 0, 1)), rounding, ImDrawFlags.None, line);
            var pad = new Vector2(MathF.Round(size.X * 0.14f));
            paint(draw, pos + pad, pos + size - pad, ImGui.GetColorU32(new Vector4(1, 1, 1, hovered ? 1f : 0.9f)));
            if (hovered) ImGui.SetTooltip(tip);
        }

        ImGui.End();
        ImGui.PopStyleVar(3);
        return result;
    }
}
