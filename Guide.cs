using System.Reflection;
using Lumina.Excel.Sheets;

namespace JolieJournal;

// Même ordre que les colonnes de images/mecaniques.png.
public enum Kind { Other, All, Tank, Zone, Stack, Spread, Push, Look, Puddle, Tether, Prison, Death, Tower, Pull, Interrupt, Far, Hide, Chase, Adds, March, Stop }

// Un sort d'un boss. Sure : son type vient de cactbot ou de BossMod ; sinon il est deviné. Shape : C cercle, K cône, L ligne, D anneau, X croix.
public sealed record Spell(string Name, Kind Kind, bool Sure, char Shape, float Cast);

public sealed record Boss(string Name, List<Spell> Spells);

// Les boss de chaque lieu et leurs sorts, tirés des chronologies de cactbot (voir Donnees). Les noms viennent du jeu, en français.
public static class Guide
{
    private static readonly Dictionary<uint, List<Boss>> Read = new();
    private static Dictionary<uint, string[]>? places;

    public static bool Has(uint zone) => Places.ContainsKey(zone);

    private static Dictionary<uint, string[]> Places
    {
        get
        {
            if (places != null) return places;
            places = new();
            using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("JolieJournal.Donnees.fiches.txt")!;
            using var reader = new StreamReader(stream);
            foreach (var part in ("\n" + reader.ReadToEnd().Replace("\r", string.Empty)).Split("\nT ", StringSplitOptions.RemoveEmptyEntries))
            {
                var lines = part.Split('\n', StringSplitOptions.RemoveEmptyEntries);
                if (uint.TryParse(lines[0], out var zone)) places[zone] = lines[1..];
            }

            return places;
        }
    }

    public static List<Boss> Of(uint zone)
    {
        if (Read.TryGetValue(zone, out var known)) return known;
        var list = Read[zone] = new List<Boss>();
        if (!Places.TryGetValue(zone, out var lines)) return list;
        var names = Plugin.DataManager.GetExcelSheet<BNpcName>(Dalamud.Game.ClientLanguage.French);
        var actions = Plugin.DataManager.GetExcelSheet<Lumina.Excel.Sheets.Action>(Dalamud.Game.ClientLanguage.French);
        Boss? boss = null;
        foreach (var line in lines)
        {
            var p = line.Split(' ');
            if (p[0] == "B")
            {
                var name = string.Join(" et ", p[1].Split(',').Select(n => names.TryGetRow(uint.Parse(n), out var row) ? Upper(row.Singular.ExtractText()) : string.Empty).Where(n => n.Length > 0));
                // Le même boss dans une autre arène : ses sorts vont sur la même fiche.
                boss = list.Find(b => b.Name == name);
                if (boss == null) list.Add(boss = new Boss(name, new List<Spell>()));
            }
            else if (boss != null && p.Length == 4 && actions.TryGetRow(uint.Parse(p[1]), out var action) && Enum.TryParse<Kind>(p[2].TrimStart('?'), out var kind))
            {
                var name = Upper(action.Name.ExtractText());
                if (name.Length > 0 && !boss.Spells.Exists(s => s.Name == name)) boss.Spells.Add(new Spell(name, kind, p[2][0] != '?', p[3][0], action.Cast100ms / 10f));
            }
        }

        list.RemoveAll(b => b.Spells.Count == 0 || b.Name.Length == 0);
        return list;
    }

    public static string Upper(string name) => name.Length == 0 ? name : char.ToUpper(name[0]) + name[1..];
}
