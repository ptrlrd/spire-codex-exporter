using Godot;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Logging;

namespace SpireExtractor.Extract;

public static class SovereignBladeRenders {
    private static readonly Vector2I Canvas = new(2048, 2048);

    public static void Enqueue(ExtractBatch batch, ExtractConfig config) {
        Submit(batch, config, "misc/sovereign_blade", 30f);
        Submit(batch, config, "misc/sovereign_blade_big", 100f);
        Submit(batch, config, "misc/sovereign_blade_max", 200f);
        Submit(batch, config, "misc/sovereign_blade_sword", 30f, clean: true);
        Submit(batch, config, "misc/sovereign_blade_sword_big", 100f, clean: true);
        Submit(batch, config, "misc/sovereign_blade_sword_max", 200f, clean: true);
    }

    private static void Submit(ExtractBatch batch, ExtractConfig config, string path, float damage, bool clean = false) {
        bool ready = false;
        batch.Submit(new(Canvas, path, onStart: drawer => {
            Node2D sword = StealSword()
                ?? throw new InvalidOperationException("sovereign_blade scene did not expose SpineSword");
            drawer.AddChild(sword);
            sword.Show();
            sword.Modulate = Colors.White;
            float size = Mathf.Clamp(damage / 200f, 0f, 1f);
            sword.Scale = Vector2.One * Mathf.Lerp(0.9f, 2f, size);
            sword.Position = (Vector2)Canvas / 2f;
            if (sword.GetNodeOrNull<Node2D>("SwordBone/ScaleContainer") is { } container) {
                bool smallHilt = size < 0.3f;
                Toggle(container, "Hilt", smallHilt);
                Toggle(container, "Hilt2", !smallHilt);
                Toggle(container, "Spikes", smallHilt);
                Toggle(container, "SpikeCircle", smallHilt);
                Toggle(container, "Spikes2", !smallHilt);
                Toggle(container, "SpikeCircle2", !smallHilt);
                Toggle(container, "Detail", damage >= 0.66f);
                Toggle(container, "BladeGlow", false);
                Toggle(container, "ForgeSparks", false);
                Toggle(container, "SpawnFlames", false);
                Toggle(container, "SpawnFlamesBack", false);
                if (container.GetNodeOrNull<GpuParticles2D>("ChargeParticles") is { } charge) {
                    int amount = (int)(size * 30f);
                    charge.Emitting = amount > 0;
                    if (amount > 0) charge.Amount = amount;
                }
                if (clean) {
                    foreach (Node child in container.GetChildren())
                        if (child is GpuParticles2D particles) {
                            particles.Visible = false;
                            particles.Emitting = false;
                        }
                    Toggle(container, "SteppedFireMix", false);
                }
            }
            MegaSprite sprite = new(sword);
            sword.RunWhenSpineReady(sprite, state => {
                state.SetTimeScale(0f);
                state.SetAnimation("idle_loop");
                using MegaTrackEntry entry = state.GetCurrent(0);
                entry?.SetMixDuration(0f);
                ready = true;
            });
            BackgroundRenders.WarmUpParticles(sword);
        }, waitExtraFrames: 60, alphaRecover: true, ready: () => ready), trim: true);
    }

    private static void Toggle(Node2D root, string name, bool on) {
        if (root.GetNodeOrNull<CanvasItem>(name) is { } node) {
            node.Visible = on;
            if (node is GpuParticles2D particles) particles.Emitting = on;
        }
    }

    private static Node2D StealSword() {
        try {
            Node scene = GD.Load<PackedScene>(SceneHelper.GetScenePath("vfx/sovereign_blade"))
                .Instantiate(PackedScene.GenEditState.Disabled);
            Node2D sword = scene.GetNodeOrNull<Node2D>("SpineSword");
            if (sword == null) {
                Log.Info("[SpireExtractor] sovereign blade: SpineSword not found in the vfx scene; skipping");
                scene.Free();
                return null;
            }
            sword.GetParent().RemoveChild(sword);
            scene.Free();
            return sword;
        } catch (Exception e) {
            Log.Info($"[SpireExtractor] sovereign blade: vfx scene unavailable ({e.Message}); skipping");
            return null;
        }
    }
}
