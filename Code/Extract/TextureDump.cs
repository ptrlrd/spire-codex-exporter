using Godot;
using MegaCrit.Sts2.Core.Assets;
using FileAccess = Godot.FileAccess;

namespace SpireExtractor.Extract;

public static class TextureDump {
    public static void Run(ExtractBatch batch) {
        DumpDir(batch, "res://");
        DumpFonts(batch);
        AtlasManager.LoadAllAtlases();
        foreach (string atlasName in AtlasManager._knownAtlases) {
            string atlasDir = $"assets/atlas-sprites/{atlasName}";
            var atlas = AtlasManager._atlases[atlasName];
            foreach ((string spriteName, _) in atlas.SpriteMap) {
                var texture = AtlasManager.GetSprite(atlasName, spriteName);
                batch.Submit(new((Vector2I)texture.GetSize(), atlasDir.PathJoin(spriteName),
                    action: drawer => drawer.DrawTexture(texture, Vector2.Zero)));
            }
        }
    }

    private static string TidyPath(string resPath) {
        string p = resPath.Replace("res://", "");
        if (p.StartsWith("images/"))
            return "assets/" + p["images/".Length..];
        return "assets/other/" + p;
    }

    private static void DumpFonts(ExtractBatch batch) {
        CopyDir("res://fonts");

        void CopyDir(string dir) {
            using var da = DirAccess.Open(dir);
            if (da == null) return;
            foreach (string sub in da.GetDirectories())
                CopyDir(dir.PathJoin(sub));
            foreach (string file in da.GetFiles()) {
                string ext = file.GetExtension().ToLowerInvariant();
                if (ext is not ("ttf" or "otf" or "woff" or "woff2")) continue;
                string full = dir.PathJoin(file);
                if (!FileAccess.FileExists(full)) continue;
                using var f = FileAccess.Open(full, FileAccess.ModeFlags.Read);
                if (f == null) continue;
                batch.SaveRawBytes(f.GetBuffer((long)f.GetLength()), full.Replace("res://", "assets/"));
            }
        }
    }

    private static void DumpDir(ExtractBatch batch, string path) {
        foreach (var file in ResourceLoader.ListDirectory(path)) {
            if (file.EndsWith('/')) {
                DumpDir(batch, path.PathJoin(file));
                continue;
            }
            if (!file.EndsWith(".png") && !file.EndsWith(".webp") && !file.EndsWith(".jpg"))
                continue;
            var resource = ResourceLoader.Load(path.PathJoin(file));
            Image img = resource switch {
                Texture2D texture => texture.GetImage(),
                Image image => image,
                _ => null,
            };
            if (img == null) continue;

            string rel = TidyPath(path.PathJoin(file));
            batch.SaveDirect(img, rel[..rel.LastIndexOf('.')]);
        }
    }
}
