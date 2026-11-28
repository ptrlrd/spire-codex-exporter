using System.Text;
using Godot;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Combat;

namespace SpireExtractor.Extract;

public static class AnimationRenders {
    private const float Fps = 20f;
    private const int MaxFramesPerAnim = 240;

    public static bool PassesFilter(ExtractConfig config, string id) =>
        config.AnimationsFilter is not { Length: > 0 } || config.AnimationsFilter.Any(id.Contains);

    public static void EnqueueFor(ExtractBatch batch, ExtractConfig config, MonsterModel monster, CharacterModel character, NCreatureVisuals visuals) {
        string kind = monster != null ? "monsters" : "characters";
        string id = (monster != null ? monster.Id : character.Id).Entry.ToLowerInvariant();
        if (!PassesFilter(config, id)) return;
        string baseDir = $"animations/{kind}/{id}";

        var animState = visuals.SpineBody.GetAnimationState();
        List<(string Name, float Duration, int Frames)> anims = [];
        foreach (string name in visuals.SpineBody.GetSkeleton().GetData().GetAnimationNames()) {
            animState.SetAnimation(name, loop: false);
            MegaTrackEntry entry = animState.GetCurrent(0);
            float duration = entry?.GetAnimationDuration() ?? 0f;
            int frames = Mathf.Clamp(Mathf.CeilToInt(duration * Fps) + 1, 1, MaxFramesPerAnim);
            anims.Add((name, duration, frames));
        }
        if (anims.Count == 0) return;

        Rect2 rootRect = visuals.GetCurrentBody().Transform * visuals.SpineBody.GetSkeleton().GetBounds();
        Rect2 canvasRect = rootRect.Grow(Mathf.Max(64f, 0.5f * Mathf.Max(rootRect.Size.X, rootRect.Size.Y)));

        List<string> skins = config.SkinVariants ? CreatureRenders.SkinNames(visuals) : [];
        if (skins.Count < 2) skins = [];

        WriteManifest(baseDir, anims, skins);
        foreach (var anim in anims) {
            if (skins.Count == 0) {
                EnqueueSequence(batch, monster, character, $"{baseDir}/{CreatureRenders.Sanitize(anim.Name)}",
                    anim.Name, anim.Frames, null, canvasRect, config.GlowAlpha);
            } else {
                foreach (string skin in skins)
                    EnqueueSequence(batch, monster, character,
                        $"{baseDir}/{CreatureRenders.Sanitize(skin)}/{CreatureRenders.Sanitize(anim.Name)}",
                        anim.Name, anim.Frames, skin, canvasRect, config.GlowAlpha);
            }
        }
    }

    private static void EnqueueSequence(
        ExtractBatch batch, MonsterModel monster, CharacterModel character, string dir, string animName,
        int frameCount, string skinOverride, Rect2 canvasRect, bool glowAlpha) {
        Vector2I canvas = (Vector2I)canvasRect.Size.Ceil();
        canvas = new(Mathf.Min(canvas.X, 4096), Mathf.Min(canvas.Y, 4096));
        Vector2 origin = -canvasRect.Position;
        MegaTrackEntry[] entry = new MegaTrackEntry[1];
        batch.SubmitSequence(new(canvas, dir,
            onStart: drawer => {
                NCreatureVisuals visuals = monster != null ? monster.CreateVisuals() : character.CreateVisuals();
                drawer.AddChild(visuals);
                if (visuals.HasSpineAnimation) {
                    var animState = visuals.SpineBody.GetAnimationState();
                    animState.SetTimeScale(0f);

                    if (monster != null)
                        CreatureRenders.SetUpMonsterSkin(visuals, monster, dir);
                    if (skinOverride != null)
                        CreatureRenders.ApplySkin(visuals, skinOverride);
                    animState.SetAnimation(animName, loop: false);
                    entry[0] = animState.GetCurrent(0);
                    entry[0]?.SetMixDuration(0f);
                }
                visuals.Position = origin;
                visuals.Show();
                visuals.Modulate = Colors.White;
            },
            onFrame: (_, f) => entry[0]?.SetTrackTime(f / Fps),
            onFrameCaptured: (img, f) => batch.SaveFrame(img, $"{dir}/{f:D3}"),
            frameCount: frameCount,
            waitExtraFrames: 1,
            alphaRecover: glowAlpha));
    }

    public static void EnqueueLowHealthOnly(ExtractBatch batch, ExtractConfig config, MonsterModel monster, CharacterModel character, NCreatureVisuals visuals) {
        string kind = monster != null ? "monsters" : "characters";
        string id = (monster != null ? monster.Id : character.Id).Entry.ToLowerInvariant();
        string baseDir = $"animations/{kind}/{id}";

        var animState = visuals.SpineBody.GetAnimationState();
        animState.SetAnimation("low_health_loop", loop: false);
        MegaTrackEntry entry = animState.GetCurrent(0);
        float duration = entry?.GetAnimationDuration() ?? 0f;
        int frames = Mathf.Clamp(Mathf.CeilToInt(duration * Fps) + 1, 1, MaxFramesPerAnim);

        Rect2 rootRect = visuals.GetCurrentBody().Transform * visuals.SpineBody.GetSkeleton().GetBounds();
        Rect2 canvasRect = rootRect.Grow(Mathf.Max(64f, 0.5f * Mathf.Max(rootRect.Size.X, rootRect.Size.Y)));

        WriteManifest(baseDir, [("low_health_loop", duration, frames)], []);
        EnqueueSequence(batch, monster, character, $"{baseDir}/low_health_loop", "low_health_loop", frames, null, canvasRect, config.GlowAlpha);
    }

    internal static void WriteManifest(string baseDir, List<(string Name, float Duration, int Frames)> anims, List<string> skins) {
        var manifest = new StringBuilder();
        manifest.Append($"{{\n  \"fps\": {Fps},\n");

        manifest.Append($"  \"skins\": [{string.Join(", ", skins.Select(s => $"\"{CreatureRenders.Sanitize(s)}\""))}],\n");
        manifest.Append("  \"animations\": {\n");
        for (int i = 0; i < anims.Count; i++) {
            var (name, duration, frames) = anims[i];
            string comma = i < anims.Count - 1 ? "," : "";
            manifest.Append(
                $"    \"{CreatureRenders.Sanitize(name)}\": " +
                $"{{ \"spineName\": \"{name}\", \"duration\": {duration:F4}, \"frames\": {frames} }}{comma}\n");
        }
        manifest.Append("  }\n}\n");
        string path = ExtractBatch.BaseDir.PathJoin(baseDir);
        DirAccess.MakeDirRecursiveAbsolute(path);
        var file = Godot.FileAccess.Open(path.PathJoin("manifest.json"), Godot.FileAccess.ModeFlags.Write);
        file.StoreString(manifest.ToString());
        file.Close();
    }
}
