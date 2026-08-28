using Godot;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;

namespace SpireExtractor.Extract;

public static class CardFrameRenders {
    private static readonly string[] Rarities =
        ["common", "uncommon", "rare", "curse", "status", "event", "quest", "ancient"];
    private static readonly string[] FrameTypes = ["attack", "skill", "power", "quest"];
    private static readonly string[] BorderTypes = ["attack", "skill", "power"];

    public static void Enqueue(ExtractBatch batch) {
        var pools = new List<(string Name, CardPoolModel Pool)>();
        foreach (CharacterModel character in ModelDb.AllCharacters)
            pools.Add((character.Id.Entry.ToLowerInvariant(), character.CardPool));
        pools.Add(("colorless", ModelDb.CardPool<ColorlessCardPool>()));
        pools.Add(("curse", ModelDb.CardPool<CurseCardPool>()));
        pools.Add(("quest", ModelDb.CardPool<QuestCardPool>()));

        foreach (string type in FrameTypes) {
            Texture2D frame = UiSprite($"card_frame_{type}_s");
            foreach (var (name, pool) in pools)
                Submit(batch, frame, $"frame_{type}_{name}", pool.FrameMaterial);
        }

        Texture2D bannerTex = UiSprite("card_banner");
        foreach (string rarity in Rarities)
            Submit(batch, bannerTex, $"banner_{rarity}", BannerMaterial(rarity));

        foreach (string type in BorderTypes) {
            Texture2D border = UiSprite($"card_portrait_border_{type}_s");
            foreach (string rarity in Rarities)
                Submit(batch, border, $"border_{type}_{rarity}", BannerMaterial(rarity));
        }

        Texture2D plaque = UiSprite("card_portrait_border_plaque_s");
        foreach (string rarity in Rarities)
            Submit(batch, plaque, $"plaque_{rarity}", BannerMaterial(rarity));

        foreach (var (name, pool) in pools)
            Submit(batch, Load(pool.EnergyIconPath), $"energy_{name}");
        Submit(batch, UiSprite("card_unplayable_icon"), "unplayable_icon");

        Submit(batch, UiSprite("ancient_banner"), "banner_ancient_raw");
        Submit(batch, Load(CardModel.AncientBorderPath), "ancient_border");
        Submit(batch, Load("res://images/vfx/ui/ui_card_mask.png"), "ancient_glass");
        foreach (string type in FrameTypes)
            Submit(batch, Load(ImageHelper.GetImagePath($"atlases/compressed_atlas.sprites/ancient_text_bg_{type}.png.tres")),
                $"ancient_textbg_{type}", optional: type == "quest");
        for (int i = 0; ; i++) {
            string path = $"res://images/atlases/compressed.sprites/card_template/ancient_flame/ancient_card_flame_{i}.tres";
            if (!ResourceLoader.Exists(path)) break;
            Texture2D flameFrame = Load(path);
            if (i == 0)
                Submit(batch, flameFrame, "ancient_flame");
            Submit(batch, flameFrame, $"ancient_flame_{i}");
        }
    }

    private static Material BannerMaterial(string rarity) {
        string path = $"res://materials/cards/banners/card_banner_{rarity}_mat.tres";
        if (!ResourceLoader.Exists(path)) {
            Log.Info($"[SpireExtractor] card-frame material missing: {path}");
            return null;
        }
        return ResourceLoader.Load<Material>(path, null, ResourceLoader.CacheMode.Reuse);
    }

    private static Texture2D UiSprite(string name) =>
        Load(ImageHelper.GetImagePath($"atlases/ui_atlas.sprites/card/{name}.tres"));

    private static Texture2D Load(string path) {
        if (ResourceLoader.Exists(path))
            return ResourceLoader.Load<Texture2D>(path, null, ResourceLoader.CacheMode.Reuse);
        return null;
    }

    private static void Submit(ExtractBatch batch, Texture2D tex, string name, Material material = null, bool optional = false) {
        if (tex == null) {
            if (!optional) {
                Log.Info($"[SpireExtractor] card-frame piece missing: {name}");
                ViewportManager.LastError ??= $"card-frames/{name}: source texture missing";
            }
            return;
        }
        Vector2I size = (Vector2I)tex.GetSize();
        batch.Submit(new(size, $"card-frames/{name}", onStart: drawer => {
            drawer.AddChild(new TextureRect {
                Texture = tex,
                Material = material,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.Scale,
                Size = size,
            });
        }));
    }
}
