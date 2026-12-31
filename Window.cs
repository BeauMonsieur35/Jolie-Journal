using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;

namespace JolieJournal;

// Fenêtre d'essai : la liste à gauche, le boss en 3D à droite.
public sealed class Window
{
    private static readonly Vector4 Gold = new(0.91f, 0.81f, 0.54f, 1), Muted = new(0.61f, 0.62f, 0.68f, 1), Night = new(0.067f, 0.067f, 0.075f, 1);
    private static readonly Vector4[] Tints =
    {
        new(0.56f, 0.80f, 0.55f, 1), new(0.94f, 0.76f, 0.42f, 1), new(0.95f, 0.58f, 0.36f, 1), new(0.93f, 0.45f, 0.45f, 1), new(0.56f, 0.78f, 0.94f, 1), new(0.85f, 0.62f, 0.94f, 1),
    };

    private readonly Stage stage;
    private bool open;
    private List<Duty>? duties;
    private Duty? chosen;
    private uint type = Duties.Dungeon;
    private string search = string.Empty;

    public Window(Stage stage) => this.stage = stage;

    public void Open() => open = true;
    public void Toggle() => open = !open;

    public void Draw()
    {
        if (!open) return;
        var scale = ImGuiHelpers.GlobalScale;
        ImGui.SetNextWindowSize(new Vector2(820, 600) * scale, ImGuiCond.FirstUseEver);
        ImGui.SetNextWindowSizeConstraints(new Vector2(560, 380) * scale, new Vector2(4000));
        ImGui.PushStyleColor(ImGuiCol.WindowBg, Night);
        ImGui.PushStyleColor(ImGuiCol.Header, Gold with { W = 0.25f });
        ImGui.PushStyleColor(ImGuiCol.HeaderHovered, Gold with { W = 0.18f });
        ImGui.PushStyleColor(ImGuiCol.HeaderActive, Gold with { W = 0.35f });
        if (ImGui.Begin("Jolie-Journal###joliejournal", ref open, ImGuiWindowFlags.NoCollapse))
        {
            Escape.Watch("###joliejournal", () => open = false);
            Inside(scale);
        }

        ImGui.End();
        ImGui.PopStyleColor(4);
    }

    private void Inside(float scale)
    {
        duties ??= Duties.Read();
        Kind("Donjons", Duties.Dungeon);
        ImGui.SameLine();
        Kind("Raids", Duties.Raid);
        if (ImGui.BeginChild("liste", new Vector2(300 * scale, 0), true)) List();
        ImGui.EndChild();
        ImGui.SameLine();
        if (ImGui.BeginChild("boss", Vector2.Zero, true, ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse)) Boss(scale);
        ImGui.EndChild();
    }

    private void Kind(string name, uint value)
    {
        var on = type == value;
        if (on) ImGui.PushStyleColor(ImGuiCol.Text, Gold);
        if (ImGui.Button(name)) type = value;
        if (on) ImGui.PopStyleColor();
    }

    private void List()
    {
        ImGui.SetNextItemWidth(-1);
        ImGui.InputTextWithHint("##recherche", "Rechercher…", ref search, 60);
        var last = uint.MaxValue;
        foreach (var duty in duties!)
        {
            if (duty.Type != type || search.Length > 0 && !duty.Name.Contains(search, StringComparison.CurrentCultureIgnoreCase)) continue;
            if (duty.Expansion != last)
            {
                last = duty.Expansion;
                ImGui.Spacing();
                ImGui.TextColored(Gold, last < Duties.Expansions.Length ? Duties.Expansions[last] : "Autres");
            }

            if (ImGui.Selectable($"{duty.Name}###{duty.Id}", chosen == duty)) chosen = duty;
            ImGui.TextColored(Muted, $"   Niv. {duty.At}");
            ImGui.SameLine();
            ImGui.TextColored(Tints[(int)duty.Level], Duties.Levels[(int)duty.Level]);
        }
    }

    private void Boss(float scale)
    {
        if (chosen is not { } duty) { ImGui.TextColored(Muted, "Choisis un donjon pour voir son boss final."); return; }
        ImGui.TextColored(Gold, duty.Name);
        ImGui.SameLine();
        ImGui.TextColored(Tints[(int)duty.Level], Duties.Levels[(int)duty.Level]);
        ImGui.TextColored(Muted, "Glisser : tourner. Molette : zoomer. Clic droit glissé : déplacer.");
        if (ImGui.Button("Recentrer")) stage.ResetView();
        stage.Ask(duty);
        var room = ImGui.GetContentRegionAvail();
        if (room.X < 20 || room.Y < 20) return;
        var at = ImGui.GetCursorScreenPos();
        if (stage.Picture() is not { } picture) { ImGui.TextColored(Muted, stage.Trouble ?? "Chargement…"); return; }

        // L'image entière, sans la déformer.
        var by = MathF.Min(room.X / picture.Size.X, room.Y / picture.Size.Y);
        var size = picture.Size * by;
        var from = at + (room - size) / 2;
        ImGui.GetWindowDrawList().AddImage(picture.Image, from, from + size, Vector2.Zero, picture.Uv);
        ImGui.SetCursorScreenPos(from);
        ImGui.InvisibleButton("vue", size, ImGuiButtonFlags.MouseButtonLeft | ImGuiButtonFlags.MouseButtonRight);
        var io = ImGui.GetIO();
        if (ImGui.IsItemHovered() && io.MouseWheel != 0) stage.Zoom(-io.MouseWheel * 0.2f);
        if (!ImGui.IsItemActive() || io.MouseDelta == Vector2.Zero) return;
        if (ImGui.IsMouseDown(ImGuiMouseButton.Left)) stage.Turn(io.MouseDelta.X);
        else stage.Move(io.MouseDelta with { Y = -io.MouseDelta.Y }, size.Y);
    }
}
