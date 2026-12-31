using FFXIVClientStructs.FFXIV.Client.Game.Character;
using FFXIVClientStructs.FFXIV.Client.UI.Misc;
using Lumina.Excel.Sheets;

namespace JolieJournal;

public enum Level { Normal, Brutal, Extreme, Savage, Unreal, Ultimate, Advanced, Chaotic }

public enum Family { Dungeon, Trial, Raid, Alliance }

// Un combat dans une difficulté. Base et Model : son boss final (Base 0 : le jeu ne dit pas lequel ; Model 0 : il a l'allure d'un personnage). Dressed : il a une tenue.
public sealed record Duty(uint Id, string Name, Family Family, uint Expansion, byte At, uint Order, Level Level, uint Zone, uint Content, uint Image, uint Base, int Model, bool Dressed);

// Le même lieu dans toutes ses difficultés, de la plus simple à la plus dure.
public sealed record Entry(string Name, Family Family, uint Expansion, byte At, uint Order, List<Duty> Duties);

public static class Duties
{
    public static readonly string[] Expansions = { "A Realm Reborn", "Heavensward", "Stormblood", "Shadowbringers", "Endwalker", "Dawntrail" };
    public static readonly string[] Levels = { "Normal", "Brutal", "Extrême", "Sadique", "Irréel", "Fatal", "Avancé", "Chaotique" };
    public static readonly string[] Families = { "Donjons", "Défis", "Raids", "Alliance" };

    // Le jeu écrit la difficulté à la fin du nom.
    private static readonly (string End, Level Level)[] Ends =
    {
        (" (brutal)", Level.Brutal), (" (extrême)", Level.Extreme), (" (sadique)", Level.Savage), (" (irréel)", Level.Unreal), (" (fatal)", Level.Ultimate), (" (avancé)", Level.Advanced), (" (chaotique)", Level.Chaotic),
    };

    public static List<Entry> Read()
    {
        var list = new List<Duty>();
        var contents = Plugin.DataManager.GetExcelSheet<InstanceContent>();
        foreach (var row in Plugin.DataManager.GetExcelSheet<ContentFinderCondition>(Dalamud.Game.ClientLanguage.French))
        {
            if (row.ContentLinkType != 1 || row.PvP || row.Name.IsEmpty) continue;
            Family? family = row.ContentType.RowId switch
            {
                2 or 30 => Family.Dungeon, // 30 : donjons à embranchements
                4 => Family.Trial,
                5 when row.ContentMemberType.RowId == 4 => Family.Alliance,
                5 or 28 => Family.Raid, // 28 : fatals
                37 => Family.Alliance, // chaotique
                _ => null,
            };
            if (family == null) continue;
            var name = row.Name.ExtractText();
            var level = Level.Normal;
            foreach (var (end, found) in Ends)
                if (name.EndsWith(end, StringComparison.OrdinalIgnoreCase)) (name, level) = (name[..^end.Length], found);

            // Modèle 1 : personnage, 2 et 3 : créature. Les autres n'ont rien à montrer.
            var (boss, model, dressed) = (0u, 0, false);
            if (contents.TryGetRow(row.Content.RowId, out var content) && content.BNpcBaseBoss.RowId != 0 && content.BNpcBaseBoss.ValueNullable is { } b
                && b.ModelChara.ValueNullable is { } m && (m.Type is 2 or 3 || m.Type == 1 && b.BNpcCustomize.RowId != 0))
                (boss, model, dressed) = (b.RowId, m.Type == 1 ? 0 : (int)m.RowId, b.NpcEquip.RowId != 0);
            list.Add(new Duty(row.RowId, Guide.Upper(name), family.Value, row.TerritoryType.Value.ExVersion.RowId, row.ClassJobLevelRequired, row.SortKey, level,
                row.TerritoryType.RowId, row.Content.RowId, row.Image, boss, model, dressed));
        }

        return list.GroupBy(d => (d.Family, d.Name)).Select(g =>
        {
            // Une même difficulté en double : celle qui a une fiche.
            var duties = g.GroupBy(d => d.Level).Select(l => l.OrderByDescending(d => Guide.Has(d.Zone)).ThenByDescending(d => d.Id).First()).OrderBy(d => d.Level).ToList();
            return new Entry(g.Key.Name, g.Key.Family, duties[0].Expansion, duties[0].At, duties[0].Order, duties);
        }).OrderBy(e => e.Expansion).ThenBy(e => e.At).ThenBy(e => e.Order).ToList();
    }

    // Corps et tenue d'un boss à l'allure de personnage. Une créature garde un corps ordinaire : son modèle le remplace.
    public static unsafe CharaViewModelData Look(Duty duty)
    {
        var data = new CharaViewModelData();
        var body = data.CustomizeData.Data;
        (body[0], body[2], body[3], body[4], body[5], body[6]) = (1, 1, 50, 1, 1, 1);
        if (!Plugin.DataManager.GetExcelSheet<BNpcBase>().TryGetRow(duty.Base, out var row)) return data;
        if (duty.Model == 0 && row.BNpcCustomize.ValueNullable is { } c)
        {
            byte[] all =
            {
                (byte)c.Race.RowId, c.Gender, c.BodyType, c.Height, (byte)c.Tribe.RowId, c.Face, c.HairStyle, c.HairHighlight, c.SkinColor, c.EyeHeterochromia, c.HairColor, c.HairHighlightColor,
                c.FacialFeature, c.FacialFeatureColor, c.Eyebrows, c.EyeColor, c.EyeShape, c.Nose, c.Jaw, c.Mouth, c.LipColor, c.BustOrTone1, c.ExtraFeature1, c.ExtraFeature2OrBust, c.FacePaint, c.FacePaintColor,
            };
            all.CopyTo(body);
        }

        // Certaines créatures ont aussi une tenue : elle choisit leur variante.
        if (row.NpcEquip.RowId != 0 && row.NpcEquip.ValueNullable is { } g)
        {
            Wear(0, g.ModelHead, g.DyeHead.RowId, g.Dye2Head.RowId);
            Wear(1, g.ModelBody, g.DyeBody.RowId, g.Dye2Body.RowId);
            Wear(2, g.ModelHands, g.DyeHands.RowId, g.Dye2Hands.RowId);
            Wear(3, g.ModelLegs, g.DyeLegs.RowId, g.Dye2Legs.RowId);
            Wear(4, g.ModelFeet, g.DyeFeet.RowId, g.Dye2Feet.RowId);
            Wear(5, g.ModelEars, g.DyeEars.RowId, g.Dye2Ears.RowId);
            Wear(6, g.ModelNeck, g.DyeNeck.RowId, g.Dye2Neck.RowId);
            Wear(7, g.ModelWrists, g.DyeWrists.RowId, g.Dye2Wrists.RowId);
            Wear(8, g.ModelRightRing, g.DyeRightRing.RowId, g.Dye2RightRing.RowId);
            Wear(9, g.ModelLeftRing, g.DyeLeftRing.RowId, g.Dye2LeftRing.RowId);
            if (duty.Model != 0) return data;
            data.WeaponModelIds[0].Value = Arm(g.ModelMainHand, g.DyeMainHand.RowId, g.Dye2MainHand.RowId);
            data.WeaponModelIds[1].Value = Arm(g.ModelOffHand, g.DyeOffHand.RowId, g.Dye2OffHand.RowId);
        }

        return data;

        void Wear(int slot, uint model, uint dye, uint dye2) => data.EquipmentModelIds[slot].Value = (model & 0xFFFFFF) | (ulong)(byte)dye << 24 | (ulong)(byte)dye2 << 32;
        static ulong Arm(ulong model, uint dye, uint dye2) => (model & 0xFFFFFFFFFFFF) | (ulong)(byte)dye << 48 | (ulong)(byte)dye2 << 56;
    }
}
