using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.ManagedFontAtlas;
using Dalamud.Interface.Textures;
using Dalamud.Interface.Utility;

namespace JolieJournal;

// La fenêtre : les lieux à gauche, le boss en image et la liste au milieu, les mécaniques à droite sur toute la hauteur.
public sealed partial class Window : IDisposable
{
    private const float TextSize = 20, TitleSize = 26;
    private const string Name = "Jolie-Journal###joliejournal";
    private static readonly string[] Roles = { "Tout", "Tank", "Soigneur", "DPS" };
    private static readonly string[] RoleNames = { "Tank", "Soigneur", "DPS" };

    private readonly Stage stage;
    private readonly Config config;
    private readonly IFontHandle textFont = Fonts.Make(TextSize), titleFont = Fonts.Make(TitleSize, true), headFont = Fonts.Make(Ui.HeadSize, true);
    private readonly HashSet<uint> folded = new();
    private List<Entry>? entries;
    private Entry? entry;
    private Duty? duty;
    private int family, boss, role;
    private uint lastZone; // dernier lieu ouvert tout seul
    private bool open, toTop, toEntry;
    private string search = string.Empty;

    public Window(Stage stage, Config config)
    {
        (this.stage, this.config) = (stage, config);
        Ui.HeadFont = headFont;
    }

    public void Dispose()
    {
        Ui.HeadFont = null;
        textFont.Dispose();
        titleFont.Dispose();
        headFont.Dispose();
    }

    public void Toggle()
    {
        if (open) open = false;
        else Open();
    }

    public void Open()
    {
        open = true;
        Theme.Refresh();
        MapButton.Refresh();
        try { entries ??= Duties.Read(); }
        catch (Exception e)
        {
            Plugin.Log.Error(e, "Liste des lieux illisible");
            entries = new();
        }

        // Dans un donjon, sa fiche s'ouvre d'elle-même, une fois.
        var zone = (uint)Plugin.ClientState.TerritoryType;
        if (zone != lastZone && entries.Find(e => e.Duties.Exists(d => d.Zone == zone)) is { } here) Choose(here, here.Duties.Find(d => d.Zone == zone)!);
        lastZone = zone;
        if (entry == null && entries.Count > 0) Choose(entries[0], entries[0].Duties[0]);
    }

    private void Choose(Entry next, Duty level)
    {
        (entry, duty, family, boss) = (next, level, (int)next.Family, 0);
        folded.Remove(next.Expansion);
        (toTop, toEntry) = (true, true);
    }

    public void Draw()
    {
        if (!open) return;
        Theme.Apply();
        var scale = ImGuiHelpers.GlobalScale;
        using var font = Fonts.Push(textFont, TextSize * scale);
        Ui.PushStyle();
        Ui.PushFields();
        ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, new Vector2(8, 4) * scale);
        ImGui.SetNextWindowSize(new Vector2(1180, 820) * scale, ImGuiCond.FirstUseEver);
        ImGui.SetNextWindowSizeConstraints(new Vector2(900, 520) * scale, new Vector2(4000));
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, Vector2.Zero);
        var shown = ImGui.Begin(Name, ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse | ImGuiWindowFlags.NoCollapse);
        ImGui.PopStyleVar();
        Escape.Watch("###joliejournal", () => open = false);
        if (shown)
        {
            var size = ImGui.GetWindowSize();
            var side = MathF.Round(280 * scale);
            var banner = MathF.Round(96 * scale);
            MoveWindow(new Vector2(size.X, banner));
            ImGui.PushStyleColor(ImGuiCol.ChildBg, Vector4.Zero);
            DrawSide(side, size.Y, banner, scale);
            DrawBanner(side, banner, scale);
            DrawPage(side, banner + MathF.Round(6 * scale), size, scale);
            ImGui.PopStyleColor();
        }

        ImGui.End();
        ImGui.PopStyleVar();
        Ui.PopFields();
        Ui.PopStyle();
    }

    // --- Colonne de gauche : le nom du plugin, le genre de combat, la recherche et les lieux.
    private void DrawSide(float width, float height, float banner, float scale)
    {
        var at = ImGui.GetWindowPos();
        var draw = ImGui.GetWindowDrawList();
        var round = ImGui.GetStyle().WindowRounding;
        draw.AddRectFilled(at + Vector2.One, at + new Vector2(width, height - 1), ImGui.GetColorU32(Ui.Night(0.045f)), round, ImDrawFlags.RoundCornersLeft);
        var none = ImGui.GetColorU32(Ui.Gold with { W = 0 });
        var tint = ImGui.GetColorU32(Ui.Gold with { W = 0.07f });
        draw.AddRectFilledMultiColor(at + new Vector2(1, round), at + new Vector2(width, banner * 0.6f), none, none, tint, tint);
        draw.AddRectFilledMultiColor(at + new Vector2(1, banner * 0.6f), at + new Vector2(width, height * 0.45f), tint, tint, none, none);
        draw.AddLine(at + new Vector2(width, 1), at + new Vector2(width, height - 1), ImGui.GetColorU32(Ui.Night(0.16f)));

        var pad = MathF.Round(12 * scale);
        using (Fonts.Push(titleFont, TitleSize * scale))
            draw.AddText(at + new Vector2(pad + 4 * scale, MathF.Round(16 * scale)), ImGui.GetColorU32(Ui.Cream), "Jolie-Journal");

        var wide = width - pad * 2;
        ImGui.SetCursorPos(new Vector2(pad, MathF.Round(56 * scale)));
        if (Ui.Segments(ref family, Duties.Families, wide, "genre")) toEntry = false;
        ImGui.SetCursorPos(new Vector2(pad, MathF.Round(56 * scale) + ImGui.GetFrameHeight() + MathF.Round(8 * scale)));
        Ui.Search("##recherche", ref search, wide);
        var top = MathF.Round(56 * scale) + ImGui.GetFrameHeight() * 2 + MathF.Round(18 * scale);
        var foot = MathF.Round(74 * scale);
        ImGui.SetCursorPos(new Vector2(pad, top));
        if (ImGui.BeginChild("lieux", new Vector2(width - pad - 2, height - top - foot))) DrawEntries(scale);
        ImGui.EndChild();

        var hide = config.HideSpoilers;
        ImGui.SetCursorPos(new Vector2(pad, height - foot + MathF.Round(12 * scale)));
        var changed = Ui.Switch("Anti-spoiler", ref hide, "Floute le nom et l'apparence des boss que tu n'as pas encore vaincus.\nUn combat terminé, dans n'importe quelle difficulté, n'est plus flouté.");
        var button = config.ShowButton;
        ImGui.SetCursorPos(new Vector2(pad, height - foot + MathF.Round(42 * scale)));
        changed |= Ui.Switch("Bouton sur la carte", ref button, "Le spriggan à côté de la mini-carte ouvre et ferme cette fenêtre.\nIl se range à la suite des boutons de Jolie-Auras et de Jolie-Miroir.");
        if (!changed) return;
        (config.HideSpoilers, config.ShowButton) = (hide, button);
        Plugin.PluginInterface.SavePluginConfig(config);
    }

    private void DrawEntries(float scale)
    {
        var width = ImGui.GetContentRegionAvail().X - MathF.Round(6 * scale);
        var words = search.Trim();
        var last = uint.MaxValue;
        var any = false;
        foreach (var e in entries!)
        {
            if ((int)e.Family != family || words.Length > 0 && !Matches(e.Name, words)) continue;
            any = true;
            if (e.Expansion != last)
            {
                last = e.Expansion;
                ImGui.Dummy(new Vector2(1, 3 * scale));
                if (Fold(last < Duties.Expansions.Length ? Duties.Expansions[last] : "Autres", last, words.Length == 0 && folded.Contains(last), width) && !folded.Remove(last)) folded.Add(last);
            }

            if (words.Length == 0 && folded.Contains(last)) continue;
            var levels = e.Duties.Count > 1 ? string.Join(", ", e.Duties.Select(d => Duties.Levels[(int)d.Level])) : e.Duties[0].Level == Level.Normal ? string.Empty : Duties.Levels[(int)e.Duties[0].Level];
            var on = entry == e;
            if (on && toEntry) { ImGui.SetScrollHereY(0.4f); toEntry = false; }
            if (!Ui.Item("lieu" + e.Duties[0].Id, e.Name, $"Niv. {e.At}" + (levels.Length > 0 ? " · " + levels : string.Empty), on, width) || on) continue;
            Choose(e, e.Duties[0]);
            toEntry = false; // il est déjà sous la souris
        }

        if (!any) ImGui.TextColored(Ui.Muted, "Rien à ce nom.");
    }

    // Sans tenir compte des accents ni des majuscules.
    private static bool Matches(string name, string words) => System.Globalization.CultureInfo.InvariantCulture.CompareInfo
        .IndexOf(name, words, System.Globalization.CompareOptions.IgnoreCase | System.Globalization.CompareOptions.IgnoreNonSpace) >= 0;

    private static bool Fold(string name, uint id, bool closed, float width)
    {
        var at = ImGui.GetCursorScreenPos();
        var high = ImGui.GetFrameHeight();
        var pressed = ImGui.InvisibleButton("extension" + id, new Vector2(width, high));
        var ink = ImGui.GetColorU32(ImGui.IsItemHovered() ? Ui.Cream : Ui.TitleInk);
        var draw = ImGui.GetWindowDrawList();
        var arm = ImGui.GetFontSize() * 0.22f;
        var m = at + new Vector2(arm * 2, high / 2);
        if (closed) draw.AddTriangleFilled(m + new Vector2(-arm * 0.6f, -arm), m + new Vector2(arm * 0.8f, 0), m + new Vector2(-arm * 0.6f, arm), ink);
        else draw.AddTriangleFilled(m + new Vector2(-arm, -arm * 0.6f), m + new Vector2(arm, -arm * 0.6f), m + new Vector2(0, arm * 0.8f), ink);
        using (Ui.Heading()) draw.AddText(new Vector2(at.X + arm * 5, MathF.Round(at.Y + (high - ImGui.GetFontSize()) / 2)), ink, name);
        return pressed;
    }

    // --- Bandeau : le lieu, sa difficulté, et la croix.
    private void DrawBanner(float left, float height, float scale)
    {
        var window = ImGui.GetWindowPos();
        var draw = ImGui.GetWindowDrawList();
        var from = window.X + left + 1;
        var end = window.X + ImGui.GetWindowSize().X - 1;
        Glow(draw, from, end, window.Y + ImGui.GetStyle().WindowRounding, window.Y + MathF.Round(height - 6 * scale));

        var frame = ImGui.GetFrameHeight();
        var cross = new Vector2(end - frame - MathF.Round(13 * scale), window.Y + MathF.Round(13 * scale));
        ImGui.SetCursorScreenPos(cross);
        if (WindowSign('x', frame, "Fermer")) open = false;
        if (entry == null || duty == null) return;

        // Une fiche par difficulté.
        var room = cross.X - MathF.Round(14 * scale);
        if (entry.Duties.Count > 1)
        {
            var names = entry.Duties.Select(d => Duties.Levels[(int)d.Level]).ToArray();
            var at = entry.Duties.IndexOf(duty);
            var wide = names.Sum(n => ImGui.CalcTextSize(n).X + 26 * scale);
            room -= wide;
            ImGui.SetCursorScreenPos(new Vector2(room, cross.Y));
            if (Ui.Segments(ref at, names, wide, "difficulte")) (duty, boss, toTop) = (entry.Duties[at], 0, true);
        }

        var x = from + MathF.Round(24 * scale);
        float low;
        using (Fonts.Push(titleFont, TitleSize * scale))
        {
            draw.AddText(new Vector2(x, window.Y + MathF.Round(16 * scale)), ImGui.GetColorU32(Ui.Cream), Ui.Short(entry.Name, room - x - 14 * scale));
            low = window.Y + MathF.Round(16 * scale) + ImGui.GetFontSize();
        }

        var count = Guide.Of(duty.Zone).Count;
        var about = $"{Duties.Levels[(int)duty.Level]}   ·   Niv. {duty.At}" + (count > 0 ? $"   ·   {count} boss" : string.Empty);
        draw.AddText(new Vector2(x, low + MathF.Round(3 * scale)), ImGui.GetColorU32(Ui.Muted), about);
    }

    // Vrai tant que ce combat n'a été terminé dans aucune difficulté.
    private bool Secret() => config.HideSpoilers && entry != null
        && !(Plugin.ClientState.IsLoggedIn && entry.Duties.Exists(d => FFXIVClientStructs.FFXIV.Client.Game.UI.UIState.IsInstanceContentCompleted(d.Content)));

    // --- La page : l'image et les boss au milieu, les mécaniques à droite sur toute la hauteur.
    private void DrawPage(float left, float top, Vector2 size, float scale)
    {
        if (duty == null) return;
        var list = Guide.Of(duty.Zone);
        var secret = Secret();
        boss = Math.Clamp(boss, 0, Math.Max(0, list.Count - 1));
        var pad = MathF.Round(16 * scale);
        var x = left + pad;
        var high = size.Y - top - pad;
        var middle = MathF.Round(Math.Clamp((size.X - left) * 0.34f, 210 * scale, 340 * scale));
        // Assez de place sous l'image pour tous les boss, tant que la fenêtre n'est pas trop petite.
        var line = ImGui.GetFontSize();
        var rows = list.Count > 1 ? line * 1.5f + list.Count * (MathF.Round(line * 1.6f) + ImGui.GetStyle().ItemSpacing.Y) + 10 * scale : 0;
        var picture = MathF.Round(Math.Clamp(high - rows, 150 * scale, middle * 1.2f));
        ImGui.SetCursorPos(new Vector2(x, top));
        // Le jeu ne donne le modèle que du dernier boss.
        DrawPicture(new Vector2(middle, picture), list.Count > 0 ? list[boss].Name : string.Empty, duty.Base != 0 && boss >= list.Count - 1, secret, scale);
        if (list.Count > 1)
        {
            var under = top + picture + MathF.Round(10 * scale);
            ImGui.SetCursorPos(new Vector2(x, under));
            if (ImGui.BeginChild("boss", new Vector2(middle, size.Y - under - pad)))
            {
                using (Ui.Heading()) ImGui.TextColored(Ui.TitleInk, "Boss");
                for (var i = 0; i < list.Count; i++)
                    if (Ui.Item("boss" + i, $"{i + 1}. {list[i].Name}", string.Empty, i == boss, ImGui.GetContentRegionAvail().X, secret)) (boss, toTop) = (i, true);
            }

            ImGui.EndChild();
        }

        x += middle + pad;
        var wide = size.X - x - pad;
        ImGui.SetCursorPos(new Vector2(x, top));
        if (list.Count == 0)
        {
            ImGui.PushTextWrapPos(x + wide);
            ImGui.TextColored(Ui.Muted, "La fiche de ce combat n'est pas encore écrite.");
            ImGui.PopTextWrapPos();
            return;
        }

        Ui.Segments(ref role, Roles, MathF.Min(wide, 460 * scale), "role");
        top += ImGui.GetFrameHeight() + MathF.Round(10 * scale);
        ImGui.SetCursorPos(new Vector2(x, top));
        if (ImGui.BeginChild("mecaniques", new Vector2(wide + pad - 4 * scale, size.Y - top - pad)))
        {
            if (toTop) { ImGui.SetScrollY(0); toTop = false; }
            DrawSpells(list[boss], wide - ImGui.GetStyle().ScrollbarSize, scale);
        }

        ImGui.EndChild();
    }

    // --- Le boss en 3D quand le jeu connaît son modèle, l'image du lieu sinon.
    private void DrawPicture(Vector2 room, string name, bool alive, bool secret, float scale)
    {
        var at = ImGui.GetCursorScreenPos();
        var draw = ImGui.GetWindowDrawList();
        var round = MathF.Round(8 * scale);
        Ui.Stage(draw, at, at + room);
        var note = string.Empty;
        if (alive)
        {
            stage.Ask(duty!);
            if (stage.Picture() is { } picture) DrawBoss(at, room, picture, secret);
            else note = stage.Trouble ?? "Chargement…";
        }

        if ((!alive || stage.Trouble != null) && duty!.Image != 0 && Plugin.Textures.TryGetFromGameIcon(new GameIconLookup(duty.Image), out var found) && found.GetWrapOrDefault() is { } image)
        {
            // Toute la place, en coupant ce qui dépasse.
            var by = MathF.Max(room.X / image.Width, room.Y / image.Height);
            var cut = (Vector2.One - room / (new Vector2(image.Width, image.Height) * by)) / 2;
            // L'image d'un défi ou d'un raid montre souvent son boss ; celle d'un donjon, seulement le lieu.
            if (secret && duty.Family != Family.Dungeon) Blur.Image(image.Handle, at, at + room, cut, Vector2.One - cut, at, at + room);
            else draw.AddImageRounded(image.Handle, at, at + room, cut, Vector2.One - cut, 0xFFFFFFFF, round);
        }

        var (none, dark) = (ImGui.GetColorU32(new Vector4(0, 0, 0, 0)), ImGui.GetColorU32(new Vector4(0, 0, 0, 0.65f)));
        draw.AddRectFilledMultiColor(new Vector2(at.X, at.Y + room.Y - 52 * scale), at + room, none, none, dark, dark);
        draw.AddRect(at, at + room, ImGui.GetColorU32(Ui.Night(0.22f)));
        var pad = 12 * scale;
        using (Fonts.Push(titleFont, TitleSize * scale))
        {
            var place = new Vector2(at.X + pad, at.Y + room.Y - ImGui.GetFontSize() - 9 * scale);
            if (secret) Blur.Text(place, Ui.Short(name, room.X - pad * 2), Ui.Cream);
            else draw.AddText(place, ImGui.GetColorU32(Ui.Cream), Ui.Short(name, room.X - pad * 2));
        }

        if (note.Length > 0) draw.AddText(at + new Vector2(pad, 9 * scale), ImGui.GetColorU32(Ui.Cream), Ui.Short(note, room.X - pad * 2));
        if (!alive || note.Length > 0) return;
        var width = ImGui.CalcTextSize("Recentrer").X + 22 * scale;
        ImGui.SetCursorScreenPos(at + new Vector2(room.X - width - 9 * scale, 9 * scale));
        if (ImGui.Button("Recentrer", new Vector2(width, 0))) stage.ResetView();
        if (ImGui.IsItemHovered()) ImGui.SetTooltip("Sur l'image : glisse pour tourner, molette pour zoomer,\nclic droit et glisse pour déplacer.");
    }

    private void DrawBoss(Vector2 at, Vector2 room, (ImTextureID Image, Vector2 Size, Vector2 Uv) picture, bool secret)
    {
        // L'image entière, sans la déformer.
        var size = picture.Size * MathF.Min(room.X / picture.Size.X, room.Y / picture.Size.Y);
        var from = at + (room - size) / 2;
        if (secret) Blur.Image(picture.Image, from, from + size, Vector2.Zero, picture.Uv, at, at + room);
        else ImGui.GetWindowDrawList().AddImage(picture.Image, from, from + size, Vector2.Zero, picture.Uv);
        ImGui.SetCursorScreenPos(at);
        ImGui.InvisibleButton("vue", room, ImGuiButtonFlags.MouseButtonLeft | ImGuiButtonFlags.MouseButtonRight);
        ImGui.SetItemAllowOverlap();
        var io = ImGui.GetIO();
        if (ImGui.IsItemHovered() && io.MouseWheel != 0) stage.Zoom(-io.MouseWheel * 0.2f);
        if (!ImGui.IsItemActive() || io.MouseDelta == Vector2.Zero) return;
        if (ImGui.IsMouseDown(ImGuiMouseButton.Left)) stage.Turn(io.MouseDelta.X);
        else stage.Move(io.MouseDelta with { Y = -io.MouseDelta.Y }, size.Y);
    }

    // --- Les mécaniques, dans l'ordre du combat.
    private void DrawSpells(Boss chosen, float width, float scale)
    {
        Block("En bref", Advice.Brief(chosen), Ui.TitleInk, width, scale);
        foreach (var spell in chosen.Spells)
        {
            if (spell.Kind == Kind.Other) continue;
            var sheet = Advice.Of(spell.Kind);
            // Un rôle choisi : ses consignes, et ce qui concerne tout le monde. Le coup sur le tank ne regarde pas les DPS.
            if (role == 3 && spell.Kind == Kind.Tank) continue;
            DrawSpell(spell, sheet, width, scale);
        }

        var others = chosen.Spells.Where(s => s.Kind == Kind.Other).Select(s => s.Name).ToList();
        if (others.Count > 0) Block("Autres sorts", string.Join(", ", others) + ".\nLeur effet n'est pas encore précisé.", Ui.Muted, width, scale);
    }

    private static void Block(string title, string text, Vector4 ink, float width, float scale)
    {
        var pad = MathF.Round(11 * scale);
        var at = ImGui.GetCursorScreenPos();
        var line = ImGui.GetFontSize();
        var inner = width - pad * 2;
        var high = pad * 1.6f + line * 1.3f + ImGui.CalcTextSize(text, false, inner).Y;
        Ui.Panel(at, at + new Vector2(width, high));
        var draw = ImGui.GetWindowDrawList();
        using (Ui.Heading()) draw.AddText(at + new Vector2(pad, pad * 0.8f), ImGui.GetColorU32(ink), title);
        Wrapped(at + new Vector2(pad, pad * 0.8f + line * 1.3f), text, inner, Ui.Cream);
        ImGui.SetCursorScreenPos(at);
        ImGui.Dummy(new Vector2(width, high + 4 * scale));
    }

    private void DrawSpell(Spell spell, Advice.Sheet sheet, float width, float scale)
    {
        var pad = MathF.Round(11 * scale);
        var line = ImGui.GetFontSize();
        var icon = MathF.Round(44 * scale);
        var at = ImGui.GetCursorScreenPos();
        var left = at.X + pad + icon + pad;
        var inner = at.X + width - pad - left;

        var text = Advice.Text(spell);
        var work = new List<string>();
        for (var i = 0; i < 3; i++)
            if ((role == 0 || role == i + 1) && sheet.Work[i].Length > 0) work.Add($"{RoleNames[i]} : {sheet.Work[i]}");
        var gap = line * 0.2f;
        var high = pad * 0.8f + line * 1.35f + ImGui.CalcTextSize(text, false, inner).Y + work.Sum(w => ImGui.CalcTextSize(w, false, inner).Y + gap) + pad * 0.9f;
        high = MathF.Max(high, icon + pad * 1.6f);
        Ui.Panel(at, at + new Vector2(width, high));

        var draw = ImGui.GetWindowDrawList();
        var corner = at + new Vector2(pad, pad * 0.8f);
        if (Plugin.Textures.GetFromManifestResource(typeof(Window).Assembly, "JolieJournal.images.mecaniques.png").GetWrapOrDefault() is { } icons)
        {
            float tiles = Enum.GetValues<Kind>().Length, tile = (int)spell.Kind;
            draw.AddImage(icons.Handle, corner, corner + new Vector2(icon), new Vector2((tile + 0.005f) / tiles, 0.00125f), new Vector2((tile + 0.995f) / tiles, 0.24875f));
        }

        // Le type à droite, le nom prend le reste.
        var label = sheet.Label + (spell.Sure ? string.Empty : " ?");
        var tag = ImGui.CalcTextSize(label);
        var tagAt = new Vector2(at.X + width - pad - tag.X - 14 * scale, at.Y + pad * 0.7f);
        draw.AddRectFilled(tagAt, tagAt + tag + new Vector2(14, 3) * scale, ImGui.GetColorU32(sheet.Tint with { W = 0.16f }), 5 * scale);
        draw.AddText(tagAt + new Vector2(7, 1.5f) * scale, ImGui.GetColorU32(sheet.Tint), label);
        var name = Ui.Short(spell.Name, tagAt.X - left - 10 * scale);
        draw.AddText(new Vector2(left, at.Y + pad * 0.8f), ImGui.GetColorU32(Ui.TitleInk), name);
        if (spell.Cast >= 1)
        {
            var after = left + ImGui.CalcTextSize(name).X + 10 * scale;
            var cast = $"{spell.Cast:0.#} s";
            if (after + ImGui.CalcTextSize(cast).X < tagAt.X - 8 * scale) draw.AddText(new Vector2(after, at.Y + pad * 0.8f), ImGui.GetColorU32(Ui.Muted), cast);
        }

        var y = at.Y + pad * 0.8f + line * 1.35f;
        y += Wrapped(new Vector2(left, y), text, inner, Ui.Cream) + gap;
        foreach (var w in work) y += Wrapped(new Vector2(left, y), w, inner, Ui.Muted) + gap;
        ImGui.SetCursorScreenPos(at);
        ImGui.Dummy(new Vector2(width, high + 4 * scale));
        if (!spell.Sure && ImGui.IsItemHovered()) ImGui.SetTooltip("« ? » : ce type est deviné d'après la forme du sort. Il peut être faux.");
    }

    private static float Wrapped(Vector2 at, string text, float width, Vector4 ink)
    {
        ImGui.SetCursorScreenPos(at);
        ImGui.PushTextWrapPos(at.X - ImGui.GetWindowPos().X + ImGui.GetScrollX() + width + 1);
        ImGui.PushStyleColor(ImGuiCol.Text, ink);
        ImGui.TextWrapped(text);
        ImGui.PopStyleColor();
        ImGui.PopTextWrapPos();
        return ImGui.CalcTextSize(text, false, width).Y;
    }
}
