using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;

namespace JolieJournal;

// Habillage de la fenêtre, repris de Jolie-Auras.
public sealed partial class Window
{
    // Sans barre de titre, c'est le haut de la fenêtre qui la déplace.
    private static void MoveWindow(Vector2 size)
    {
        ImGui.SetCursorPos(Vector2.Zero);
        ImGui.InvisibleButton("##deplacer", size);
        ImGui.SetItemAllowOverlap();
        if (ImGui.IsItemActive() && ImGui.IsMouseDragging(ImGuiMouseButton.Left)) ImGui.SetWindowPos(ImGui.GetWindowPos() + ImGui.GetIO().MouseDelta);
    }

    private static bool WindowSign(char sign, float side, string tip)
    {
        var at = ImGui.GetCursorScreenPos();
        var pressed = ImGui.InvisibleButton("##signe" + sign, new Vector2(side));
        if (ImGui.IsItemHovered()) ImGui.SetTooltip(tip);
        var ink = ImGui.GetColorU32(ImGui.IsItemHovered() ? Vector4.One : Ui.Muted);
        var middle = at + new Vector2(side / 2);
        var arm = side * 0.2f;
        var draw = ImGui.GetWindowDrawList();
        if (sign == 'x')
        {
            draw.AddLine(middle - new Vector2(arm), middle + new Vector2(arm), ink, 1.6f);
            draw.AddLine(middle + new Vector2(-arm, arm), middle + new Vector2(arm, -arm), ink, 1.6f);
            return pressed;
        }

        arm *= 1.3f;
        draw.AddLine(middle - new Vector2(arm, 0), middle + new Vector2(arm, 0), ink, 1.8f);
        if (sign == '+') draw.AddLine(middle - new Vector2(0, arm), middle + new Vector2(0, arm), ink, 1.8f);
        return pressed;
    }

    // Bandeau : un reflet qui descend jusqu'au trait de lumière. Le trait, de plus en plus vif vers la droite, y monte en une longue vague.
    private static void Glow(ImDrawListPtr draw, float from, float to, float top, float y)
    {
        var scale = ImGuiHelpers.GlobalScale;
        var wide = to - from;
        var columns = Math.Clamp((int)(wide / (6 * scale)), 24, 300);
        var rise = MathF.Round(18 * scale);
        var half = MathF.Max(1, 1.5f * scale) / 2;

        float Wave(float part)
        {
            var t = Math.Clamp((part - 0.5f) / 0.36f, 0, 1);
            return y - rise * t * t * t * (t * (6 * t - 15) + 10);
        }

        static float Light(float part) => part < 0.8f ? part * 0.75f : 0.6f + (part - 0.8f) * 2;

        // Le reflet, puis la lueur en dégradé, puis le trait et ses bords adoucis.
        Ribbon([0, 1], [0, 0.16f], (part, row) => row == 0 ? top : Wave(part), false);
        float[] far = [-18, -12, -7.5f, -4, 0, 4, 7.5f, 12, 18];
        Ribbon(far, [0, 0.03f, 0.1f, 0.22f, 0.36f, 0.22f, 0.1f, 0.03f, 0], (part, row) => Wave(part) + far[row] * scale, true);
        float[] near = [-half - 0.8f, -half, half, half + 0.8f];
        Ribbon(near, [0, 0.95f, 0.95f, 0], (part, row) => Wave(part) + near[row], true);

        // Une bande de couleur d'un seul tenant : aucune couture entre ses morceaux.
        void Ribbon(float[] rows, float[] alphas, Func<float, int, float> height, bool lit)
        {
            var count = rows.Length;
            var white = ImGui.GetFontTexUvWhitePixel();
            draw.PrimReserve(columns * (count - 1) * 6, (columns + 1) * count);
            var first = draw.VtxCurrentIdx;
            for (var c = 0; c <= columns; c++)
            {
                var part = c / (float)columns;
                for (var r = 0; r < count; r++)
                    draw.PrimWriteVtx(new Vector2(from + wide * part, height(part, r)), white, ImGui.GetColorU32(Ui.Gold with { W = alphas[r] * (lit ? Light(part) : 1) }));
            }

            for (var c = 0; c < columns; c++)
                for (var r = 0; r < count - 1; r++)
                {
                    var corner = (uint)(first + c * count + r);
                    foreach (var add in new[] { 0, count, count + 1, 0, count + 1, 1 }) draw.PrimWriteIdx((ushort)(corner + add));
                }
        }
    }
}
