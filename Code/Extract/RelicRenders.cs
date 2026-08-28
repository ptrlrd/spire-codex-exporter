using Godot;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Screens.InspectScreens;

namespace SpireExtractor.Extract;

public static class RelicRenders {
    private static readonly Vector2I ImgSize = new(200, 200);
    private static TextureRect templateRect;

    public static void Enqueue(ExtractBatch batch, bool mock) {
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

    private static void Submit(ExtractBatch batch, RelicModel relic, string path, string texturePathOverride) {
        batch.Submit(new(ImgSize, path, onStart: drawer => {
            if (templateRect == null) {
                var screen = NInspectRelicScreen.Create();
                templateRect = screen.GetNode<TextureRect>("%RelicImage");
            }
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
