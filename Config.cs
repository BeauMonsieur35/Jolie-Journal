using Dalamud.Configuration;

namespace JolieJournal;

[Serializable]
public sealed class Config : IPluginConfiguration
{
    public int Version { get; set; } = 1;
    public bool HideSpoilers { get; set; } = true; // boss flouté tant que son combat n'est pas terminé
    public bool ShowButton { get; set; } = true; // bouton à côté de la mini-carte
}
