using Praetoria.Core.Presentation;

namespace Praetoria.Web.Services;

/// <summary>The painted portraits (docs/ART_DIRECTION.md, "Portraits"; made by tools/art/portraits.py), as the client loads them. The book of
/// faces and the rules of who wears which are in Core (<see cref="FaceBook"/>, <see cref="FaceCast"/>), where the tests read them; this is
/// what the creator asks of them: the faces a player may choose among, and one face across a life.</summary>
public sealed class PortraitLibrary
{
    public FaceBook Book { get; }
    private PortraitLibrary(FaceBook book) => Book = book;
    public int Count => Book.Count;
    public static readonly string[] Bands = FaceBook.Bands;
    public static readonly string[] BandNames = { "a child", "in youth", "grown", "in middle age", "in old age" };

    /// <summary>The finishes the faces are kept in (docs/ART_DIRECTION.md, "Portraits"): the paintings, and the modelled heads engraved, carved
    /// or as they are. The same names and ages in each, so who wears which face (<see cref="FaceCast"/>) is the same whatever the finish.</summary>
    public static readonly string[] Finishes = { "painted", "engraved", "carved", "modelled" };
    /// <summary>The finish chosen in Options.</summary>
    public static string Finish { get; private set; } = "painted";
    /// <summary>The finish has changed: every plate on the screen takes its picture again.</summary>
    public static event Action? Refinished;
    public static void SetFinish(string finish) { if (finish == Finish || !Finishes.Contains(finish)) return; Finish = finish; Refinished?.Invoke(); }
    /// <summary>A picture, in the finish chosen.</summary>
    public static string? Finished(string? url) => url == null || Finish == "painted" ? url : url.Replace("img/portraits/", $"img/faces/{Finish}/");

    public static PortraitLibrary Parse(string manifestJson) => new(FaceBook.Parse(manifestJson));

    /// <summary>The picture for someone the world does not hold (the creator's previews), or null where the plate draws the stand-in.
    /// <paramref name="chosen"/> is a face the player picked, counted among the faces of their sex and ancestry; otherwise the id decides.</summary>
    public string? Url(string id, string sex, int age, string ancestry, int chosen = -1) => Finished(FaceCast.Picture(null, null, Book, id, sex, age, ancestry, chosen));

    /// <summary>How many faces there are to choose from for a sex and an ancestry.</summary>
    public int Choices(string sex, string ancestry) => Book.Painted(sex, ancestry).Count;
    /// <summary>Every face of a sex and an ancestry at an age, in the order a chosen face is counted in: for a player picking their own. A face
    /// not painted at that age shows itself at the nearest age it was painted at, so each choice is that face and no other.</summary>
    public IReadOnlyList<string> Faces(string sex, string ancestry, int age)
    {
        string band = FaceCast.Band(age, sex) ?? "child"; int at = Array.IndexOf(Bands, band);
        return Book.Painted(sex, ancestry).Select(f => Enumerable.Range(0, Bands.Length).OrderBy(i => Math.Abs(i - at)).ThenByDescending(i => i).Select(i => Bands[i]).Where(f.Has).Select(b => Finished(f.Url(b))).FirstOrDefault() ?? "").ToList();
    }
    /// <summary>One chosen face at each age it was painted at: who the player will be across a life.</summary>
    public IReadOnlyList<(string when, string url)> Life(string sex, string ancestry, int chosen)
    {
        var pool = Book.Painted(sex, ancestry); if (chosen < 0 || pool.Count == 0) return Array.Empty<(string, string)>();
        var face = pool[chosen % pool.Count];
        return Bands.Select((b, i) => (BandNames[i], face.Has(b) ? Finished(face.Url(b))! : "")).Where(x => x.Item2.Length > 0).ToList();
    }
}
