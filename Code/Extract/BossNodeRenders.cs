using Godot;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;

namespace SpireExtractor.Extract;

public static class BossNodeRenders {
    private static readonly Vector2I Canvas = new(1024, 1024);

    public static void Enqueue(ExtractBatch batch, ExtractConfig config) {
        foreach (EncounterModel encounter in ModelDb.AllAbstractModelSubtypes
                     .Where(static t => t.IsSubclassOf(typeof(EncounterModel)) && !t.IsAbstract)
                     .Select(static t => (EncounterModel)ModelDb.Get(t))
                     .Where(e => e.RoomType == RoomType.Boss)
                     .OrderBy(e => e.Id.Entry)) {
            string path = $"misc/boss_nodes/{encounter.Id.Entry.ToLowerInvariant()}_icon";
            MegaSkeletonDataResource rig = null;
            try { rig = encounter.BossNodeSpineResource; } catch { }
            if (rig != null) {
                SubmitSpine(batch, config, rig, path);
            } else {
                SaveTexture(batch, encounter.BossNodePath + ".png", path);
                SaveTexture(batch, encounter.BossNodePath + "_outline.png", $"{path}_outline");
            }
        }
    }

    private static void SubmitSpine(ExtractBatch batch, ExtractConfig config, MegaSkeletonDataResource rig, string path) {
        bool ready = false;
        batch.Submit(new(Canvas, path, onStart: drawer => {
            Node2D sprite = StealSprite()
                ?? throw new InvalidOperationException("boss_map_point scene did not expose %SpineSprite");
            drawer.AddChild(sprite);
            sprite.Show();
            sprite.Modulate = Colors.White;
            sprite.SelfModulate = Colors.White;
            MegaSprite mega = new(sprite);
            mega.SetSkeletonDataRes(rig);
            sprite.RunWhenSpineReady(mega, state => {
                state.SetTimeScale(0f);
                var names = mega.GetSkeleton().GetData().GetAnimationNames();
                string idle = names.FirstOrDefault(n => n.Contains("idle") && !n.StartsWith("_"))
                    ?? names.FirstOrDefault(n => n.EndsWith("_loop") && !n.StartsWith("_"))
                    ?? names.FirstOrDefault();
                if (idle != null) {
                    state.SetAnimation(idle);
                    using MegaTrackEntry entry = state.GetCurrent(0);
                    entry?.SetMixDuration(0f);
                }
                Rect2 rect = mega.GetSkeleton().GetBounds().Grow(32f);
                if (rect.Size.X > 1 && rect.Size.Y > 1) {
                    float k = Mathf.Min(1f, Mathf.Min(
                        Canvas.X / (rect.Size.X * sprite.Scale.X),
                        Canvas.Y / (rect.Size.Y * sprite.Scale.Y)));
                    sprite.Scale *= k;
                    sprite.Position = -rect.Position * sprite.Scale;
                }
                ready = true;
            });
        }, waitExtraFrames: 1, alphaRecover: true, ready: () => ready), trim: true);
    }

    private static Node2D StealSprite() {
        try {
            Node scene = GD.Load<PackedScene>(SceneHelper.GetScenePath("ui/boss_map_point"))
                .Instantiate(PackedScene.GenEditState.Disabled);
            Node2D sprite = scene.GetNodeOrNull<Node2D>("%SpineSprite");
            if (sprite == null) {
                Log.Info("[SpireExtractor] boss nodes: %SpineSprite not found in boss_map_point; skipping");
                scene.Free();
                return null;
            }
            sprite.GetParent().RemoveChild(sprite);
            scene.Free();
            return sprite;
        } catch (Exception e) {
            Log.Info($"[SpireExtractor] boss nodes: boss_map_point scene unavailable ({e.Message}); skipping");
            return null;
        }
    }

    private static void SaveTexture(ExtractBatch batch, string resPath, string outPath) {
        if (!ResourceLoader.Exists(resPath)) return;
        if (ResourceLoader.Load<Texture2D>(resPath, null, ResourceLoader.CacheMode.Reuse)?.GetImage() is { } img)
            batch.SaveDirect(img, outPath);
    }
}
