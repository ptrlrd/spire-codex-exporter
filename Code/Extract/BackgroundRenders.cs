using Godot;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Rooms;

namespace SpireExtractor.Extract;

public static class BackgroundRenders {
    private static readonly Vector2I Canvas = new(1920, 1080);

    public static void Enqueue(ExtractBatch batch) {
        foreach (CharacterModel character in ModelDb.AllCharacters)
            Submit(batch, character.CharacterSelectBg, $"backgrounds/char_select_{character.Id.Entry.ToLowerInvariant()}");
        string random = SceneHelper.GetScenePath("screens/char_select/char_select_bg_random_character");
        if (ResourceLoader.Exists(random))
            Submit(batch, random, "backgrounds/char_select_random_character");
        EnqueueCombatAndMenu(batch);
    }

    private const int RoomVariants = 1;

    private static void EnqueueCombatAndMenu(ExtractBatch batch) {
        const string root = "res://scenes/backgrounds/";
        foreach (string entry in ResourceLoader.ListDirectory(root)) {
            if (entry.EndsWith('/')) {
                string name = entry.TrimSuffix("/");
                if (!ResourceLoader.Exists($"{root}{name}/{name}_background.tscn"))
                    continue;
                if (DirAccess.DirExistsAbsolute($"{root}{name}/layers")) {
                    for (int seed = 1; seed <= RoomVariants; seed++) {
                        uint s = (uint)seed;

                        string suffix = RoomVariants > 1 ? $"_{s}" : "";
                        Submit(batch, $"backgrounds/{name}{suffix}", () =>
                            NCombatBackground.Create(new BackgroundAssets(name, new Rng(s))));
                    }
                } else {
                    Submit(batch, $"{root}{name}/{name}_background.tscn", $"backgrounds/{name}");
                }
            } else if (entry.EndsWith(".tscn")) {
                Submit(batch, root + entry, $"backgrounds/{entry.TrimSuffix(".tscn")}");
            }
        }
    }

    private static void Submit(ExtractBatch batch, string scenePath, string outPath) =>
        Submit(batch, outPath, () => GD.Load<PackedScene>(scenePath).Instantiate(PackedScene.GenEditState.Disabled));

    private static void Submit(ExtractBatch batch, string outPath, Func<Node> make) {
        batch.Submit(new(Canvas, outPath, onStart: drawer => {
            Node scene = make();
            if (scene is NCombatBackground room) {
                Control wrapper = new() { Size = Canvas };
                drawer.AddChild(wrapper);
                wrapper.AddChild(room);
                room.Position = new Vector2(Canvas.X / 2f + 23, Canvas.Y / 2f);
                WarmUpParticles(room);
            } else if (scene is Control control) {
                Control wrapper = new() { Size = Canvas };
                drawer.AddChild(wrapper);
                wrapper.AddChild(control);
                control.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            } else {
                drawer.AddChild(scene);
            }
        }, waitExtraFrames: 90));
    }

    public static void WarmUpParticles(Node node) {
        if (node is GpuParticles2D gpu && !gpu.OneShot) {
            gpu.Preprocess = Math.Max(gpu.Preprocess, 4.0);
            gpu.Restart();
        } else if (node is CpuParticles2D cpu && !cpu.OneShot) {
            cpu.Preprocess = Math.Max(cpu.Preprocess, 4.0);
            cpu.Restart();
        }
        foreach (Node child in node.GetChildren())
            WarmUpParticles(child);
    }
}
