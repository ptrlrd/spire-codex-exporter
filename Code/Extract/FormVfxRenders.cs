using System.Reflection;
using Godot;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Combat;

namespace SpireExtractor.Extract;

public static class FormVfxRenders {
    private static readonly Vector2I Canvas = new(2400, 2400);

    private const float RenderScale = 2f;

    private static Type FormBase =>
        typeof(NCreatureVisuals).Assembly.GetType("MegaCrit.Sts2.Core.Nodes.Vfx.Forms.NFormVfx");

    private static void Invoke(GodotObject target, string method, params object[] args) =>
        FormBase.GetMethod(method, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
            ?.Invoke(target, args);

    public static void Enqueue(ExtractBatch batch, ExtractConfig config) {
        if (FormBase == null) {
            Log.Info("[SpireExtractor] this game build has no form VFX (added in v0.110.0); skipping");
            return;
        }
        foreach (Type vfxType in FormVfxTypes()) {
            string formName = vfxType.Name.TrimPrefix("N").TrimSuffix("Vfx");
            string normalized = formName.ToLowerInvariant();
            CardModel card = ModelDb.AllCards.FirstOrDefault(
                c => c.Id.Entry.Replace("_", "").ToLowerInvariant() == normalized);
            CharacterModel character = card == null ? null
                : ModelDb.AllCharacters.FirstOrDefault(c => c.CardPool.GetType() == card.Pool?.GetType());
            if (character == null) {
                Log.Info(
                    $"[SpireExtractor] no host character for {vfxType.Name} " +
                    $"(card: {card?.Id.Entry ?? "not found"}, pool: {card?.Pool?.GetType().Name ?? "-"}); skipping");
                continue;
            }
            string scenePath = (string)vfxType
                .GetField("_scenePath", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)
                ?.GetValue(null);
            if (scenePath == null || !ResourceLoader.Exists(scenePath)) {
                Log.Info($"[SpireExtractor] {vfxType.Name} has no loadable scene ('{scenePath}'); skipping");
                continue;
            }
            string path = $"characters-forms/{character.Id.Entry.ToLowerInvariant()}_{card.Id.Entry.ToLowerInvariant()}";
            Submit(batch, config, (CharacterModel)character.MutableClone(), scenePath, path);
        }
    }

    private static IEnumerable<Type> FormVfxTypes() {
        Type formBase = FormBase;
        try {
            return formBase.Assembly.GetTypes()
                .Where(t => t.IsSubclassOf(formBase) && !t.IsAbstract)
                .OrderBy(static t => t.Name);
        } catch (ReflectionTypeLoadException e) {
            return e.Types.Where(t => t != null && t.IsSubclassOf(formBase) && !t.IsAbstract);
        }
    }

    private static void Submit(ExtractBatch batch, ExtractConfig config, CharacterModel character, string scenePath, string path) {
        batch.Submit(new(Canvas, path,
            onStart: drawer => Build(character, scenePath, path, frozen: true, drawer),
            waitExtraFrames: 90, alphaRecover: config.GlowAlpha), trim: true, trimAlphaThreshold: 16);

        string seqDir = $"animations/{path}";
        batch.AddPhase(() => {
            ulong[] ticks = new ulong[2];
            Node[] live = new Node[1];
            batch.SubmitSequence(new(Canvas, seqDir,
                onStart: drawer => live[0] = Build(character, scenePath, seqDir, frozen: false, drawer),

                onFrame: (_, f) => {
                    if (f == TriggerFrame && GodotObject.IsInstanceValid(live[0]))
                        Invoke(live[0], "OnEffectTriggered");
                },
                onFrameCaptured: (img, f) => {
                    if (f == 0) ticks[0] = Time.GetTicksMsec();
                    ticks[1] = Time.GetTicksMsec();
                    batch.SaveFrame(img, $"{seqDir}/{f:D3}");
                    if (f == SequenceFrames - 1)
                        WriteManifest(seqDir, ticks);
                },
                frameCount: SequenceFrames,
                waitExtraFrames: 90));
        });
    }

    private const int SequenceFrames = 150;

    private const int TriggerFrame = 30;

    private static Node Build(CharacterModel character, string scenePath, string path, bool frozen, Node drawer) {
        if (!frozen) {
            drawer.AddChild(new ColorRect { Color = new Color("0a1118"), Size = Canvas });
        }
        NCreatureVisuals visuals = character.CreateVisuals();
        drawer.AddChild(visuals);
        if (visuals.HasSpineAnimation) {
            var animState = visuals.SpineBody.GetAnimationState();
            animState.SetTimeScale(frozen ? 0f : 1f);

            var animNames = visuals.SpineBody.GetSkeleton().GetData().GetAnimationNames();
            if (animNames.Contains("idle_loop")) {
                animState.SetAnimation("idle_loop", loop: !frozen);
                using var entry = animState.GetCurrent(0);
                entry?.SetMixDuration(0f);
            }
        }
        visuals.Position = new Vector2(Canvas.X / 2f, Canvas.Y - 400);
        visuals.Scale = Vector2.One * RenderScale;
        visuals.Show();
        visuals.Modulate = Colors.White;

        Node vfx = GD.Load<PackedScene>(scenePath).Instantiate();
        try {
            typeof(NCreatureVisuals).GetMethod("AddFormVfx").Invoke(visuals, new object[] { vfx });
        } catch (Exception e) {
            Log.Info($"[SpireExtractor] AddFormVfx failed for {path} ({e.Message}); attaching to visuals root");
            visuals.AddChild(vfx);
            if (vfx is Node2D n2) n2.Position = Vector2.Zero;
        }
        object body = typeof(NCreatureVisuals).GetMethod("GetCurrentBody")?.Invoke(visuals, null);
        Invoke(vfx, "ForceSetSpineSprite", body);
        Invoke(vfx, "SetActive", true);

        BackgroundRenders.WarmUpParticles(vfx);
        return vfx;
    }

    private static void WriteManifest(string seqDir, ulong[] ticks) {
        float fps = ticks[1] > ticks[0] ? (SequenceFrames - 1) * 1000f / (ticks[1] - ticks[0]) : 60f;
        string dir = ExtractBatch.BaseDir.PathJoin(seqDir);
        DirAccess.MakeDirRecursiveAbsolute(dir);
        var file = Godot.FileAccess.Open(dir.PathJoin("manifest.json"), Godot.FileAccess.ModeFlags.Write);
        file.StoreString($"{{ \"fps\": {fps:F1}, \"frames\": {SequenceFrames}, \"loop\": true }}\n");
        file.Close();
    }
}
