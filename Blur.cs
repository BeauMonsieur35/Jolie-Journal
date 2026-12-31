using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace JolieJournal;

// Flou : la même image posée plusieurs fois, un peu décalée, chaque copie comptant pour autant que les autres.
internal static class Blur
{
    private const int Copies = 72;

    public static void Image(ImTextureID image, Vector2 from, Vector2 to, Vector2 uvFrom, Vector2 uvTo, Vector2 min, Vector2 max)
    {
        var draw = ImGui.GetWindowDrawList();
        var reach = (max.Y - min.Y) * 0.11f;
        draw.PushClipRect(min, max, true);
        for (var i = 0; i < Copies; i++)
        {
            var by = Spot(i, Copies) * reach;
            draw.AddImage(image, from + by, to + by, uvFrom, uvTo, ImGui.GetColorU32(new Vector4(1, 1, 1, 1f / (i + 1))));
        }

        draw.PopClipRect();
    }

    // Les lettres sont remplacées avant d'être floutées : le vrai nom ne se devine pas.
    public static void Text(Vector2 at, string text, Vector4 ink)
    {
        const int copies = 28;
        var draw = ImGui.GetWindowDrawList();
        var fake = Fake(text);
        var reach = ImGui.GetFontSize() * 0.2f;
        var color = ImGui.GetColorU32(ink with { W = ink.W * 0.075f });
        for (var i = 0; i < copies; i++) draw.AddText(at + Spot(i, copies) * reach, color, fake);
    }

    private static string Fake(string text)
    {
        const string letters = "aneosur";
        return string.Concat(text.Select((c, i) => c == ' ' ? ' ' : letters[i * 5 % letters.Length]));
    }

    // Points répartis également dans un cercle.
    private static Vector2 Spot(int i, int count)
    {
        var (sin, cos) = MathF.SinCos(i * 2.39996f);
        return new Vector2(cos, sin) * MathF.Sqrt((i + 0.5f) / count);
    }
}
