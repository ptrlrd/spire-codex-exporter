using Godot;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Nodes.Cards;

namespace SpireExtractor.Extract;

public static class AttachmentRenders {
    private static readonly Vector2I TabSize = new(68, 54);
    private static readonly Vector2I CardSize = new(734, 916);

    public static void Enqueue(ExtractBatch batch, bool enchants, bool afflictions) {
        if (enchants) {
            PackedScene cardScene = GD.Load<PackedScene>(NCard._scenePath);
            foreach (EnchantmentModel enchantment in ModelDb.DebugEnchantments) {
                EnchantmentModel ench = enchantment.ToMutable();
                ench.Amount = 999;
                batch.Submit(TabRequest(cardScene, ench));
            }
        }
        EnqueueCards(batch, null, enchants, afflictions);
    }

    public static void EnqueueCards(ExtractBatch batch, string lang, bool enchants, bool afflictions) {
        PackedScene cardScene = GD.Load<PackedScene>(NCard._scenePath);
        string sub = lang == null ? "" : $"{lang}/";
        if (enchants)
            foreach (EnchantmentModel enchantment in ModelDb.DebugEnchantments) {
                string dir = $"enchantments-cards/{sub}{enchantment.Id.Entry.ToLowerInvariant()}";
                foreach (var (canonical, upgrades, name) in CardRenders.LibraryCardStates())
                    batch.Submit(MatrixRequest(cardScene, $"{dir}/{name}", canonical, upgrades, enchantment, null));
            }
        if (afflictions)
            foreach (AfflictionModel affliction in ModelDb.DebugAfflictions) {
                string dir = $"afflictions-cards/{sub}{affliction.Id.Entry.ToLowerInvariant()}";
                foreach (var (canonical, upgrades, name) in CardRenders.LibraryCardStates())
                    batch.Submit(MatrixRequest(cardScene, $"{dir}/{name}", canonical, upgrades, null, affliction));
            }
    }

    private static ViewportManager.DrawRequest MatrixRequest(PackedScene cardScene, string path, CardModel canonical, int upgrades, EnchantmentModel ench, AfflictionModel aff) =>
        new(CardSize, path, onStart: drawer => {
            CardModel model = canonical.ToMutable();
            for (int i = 0; i < upgrades; i++)
                model.UpgradeInternal();
            if (ench != null) {
                EnchantmentModel e = ench.ToMutable();
                e.Amount = 999;
                model.EnchantInternal(e, e.Amount);

                try { (model.Enchantment ?? e).RecalculateValues(); } catch (Exception ex) {
                    Log.Info($"[SpireExtractor] RecalculateValues failed for {ench.Id.Entry} ({ex.Message}); amount may render as 0");
                }
            }
            if (aff != null) {
                AfflictionModel a = aff.ToMutable();
                model.AfflictInternal(a, a.Amount);
            }
            NCard card = cardScene.Instantiate<NCard>();
            drawer.AddChild(card);
            card.Scale = Vector2.One * 2f;
            card.Modulate = Colors.White;
            card.Position = (Vector2)CardSize / 2f;
            card.Model = model;
            card.UpdateVisuals(PileType.None, CardPreviewMode.Normal);

            card._enchantmentLabel.Visible = false;

            card._descriptionLabel.Text = card._descriptionLabel.Text.Replace("999", "X");

            CardRenders.FreezeFlame(card, 0);
        });

    private static ViewportManager.DrawRequest TabRequest(PackedScene cardScene, EnchantmentModel model) =>
        new(TabSize, $"enchantments/{model.Id.Entry.ToLowerInvariant()}", onStart: drawer => {
            NCard card = cardScene.Instantiate<NCard>();
            drawer.AddChild(card);
            card.Model = ((CardModel)ModelDb.Get(typeof(UltimateDefend))).ToMutable();
            card.UpdateVisuals(PileType.None, CardPreviewMode.Normal);
            Control tab = new() { Size = Vector2.Zero };
            card._enchantmentTab.Show();
            card._enchantmentIcon.Texture = model.Icon;
            card._enchantmentLabel.Visible = false;
            card._enchantmentTab.Reparent(tab);
            drawer.AddChild(tab);
            tab.Position = new(164, 161);
            card.QueueFree();
        });
}
