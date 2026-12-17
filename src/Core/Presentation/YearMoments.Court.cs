using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Presentation;

/// <summary>
/// The court's moments of the year (the persona playtest, round 2, F-06): the New Reign, when the throne has passed to another as the year
/// turned. It follows the old monarch's death in the same year's cards, names the new one, the consort, what each monarch thought of the
/// player's head, and what it means for the player's aim and place at court. Read only; no dice.
/// </summary>
public static partial class YearMoments
{
    public const string Reign = "reign";
    /// <summary>A new reign weighs as a war declared: it is a card, after the deaths of the year.</summary>
    public const int NewReign = 85;

    private static void Court(World w, Character head, House house, int year, List<Moment> list)
    {
        if (ReignCarded(w, head, house) is not { } r) return;
        var (old, now, before) = r;
        string style = Pronoun.Monarch(now), oldStyle = Pronoun.Monarch(old);
        int regard = ImperialCourt.Regard(w, head);
        var consort = DynastySystem.Spouse(w, now);
        // the head is the new monarch's consort: the card is the head's own (the Institute playthrough of 2026-12-17: the Empress was "your
        // wife", and the card had her not yet made up her mind about you, with Cassian Thorne twice on it, as consort and as you)
        bool mine = consort?.Id == head.Id;
        string how = old.Alive ? $"{old.Name} is cast down" : $"{old.Name}, {oldStyle}, is dead";
        string favour = old.Alive || before == 0 ? "" : $" {old.Name} thought {Counted.Signed(before)} of you, and that went with {Pronoun.Him(old)}.";
        int place = ImperialCourt.PlaceOf(w, head);
        string aim = !mine && (head.Ambition == "master_the_senate" || place > 0)
            ? $" Win the {style}'s favour: the favour you had was {First(old.Name)}'s.{(place > 0 ? $" Your place at court, {ImperialCourt.PlaceName(w, head, place)}, is kept: it is the court's, not the one who sat on the throne." : "")}"
            : "";
        var around = new List<MomentFace> { new(head.Id, mine ? "you · consort" : "you") };
        if (consort != null && !mine) around.Insert(0, new MomentFace(consort.Id, Join("consort", w.House(consort.HouseId)?.Name ?? "")));
        if (!old.Alive) around.Add(new MomentFace(old.Id, Join("the late " + oldStyle.ToLowerInvariant(), $"died at {old.Age}")));
        list.Add(new Moment(Reign, "reign:" + now.Id + ":" + year, NewReign, "The new reign", $"{now.Name} is {style}",
            $"{how}, and {now.Name} holds the throne as {style}{(mine ? $", with you as {Pronoun.His(now)} consort" : consort != null ? $", with {consort.Name} as {Pronoun.His(now)} consort" : "")}. {Pronoun.HeCap(now)} thinks {Counted.Signed(regard)} of you.{favour}{aim}",
            mine ? $"Stand at {Pronoun.His(now)} shoulder" : "Kneel to the new reign", "crown",
            new[] { new MomentFace(now.Id, Join(style, now.Age > 0 ? $"{now.Age}" : "", w.House(now.HouseId)?.Name ?? "")) }, around, now.HouseId,
            now.Id, YearInBrief.Senate, "info", $"{how}: {now.Name} holds the throne as {style}, and thinks {Counted.Signed(regard)} of you.{favour}", "houses")
        {
            // the death is told here and not on a card of its own (the Institute playthrough, 2026-12-16: "The new reign" and "The Emperor is
            // dead" were two cards of one death, and the one said the heir might never have heard your name while the other said she knew you)
            Why = mine ? ConsortWhy(now)
                : old.Alive ? "The throne has a new master. The court that opened its doors to your name answers now to someone who may never have heard it."
                : FallenWhy(w, old, now, before, regard, AsEmperor),
        });
    }

    /// <summary>What the new reign is to the head who is its consort.</summary>
    public static string ConsortWhy(Character now)
    {
        string spouse = now.Sex == "female" ? "wife" : now.Sex == "male" ? "husband" : "spouse", his = Pronoun.His(now), him = Pronoun.Him(now);
        return $"{now.Name} is your {spouse}, and the throne is {Pronoun.Hers(now)} now. You stand at {his} shoulder as {his} consort, and the court will come to you for what it dares not ask of {him}.";
    }

    /// <summary>The new reign the year's card tells, or null: none, or one of your own house or yourself on the throne (the seat's own story).</summary>
    private static (Character old, Character now, int before)? ReignCarded(World w, Character head, House house) =>
        ImperialCourt.NewReign(w) is { } r && r.now.HouseId != house.Id && r.now.Id != head.Id ? r : null;

    private static string First(string name) { int space = name.IndexOf(' '); return space > 0 ? name[..space] : name; }
}
