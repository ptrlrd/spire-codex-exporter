using Godot;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;

namespace SpireExtractor.Extract;

public static class TreasureChestRenders {
    private static readonly Vector2I Canvas = new(2048, 2048);

    public static void Enqueue(ExtractBatch batch, ExtractConfig config) {
        HashSet<string> seenRigs = [];
        foreach (ActModel act in ModelDb.AllAbstractModelSubtypes
                     .Where(static t => t.IsSubclassOf(typeof(ActModel)) && !t.IsAbstract)
                     .Select(static t => (ActModel)ModelDb.Get(t))
                     .OrderBy(a => a.ChestSpineSkinNameNormal)) {
            if (!ResourceLoader.Exists(act.ChestSpineResourcePath) || !seenRigs.Add(act.ChestSpineResourcePath))
                continue;
            string name = $"misc/treasure_chest_{CreatureRenders.Sanitize(act.ChestSpineSkinNameNormal)}";
            Submit(batch, config, act, name, open: false);
            Submit(batch, config, act, $"{name}_open", open: true);
            Submit(batch, config, act, $"{name}_looted", open: true, faded: true);
        }
    }

    private static void Submit(ExtractBatch batch, ExtractConfig config, ActModel act, string path, bool open, bool faded = false) {
        bool ready = false;
        batch.Submit(new(Canvas, path, onStart: drawer => {
            Node2D chest = StealChestVisual()
                ?? throw new InvalidOperationException("treasure room scene did not expose %ChestVisual");
            drawer.AddChild(chest);
            chest.Show();
            chest.Modulate = Colors.White;
            MegaSprite sprite = new(chest);
            sprite.SetSkeletonDataRes(act.ChestSpineResource);
            chest.RunWhenSpineReady(sprite, state => {
                MegaSkeleton skeleton = sprite.GetSkeleton();
                MegaSkeletonDataResource data = skeleton.GetData();
                if (data.FindSkin(act.ChestSpineSkinNameNormal) is { } skin)
                    skeleton.SetSkin(skin);
                skeleton.SetSlotsToSetupPose();
                state.SetTimeScale(0f);
                state.SetAnimation("animation", loop: false);
                using (MegaTrackEntry entry = state.GetCurrent(0)) {
                    entry?.SetMixDuration(0f);
                    if (open && entry != null)
                        entry.SetTrackTime(entry.GetAnimationDuration());
                }
                if (faded && sprite.HasAnimation("shine_fade")) {
                    state.SetAnimation("shine_fade", loop: false, 1);
                    using MegaTrackEntry fade = state.GetCurrent(1);
                    if (fade != null) {
                        fade.SetMixDuration(0f);
                        fade.SetTrackTime(fade.GetAnimationDuration());
                    }
                }
                state.Apply(skeleton);
                Rect2 rect = skeleton.GetBounds().Grow(64f);
                if (rect.Size.X > 1 && rect.Size.Y > 1) {
                    float k = Mathf.Min(1f, Mathf.Min(
                        Canvas.X / (rect.Size.X * chest.Scale.X),
                        Canvas.Y / (rect.Size.Y * chest.Scale.Y)));
                    chest.Scale *= k;
                    chest.Position = -rect.Position * chest.Scale;
                }
                ready = true;
            });
        }, waitExtraFrames: 1, alphaRecover: true, ready: () => ready), trim: true);
    }

    private static Node2D StealChestVisual() {
        Node scene = GD.Load<PackedScene>(SceneHelper.GetScenePath("rooms/treasure_room"))
            .Instantiate(PackedScene.GenEditState.Disabled);
        Node2D visual = scene.GetNodeOrNull<Node2D>("%ChestVisual")
            ?? scene.GetNodeOrNull<Control>("%Chest")?.GetNodeOrNull<Node2D>("%ChestVisual");
        if (visual == null) {
            scene.Free();
            return null;
        }
        visual.GetParent().RemoveChild(visual);
        scene.Free();
        return visual;
    }
}
