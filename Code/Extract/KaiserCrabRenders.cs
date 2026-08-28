using Godot;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Encounters;

namespace SpireExtractor.Extract;

public static class KaiserCrabRenders {
    private const float Fps = 20f;
    private const int MaxFramesPerAnim = 240;

    private static readonly Vector2I Canvas = new(4096, 2304);

    public static void Enqueue(ExtractBatch batch, ExtractConfig config) {
        bool ready = false;
        batch.Submit(new(Canvas, "monsters/kaiser_crab", onStart: drawer => {
            var parts = AddCrab(drawer)
                ?? throw new InvalidOperationException("Kaiser Crab scene did not expose its render rig");

            parts.Crab.RunWhenSpineReady(parts.Sprite, state => {
                state.SetTimeScale(0f);
                if (config.Animations && AnimationRenders.PassesFilter(config, "kaiser_crab"))
                    EnqueueAnimations(batch, config, parts.Sprite, state);
                SetIdles(state);
                Place(parts);
                ready = true;
            });
        }, waitExtraFrames: 1, alphaRecover: config.GlowAlpha, ready: () => ready), trim: true);
    }

    private sealed record CrabParts(Node2D Crab, Node2D Visuals, MegaSprite Sprite);

    private static CrabParts AddCrab(Node drawer) {
        Node2D crab, visuals;
        try {
            var encounter = (EncounterModel)ModelDb.Get(typeof(KaiserCrabBoss));
            Control scene = encounter.CreateScene();
            crab = scene.GetNodeOrNull<Node2D>("%KaiserCrab");
            visuals = crab?.GetNodeOrNull<Node2D>("%Visuals");
            if (visuals == null) {
                Log.Info("[SpireExtractor] kaiser crab: %KaiserCrab/%Visuals not found in the encounter scene; skipping");
                scene.Free();
                return null;
            }
            crab.GetParent().RemoveChild(crab);
            scene.Free();
        } catch (Exception e) {
            Log.Info($"[SpireExtractor] kaiser crab: encounter scene unavailable ({e.Message}); skipping");
            return null;
        }
        drawer.AddChild(crab);
        crab.Show();
        return new(crab, visuals, new MegaSprite(visuals));
    }

    private static void SetIdles(MegaAnimationState state, int skipTrack = -1) {
        foreach (var (anim, track) in new[] { ("body/idle_loop", 0), ("left/idle_loop", 1), ("right/idle_loop", 2) }) {
            if (track == skipTrack) continue;
            state.SetAnimation(anim, loop: true, track);
            using MegaTrackEntry entry = state.GetCurrent(track);
            entry?.SetMixDuration(0f);
        }
    }

    private static void Place(CrabParts parts) {
        Rect2 rect = (parts.Crab.GlobalTransform.AffineInverse() * parts.Visuals.GlobalTransform)
            * parts.Sprite.GetSkeleton().GetBounds();
        rect = rect.Grow(0.05f * Mathf.Max(rect.Size.X, rect.Size.Y));
        if (rect.Size.X < 1 || rect.Size.Y < 1) return;
        float k = Mathf.Min(1f, Mathf.Min(
            Canvas.X / (rect.Size.X * parts.Crab.Scale.X),
            Canvas.Y / (rect.Size.Y * parts.Crab.Scale.Y)));
        parts.Crab.Scale *= k;
        parts.Crab.Position = -rect.Position * parts.Crab.Scale;
    }

    private static void EnqueueAnimations(ExtractBatch batch, ExtractConfig config, MegaSprite sprite, MegaAnimationState state) {
        const string baseDir = "animations/monsters/kaiser_crab";
        List<(string Name, float Duration, int Frames)> anims = [];
        foreach (string name in sprite.GetSkeleton().GetData().GetAnimationNames()) {
            state.SetAnimation(name, loop: false);
            using MegaTrackEntry entry = state.GetCurrent(0);
            float duration = entry?.GetAnimationDuration() ?? 0f;
            anims.Add((name, duration, Mathf.Clamp(Mathf.CeilToInt(duration * Fps) + 1, 1, MaxFramesPerAnim)));
        }
        if (anims.Count == 0) return;
        AnimationRenders.WriteManifest(baseDir, anims, skins: []);
        foreach (var anim in anims)
            EnqueueSequence(batch, $"{baseDir}/{CreatureRenders.Sanitize(anim.Name)}", anim.Name, anim.Frames, config.GlowAlpha);
    }

    private static void EnqueueSequence(ExtractBatch batch, string dir, string animName, int frameCount, bool glowAlpha) {
        int track = animName.StartsWith("left/") ? 1
            : animName.StartsWith("right/") ? 2
            : animName.StartsWith("reactions/") ? 3 : 0;
        MegaTrackEntry[] entry = new MegaTrackEntry[1];
        bool ready = false;
        batch.SubmitSequence(new(Canvas, dir,
            onStart: drawer => {
                var parts = AddCrab(drawer)
                    ?? throw new InvalidOperationException("Kaiser Crab scene did not expose its render rig");
                parts.Crab.RunWhenSpineReady(parts.Sprite, state => {
                    state.SetTimeScale(0f);
                    SetIdles(state, skipTrack: track);
                    state.SetAnimation(animName, loop: false, track);
                    entry[0] = state.GetCurrent(track);
                    entry[0]?.SetMixDuration(0f);
                    Place(parts);
                    ready = true;
                });
            },
            onFrame: (_, f) => entry[0]?.SetTrackTime(f / Fps),
            onFrameCaptured: (img, f) => batch.SaveFrame(img, $"{dir}/{f:D3}"),
            frameCount: frameCount,
            waitExtraFrames: 1,
            alphaRecover: glowAlpha,
            ready: () => ready));
    }
}
