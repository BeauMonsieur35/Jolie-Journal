using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;

namespace JolieJournal;

// Style des fenêtres (bleu nuit et crème, coins arrondis, titres dorés, fin liseré en haut) et quelques composants maison.
internal static class Ui
{
    // Titres du menu, choix en cours et repères : la couleur du liseré, éclaircie si elle est trop sombre pour être lue.
    public static Vector4 Gold
    {
        get
        {
            var light = Light(StripColor);
            return (light < 0.45f ? Vector4.Lerp(StripColor, Vector4.One, (0.45f - light) / (1 - light)) : StripColor) with { W = 1 };
        }
    }
    public static readonly Vector4 TitleInk = new(0xF0 / 255f, 0xD6 / 255f, 0x8C / 255f, 1f); // jaune doux des titres de cadres
    public static Vector4 Muted => Clear(new(0.56f, 0.57f, 0.67f, 1f));
    // Blanc cassé (F6EED4) : la couleur de départ de tous les textes blancs, en jeu et dans les fenêtres.
    public static readonly Vector4 Ink = new(0xF6 / 255f, 0xEE / 255f, 0xD4 / 255f, 1f);
    // Textes des fenêtres, pris dans les réglages de Jolie-Auras.
    public static Vector4 Cream { get; set; } = Ink;

    // Textes discrets : éclaircis d'autant que le fond choisi est clair, pour rester lisibles.
    private static Vector4 Clear(Vector4 color)
    {
        var more = Math.Clamp(MathF.Max(BackColor.X, MathF.Max(BackColor.Y, BackColor.Z)) - 0.047f, 0, 0.3f);
        return Vector4.Min(color + new Vector4(more, more, more, 0), Vector4.One);
    }

    public static readonly Vector4 StripDefault = new(0xD6 / 255f, 0xA3 / 255f, 0xD8 / 255f, 1f); // lilas

    // Fond des fenêtres, pris dans les réglages de Jolie-Auras. Le gris de Frost UI.
    public static readonly Vector4 BackDefault = new(0.022f, 0.025f, 0.047f, 0.98f); // bleu nuit
    public static Vector4 BackColor { get; set; } = BackDefault;

    // Le fond (0.065), puis des tons de plus en plus clairs de la même teinte : cartes, champs et boutons.
    public static Vector4 Night(float v, float a = 1f)
    {
        var back = BackColor;
        var top = MathF.Max(back.X, MathF.Max(back.Y, back.Z));
        var hue = top < 0.004f ? Vector4.One : Vector4.Lerp(Vector4.One, back / top, 0.45f);
        var lift = (v - 0.065f) * 1.1f;
        return new Vector4(Math.Clamp(back.X + hue.X * lift, 0, 1), Math.Clamp(back.Y + hue.Y * lift, 0, 1), Math.Clamp(back.Z + hue.Z * lift, 0, 1), a);
    }

    public static Vector4 Back(float alpha) => Night(0.065f, alpha);

    private static float Round(float points) => MathF.Round(points * ImGuiHelpers.GlobalScale);

    // Couleur du liseré, prise dans les réglages de Jolie-Auras.
    public static Vector4 StripColor { get; set; } = StripDefault;

    // Interrupteurs allumés et cases cochées : la couleur du liseré, toujours opaque.
    private static Vector4 Accent => StripColor with { W = 1 };
    private static float Light(Vector4 color) => color.X * 0.3f + color.Y * 0.59f + color.Z * 0.11f;

    // Fin liseré tout en haut de la fenêtre courante, coins arrondis compris. À appeler juste après Begin.
    // Une fenêtre transparente (alpha) a un liseré aussi transparent qu'elle.
    public static void Strip(float alpha = 1)
    {
        if (alpha <= 0) return;
        var draw = ImGui.GetWindowDrawList();
        var min = ImGui.GetWindowPos();
        var max = min + ImGui.GetWindowSize();
        var round = ImGui.GetStyle().WindowRounding;
        draw.PushClipRect(min, new Vector2(max.X, min.Y + MathF.Max(2, Round(3))), false);
        draw.AddRectFilled(min, new Vector2(max.X, min.Y + round * 2 + Round(6)), ImGui.GetColorU32(StripColor with { W = StripColor.W * alpha }), round, ImDrawFlags.RoundCornersTop);
        draw.PopClipRect();
    }

    // Police des titres (Urbanist), posée par la fenêtre.
    public static Dalamud.Interface.ManagedFontAtlas.IFontHandle? HeadFont { get; set; }
    public const float HeadSize = 18;

    public static IDisposable? Heading() => HeadFont == null ? null : Fonts.Push(HeadFont, HeadSize * ImGuiHelpers.GlobalScale);

    // Fond d'un aperçu : sombre, avec une lueur de la couleur du plugin qui monte du bas.
    public static void Stage(ImDrawListPtr draw, Vector2 min, Vector2 max)
    {
        draw.AddRectFilled(min, max, ImGui.GetColorU32(Night(0.035f)));
        var (none, glow) = (ImGui.GetColorU32(Gold with { W = 0 }), ImGui.GetColorU32(Gold with { W = 0.13f }));
        draw.AddRectFilledMultiColor(min, max, none, none, glow, glow);
    }

    private const int ColorCount = 40;
    private const int VarCount = 11;

    private static void Color(ImGuiCol slot, float r, float g, float b, float a = 1f) =>
        ImGui.PushStyleColor(slot, r == g && g == b ? Night(r, a) : new Vector4(r, g, b, a));

    // À appeler avant Begin ; PopStyle après End.
    public static void PushStyle()
    {
        Color(ImGuiCol.WindowBg, 0.065f, 0.065f, 0.065f, BackColor.W);
        Color(ImGuiCol.ChildBg, 0.085f, 0.085f, 0.085f);
        Color(ImGuiCol.PopupBg, 0.08f, 0.08f, 0.08f, 0.98f);
        Color(ImGuiCol.Border, 0.20f, 0.20f, 0.20f);
        Color(ImGuiCol.TitleBg, 0.05f, 0.05f, 0.05f);
        Color(ImGuiCol.TitleBgActive, 0.065f, 0.065f, 0.065f);
        Color(ImGuiCol.FrameBg, 0.105f, 0.105f, 0.105f);
        Color(ImGuiCol.FrameBgHovered, 0.15f, 0.15f, 0.15f);
        Color(ImGuiCol.FrameBgActive, 0.18f, 0.18f, 0.18f);
        Color(ImGuiCol.Button, 0.125f, 0.125f, 0.125f);
        Color(ImGuiCol.ButtonHovered, 0.19f, 0.19f, 0.19f);
        Color(ImGuiCol.ButtonActive, 0.25f, 0.25f, 0.25f);
        Color(ImGuiCol.Header, 0.13f, 0.13f, 0.13f);
        Color(ImGuiCol.HeaderHovered, 0.19f, 0.19f, 0.19f);
        Color(ImGuiCol.HeaderActive, 0.24f, 0.24f, 0.24f);
        Color(ImGuiCol.Tab, 0f, 0f, 0f, 0f);
        Color(ImGuiCol.TabHovered, 0.15f, 0.15f, 0.15f);
        Color(ImGuiCol.TabActive, 0.085f, 0.085f, 0.085f);
        Color(ImGuiCol.Separator, 0.17f, 0.17f, 0.17f);
        ImGui.PushStyleColor(ImGuiCol.Text, Cream with { W = 1 });
        Color(ImGuiCol.TextDisabled, Muted.X, Muted.Y, Muted.Z);
        ImGui.PushStyleColor(ImGuiCol.CheckMark, Accent);
        Color(ImGuiCol.SliderGrab, Cream.X, Cream.Y, Cream.Z, 0.85f);
        Color(ImGuiCol.SliderGrabActive, Cream.X, Cream.Y, Cream.Z);
        Color(ImGuiCol.ScrollbarBg, 0f, 0f, 0f, 0f);
        Color(ImGuiCol.ScrollbarGrab, 0.22f, 0.22f, 0.22f);
        Color(ImGuiCol.TextSelectedBg, Gold.X, Gold.Y, Gold.Z, 0.35f);

        // Le reste du thème d'ImGui est bleu par défaut.
        Color(ImGuiCol.TitleBgCollapsed, 0.05f, 0.05f, 0.05f);
        Color(ImGuiCol.TabUnfocused, 0f, 0f, 0f, 0f);
        Color(ImGuiCol.TabUnfocusedActive, 0.085f, 0.085f, 0.085f);
        Color(ImGuiCol.ScrollbarGrabHovered, 0.30f, 0.30f, 0.30f);
        Color(ImGuiCol.ScrollbarGrabActive, 0.38f, 0.38f, 0.38f);
        Color(ImGuiCol.SeparatorHovered, 0.40f, 0.40f, 0.40f);
        Color(ImGuiCol.SeparatorActive, Gold.X, Gold.Y, Gold.Z);
        Color(ImGuiCol.ResizeGrip, 0.25f, 0.25f, 0.25f);
        Color(ImGuiCol.ResizeGripHovered, 0.40f, 0.40f, 0.40f);
        Color(ImGuiCol.ResizeGripActive, Gold.X, Gold.Y, Gold.Z);
        Color(ImGuiCol.TableHeaderBg, 0.13f, 0.13f, 0.13f);
        Color(ImGuiCol.MenuBarBg, 0.085f, 0.085f, 0.085f);
        Color(ImGuiCol.NavHighlight, 0.45f, 0.45f, 0.45f);

        ImGui.PushStyleVar(ImGuiStyleVar.WindowRounding, Round(10));
        ImGui.PushStyleVar(ImGuiStyleVar.ChildRounding, 0f);
        ImGui.PushStyleVar(ImGuiStyleVar.PopupRounding, Round(8));
        ImGui.PushStyleVar(ImGuiStyleVar.FrameRounding, Round(6));
        ImGui.PushStyleVar(ImGuiStyleVar.GrabRounding, Round(4));
        ImGui.PushStyleVar(ImGuiStyleVar.ScrollbarRounding, Round(6));
        ImGui.PushStyleVar(ImGuiStyleVar.TabRounding, 0f);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowBorderSize, 1f);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(14, 12));
        ImGui.PushStyleVar(ImGuiStyleVar.FramePadding, new Vector2(8, 5));
        ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, new Vector2(10, 8));
    }

    public static void PopStyle()
    {
        ImGui.PopStyleVar(VarCount);
        ImGui.PopStyleColor(ColorCount);
    }

    // Champs et boutons plus clairs que les cartes, pour bien les voir.
    public static void PushFields()
    {
        Color(ImGuiCol.FrameBg, 0.155f, 0.155f, 0.155f);
        Color(ImGuiCol.FrameBgHovered, 0.20f, 0.20f, 0.20f);
        Color(ImGuiCol.Button, 0.18f, 0.18f, 0.18f);
        Color(ImGuiCol.ButtonHovered, 0.25f, 0.25f, 0.25f);
        Color(ImGuiCol.ButtonActive, 0.31f, 0.31f, 0.31f);
        Color(ImGuiCol.Border, 0.27f, 0.27f, 0.27f);
        ImGui.PushStyleVar(ImGuiStyleVar.FrameBorderSize, 1f);
    }

    public static void PopFields()
    {
        ImGui.PopStyleVar();
        ImGui.PopStyleColor(6);
    }

    // Champ de recherche, avec une croix à droite pour l'effacer dès qu'il contient du texte.
    public static void Search(string id, ref string text, float width)
    {
        var side = ImGui.GetFrameHeight();
        var at = ImGui.GetCursorScreenPos();
        var draw = ImGui.GetWindowDrawList();
        draw.AddRectFilled(at, at + new Vector2(width, side), ImGui.GetColorU32(ImGuiCol.FrameBg), ImGui.GetStyle().FrameRounding);
        ImGui.PushStyleColor(ImGuiCol.FrameBg, 0);
        ImGui.PushStyleColor(ImGuiCol.FrameBgHovered, 0);
        ImGui.PushStyleColor(ImGuiCol.FrameBgActive, 0);
        ImGui.SetNextItemWidth(width - side);
        ImGui.InputTextWithHint(id, "Rechercher…", ref text, 60);
        ImGui.PopStyleColor(3);
        ImGui.SameLine(0, 0);
        if (text.Length == 0) { ImGui.Dummy(new Vector2(side)); return; }
        var clear = ImGui.InvisibleButton(id + "effacer", new Vector2(side));
        var hovered = ImGui.IsItemHovered();
        var ink = ImGui.GetColorU32(hovered ? Vector4.One : Muted);
        var middle = at + new Vector2(width - side / 2, side / 2);
        var arm = side * 0.18f;
        draw.AddLine(middle - new Vector2(arm), middle + new Vector2(arm), ink, 1.6f);
        draw.AddLine(middle + new Vector2(-arm, arm), middle + new Vector2(arm, -arm), ink, 1.6f);
        if (hovered) ImGui.SetTooltip("Effacer");
        if (clear) text = string.Empty;
    }

    // Choix côte à côte : chacun prend la place de son nom, et le reste est partagé.
    public static bool Segments(ref int index, string[] names, float width, string id)
    {
        var words = names.Select(n => ImGui.CalcTextSize(n).X + 6).ToArray();
        var spare = MathF.Max(0, (width - 2 * (names.Length - 1) - words.Sum()) / names.Length);
        var at = ImGui.GetCursorScreenPos();
        var changed = false;
        ImGui.PushID(id);
        ImGui.PushStyleVar(ImGuiStyleVar.FramePadding, new Vector2(2, ImGui.GetStyle().FramePadding.Y));
        var left = 0f;
        for (var i = 0; i < names.Length; i++)
        {
            var wide = MathF.Floor(words[i] + spare);
            ImGui.SetCursorScreenPos(at + new Vector2(left, 0));
            left += wide + 2;
            var on = i == index;
            ImGui.PushStyleColor(ImGuiCol.Button, on ? Night(0.29f) : Night(0.155f));
            ImGui.PushStyleColor(ImGuiCol.Text, on ? Gold : Muted);
            if (ImGui.Button($"{names[i]}##{i}", new Vector2(wide, 0)) && !on) { index = i; changed = true; }
            ImGui.PopStyleColor(2);
        }

        ImGui.PopStyleVar();
        ImGui.PopID();
        return changed;
    }

    // Interrupteur suivi de son nom, comme dans Jolie-Auras. Vrai au clic.
    public static bool Switch(string name, ref bool on, string help)
    {
        var line = ImGui.GetFontSize();
        var size = new Vector2(MathF.Round(line * 1.9f), MathF.Round(line * 1.05f));
        var at = ImGui.GetCursorScreenPos();
        var pressed = ImGui.InvisibleButton(name, new Vector2(size.X + line * 0.5f + ImGui.CalcTextSize(name).X, size.Y));
        if (ImGui.IsItemHovered())
        {
            ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
            ImGui.SetTooltip(help);
        }

        if (pressed) on = !on;
        var draw = ImGui.GetWindowDrawList();
        var radius = size.Y / 2;
        draw.AddRectFilled(at, at + size, ImGui.GetColorU32(on ? Accent : Night(0.25f)), radius);
        draw.AddCircleFilled(new Vector2(on ? at.X + size.X - radius : at.X + radius, at.Y + radius), radius - 2, ImGui.GetColorU32(on && Light(Accent) > 0.35f ? Night(0.065f) with { W = 1 } : Cream), 20);
        draw.AddText(new Vector2(at.X + size.X + line * 0.5f, MathF.Round(at.Y + (size.Y - line) / 2)), ImGui.GetColorU32(on ? Cream : Muted), name);
        return pressed;
    }

    // Le début du texte, suivi de « … », quand il est trop long.
    public static string Short(string text, float width)
    {
        if (ImGui.CalcTextSize(text).X <= width) return text;
        var keep = text.Length;
        while (keep > 1 && ImGui.CalcTextSize(text[..keep] + "…").X > width) keep--;
        return text[..keep].TrimEnd() + "…";
    }

    // Fond d'un cadre, avec le même bord que ceux de Jolie-Auras.
    public static void Panel(Vector2 min, Vector2 max)
    {
        var draw = ImGui.GetWindowDrawList();
        draw.AddRectFilled(min, max, ImGui.GetColorU32(Night(0.105f)), Round(8));
        draw.AddRect(min, max, ImGui.GetColorU32(Accent with { W = 0.24f }), Round(8));
    }

    // Ligne d'une liste : nom, et une phrase grise dessous. Vrai au clic.
    public static bool Item(string id, string name, string below, bool on, float width, bool blurred = false)
    {
        var line = ImGui.GetFontSize();
        var high = MathF.Round(line * (below.Length > 0 ? 2.5f : 1.6f));
        var at = ImGui.GetCursorScreenPos();
        var pressed = ImGui.InvisibleButton(id, new Vector2(width, high));
        var hot = ImGui.IsItemHovered();
        var draw = ImGui.GetWindowDrawList();
        if (on || hot) draw.AddRectFilled(at, at + new Vector2(width, high), ImGui.GetColorU32(on ? Gold with { W = 0.2f } : Night(0.14f)), Round(6));
        if (on) draw.AddRectFilled(at + new Vector2(0, Round(5)), at + new Vector2(Round(3), high - Round(5)), ImGui.GetColorU32(Gold), Round(2));
        var x = at.X + Round(11);
        var shown = Short(name, width - Round(18));
        var place = new Vector2(x, at.Y + MathF.Round(line * 0.25f));
        if (blurred) Blur.Text(place, shown, on ? Gold : Cream);
        else draw.AddText(place, ImGui.GetColorU32(on ? Gold : Cream), shown);
        if (below.Length > 0) draw.AddText(new Vector2(x, at.Y + MathF.Round(line * 1.25f)), ImGui.GetColorU32(Muted), Short(below, width - Round(18)));
        if (hot && shown != name && !blurred) ImGui.SetTooltip(name);
        return pressed;
    }
}
