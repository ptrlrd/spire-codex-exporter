namespace SpireExtractor.Extract;

public struct ExtractConfig {
    public bool Cards;
    public bool BetaCardArt;
    public string[] CardsFilter;

    public string[] Languages;
    public bool SkipBaseMatrix;

    public bool Enchantments;
    public bool Afflictions;

    public bool CardFrames;
    public bool Creatures;
    public bool SkinVariants;

    public bool FormVfx;
    public bool Animations;
    public string[] AnimationsFilter;

    public bool GlowAlpha;
    public bool Relics;
    public bool Potions;
    public bool Powers;
    public bool Backgrounds;
    public bool Misc;
    public bool Mock;
    public bool TexDump;
}
