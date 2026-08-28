using Godot;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Potions;

namespace SpireExtractor.Extract;

public static class PotionRenders {
    private static readonly Vector2I ImgSize = new(64, 64);

    public static void Enqueue(ExtractBatch batch) {
        foreach (PotionModel potionModel in ModelDb.AllPotions) {
            PotionModel model = potionModel.ToMutable();
            batch.Submit(new(ImgSize, $"potions/{model.Id.Entry.ToLowerInvariant()}", onStart: drawer => {
                NPotion potion = NPotion.Create(model);
                drawer.AddChild(potion);
                potion.Modulate = Colors.White;
                potion.Position = (Vector2)ImgSize / 2f - potion.Size / 2f;
                potion.Model = model;
            }));
        }
    }
}
