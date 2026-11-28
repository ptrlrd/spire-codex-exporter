using System.Text;
using Godot;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Screens.InspectScreens;

namespace SpireExtractor.Extract;

public static class RelicRenders {
    private static readonly Vector2I ImgSize = new(200, 200);
    private static readonly Vector2I FrameCanvas = new(512, 512);
    private static TextureRect templateRect;
    private static TextureRect frameRect;

    private static readonly (string Name, float H, float S, float V, string Note)[] FrameTints = [
        ("base", 1f, 1f, 1f, "untinted texture"),
        ("common", 0.95f, 0.25f, 0.9f, "also used for starter relics"),
        ("uncommon", 0.426f, 0.8f, 1.1f, ""),
        ("rare", 1f, 0.8f, 1.15f, ""),
        ("shop", 0.525f, 2.5f, 0.85f, ""),
        ("event", 0.23f, 0.75f, 0.9f, ""),
        ("ancient", 0.875f, 3f, 0.9f, ""),
    ];

    public static void Enqueue(ExtractBatch batch, bool mock) {
        EnqueueFrames(batch);
        List<(string, string)> betaArts = [];
        foreach (RelicModel relic in ModelDb.AllRelics)
            if (ResourceLoader.Exists(relic.BigBetaIconPath))
                betaArts.Add((relic.Id.Entry, relic.BigBetaIconPath));
        HashSet<string> placeholders = [];
        foreach (string id in BetaManifest.FindPlaceholders(betaArts)) {
            BetaManifest.RelicPlaceholder(id);
            placeholders.Add(id);
        }
        foreach (RelicModel relic in ModelDb.AllRelics) {
            bool hasOfficial = ResourceLoader.Exists(relic.BigIconPath);
            bool hasBeta = ResourceLoader.Exists(relic.BigBetaIconPath);
            BetaManifest.Relic(relic.Id.Entry, hasOfficial, hasBeta);
            Submit(batch, relic, $"relics/{relic.Id.Entry.ToLowerInvariant()}", null);
            if (hasOfficial && hasBeta && (mock || !placeholders.Contains(relic.Id.Entry)))
                Submit(batch, relic, $"relics/beta/{relic.Id.Entry.ToLowerInvariant()}", relic.BigBetaIconPath);
        }
    }

    private static void EnsureTemplates() {
        if (templateRect != null) return;
        var screen = NInspectRelicScreen.Create();
        templateRect = screen.GetNode<TextureRect>("%RelicImage");
        frameRect = screen.GetNodeOrNull<TextureRect>("%Frame");
    }

    private static void EnqueueFrames(ExtractBatch batch) {
        foreach (var tint in FrameTints)
            batch.Submit(new(FrameCanvas, $"relics/frames/{tint.Name}", onStart: drawer => {
                EnsureTemplates();
                if (frameRect?.Texture == null) throw new InvalidOperationException("inspect screen has no %Frame");
                TextureRect rect = (TextureRect)frameRect.Duplicate();
                drawer.AddChild(rect);
                rect.Material = (Material)rect.Material.Duplicate();
                var mat = (ShaderMaterial)rect.Material;
                mat.SetShaderParameter("h", tint.H);
                mat.SetShaderParameter("s", tint.S);
                mat.SetShaderParameter("v", tint.V);
                rect.Position = Vector2.Zero;
                rect.Size = frameRect.Texture.GetSize();
            }), trim: true);
        WriteShaderValues();
    }

    private static void WriteShaderValues() {
        var text = new StringBuilder();
        text.Append("Relic inspect frame tints\n");
        text.Append("Shader: res://shaders/hsv.gdshader applied to the frame TextureRect; parameters h, s, v.\n");
        text.Append("Base texture: res://images/packed/inspect_relic_screen/relic_inspect_frame.png (exported as base.png, untinted).\n");
        text.Append("Per-rarity values from the game's relic inspect screen:\n\n");
        foreach (var tint in FrameTints)
            text.Append($"{tint.Name,-9} h={tint.H,-6} s={tint.S,-5} v={tint.V}{(tint.Note == "" ? "" : "   (" + tint.Note + ")")}\n");
        string dir = ExtractBatch.BaseDir.PathJoin("relics/frames");
        DirAccess.MakeDirRecursiveAbsolute(dir);
        var file = Godot.FileAccess.Open(dir.PathJoin("shader-values.txt"), Godot.FileAccess.ModeFlags.Write);
        file.StoreString(text.ToString());
        file.Close();
    }

    private static void Submit(ExtractBatch batch, RelicModel relic, string path, string texturePathOverride) {
        batch.Submit(new(ImgSize, path, onStart: drawer => {
            EnsureTemplates();
            TextureRect rect = (TextureRect)templateRect.Duplicate();
            drawer.AddChild(rect);
            rect.SelfModulate = Colors.White;
            rect.Texture = texturePathOverride != null
                ? ResourceLoader.Load<Texture2D>(texturePathOverride, null, ResourceLoader.CacheMode.Reuse)
                : relic.BigIcon;
            rect.Position = (Vector2)ImgSize / 2f - rect.Size / 2f;
        }));
    }
}
