using FFXIVClientStructs.FFXIV.Client.Game.Character;
using FFXIVClientStructs.FFXIV.Client.UI.Misc;
using Lumina.Excel.Sheets;

namespace JolieJournal;

public enum Level { Normal, Brutal, Extreme, Savage, Unreal, Ultimate }

// Un donjon ou un raid dans une difficulté. Model : celui du boss final, 0 pour un boss à l'allure de personnage. Dressed : il a une tenue.
public sealed record Duty(uint Id, string Name, uint Type, uint Expansion, byte At, Level Level, uint Base, int Model, bool Dressed);

public static class Duties
{
    public const uint Dungeon = 2, Raid = 5;

    public static readonly string[] Expansions = { "A Realm Reborn", "Heavensward", "Stormblood", "Shadowbringers", "Endwalker", "Dawntrail" };
    public static readonly string[] Levels = { "Normal", "Brutal", "Extrême", "Sadique", "Irréel", "Fatal" };

    // Le jeu écrit la difficulté à la fin du nom.
    private static readonly (string End, Level Level)[] Ends =
    {
        (" (brutal)", Level.Brutal), (" (extrême)", Level.Extreme), (" (sadique)", Level.Savage), (" (irréel)", Level.Unreal), (" (fatal)", Level.Ultimate),
    };

    // Pour l'essai : seulement ceux dont le jeu donne le modèle du boss final.
    public static List<Duty> Read()
    {
        var list = new List<Duty>();
        var french = Dalamud.Game.ClientLanguage.French;
        var contents = Plugin.DataManager.GetExcelSheet<InstanceContent>();
        foreach (var row in Plugin.DataManager.GetExcelSheet<ContentFinderCondition>(french))
        {
            if (row.ContentLinkType != 1 || row.PvP || row.ContentType.RowId is not (Dungeon or Raid) || row.Name.IsEmpty) continue;
            if (!contents.TryGetRow(row.Content.RowId, out var content) || content.BNpcBaseBoss.RowId == 0 || content.BNpcBaseBoss.ValueNullable is not { } boss) continue;
            // 1 : personnage, 2 et 3 : créature. Les autres n'ont rien à montrer.
            if (boss.ModelChara.ValueNullable is not { } model || model.Type is not (1 or 2 or 3) || model.Type == 1 && boss.BNpcCustomize.RowId == 0) continue;
            var name = row.Name.ExtractText();
            var level = Level.Normal;
            foreach (var (end, found) in Ends)
                if (name.EndsWith(end, StringComparison.OrdinalIgnoreCase)) (name, level) = (name[..^end.Length], found);
            name = char.ToUpper(name[0]) + name[1..];
            list.Add(new Duty(row.RowId, name, row.ContentType.RowId, row.TerritoryType.Value.ExVersion.RowId, row.ClassJobLevelRequired, level, boss.RowId, model.Type == 1 ? 0 : (int)model.RowId, boss.NpcEquip.RowId != 0));
        }

        return list.OrderBy(d => d.Expansion).ThenBy(d => d.At).ThenBy(d => d.Id).ToList();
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
