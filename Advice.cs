using System.Numerics;

namespace JolieJournal;

// Nos conseils, écrits pour chaque type de mécanique : une phrase pour tous, puis une par rôle quand son travail est différent.
public static class Advice
{
    private static readonly Vector4 Red = new(0.99f, 0.45f, 0.40f, 1), Amber = new(0.95f, 0.75f, 0.31f, 1), Teal = new(0.30f, 0.78f, 0.70f, 1),
        Violet = new(0.72f, 0.58f, 0.96f, 1), Blue = new(0.47f, 0.72f, 0.96f, 1), Gray = new(0.66f, 0.66f, 0.70f, 1);

    // Work : ce que chacun a à faire en plus, dans l'ordre tank, soigneur, DPS. Vide : rien de particulier.
    public sealed record Sheet(string Label, Vector4 Tint, string Text, string[] Work, string Count, string Counts);

    private static readonly string[] None = { "", "", "" };

    private static readonly Dictionary<Kind, Sheet> Sheets = new()
    {
        [Kind.Tank] = new("Coup sur le tank", Red, "Gros dégâts sur le tank. Les autres restent à l'écart de lui.",
            new[] { "Utilise une réduction avant la fin de l'incantation.", "Un bouclier avant, un gros soin juste après.", "" }, "coup sur le tank", "coups sur le tank"),
        [Kind.All] = new("Dégâts de groupe", Red, "Tout le monde est touché : impossible à éviter.",
            new[] { "Ta réduction de groupe aide ici.", "Groupe en pleine santé avant, soin de zone juste après.", "Ta réduction de groupe, si ton job en a une." }, "dégâts de groupe", "dégâts de groupe"),
        [Kind.Death] = new("Coup mortel", Red, "Peut tuer d'un coup : la consigne passe avant tes dégâts.", None, "coup mortel", "coups mortels"),
        [Kind.Zone] = new("Zone à éviter", Amber, "Sors de la zone dangereuse.", None, "zone à éviter", "zones à éviter"),
        [Kind.Puddle] = new("Zone qui reste", Amber, "Le sol reste dangereux : pose-la au bord, puis ne marche plus dedans.", None, "zone qui reste", "zones qui restent"),
        [Kind.Far] = new("S'éloigner", Amber, "Plus tu es loin du point d'impact, moins tu as mal.", None, "impact à fuir", "impacts à fuir"),
        [Kind.Chase] = new("Zone qui poursuit", Amber, "Les zones te suivent : continue d'avancer sans revenir sur tes pas.", None, "zone qui poursuit", "zones qui poursuivent"),
        [Kind.Hide] = new("Se cacher", Amber, "Mets un obstacle entre toi et l'attaque.", None, "attaque à couvert", "attaques à couvert"),
        [Kind.Stack] = new("Se regrouper", Teal, "Les dégâts se partagent : tous sur la personne marquée.",
            new[] { "", "Soin de zone juste après.", "" }, "regroupement", "regroupements"),
        [Kind.Spread] = new("S'écarter", Teal, "Chacun a sa zone : éloigne-toi des autres pour ne pas les toucher.",
            new[] { "", "Plusieurs personnes blessées en même temps : prépare un soin de zone.", "" }, "dispersion", "dispersions"),
        [Kind.Tether] = new("Lien", Teal, "Un lien t'attache à quelqu'un ou à quelque chose : en général, éloigne-toi pour le casser.", None, "lien", "liens"),
        [Kind.Prison] = new("Prison", Teal, "Quelqu'un est immobilisé : libérez-le vite.",
            new[] { "", "Garde en vie la personne prise.", "Attaque la prison en priorité." }, "prison", "prisons"),
        [Kind.Tower] = new("Tour", Teal, "Quelqu'un doit se tenir dans chaque cercle, sinon tout le groupe prend de gros dégâts.", None, "série de tours", "séries de tours"),
        [Kind.Push] = new("Repoussée", Violet, "Tu vas être projeté : place-toi pour rester dans l'arène. Ta technique contre les projections marche souvent.", None, "repoussée", "repoussées"),
        [Kind.Pull] = new("Attraction", Violet, "Tu vas être attiré : éloigne-toi avant, et sors aussitôt si une zone suit.", None, "attraction", "attractions"),
        [Kind.March] = new("Marche forcée", Violet, "Tu vas avancer tout seul : tourne-toi vers un endroit sûr.", None, "marche forcée", "marches forcées"),
        [Kind.Look] = new("Regard", Blue, "Tourne le dos à la source avant la fin de l'incantation.", None, "regard", "regards"),
        [Kind.Interrupt] = new("À interrompre", Blue, "Cette incantation peut être coupée.",
            new[] { "C'est à toi : Interjection.", "", "Jobs à distance physiques : Écorche-tête." }, "sort à interrompre", "sorts à interrompre"),
        [Kind.Adds] = new("Renforts", Blue, "D'autres ennemis arrivent.",
            new[] { "Prends-les sur toi.", "Le tank va prendre plus de dégâts.", "Élimine-les en priorité." }, "vague de renforts", "vagues de renforts"),
        [Kind.Stop] = new("Ne plus bouger", Blue, "Arrête tout, déplacements et actions, jusqu'à la fin de l'effet.", None, "arrêt complet", "arrêts complets"),
        [Kind.Other] = new("Non précisé", Gray, string.Empty, None, "", ""),
    };

    public static Sheet Of(Kind kind) => Sheets[kind];

    // La forme donnée par le jeu rend le conseil plus précis.
    public static string Text(Spell spell) => (spell.Kind, spell.Shape) switch
    {
        (Kind.Zone, 'C') => "Cercle : sors-en.",
        (Kind.Zone, 'K') => "Cône : passe sur le côté.",
        (Kind.Zone, 'L') => "Ligne droite : fais un pas de côté.",
        (Kind.Zone, 'D') => "Anneau : le centre est sûr.",
        (Kind.Zone, 'X') => "Croix : place-toi entre les branches.",
        _ => Sheets[spell.Kind].Text,
    };

    // Ce qui attend le groupe, en une phrase.
    public static string Brief(Boss boss)
    {
        var parts = boss.Spells.Where(s => s.Kind != Kind.Other).GroupBy(s => s.Kind).OrderByDescending(g => g.Count()).Take(5)
            .Select(g => $"{g.Count()} {(g.Count() > 1 ? Sheets[g.Key].Counts : Sheets[g.Key].Count)}").ToList();
        return parts.Count == 0 ? "Aucune mécanique précisée pour l'instant." : string.Join(", ", parts) + ".";
    }
}
