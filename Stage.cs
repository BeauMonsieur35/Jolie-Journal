using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Game.Character;
using FFXIVClientStructs.FFXIV.Client.Game.Object;
using FFXIVClientStructs.FFXIV.Client.Graphics.Render;
using FFXIVClientStructs.FFXIV.Client.Graphics.Scene;
using FFXIVClientStructs.FFXIV.Client.System.Memory;
using FFXIVClientStructs.FFXIV.Client.UI.Misc;

namespace JolieJournal;

// Le boss en 3D, dessiné par le moteur d'aperçu du jeu (celui de la fiche de personnage) dans une image à part.
// Le jeu crée le corps à la première image, d'après un numéro de modèle : on y met celui du boss juste avant.
public sealed unsafe class Stage : IDisposable
{
    private const uint Slot = 6;                // Jolie-Miroir se sert de la 7
    private const ushort Body = 240 + (int)Slot; // place du personnage de cet aperçu dans la liste du jeu
    private const uint Ready = 6;
    private const float Start0 = 3, Near = 0.5f, Far = 5, Notch = 0.2f, Mouse = 0.01f; // unités de la caméra du jeu, voir Jolie-Miroir
    private const float Aimed = 1.4f, Tall = 2.1f; // hauteur visée par la caméra, et taille donnée au boss

    private CharaView* view;
    private Duty? asked, shown;
    private DateTime askedAt, startedAt;
    private bool broken;
    private float yaw, height = Start0, size;
    private Vector2 pan;
    private int measures;
    private (Vector3 Min, Vector3 Max) box;

    public string? Trouble { get; private set; }

    public Stage() => Plugin.Framework.Update += Tick;

    public void Dispose()
    {
        Plugin.Framework.Update -= Tick;
        Stop();
    }

    // Demandé à chaque image tant que la page est ouverte ; sans demande, l'aperçu s'arrête.
    public void Ask(Duty duty) => (asked, askedAt) = (duty, DateTime.UtcNow);

    public (ImTextureID Image, Vector2 Size, Vector2 Uv)? Picture()
    {
        if (view == null || view->State != Ready || size == 0) return null;
        var targets = RenderTargetManager.Instance();
        var texture = targets == null ? null : targets->GetCharaViewTexture(Slot);
        if (texture == null || texture->D3D11ShaderResourceView == null || texture->AllocatedWidth == 0 || texture->AllocatedHeight == 0) return null;
        var full = new Vector2(texture->ActualWidth, texture->ActualHeight);
        return (new ImTextureID((nint)texture->D3D11ShaderResourceView), full, full / new Vector2(texture->AllocatedWidth, texture->AllocatedHeight));
    }

    public void Turn(float by)
    {
        yaw += by;
        if (Shown) view->SetCameraYawAndPitch(by, 0);
    }

    public void Zoom(float by)
    {
        var next = Math.Clamp(height + by, Near, Far);
        if (Shown) view->SetCameraDistance((next - height) / Notch);
        height = next;
    }

    // by : en pixels de l'image, tall : sa hauteur.
    public void Move(Vector2 by, float tall) => Shift(by / tall * height);

    public void ResetView()
    {
        Turn(-yaw);
        Zoom(Start0 - height);
        measures = 0; // recentré à la prochaine mesure
    }

    private void Shift(Vector2 by)
    {
        var before = pan;
        pan = Vector2.Clamp(pan + by, new Vector2(-1, -1.4f), new Vector2(1, 1.4f)); // limites du jeu
        by = (pan - before) / (Mouse * height / Start0); // le jeu attend des pixels de souris, réduits quand on est près
        if (Shown && by != Vector2.Zero) view->SetCameraXAndY(by.X, by.Y);
    }

    private bool Shown => view != null && view->State == Ready;

    private static string? Unsafe()
    {
        var c = Plugin.Condition;
        if (Plugin.Objects.LocalPlayer == null || c[ConditionFlag.BetweenAreas] || c[ConditionFlag.BetweenAreas51] || c[ConditionFlag.LoggingOut] || c[ConditionFlag.CreatingCharacter]) return "Pas pendant un chargement.";
        if (c[ConditionFlag.OccupiedInCutSceneEvent] || c[ConditionFlag.WatchingCutscene] || c[ConditionFlag.WatchingCutscene78] || Plugin.ClientState.IsGPosing) return "Pas pendant une cinématique ou une photo.";
        if (c[ConditionFlag.InCombat]) return "Pas en combat.";
        return Plugin.GameGui.GetAddonByName("BannerParty").Address != nint.Zero ? "Pas pendant le portrait de groupe." : null;
    }

    private void Tick(IFramework framework)
    {
        if (broken) return;
        try
        {
            if (asked is not { } duty || (DateTime.UtcNow - askedAt).TotalSeconds > 0.5) { Stop(); return; }
            Trouble = Unsafe();
            if (Trouble != null) { Stop(); return; }
            // Le jeu a repris la place pour une de ses fenêtres : on la lui laisse.
            if (view != null && Taken()) { Leave(); return; }
            if (view == null || shown != duty)
            {
                // Pas de changement plus de quatre fois par seconde : parcourir la liste ne charge pas tout.
                if ((DateTime.UtcNow - startedAt).TotalMilliseconds < 250) return;
                if (!Begin(duty)) return;
            }

            view->Render(FFXIVClientStructs.FFXIV.Client.System.Framework.Framework.Instance()->FrameCounter);
            if (Shown) Fit();
        }
        catch (Exception e)
        {
            broken = true;
            Trouble = "L'aperçu s'est arrêté. Le détail est dans le journal de Dalamud.";
            Plugin.Log.Error(e, "Aperçu du boss arrêté");
        }
    }

    private bool Begin(Duty duty)
    {
        startedAt = DateTime.UtcNow;
        var objects = ClientObjectManager.Instance();
        if (view == null)
        {
            if (objects == null || objects->GetObjectByIndex(Body) != null) { Trouble = "Le jeu se sert déjà de cet aperçu. Ferme ses autres fenêtres de personnage."; return false; }
            view = IMemorySpace.GetUISpace()->Create<CharaView>();
            if (view == null) { broken = true; return false; }
        }
        else view->Release();

        view->Initialize(null, Slot, 0);
        var data = Duties.Look(duty);
        view->SetModelData(&data);
        var body = view->GetCharacter();
        if (body == null) { Trouble = "Le jeu n'a plus de place pour cet aperçu."; Stop(); return false; }
        body->ModelContainer.ModelCharaId = duty.Model;
        (shown, size, measures, yaw, height, pan) = (duty, 0, 0, 0, Start0, Vector2.Zero);
        Plugin.Log.Information($"Aperçu : {duty.Name} ({duty.Level}), base {duty.Base}, modèle {duty.Model}");
        return true;
    }

    private bool Taken()
    {
        var body = view->GetCharacter();
        return body == null || shown != null && body->ModelContainer.ModelCharaId != shown.Model;
    }

    // Donne au boss une taille qui remplit l'image, et le centre. Mesuré sur ses os pendant une seconde, le temps que sa pose se mette en place.
    private void Fit()
    {
        var thing = view->GetCharacter();
        var body = thing == null ? null : (CharacterBase*)thing->DrawObject;
        if (body == null) return;
        if (measures < 60 && Bones(body) is { } bones)
        {
            box = measures == 0 ? bones : (Vector3.Min(box.Min, bones.Min), Vector3.Max(box.Max, bones.Max));
            measures++;
            var span = box.Max - box.Min;
            var most = MathF.Max(span.Y, MathF.Max(span.X, span.Z) * 0.8f);
            var ratio = view->ZoomRatio > 0 && float.IsFinite(view->ZoomRatio) ? view->ZoomRatio : 1;
            if (most > 0.01f)
            {
                size = Tall / (most * ratio);
                Shift(new Vector2(0, Aimed - (box.Min.Y + box.Max.Y) / 2 * size * ratio) - pan);
            }

            if (measures == 60) Plugin.Log.Information($"Aperçu : type {body->GetModelType()}, mesure {span}, taille {size:0.###}, rapport {ratio:0.###}");
        }
        else if (size == 0 && (DateTime.UtcNow - startedAt).TotalSeconds > 3) size = 1; // pas d'os lisible

        if (size == 0 || !float.IsFinite(size) || MathF.Abs(body->Scale.X - size) < 0.0005f) return;
        body->Scale = new(size, size, size);
        body->ObjectFlags |= 2; // comme le jeu : le dessin est prévenu du changement
    }

    private static (Vector3 Min, Vector3 Max)? Bones(CharacterBase* body)
    {
        if (body->Skeleton == null || body->Skeleton->PartialSkeletonCount == 0 || body->Skeleton->PartialSkeletons == null) return null;
        var pose = body->Skeleton->PartialSkeletons[0].GetHavokPose(0);
        if (pose == null || pose->Skeleton == null || pose->ModelPose.Length < 2) return null;
        var (min, max) = (new Vector3(float.MaxValue), new Vector3(float.MinValue));
        for (var i = 0; i < pose->ModelPose.Length; i++)
        {
            var bone = pose->ModelPose[i].Translation;
            var place = new Vector3(bone.X, bone.Y, bone.Z);
            if (!float.IsFinite(place.X + place.Y + place.Z)) return null;
            (min, max) = (Vector3.Min(min, place), Vector3.Max(max, place));
        }

        return (min, max);
    }

    private void Stop()
    {
        if (view == null) return;
        if (Taken()) { Leave(); return; }
        var old = view;
        view = null;
        shown = null;
        old->Release();
        old->Dtor(0);
        IMemorySpace.Free(old);
    }

    // La place est à quelqu'un d'autre : la rendre effacerait son personnage. Notre petit bloc de mémoire est abandonné.
    private void Leave()
    {
        view = null;
        shown = null;
        Trouble = "Le jeu a repris cet aperçu.";
    }
}
