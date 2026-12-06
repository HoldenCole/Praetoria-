using Praetoria.Core.Data;
using Praetoria.Core.State;

namespace Praetoria.Core.Creation;

/// <summary>
/// What the creator's choices would make of a written start's protagonist, by the rules <see cref="CharacterCreation.Apply"/> follows,
/// without touching a world: the creator shows it while the choices are made (its header's portrait, line and trait tiles; docs/VISUAL_SYSTEM.md
/// 10). A name, a sex, a service and an ambition chosen replace the start's own, and a background's leaning stands in for a service or an
/// ambition not chosen; traits chosen take the place of the start's own, and a background adds its own on top.
/// </summary>
public static class CreationPreview
{
    /// <summary>The protagonist as the choices would make them.</summary>
    public sealed record Made(string Name, string Sex, string Track, string Ambition, IReadOnlyList<string> Nature, IReadOnlyList<string> Aptitude, BackgroundDef? Background);

    public static Made Of(Character p, CreationOptions o, ContentDatabase content)
    {
        var bg = o.BackgroundId != null ? content.Backgrounds.ById(o.BackgroundId) : null;
        static List<string> Traits(IReadOnlyCollection<string> chosen, IEnumerable<string> written, IReadOnlyList<string>? added) =>
            (chosen.Count > 0 ? chosen : written).Concat(added ?? Array.Empty<string>()).Distinct().ToList();
        return new Made(
            string.IsNullOrWhiteSpace(o.Name) ? p.Name : o.Name.Trim(),
            o.Sex ?? p.Sex,
            o.CareerTrack ?? bg?.TrackHint ?? p.CareerTrack,
            o.Ambition ?? (p.Ambition.Length > 0 ? p.Ambition : bg?.AmbitionHint ?? p.Ambition),   // the start's own unless chosen (round 2, B-20)
            Traits(o.Nature, p.NatureTraits.OrderBy(t => t, StringComparer.Ordinal), bg?.Nature),
            Traits(o.Aptitude, p.AptitudeTraits.OrderBy(t => t, StringComparer.Ordinal), bg?.Aptitude),
            bg);
    }

    /// <summary>Traits picked in the creator as they go to <see cref="CharacterCreation"/>: none when they are the start's own (or nothing was
    /// picked), so a start whose traits were left as they are, or put back as they were, is begun exactly as written.</summary>
    public static List<string> Chosen(IReadOnlyCollection<string> picks, IReadOnlyCollection<string> written) =>
        picks.Count == 0 || (picks.Count == written.Count && picks.All(written.Contains)) ? new List<string>() : picks.ToList();
}
