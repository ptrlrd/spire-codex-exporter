using System.Security.Cryptography;
using System.Text;
using Godot;

namespace SpireExtractor.Extract;

public static class BetaManifest {
    private static readonly List<string> cardsWithBeta = [];
    private static readonly List<string> cardsBetaPlaceholder = [];
    private static readonly List<string> relicsOfficialAndBeta = [];
    private static readonly List<string> relicsBetaOnly = [];
    private static readonly List<string> relicsBetaPlaceholder = [];
    private static readonly List<string> relicsMissingArt = [];
    private static readonly List<string> powersOfficialAndBeta = [];
    private static readonly List<string> powersBetaOnly = [];
    private static readonly List<string> powersBetaPlaceholder = [];
    private static readonly List<string> powersMissingArt = [];

    public static void Reset() {
        cardsWithBeta.Clear();
        cardsBetaPlaceholder.Clear();
        relicsOfficialAndBeta.Clear();
        relicsBetaOnly.Clear();
        relicsBetaPlaceholder.Clear();
        relicsMissingArt.Clear();
        powersOfficialAndBeta.Clear();
        powersBetaOnly.Clear();
        powersBetaPlaceholder.Clear();
        powersMissingArt.Clear();
    }

    public static void Card(string id) => cardsWithBeta.Add(id);
    public static void CardPlaceholder(string id) => cardsBetaPlaceholder.Add(id);
    public static void RelicPlaceholder(string id) => relicsBetaPlaceholder.Add(id);
    public static void PowerPlaceholder(string id) => powersBetaPlaceholder.Add(id);

    public static void Relic(string id, bool hasOfficial, bool hasBeta) {
        if (hasOfficial && hasBeta) relicsOfficialAndBeta.Add(id);
        else if (hasBeta) relicsBetaOnly.Add(id);
        else if (!hasOfficial) relicsMissingArt.Add(id);
    }

    public static void Power(string id, bool hasOfficial, bool hasBeta) {
        if (hasOfficial && hasBeta) powersOfficialAndBeta.Add(id);
        else if (hasBeta) powersBetaOnly.Add(id);
        else if (!hasOfficial) powersMissingArt.Add(id);
    }

    public static List<string> FindPlaceholders(List<(string Id, string TexPath)> items) {
        var groups = new Dictionary<string, List<string>>();
        using var md5 = MD5.Create();
        foreach (var (id, path) in items) {
            if (ResourceLoader.Load<Texture2D>(path, null, ResourceLoader.CacheMode.Reuse) is not { } tex)
                continue;
            Image img = tex.GetImage();
            if (img == null) continue;
            string key;
            try {
                key = $"{img.GetWidth()}x{img.GetHeight()}|" + Convert.ToHexString(md5.ComputeHash(img.GetData()));
            } finally {
                img.Dispose();
            }
            if (!groups.TryGetValue(key, out var list)) groups[key] = list = [];
            list.Add(id);
        }
        return groups.Values.Where(g => g.Count >= 3).SelectMany(g => g).ToList();
    }

    public static void Write() {
        if (cardsWithBeta.Count + relicsOfficialAndBeta.Count + relicsBetaOnly.Count + relicsMissingArt.Count
            + powersOfficialAndBeta.Count + powersBetaOnly.Count + powersMissingArt.Count == 0)
            return;
        var json = new StringBuilder();
        json.Append("{\n");
        json.Append($"  \"cardsWithBetaPortrait\": {Arr(cardsWithBeta)},\n");
        json.Append($"  \"cardsBetaPlaceholderArt\": {Arr(cardsBetaPlaceholder)},\n");
        json.Append($"  \"relicsOfficialAndBeta\": {Arr(relicsOfficialAndBeta)},\n");
        json.Append($"  \"relicsBetaOnly\": {Arr(relicsBetaOnly)},\n");
        json.Append($"  \"relicsBetaPlaceholderArt\": {Arr(relicsBetaPlaceholder)},\n");
        json.Append($"  \"relicsMissingArt\": {Arr(relicsMissingArt)},\n");
        json.Append($"  \"powersOfficialAndBeta\": {Arr(powersOfficialAndBeta)},\n");
        json.Append($"  \"powersBetaOnly\": {Arr(powersBetaOnly)},\n");
        json.Append($"  \"powersBetaPlaceholderArt\": {Arr(powersBetaPlaceholder)},\n");
        json.Append($"  \"powersMissingArt\": {Arr(powersMissingArt)}\n");
        json.Append("}\n");
        var file = Godot.FileAccess.Open(ExtractBatch.BaseDir.PathJoin("beta-art-manifest.json"), Godot.FileAccess.ModeFlags.Write);
        file.StoreString(json.ToString());
        file.Close();

        static string Arr(List<string> ids) => "[" + string.Join(", ", ids.Select(i => $"\"{i}\"")) + "]";
    }
}
