namespace Praetoria.Web.Services;

/// <summary>The glyphs of the creator's attributes, temperaments and gifts of birth (docs/CHARACTER.md, "Mind and body"), from the
/// sprite in index.html. The natures and aptitudes keep theirs on the screens that draw them; this is what they fall back to.</summary>
public static class CharacterIcons
{
    public static string Attribute(string id) => id switch
    {
        "intellect" => "brain", "presence" => "laurels", "cunning" => "cowled", "valour" => "crossed-sabres", "vigour" => "heart-beats", "resolve" => "checked-shield", _ => "medal"
    };
    /// <summary>A temperament's or a gift's glyph, or null for any other trait.</summary>
    public static string? Extra(string id) => id switch
    {
        "Brave" => "rally-the-troops", "Craven" => "anticlockwise-rotation", "Calm" => "candle-light", "Wrathful" => "threat", "Diligent" => "abacus", "Lazy" => "wooden-chair",
        "Gregarious" => "three-friends", "Shy" => "stone-bust", "Honest" => "wax-seal", "Deceitful" => "knife", "Patient" => "hourglass", "Impulsive" => "flying-flag",
        "Generous" => "receive-money", "Frugal" => "money-stack", "Forgiving" => "shaking-hands", "Kind" => "heart-organ", "Humble" => "roman-toga",
        "genius" => "smart", "quick" => "star", "slow" => "sundial", "strong" => "fortress", "slight" => "sprout", "hale" => "heart-beats", "sickly" => "pill",
        "striking" => "sun", "plain" => "position-marker", "iron_willed" => "honor", "highly_strung" => "stress", "keen_eyed" => "target-arrows",
        _ => null
    };
}
