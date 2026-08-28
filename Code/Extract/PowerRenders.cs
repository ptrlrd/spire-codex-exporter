using Godot;
using MegaCrit.Sts2.Core.Models;

namespace SpireExtractor.Extract;

public static class PowerRenders {
    public static void Enqueue(ExtractBatch batch, bool mock) {
        List<(string, string)> betaArts = [];
        foreach (PowerModel power in ModelDb.AllPowers)
            if (ResourceLoader.Exists(power.BigBetaIconPath))
                betaArts.Add((power.Id.Entry, power.BigBetaIconPath));
        HashSet<string> placeholders = [];
        foreach (string id in BetaManifest.FindPlaceholders(betaArts)) {
            BetaManifest.PowerPlaceholder(id);
            placeholders.Add(id);
        }
        foreach (PowerModel power in ModelDb.AllPowers) {
            string id = power.Id.Entry.ToLowerInvariant();
            bool hasOfficial = ResourceLoader.Exists(power.BigIconPath);
            bool hasBeta = ResourceLoader.Exists(power.BigBetaIconPath);
            BetaManifest.Power(power.Id.Entry, hasOfficial, hasBeta);
            SaveTexture(batch, power.ResolvedBigIconPath, $"powers/{id}");
            if (hasOfficial && hasBeta && (mock || !placeholders.Contains(power.Id.Entry)))
                SaveTexture(batch, power.BigBetaIconPath, $"powers/beta/{id}");
            if (ResourceLoader.Exists(power.PackedIconPath)
                    && ResourceLoader.Load(power.PackedIconPath) is Texture2D packed)
                batch.Submit(new((Vector2I)packed.GetSize(), $"powers/icons/{id}",
                    action: drawer => drawer.DrawTexture(packed, Vector2.Zero)));
        }
    }

    private static void SaveTexture(ExtractBatch batch, string path, string outPath) {
        if (!ResourceLoader.Exists(path)) return;
        if (ResourceLoader.Load<Texture2D>(path, null, ResourceLoader.CacheMode.Reuse)?.GetImage() is { } img)
            batch.SaveDirect(img, outPath);
    }
}
