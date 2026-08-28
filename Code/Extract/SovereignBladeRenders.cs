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
        SubmitForge(batch, "animations/misc/sovereign_blade_forge", 200f);
    }

    private const int ForgeFrames = 120;
    private const int ForgeTriggerFrame = 10;

    private static void SubmitForge(ExtractBatch batch, string dir, float damage) {
        bool ready = false;
        ulong[] ticks = new ulong[2];
        Node2D[] swordRef = new Node2D[1];
        batch.SubmitSequence(new(Canvas, dir,
            onStart: drawer => {
                drawer.AddChild(new ColorRect { Color = new Color("0a1118"), Size = Canvas });
                Node2D sword = StealSword()
                    ?? throw new InvalidOperationException("sovereign_blade scene did not expose SpineSword");
                swordRef[0] = sword;
                drawer.AddChild(sword);
                sword.Show();
                sword.Modulate = Colors.White;
                sword.Position = (Vector2)Canvas / 2f;
                sword.Scale = Vector2.Zero;
                float size = Mathf.Clamp(damage / 200f, 0f, 1f);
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
                    Toggle(container, "ChargeParticles", false);
                    Toggle(container, "ForgeSparks", false);
                    Toggle(container, "SpawnFlames", false);
                    Toggle(container, "SpawnFlamesBack", false);
                }
                MegaSprite sprite = new(sword);
                sword.RunWhenSpineReady(sprite, state => {
                    state.SetAnimation("idle_loop");
                    ready = true;
                });
            },
            onFrame: (_, f) => {
                if (f == 0) ticks[0] = Time.GetTicksMsec();
                if (f == ForgeFrames - 1) ticks[1] = Time.GetTicksMsec();
                if (f == ForgeTriggerFrame && swordRef[0] is { } sword)
                    RunForge(sword, damage);
            },
            onFrameCaptured: (img, f) => {
                batch.SaveFrame(img, $"{dir}/{f:D3}");
                if (f == ForgeFrames - 1)
                    WriteForgeManifest(dir, ticks);
            },
            frameCount: ForgeFrames,
            waitExtraFrames: 30,
            ready: () => ready));
    }

    private static void RunForge(Node2D sword, float damage) {
        float size = Mathf.Clamp(damage / 200f, 0f, 1f);
        Vector2 target = Vector2.One * Mathf.Lerp(0.9f, 2f, size);
        Node2D container = sword.GetNodeOrNull<Node2D>("SwordBone/ScaleContainer");
        if (container?.GetNodeOrNull<Sprite2D>("BladeGlow") is { } glow) {
            Color orange = Color.FromHtml("#ff7300");
            Color faded = orange;
            faded.A = 0f;
            glow.Modulate = faded;
            glow.Visible = true;
            Tween glowTween = glow.CreateTween();
            glowTween.TweenProperty(glow, "modulate", orange, 0.05).SetEase(Tween.EaseType.Out);
            glowTween.Chain().TweenProperty(glow, "modulate", faded, 0.5).SetEase(Tween.EaseType.In)
                .SetTrans(Tween.TransitionType.Cubic);
        }
        if (container != null) {
            Burst(container, "SpawnFlames");
            Burst(container, "SpawnFlamesBack");
            if (container.GetNodeOrNull<GpuParticles2D>("ChargeParticles") is { } charge) {
                int amount = (int)(size * 30f);
                if (amount > 0) {
                    charge.Amount = amount;
                    charge.Visible = true;
                    charge.Emitting = true;
                }
            }
        }
        Tween scaleTween = sword.CreateTween();
        scaleTween.TweenProperty(sword, "scale", target * 1.2f, 0.05).SetEase(Tween.EaseType.Out)
            .SetTrans(Tween.TransitionType.Cubic);
        scaleTween.Chain().TweenCallback(Callable.From(() => {
            if (container != null) Burst(container, "ForgeSparks");
        }));
        scaleTween.Chain().TweenProperty(sword, "scale", target, 0.3).SetEase(Tween.EaseType.InOut)
            .SetTrans(Tween.TransitionType.Cubic);
    }

    private static void Burst(Node2D container, string name) {
        if (container.GetNodeOrNull<GpuParticles2D>(name) is { } particles) {
            particles.Visible = true;
            particles.Restart();
        }
    }

    private static void WriteForgeManifest(string dir, ulong[] ticks) {
        float fps = ticks[1] > ticks[0] ? (ForgeFrames - 1) * 1000f / (ticks[1] - ticks[0]) : 60f;
        string path = ExtractBatch.BaseDir.PathJoin(dir);
        DirAccess.MakeDirRecursiveAbsolute(path);
        var file = Godot.FileAccess.Open(path.PathJoin("manifest.json"), Godot.FileAccess.ModeFlags.Write);
        file.StoreString($"{{ \"fps\": {fps:F1}, \"frames\": {ForgeFrames}, \"loop\": false }}\n");
        file.Close();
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
                Toggle(container, "YellowDots", false);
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
        }, waitExtraFrames: 60, alphaRecover: true, ready: () => ready), trim: true, trimAlphaThreshold: 16);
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
